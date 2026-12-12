using System.IO;
using System.Windows;
using System.Windows.Threading;
using GorgonNexus.App.Services;
using GorgonNexus.App.ViewModels;
using GorgonNexus.Core.Services;

namespace GorgonNexus.App;

public partial class App : System.Windows.Application
{
    private AppHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _host = new AppHost();
        var viewModel = new MainViewModel(_host);
        var window = new MainWindow(viewModel, _host);
        MainWindow = window;
        window.Show();
        _ = viewModel.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }

    private static void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Root);
            File.AppendAllText(
                Path.Combine(AppPaths.Root, "errors.log"),
                $"{DateTimeOffset.Now:O} {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
        }

        System.Windows.MessageBox.Show(
            e.Exception.Message,
            "Gorgon Nexus error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
