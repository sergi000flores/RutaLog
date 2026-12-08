namespace RutaLog.Core;

public sealed record NodoLogistico(string Nombre, string Tipo, float X, float Y);
public sealed record Tramo(int A, int B, int Km, bool Activo = true);
public sealed record PasoRuta(int Nodo, long Distancia, int Predecesor, string Relajaciones);
public sealed record ResultadoRuta(long? Distancia, int[] Camino, PasoRuta[] Traza);

/// <summary>Grafo no dirigido. Las dos referencias de adyacencia comparten el mismo identificador de tramo.</summary>
public sealed class RedLogistica
{
    private sealed record Arista(int Destino, int Tramo, Arista? Siguiente);
    private readonly NodoLogistico[] nodos;
    private readonly Arista?[] adyacencia;
    private readonly List<Tramo> tramos = [];

    public RedLogistica(IEnumerable<NodoLogistico> nodos)
    {
        this.nodos = nodos.ToArray();
        adyacencia = new Arista?[this.nodos.Length];
        Nodos = Array.AsReadOnly(this.nodos);
        Tramos = tramos.AsReadOnly();
    }

    public IReadOnlyList<NodoLogistico> Nodos { get; }
    public IReadOnlyList<Tramo> Tramos { get; }

    public void AgregarTramo(int a, int b, int km)
    {
        ValidarNodo(a);
        ValidarNodo(b);
        if (a == b || km < 0) throw new ArgumentException("Une nodos distintos con un peso no negativo.");
        for (var arista = adyacencia[a]; arista != null; arista = arista.Siguiente)
            if (arista.Destino == b) throw new ArgumentException("El tramo ya existe.");
        int id = tramos.Count;
        tramos.Add(new Tramo(a, b, km));
        adyacencia[a] = new Arista(b, id, adyacencia[a]);
        adyacencia[b] = new Arista(a, id, adyacencia[b]);
    }

    public void ActualizarTramo(int id, int km, bool activo)
    {
        if (km < 0) throw new ArgumentOutOfRangeException(nameof(km), "Dijkstra requiere un peso no negativo.");
        tramos[id] = tramos[id] with { Km = km, Activo = activo };
    }

    public ResultadoRuta Dijkstra(int origen, int destino, bool capturarTraza = true)
    {
        ValidarNodo(origen);
        ValidarNodo(destino);
        var distancia = new long[nodos.Length];
        var previo = new int[nodos.Length];
        Array.Fill(distancia, long.MaxValue);
        Array.Fill(previo, -1);

        // Una referencia por vértice permite decrease-key sin duplicar candidatos.
        var frontera = new Monticulo<(long Costo, int Nodo)>((a, b) => a.CompareTo(b));
        var referencias = new Monticulo<(long, int)>.Referencia?[nodos.Length];
        var pasos = capturarTraza ? new List<PasoRuta>() : null;
        distancia[origen] = 0;
        referencias[origen] = frontera.Agregar((0, origen));
        while (frontera.IntentarExtraer(out var extremo))
        {
            var (costo, actual) = extremo;
            referencias[actual] = null;
            var cambios = pasos is null ? null : new List<string>();
            if (actual != destino)
            {
                for (var arista = adyacencia[actual]; arista != null; arista = arista.Siguiente)
                {
                    Tramo tramo = tramos[arista.Tramo];
                    int vecino = arista.Destino;
                    long candidato = costo + tramo.Km;
                    if (!tramo.Activo || candidato >= distancia[vecino]) continue;
                    long anterior = distancia[vecino];
                    distancia[vecino] = candidato;
                    previo[vecino] = actual;
                    if (referencias[vecino] is { } referencia)
                        frontera.Actualizar(referencia, (candidato, vecino));
                    else
                        referencias[vecino] = frontera.Agregar((candidato, vecino));
                    cambios?.Add($"{nodos[vecino].Nombre} {(anterior == long.MaxValue ? "∞" : anterior)} → {candidato}");
                }
            }
            if (pasos is not null)
                pasos.Add(new PasoRuta(actual, costo, previo[actual], string.Join(" · ", cambios!)));
            if (actual == destino)
                return new ResultadoRuta(costo, Reconstruir(previo, destino), pasos?.ToArray() ?? []);
        }
        return new ResultadoRuta(null, [], pasos?.ToArray() ?? []);
    }

    private static int[] Reconstruir(int[] previo, int destino)
    {
        int longitud = 0;
        for (int cursor = destino; cursor >= 0; cursor = previo[cursor]) longitud++;
        var camino = new int[longitud];
        EscribirCamino(previo, camino, 0, longitud, ref destino);
        return camino;
    }

    // Se recorre la cadena de atrás hacia delante. Dividir el intervalo limita la pila de llamadas a O(log k).
    private static void EscribirCamino(int[] previo, int[] camino, int inicio, int longitud, ref int cursor)
    {
        if (longitud == 1)
        {
            camino[inicio] = cursor;
            cursor = previo[cursor];
            return;
        }
        int izquierda = longitud / 2;
        EscribirCamino(previo, camino, inicio + izquierda, longitud - izquierda, ref cursor);
        EscribirCamino(previo, camino, inicio, izquierda, ref cursor);
    }

    private void ValidarNodo(int id)
    {
        if ((uint)id >= (uint)nodos.Length) throw new ArgumentOutOfRangeException(nameof(id));
    }

    public static RedLogistica CrearDemo()
    {
        var red = new RedLogistica([
            new("Almacén central", "Almacén", .12f, .48f),
        new("Hub Norte", "Acopio", .34f, .18f),
        new("Hub Oriente", "Acopio", .38f, .47f),
        new("Hub Sur", "Acopio", .33f, .79f),
        new("Hub Centro", "Acopio", .59f, .25f),
        new("Zona industrial", "Acopio", .63f, .63f),
        new("Punto Río", "Entrega", .86f, .20f),
        new("Punto Parque", "Entrega", .85f, .73f),
       new("Punto Sierra", "Entrega", .94f, .45f)
        ]);

        foreach (var (a, b, km) in new (int, int, int)[]
        {
        (0, 1, 4), (0, 2, 6), (0, 3, 7), (1, 2, 4), (1, 4, 3),
        (2, 5, 2), (3, 4, 2), (3, 5, 4), (4, 5, 6), (4, 6, 4),
        (5, 6, 5), (5, 7, 3), (6, 7, 8),
        (6, 8, 3), // Punto Río ↔ Punto Sierra
        (7, 8, 4)  // Punto Parque ↔ Punto Sierra
        })
        {
            red.AgregarTramo(a, b, km);
        }

        return red;
    }
}
