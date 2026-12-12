using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.App.ViewModels;
using GorgonNexus.App.Views;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App;

public partial class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly MainViewModel _viewModel;
    private readonly TrayService _tray;
    private bool _allowClose;

    public MainWindow(MainViewModel viewModel, AppHost host)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _host = host;
        DataContext = viewModel;

        _tray = new TrayService();
        _tray.OpenRequested += (_, _) => ShowFromTray();
        _tray.RefreshRequested += (_, _) => _viewModel.RefreshCommand.Execute(null);
        _tray.UpdateRequested += (_, _) => _viewModel.UpdateGameDataCommand.Execute(null);
        _tray.ExitRequested += (_, _) => ExitApplication();

        _viewModel.ExitRequested += (_, _) => ExitApplication();
        _viewModel.WorkOrders.PickerRequested += OnWorkOrderPickerRequested;
        _host.WorkOrderAlertRaised += OnWorkOrderAlertRaised;
        Closing += OnClosing;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _tray.SetStatus("Gorgon Nexus");

        if (_host.SettingsService.Settings.StartMinimized)
        {
            Hide();
        }
    }

    private void OnWorkOrderPickerRequested(object? sender, EventArgs e)
    {
        if (_host.WorkOrderCatalog is null)
        {
            _viewModel.StatusText = "Download game data before adding work orders";
            return;
        }

        var picker = new WorkOrderPickerWindow(
            _host.WorkOrderCatalog,
            _host.SettingsService.Settings.TrackedWorkOrders)
        {
            Owner = this
        };

        if (picker.ShowDialog() == true)
        {
            _ = _viewModel.WorkOrders.AddTrackedAsync(picker.SelectedKeys);
        }
    }

    private void OnWorkOrderAlertRaised(object? sender, WorkOrderAlert alert)
    {
        _tray.ShowBalloon("Work orders ready", alert.Message);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose || !_host.SettingsService.Settings.MinimizeToTray)
        {
            _tray.Dispose();
            return;
        }

        e.Cancel = true;
        Hide();
        _tray.ShowBalloon(
            "Gorgon Nexus is still running",
            "The tracker keeps monitoring your exports in the system tray.");
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ExitApplication()
    {
        _allowClose = true;
        System.Windows.Application.Current.Shutdown();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
}
