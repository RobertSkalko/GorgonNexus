using System.Windows;
using System.Windows.Input;
using GorgonNexus.App.ViewModels;
using GorgonNexus.WorkOrders;

namespace GorgonNexus.App.Views;

public partial class WorkOrderPickerWindow : Window
{
    private readonly WorkOrderPickerViewModel _viewModel;

    public WorkOrderPickerWindow(WorkOrderCatalog catalog, IEnumerable<string> trackedKeys)
    {
        InitializeComponent();
        _viewModel = new WorkOrderPickerViewModel(catalog, trackedKeys);
        DataContext = _viewModel;
    }

    public IReadOnlyList<string> SelectedKeys => _viewModel.SelectedKeys;

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
