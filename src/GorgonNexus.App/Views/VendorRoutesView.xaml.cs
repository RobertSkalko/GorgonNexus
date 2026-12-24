using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GorgonNexus.App.ViewModels;
using UserControl = System.Windows.Controls.UserControl;

namespace GorgonNexus.App.Views;

public partial class VendorRoutesView : UserControl
{
    public VendorRoutesView()
    {
        InitializeComponent();
    }

    private void CategoryCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement card ||
            card.DataContext is not VendorCategoryFilterViewModel category)
        {
            return;
        }

        var hit = VisualTreeHelper.HitTest(card, e.GetPosition(card))?.VisualHit;
        if (hit is not null && IsInteractiveElement(hit, card))
        {
            return;
        }

        category.IsSelected = !category.IsSelected;
    }

    private static bool IsInteractiveElement(DependencyObject source, DependencyObject card)
    {
        for (var current = source;
             current is not null && !ReferenceEquals(current, card);
             current = current is Visual ? VisualTreeHelper.GetParent(current) : null)
        {
            if (current is System.Windows.Controls.Primitives.TextBoxBase or
                System.Windows.Controls.Primitives.ButtonBase or
                System.Windows.Controls.Primitives.Selector or
                System.Windows.Controls.Primitives.ScrollBar)
            {
                return true;
            }
        }

        return false;
    }
}
