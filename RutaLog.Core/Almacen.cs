using System.Text.Json;
using System.Text.RegularExpressions;

namespace RutaLog.Core;

public enum Urgencia { Estandar, Express }
public enum EstadoEnvio { EnAlmacen, EnTransito, Entregado }

public sealed record Cliente(string Nombre);
public sealed record Pedido(string CodigoPostal, int Origen, int Destino, Urgencia Urgencia);
public sealed record DatosEnvio(string Guia, Cliente Cliente, Pedido Pedido, decimal Peso);
public sealed record Envio(DatosEnvio Datos, long Turno, EstadoEnvio Estado = EstadoEnvio.EnAlmacen, string? Unidad = null)
{
    public string Guia => Datos.Guia;
}
public sealed record Vehiculo(string Id, string Nombre, decimal Capacidad);
public sealed record CargaVehicular(Vehiculo Vehiculo, decimal Carga);
public sealed record Cambio(string Accion, Envio? Antes, Envio? Despues)
{
    public string Guia => (Despues ?? Antes)!.Guia;
}
public sealed record Evento(DateTimeOffset Hora, string Accion, string Guia, string Estado);
public sealed record Instantanea(long SiguienteTurno, Envio[] Envios, Cambio[] PendientesDeDeshacer, Evento[] Bitacora);

public interface IAlmacenEstado
{
    Instantanea? Leer();
    void Guardar(Instantanea estado);
}

/// <summary>Escribe en el mismo directorio y publica mediante reemplazo para evitar archivos parciales.</summary>
public sealed class ArchivoAlmacen(string ruta) : IAlmacenEstado
{
    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    public Instantanea? Leer()
    {
        if (!File.Exists(ruta)) return null;
        using var stream = File.OpenRead(ruta);
        return JsonSerializer.Deserialize<Instantanea>(stream, Opciones)
            ?? throw new InvalidDataException("El archivo del almacén está vacío.");
    }

    public void Guardar(Instantanea estado)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        string temporal = ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, estado, Opciones);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporal); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

/// <summary>Coordina los índices, la flota y la pila. Los cambios representan imágenes anterior y posterior.</summary>
public sealed partial class Almacen
{
    private sealed class Entrada(Envio envio)
    {
        public Envio Envio { get; } = envio;
        public Monticulo<Envio>.Referencia? EnCola { get; set; }
    }

    private static readonly Vehiculo[] Flota =
    [
        new("VH-01", "Van urbana", 120), new("VH-02", "Furgón regional", 350), new("VH-03", "Camión de carga", 1_200)
    ];

    private readonly TablaHash<Entrada> catalogo = new();
    private readonly Monticulo<Envio> cola = new(CompararTurno);
    private readonly Pila<Cambio> deshacer = new();
    private readonly List<Evento> bitacora = [];
    private readonly decimal[] cargas = new decimal[Flota.Length];
    private readonly IAlmacenEstado? archivo;
    private readonly int cantidadNodos;
    private long siguienteTurno = 1;

    public Almacen(int cantidadNodos, IAlmacenEstado? archivo = null, bool incluirDemo = false)
    {
        if (cantidadNodos <= 0) throw new ArgumentOutOfRangeException(nameof(cantidadNodos));
        this.cantidadNodos = cantidadNodos;
        this.archivo = archivo;
        var estado = archivo?.Leer();
        if (estado is not null) Cargar(estado);
        else if (incluirDemo) CargarDemo();
    }

    public int Pendientes => cola.Count;
    public int Count => catalogo.Count;
    public int CapacidadIndice => catalogo.Capacidad;
    public double FactorCarga => catalogo.Carga;
    public string? UltimaAccion => deshacer.IntentarVer(out var cambio) ? $"{cambio.Accion} · {cambio.Guia}" : null;
    public Envio? Proximo => cola.IntentarVer(out var envio) ? envio : null;
    public IEnumerable<Envio> Envios => catalogo.Valores().Select(entrada => entrada.Envio);
    public IEnumerable<Evento> Eventos => bitacora.AsEnumerable().Reverse();
    public IEnumerable<CargaVehicular> Vehiculos => Flota.Select((vehiculo, i) => new CargaVehicular(vehiculo, cargas[i]));

