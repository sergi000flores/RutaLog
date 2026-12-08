using System.Globalization;
using System.Text;
using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed partial class VentanaPrincipal
{
    private ComboBox origenRuta = null!;
    private ComboBox destinoRuta = null!;
    private MapaRed mapa = null!;
    private ResultadoRuta? rutaActual;
    private string? guiaRuta;
    private Button exportarRuta = null!;
    private readonly Label resumenRuta = Vista.Etiqueta("", 10, true, Vista.Verde);
    private readonly DataGridView trazaRuta = Vista.Tabla(("Nodo fijado", 92), ("Km", 44), ("Predecesor", 82), ("Relajaciones", 130));
    private readonly DataGridView tramos = Vista.Tabla(("Desde", 95), ("Hasta", 95), ("Km", 46), ("Estado", 61));

    private Control PrepararRutas()
    {
        origenRuta = Vista.Selector(red.Nodos.Select(n => n.Nombre), 148, "Origen de ruta");
        destinoRuta = Vista.Selector(red.Nodos.Select(n => n.Nombre), 148, "Destino de ruta");
        destinoRuta.SelectedIndex = 6;
        mapa = new MapaRed(red);
        var controles = Vista.Barra();
        exportarRuta = Vista.Boton("Exportar hoja", ExportarRuta);
        controles.Controls.AddRange([
            Rotulo("Desde"), origenRuta, Rotulo("Hasta"), destinoRuta,
            Vista.Boton("Calcular ruta", CalcularRuta, true), exportarRuta
        ]);
        var layout = Vista.Columna((SizeType.Absolute, 43), (SizeType.Absolute, 31), (SizeType.Percent, 100));
        layout.Controls.Add(controles, 0, 0);
        layout.Controls.Add(resumenRuta, 0, 1);
        var doble = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        doble.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        var izquierda = Vista.Columna((SizeType.Absolute, 29), (SizeType.Percent, 100), (SizeType.Absolute, 25));
        izquierda.Margin = new Padding(0, 0, 10, 0);
        izquierda.Controls.Add(Vista.Etiqueta("Mapa de distribución", 12, true), 0, 0);
        izquierda.Controls.Add(mapa, 0, 1);
        izquierda.Controls.Add(Vista.Etiqueta("Verde: ruta  ·  Discontinuo: tramo cerrado", 9, false, Vista.Secundario), 0, 2);
        doble.Controls.Add(izquierda, 0, 0);
        var derecha = Vista.Columna((SizeType.Absolute, 29), (SizeType.Percent, 46), (SizeType.Absolute, 29),
            (SizeType.Percent, 54), (SizeType.Absolute, 43));
        derecha.Controls.Add(Vista.Etiqueta("Traza de Dijkstra", 12, true), 0, 0);
        derecha.Controls.Add(trazaRuta, 0, 1);
        derecha.Controls.Add(Vista.Etiqueta("Tramos de la red", 12, true), 0, 2);
        derecha.Controls.Add(tramos, 0, 3);
        var acciones = Vista.Barra();
        acciones.Controls.Add(Vista.Boton("Editar tramo", EditarTramo));
        derecha.Controls.Add(acciones, 0, 4);
        doble.Controls.Add(derecha, 1, 0);
        layout.Controls.Add(doble, 0, 2);
        origenRuta.SelectedIndexChanged += (_, _) => InvalidarRuta();
        destinoRuta.SelectedIndexChanged += (_, _) => InvalidarRuta();
        tramos.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditarTramo(); };
        RefrescarTramos();
        CalcularRuta();
        return Vista.Tarjeta(layout);
    }

    private static Label Rotulo(string texto)
    {
        var label = Vista.Texto(texto, 9, true, Vista.Secundario);
        label.Margin = new Padding(0, 12, 5, 0);
        return label;
    }

    private void AbrirRuta(Envio envio)
    {
        origenRuta.SelectedIndex = envio.Datos.Pedido.Origen;
        destinoRuta.SelectedIndex = envio.Datos.Pedido.Destino;
        guiaRuta = envio.Guia;
        Mostrar(3);
        CalcularRuta();
    }

    private void InvalidarRuta()
    {
        guiaRuta = null;
        rutaActual = null;
        mapa.Camino = [];
        mapa.Invalidate();
        trazaRuta.Rows.Clear();
        exportarRuta.Enabled = false;
        resumenRuta.ForeColor = Vista.Secundario;
        resumenRuta.Text = "Calcula la ruta para los nodos seleccionados.";
    }

    private void CalcularRuta()
    {
        rutaActual = red.Dijkstra(origenRuta.SelectedIndex, destinoRuta.SelectedIndex);
        trazaRuta.Rows.Clear();
        foreach (var paso in rutaActual.Traza)
            Vista.Agregar(trazaRuta, paso, NombreNodo(paso.Nodo), paso.Distancia,
                paso.Predecesor < 0 ? "—" : NombreNodo(paso.Predecesor), paso.Relajaciones.Length == 0 ? "—" : paso.Relajaciones);
        foreach (DataGridViewRow fila in trazaRuta.Rows)
        {
            var paso = (PasoRuta)fila.Tag!;
            fila.Cells[3].ToolTipText = paso.Relajaciones;
        }
        mapa.Camino = rutaActual.Camino;
        mapa.Invalidate();
        exportarRuta.Enabled = rutaActual.Distancia.HasValue;
        resumenRuta.ForeColor = rutaActual.Distancia.HasValue ? Vista.Verde : Vista.Advertencia;
        string envio = guiaRuta is null ? "" : $"{guiaRuta} · ";
        resumenRuta.Text = rutaActual.Distancia is { } distancia
            ? $"{envio}{distancia} km   ·   {string.Join(" → ", rutaActual.Camino.Select(NombreNodo))}"
            : $"{envio}Sin ruta entre {NombreNodo(origenRuta.SelectedIndex)} y {NombreNodo(destinoRuta.SelectedIndex)}.";
    }

    private void RefrescarTramos(int id = 0)
    {
        tramos.Rows.Clear();
        for (int i = 0; i < red.Tramos.Count; i++)
        {
            var tramo = red.Tramos[i];
            Vista.Agregar(tramos, i, NombreNodo(tramo.A), NombreNodo(tramo.B), tramo.Km, tramo.Activo ? "Abierto" : "Cerrado");
        }
        if (tramos.Rows.Count > id) tramos.CurrentCell = tramos.Rows[id].Cells[0];
    }

    private void EditarTramo() => Ejecutar(() =>
    {
        if (tramos.CurrentRow?.Tag is not int id) throw new InvalidOperationException("Selecciona un tramo.");
        var tramo = red.Tramos[id];
        using var dialogo = new Form
        {
            Text = "Editar tramo", ClientSize = new Size(424, 207), Padding = new Padding(19),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = Vista.Superficie,
            AutoScaleMode = AutoScaleMode.Dpi, Font = Vista.Fuente(10)
        };
        var layout = Vista.Columna((SizeType.Absolute, 33), (SizeType.Absolute, 22), (SizeType.Absolute, 36),
            (SizeType.Absolute, 33), (SizeType.Percent, 100));
        layout.Controls.Add(Vista.Etiqueta($"{NombreNodo(tramo.A)} → {NombreNodo(tramo.B)}", 13, true), 0, 0);
        layout.Controls.Add(Vista.Etiqueta("Distancia en kilómetros"), 0, 1);
        var km = new NumericUpDown { Minimum = 0, Maximum = 100_000, Value = tramo.Km, Width = 120, AccessibleName = "Distancia en kilómetros" };
        layout.Controls.Add(km, 0, 2);
        var activo = new CheckBox { Text = "Tramo abierto al tránsito", AutoSize = true, Checked = tramo.Activo };
        layout.Controls.Add(activo, 0, 3);
        var botones = Vista.Barra();
        var guardar = Vista.Boton("Aplicar", () => dialogo.DialogResult = DialogResult.OK, true);
        var cancelar = Vista.Boton("Cancelar", () => dialogo.DialogResult = DialogResult.Cancel);
        botones.Controls.AddRange([guardar, cancelar]);
        dialogo.AcceptButton = guardar;
        dialogo.CancelButton = cancelar;
        layout.Controls.Add(botones, 0, 4);
        dialogo.Controls.Add(layout);
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        red.ActualizarTramo(id, (int)km.Value, activo.Checked);
        RefrescarTramos(id);
        CalcularRuta();
        Estado("Tramo actualizado. Se recalculó la ruta.");
    });

    private void ExportarRuta() => Ejecutar(() =>
    {
        if (rutaActual?.Distancia is not { } distancia) return;
        using var dialogo = new SaveFileDialog
        {
            Filter = "Documento de texto|*.txt", FileName = $"RutaLog-{guiaRuta ?? "ruta"}.txt", AddExtension = true
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        var texto = new StringBuilder("RutaLog | Hoja de ruta\n");
        texto.AppendLine($"Generada {DateTime.Now.ToString("g", CultureInfo.CurrentCulture)}");
        if (guiaRuta is not null) texto.AppendLine($"Guía {guiaRuta}");
        texto.AppendLine($"Distancia total {distancia} km").AppendLine();
        texto.AppendLine($"Salida · {NombreNodo(rutaActual.Camino[0])}");
        for (int i = 1; i < rutaActual.Camino.Length; i++)
        {
            int a = rutaActual.Camino[i - 1], b = rutaActual.Camino[i];
            var tramo = red.Tramos.First(t => t.A == a && t.B == b || t.A == b && t.B == a);
            texto.AppendLine($"{i}. {NombreNodo(a)} → {NombreNodo(b)} · {tramo.Km} km");
        }
        texto.AppendLine($"Llegada · {NombreNodo(rutaActual.Camino[^1])}");
        File.WriteAllText(dialogo.FileName, texto.ToString(), Encoding.UTF8);
        Estado($"Hoja de ruta guardada en {Path.GetFileName(dialogo.FileName)}.");
    });
}
