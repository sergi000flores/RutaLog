using System.Drawing.Drawing2D;
using RutaLog.Core;

namespace RutaLog.WinForms;

internal sealed class MapaRed : Control
{
    private readonly RedLogistica red;
    public int[] Camino { get; set; } = [];

    public MapaRed(RedLogistica red)
    {
        this.red = red;
        Dock = DockStyle.Fill;
        BackColor = Vista.Fondo;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "Mapa de la red con ruta resaltada";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 100 || Height < 100) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using var rejilla = new SolidBrush(Vista.Borde);
        for (int x = 12; x < Width; x += 17)
            for (int y = 12; y < Height; y += 17)
                g.FillEllipse(rejilla, x, y, 1.7f, 1.7f);

        var puntos = red.Nodos.Select(n => new PointF(20 + n.X * (Width - 40), 20 + n.Y * (Height - 40))).ToArray();
        var ruta = new HashSet<(int, int)>();
        for (int i = 1; i < Camino.Length; i++) ruta.Add((Math.Min(Camino[i - 1], Camino[i]), Math.Max(Camino[i - 1], Camino[i])));
        using var normal = new Pen(Vista.CafeLinea, 2);
        using var cerrado = new Pen(Vista.Advertencia, 2) { DashStyle = DashStyle.Dash };
        using var seleccionado = new Pen(Vista.Verde, 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var capa = new SolidBrush(Vista.Superficie);
        using var tinta = new SolidBrush(Vista.Tinta);
        using var verde = new SolidBrush(Vista.Verde);
        using var cafe = new SolidBrush(Vista.Cafe);
        using var aislado = new SolidBrush(Vista.CafeLinea);
        using var nodos = Vista.Fuente(8, FontStyle.Bold);
        using var pesos = Vista.Fuente(8);
        foreach (var tramo in red.Tramos)
        {
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            bool resaltado = ruta.Contains((Math.Min(tramo.A, tramo.B), Math.Max(tramo.A, tramo.B)));
            g.DrawLine(resaltado ? seleccionado : tramo.Activo ? normal : cerrado, a, b);
        }
        foreach (var tramo in red.Tramos)
        {
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            var punto = new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            string texto = tramo.Km.ToString();
            SizeF medida = g.MeasureString(texto, pesos);
            using var borde = Vista.Redondeado(new RectangleF(punto.X - medida.Width / 2 - 3,
                punto.Y - medida.Height / 2 - 1, medida.Width + 6, medida.Height + 2), 4);
            g.FillPath(capa, borde);
            g.DrawString(texto, pesos, tinta, punto.X - medida.Width / 2, punto.Y - medida.Height / 2);
        }
        for (int i = 0; i < puntos.Length; i++)
        {
            var punto = puntos[i];
            var nodo = red.Nodos[i];
            var relleno = Camino.Contains(i) ? verde : nodo.Tipo == "Entrega aislada" ? aislado : cafe;
            g.FillEllipse(capa, punto.X - 9, punto.Y - 9, 18, 18);
            g.FillEllipse(relleno, punto.X - 6, punto.Y - 6, 12, 12);
            var medida = g.MeasureString(nodo.Nombre, nodos);
            float x = Math.Clamp(punto.X - medida.Width / 2, 1, Math.Max(1, Width - medida.Width - 2));
            using var fondo = Vista.Redondeado(new RectangleF(x - 1, punto.Y + 9, medida.Width + 2, medida.Height + 1), 4);
            g.FillPath(capa, fondo);
            g.DrawString(nodo.Nombre, nodos, tinta, x, punto.Y + 9);
        }
    }
}
