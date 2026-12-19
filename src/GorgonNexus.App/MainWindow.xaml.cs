using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using GorgonNexus.App.Services;
using GorgonNexus.App.ViewModels;
using GorgonNexus.App.Views;

namespace GorgonNexus.App;

public partial class MainWindow : Window
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const int MonitorDefaultToNearest = 0x00000002;

    private readonly AppHost _host;
    private readonly MainViewModel _viewModel;
    private readonly TrayService _tray;
    private bool _allowClose;
    private WindowState _restoreState = WindowState.Normal;
    private WhatsNewRequestedEventArgs? _pendingWhatsNew;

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
        _viewModel.UpdateAttentionRequested += OnUpdateAttentionRequested;
        _viewModel.WhatsNewRequested += OnWhatsNewRequested;
        _viewModel.WorkOrders.PickerRequested += OnWorkOrderPickerRequested;
        Closing += OnClosing;
        Loaded += OnLoaded;
        SourceInitialized += OnSourceInitialized;
        StateChanged += OnStateChanged;
        PreviewMouseDown += OnWindowPreviewMouseDown;
        Deactivated += OnWindowDeactivated;

        if (_host.SettingsService.Settings.StartMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        _restoreState = WindowState;
        UpdateWindowStateVisuals();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _tray.SetStatus("Gorgon Nexus");

        if (_host.SettingsService.Settings.StartMinimized)
        {
            Hide();
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(handle)?.AddHook(WindowProc);
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState != WindowState.Minimized)
        {
            _restoreState = WindowState;
        }

        UpdateWindowStateVisuals();
    }

    private void UpdateWindowStateVisuals()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
        AutomationProperties.SetName(MaximizeButton, maximized ? "Restore" : "Maximize");
        WindowBorder.BorderThickness = maximized ? new Thickness(0) : new Thickness(1);
    }

    private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_viewModel.IsNotificationOpen)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source && IsInside(source, NotificationButton))
        {
            return;
        }

        _viewModel.IsNotificationOpen = false;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        _viewModel.IsNotificationOpen = false;
    }

    private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            ApplyMaximizeBounds(hwnd, lParam);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private static void ApplyMaximizeBounds(IntPtr hwnd, IntPtr lParam)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return;
        }

        var info = new MonitorInfo
        {
            cbSize = Marshal.SizeOf<MonitorInfo>()
        };

        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var bounds = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        bounds.ptMaxPosition.X = info.rcWork.Left - info.rcMonitor.Left;
        bounds.ptMaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top;
        bounds.ptMaxSize.X = info.rcWork.Right - info.rcWork.Left;
        bounds.ptMaxSize.Y = info.rcWork.Bottom - info.rcWork.Top;
        Marshal.StructureToPtr(bounds, lParam, true);
    }

    private static bool IsInside(DependencyObject source, DependencyObject target)
    {
        for (var current = source; current is not null; current = GetParent(current))
        {
            if (ReferenceEquals(current, target))
            {
                return true;
            }
        }

        return false;
    }

    private static DependencyObject? GetParent(DependencyObject value) =>
        value is Visual ? VisualTreeHelper.GetParent(value) : LogicalTreeHelper.GetParent(value);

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

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose || !_host.SettingsService.Settings.MinimizeToTray)
        {
            _tray.Dispose();
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private void OnUpdateAttentionRequested(object? sender, UpdateAttentionEventArgs e)
    {
        _tray.ShowBalloon(e.Title, e.Message);

        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            ShowFromTray();
        }

        FlashWindow();
    }

    private void OnWhatsNewRequested(object? sender, WhatsNewRequestedEventArgs e)
    {
        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            _pendingWhatsNew = e;
            return;
        }

        ShowWhatsNew(e);
    }

    private void ShowWhatsNew(WhatsNewRequestedEventArgs e)
    {
        var viewModel = new WhatsNewViewModel(
            e.Entries,
            e.PreviousVersion,
            e.CurrentVersion,
            e.ReleaseUrl,
            e.IsUpdate);
        var window = new WhatsNewWindow(viewModel)
        {
            Owner = this
        };
        window.ShowDialog();
        _ = _viewModel.MarkWhatsNewSeenAsync(e.CurrentVersion);
    }

    private void FlashWindow()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var info = new FlashWindowInfo
        {
            cbSize = (uint)Marshal.SizeOf<FlashWindowInfo>(),
            hwnd = handle,
            dwFlags = 0x00000003 | 0x0000000C,
            uCount = 6,
            dwTimeout = 0
        };

        FlashWindowEx(ref info);
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _restoreState;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();

        if (_pendingWhatsNew is not null)
        {
            var pending = _pendingWhatsNew;
            _pendingWhatsNew = null;
            ShowWhatsNew(pending);
        }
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

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public NativeRect rcMonitor;
        public NativeRect rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint ptReserved;
        public NativePoint ptMaxSize;
        public NativePoint ptMaxPosition;
        public NativePoint ptMinTrackSize;
        public NativePoint ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashWindowInfo
    {
        public uint cbSize;
        public IntPtr hwnd;
        public uint dwFlags;
        public uint uCount;
        public uint dwTimeout;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FlashWindowInfo info);
}