    [GeneratedRegex("^[A-Z0-9-]{3,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoGuia();
    [GeneratedRegex("^[0-9]{5}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoCodigoPostal();

    public static string NormalizarGuia(string guia) => guia.Trim().ToUpperInvariant();
    public Envio? Buscar(string guia) => catalogo.Buscar(NormalizarGuia(guia), out var entrada) ? entrada.Envio : null;
    public (uint Hash, int Cubeta, string[] Visitadas, bool Encontrada) Trazar(string guia) =>
        catalogo.Trazar(NormalizarGuia(guia));

    public void Registrar(DatosEnvio datos)
    {
        datos = Validar(datos);
        if (catalogo.Buscar(datos.Guia, out _)) throw new InvalidOperationException("La guía ya está registrada.");
        long turno = siguienteTurno;
        siguienteTurno = checked(turno + 1);
        try { Confirmar(new Cambio("Registro", null, new Envio(datos, turno))); }
        catch { siguienteTurno = turno; throw; }
    }

    public void Editar(string guia, DatosEnvio datos)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        datos = Validar(datos with { Guia = anterior.Guia });
        if (datos != anterior.Datos) Confirmar(new Cambio("Edición", anterior, anterior with { Datos = datos }));
    }

    public void Eliminar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        Confirmar(new Cambio("Baja", anterior, null));
    }

    public Envio Despachar(string unidad)
    {
        var anterior = Proximo ?? throw new InvalidOperationException("La cola de despacho está vacía.");
        int i = IndiceUnidad(unidad);
        decimal libre = Flota[i].Capacidad - cargas[i];
        if (anterior.Datos.Peso > libre)
            throw new InvalidOperationException($"La guía {anterior.Guia} pesa {anterior.Datos.Peso:0.##} kg. La unidad tiene {libre:0.##} kg libres.");
        var enviado = anterior with { Estado = EstadoEnvio.EnTransito, Unidad = unidad };
        Confirmar(new Cambio("Despacho", anterior, enviado));
        return enviado;
    }

    public void Entregar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnTransito);
        Confirmar(new Cambio("Entrega", anterior, anterior with { Estado = EstadoEnvio.Entregado }));
    }

    public bool Deshacer()
    {
        if (!deshacer.IntentarVer(out var cambio)) return false;
        Aplicar(cambio.Despues, cambio.Antes);
        deshacer.IntentarDesapilar(out _);
        bitacora.Add(NuevoEvento($"Deshacer {cambio.Accion.ToLowerInvariant()}", cambio.Guia, cambio.Antes));
        try { Guardar(); }
        catch
        {
            bitacora.RemoveAt(bitacora.Count - 1);
            deshacer.Apilar(cambio);
            Aplicar(cambio.Antes, cambio.Despues);
            throw;
        }
        return true;
    }

    public static int CompararTurno(Envio a, Envio b)
    {
        int urgencia = b.Datos.Pedido.Urgencia.CompareTo(a.Datos.Pedido.Urgencia);
        return urgencia != 0 ? urgencia : a.Turno.CompareTo(b.Turno);
    }

    private void Confirmar(Cambio cambio)
    {
        Aplicar(cambio.Antes, cambio.Despues);
        deshacer.Apilar(cambio);
        bitacora.Add(NuevoEvento(cambio.Accion, cambio.Guia, cambio.Despues));
        try { Guardar(); }
        catch
        {
            bitacora.RemoveAt(bitacora.Count - 1);
            deshacer.IntentarDesapilar(out _);
            Aplicar(cambio.Despues, cambio.Antes);
            throw;
        }
    }

    private void Aplicar(Envio? antes, Envio? despues)
    {
        if (antes is not null)
        {
            if (!catalogo.Buscar(antes.Guia, out var entrada))
                throw new InvalidDataException("La operación hace referencia a una guía ausente.");
            if (entrada.EnCola is { } referencia) cola.Quitar(referencia);
            if (antes.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(antes.Unidad!)] -= antes.Datos.Peso;
            catalogo.Quitar(antes.Guia);
        }
        if (despues is not null)
        {
            var entrada = new Entrada(despues);
            if (!catalogo.Agregar(despues.Guia, entrada)) throw new InvalidDataException("El almacén contiene guías duplicadas.");
            if (despues.Estado == EstadoEnvio.EnAlmacen) entrada.EnCola = cola.Agregar(despues);
            if (despues.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(despues.Unidad!)] += despues.Datos.Peso;
        }
    }

    private static Evento NuevoEvento(string accion, string guia, Envio? estado) =>
        new(DateTimeOffset.Now, accion, guia, estado is null ? "Retirado" : NombreEstado(estado.Estado));

    public static string NombreEstado(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.EnAlmacen => "En almacén",
        EstadoEnvio.EnTransito => "En tránsito",
        EstadoEnvio.Entregado => "Entregado",
        _ => throw new ArgumentOutOfRangeException(nameof(estado))
    };

