using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace FileWatcher;

public partial class App : Application
{
    private static readonly string CrashLogPath = Path.Combine(AppContext.BaseDirectory, "startup-error.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            HandleFatalException("Startup", exception);
            Shutdown(-1);
            return;
        }

        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleFatalException("Dispatcher", e.Exception);
        e.Handled = true;
        Shutdown(-1);
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            HandleFatalException("AppDomain", exception);
        }
    }

    private static void HandleFatalException(string source, Exception exception)
    {
        try
        {
            var content =
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {source} exception{Environment.NewLine}" +
                exception + Environment.NewLine + Environment.NewLine;
            File.AppendAllText(CrashLogPath, content);
        }
        catch
        {
            // Best effort logging only.
        }

        MessageBox.Show(
            $"The program hit a startup error and wrote details to:{Environment.NewLine}{CrashLogPath}{Environment.NewLine}{Environment.NewLine}{exception.Message}",
            "Startup Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}
