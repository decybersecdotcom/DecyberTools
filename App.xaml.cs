using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace DecyberTools;

public partial class App : System.Windows.Application
{
    private static string LogDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DecyberTools");
    private static string LogPath => Path.Combine(LogDirectory, "startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            WriteLog("Inicio de Decyber Tools V0.9");
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            WriteLog("Ventana principal mostrada correctamente.");
        }
        catch (Exception ex)
        {
            WriteLog("ERROR FATAL DE ARRANQUE: " + ex);
            MessageBox.Show(
                "Decyber Tools no ha podido arrancar.\n\n" + ex.Message +
                "\n\nSe ha guardado un diagnóstico en:\n" + LogPath,
                "Error de inicio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteLog("ERROR DE INTERFAZ: " + e.Exception);
        MessageBox.Show(
            "Se ha producido un error en la aplicación:\n\n" + e.Exception.Message +
            "\n\nDiagnóstico:\n" + LogPath,
            "Decyber Tools",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        => WriteLog("ERROR NO CONTROLADO: " + e.ExceptionObject);

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteLog("ERROR DE TAREA: " + e.Exception);
        e.SetObserved();
    }

    public static void WriteLog(string text)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}{Environment.NewLine}");
        }
        catch { }
    }
}