    private Envio ExigirEstado(string guia, EstadoEnvio estado)
    {
        var envio = Buscar(guia) ?? throw new InvalidOperationException("La guía no existe.");
        if (envio.Estado != estado) throw new InvalidOperationException($"La guía debe estar en estado «{NombreEstado(estado)}».");
        return envio;
    }

    private DatosEnvio Validar(DatosEnvio datos)
    {
        string guia = NormalizarGuia(datos.Guia);
        string cliente = datos.Cliente.Nombre.Trim();
        string cp = datos.Pedido.CodigoPostal.Trim();
        if (!FormatoGuia().IsMatch(guia)) throw new ArgumentException("Escribe una guía de 3 a 24 letras, dígitos o guiones.");
        if (cliente.Length is < 2 or > 100) throw new ArgumentException("Escribe un nombre de cliente de 2 a 100 caracteres.");
        if (!FormatoCodigoPostal().IsMatch(cp)) throw new ArgumentException("El código postal debe tener cinco dígitos.");
        if (datos.Peso <= 0 || datos.Peso > Flota[^1].Capacidad)
            throw new ArgumentException($"El peso debe ser mayor que cero y de hasta {Flota[^1].Capacidad:0} kg.");
        if (!Enum.IsDefined(datos.Pedido.Urgencia) || (uint)datos.Pedido.Origen >= (uint)cantidadNodos ||
            (uint)datos.Pedido.Destino >= (uint)cantidadNodos || datos.Pedido.Origen == datos.Pedido.Destino)
            throw new ArgumentException("Selecciona una urgencia y dos nodos distintos de la red.");
        return datos with { Guia = guia, Cliente = new Cliente(cliente), Pedido = datos.Pedido with { CodigoPostal = cp } };
    }

    private static int IndiceUnidad(string id)
    {
        for (int i = 0; i < Flota.Length; i++)
            if (Flota[i].Id == id) return i;
        throw new ArgumentException("Selecciona una unidad válida.", nameof(id));
    }

    private void Guardar()
    {
        if (archivo is null) return;
        archivo.Guardar(new Instantanea(siguienteTurno, Envios.ToArray(),
            deshacer.DesdeCima().Reverse().ToArray(), bitacora.ToArray()));
    }

    private void Cargar(Instantanea estado)
    {
        if (estado.Envios is null || estado.PendientesDeDeshacer is null || estado.Bitacora is null ||
            estado.SiguienteTurno <= 0) throw new InvalidDataException("El archivo del almacén está incompleto.");
        foreach (var envio in estado.Envios)
        {
            if (Validar(envio.Datos) != envio.Datos || !Enum.IsDefined(envio.Estado) ||
                envio.Turno <= 0 || envio.Turno >= estado.SiguienteTurno ||
                (envio.Estado == EstadoEnvio.EnAlmacen ? envio.Unidad is not null : envio.Unidad is null))
                throw new InvalidDataException("El archivo contiene un envío inválido.");
            Aplicar(null, envio);
        }
        for (int i = 0; i < Flota.Length; i++)
            if (cargas[i] > Flota[i].Capacidad) throw new InvalidDataException("El archivo excede la capacidad de una unidad.");
        foreach (var cambio in estado.PendientesDeDeshacer) deshacer.Apilar(cambio);
        bitacora.AddRange(estado.Bitacora);
        siguienteTurno = estado.SiguienteTurno;
    }

    private void CargarDemo()
    {
        foreach (var (guia, cliente, cp, peso, urgencia, destino) in new (string, string, string, decimal, Urgencia, int)[]
        {
            ("RL-1001", "Abarrotes Luna", "01090", 18.5m, Urgencia.Estandar, 7),
            ("RL-1002", "Clínica Río", "06700", 24, Urgencia.Express, 6),
            ("RL-1003", "Papelería Norte", "02900", 31, Urgencia.Express, 1),
            ("RL-1004", "Taller Prisma", "09820", 145, Urgencia.Estandar, 5),
            ("RL-1005", "Estudio Olmo", "03710", 12, Urgencia.Estandar, 4),
            ("RL-1006", "Mercado del Parque", "03100", 42, Urgencia.Estandar, 7),
            ("RL-1012", "Librería Sierra", "04500", 16, Urgencia.Estandar, 8)
        })
        {
            var datos = Validar(new DatosEnvio(guia, new Cliente(cliente), new Pedido(cp, 0, destino, urgencia), peso));
            Aplicar(null, new Envio(datos, siguienteTurno++));
        }
        Guardar();
    }
}
