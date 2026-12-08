using System.Text.Json;
using RutaLog.Core;

namespace RutaLog.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instancia = new Mutex(true, @"Local\RutaLog.Almacen.v1", out bool primera);
        if (!primera)
        {
            MessageBox.Show("RutaLog ya está abierto.", "RutaLog", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RutaLog");
            var red = RedLogistica.CrearDemo();
            var almacen = new Almacen(red.Nodos.Count, new ArchivoAlmacen(Path.Combine(carpeta, "almacen.json")), incluirDemo: true);
            Application.Run(new VentanaPrincipal(almacen, red));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or NullReferenceException)
        {
            MessageBox.Show($"No se pudo abrir el almacén local.\n\n{error.Message}", "RutaLog", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
