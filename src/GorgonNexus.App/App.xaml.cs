using System.IO;
using System.Windows;
using System.Windows.Threading;
using GorgonNexus.App.Services;
using GorgonNexus.App.ViewModels;
using GorgonNexus.Core.Services;

namespace GorgonNexus.App;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceMutexName = @"Local\GorgonNexus.SingleInstance";
    private const string ShowWindowEventName = @"Local\GorgonNexus.ShowWindow";

    private AppHost? _host;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private RegisteredWaitHandle? _showWindowRegistration;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(false, SingleInstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            NotifyExistingInstance();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        _showWindowRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showWindowEvent,
            (_, _) => Dispatcher.InvokeAsync(ShowMainWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        _host = new AppHost();
        var viewModel = new MainViewModel(_host);
        var window = new MainWindow(viewModel, _host);
        MainWindow = window;
        window.Show();
        _ = viewModel.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWindowRegistration?.Unregister(null);
        _showWindowEvent?.Dispose();
        _instanceMutex?.Dispose();
        _host?.Dispose();
        base.OnExit(e);
    }

    private static void NotifyExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ShowWindowEventName, out var handle))
            {
                using (handle)
                {
                    handle.Set();
                }
            }
        }
        catch
        {
        }
    }

    private void ShowMainWindow()
    {
        if (MainWindow is MainWindow window)
        {
            window.ShowFromTray();
        }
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
