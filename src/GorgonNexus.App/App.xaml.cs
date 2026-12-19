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
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        _showWindowRegistration = ThreadPool.RegisterWaitForSingleObject(
            _showWindowEvent,
            (_, _) => Dispatcher.InvokeAsync(ShowMainWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        try
        {
            _host = new AppHost();
            var viewModel = new MainViewModel(_host);
            var window = new MainWindow(viewModel, _host);
            MainWindow = window;
            window.Show();
            _ = viewModel.InitializeAsync();
        }
        catch (Exception error)
        {
            WriteErrorLog(error);
            System.Windows.MessageBox.Show(
                $"Gorgon Nexus could not start.{Environment.NewLine}{Environment.NewLine}{error.Message}{Environment.NewLine}{Environment.NewLine}Details were saved to {ErrorLogPath}",
                "Gorgon Nexus error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        _showWindowRegistration?.Unregister(null);
        _showWindowEvent?.Dispose();
        _instanceMutex?.Dispose();
        _host?.Dispose();
        base.OnExit(e);
    }

    private const long MaxErrorLogBytes = 1024 * 1024;

    private static string ErrorLogPath => AppPaths.ErrorLogFile;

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

    private static void WriteErrorLog(Exception exception)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.Root);
            if (File.Exists(ErrorLogPath) && new FileInfo(ErrorLogPath).Length >= MaxErrorLogBytes)
            {
                if (File.Exists(AppPaths.ErrorLogArchiveFile))
                {
                    File.Delete(AppPaths.ErrorLogArchiveFile);
                }

                File.Move(ErrorLogPath, AppPaths.ErrorLogArchiveFile);
            }

            File.AppendAllText(
                ErrorLogPath,
                $"{DateTimeOffset.Now:O} {exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
        }
    }

    private static void OnDispatcherUnhandledException(
        object? sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        WriteErrorLog(e.Exception);
        System.Windows.MessageBox.Show(
            $"{e.Exception.Message}{Environment.NewLine}{Environment.NewLine}Details were saved to {ErrorLogPath}",
            "Gorgon Nexus error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnAppDomainUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            WriteErrorLog(exception);
        }
        else
        {
            WriteErrorLog(new InvalidOperationException(e.ExceptionObject?.ToString() ?? "Unknown error"));
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteErrorLog(e.Exception);
        e.SetObserved();
    }
}
