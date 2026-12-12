using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using GorgonNexus.WorkOrders;
using GorgonNexus.WorkOrders.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class WorkOrderPickerViewModel : ObservableObject
{
    private readonly ICollectionView _view;
    private string _searchText = string.Empty;
    private string _selectedSkill = "All skills";
    private string _selectedBoard = "All boards";

    public WorkOrderPickerViewModel(WorkOrderCatalog catalog, IEnumerable<string> trackedKeys)
    {
        var tracked = trackedKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in catalog.Definitions)
        {
            var item = new WorkOrderSelectionItem
            {
                Definition = definition,
                IsBuiltIn = definition.IsBuiltIn,
                IsSelected = definition.IsBuiltIn || tracked.Contains(definition.Key)
            };
            item.PropertyChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(SelectedCount));
                OnPropertyChanged(nameof(AddButtonText));
            };
            Items.Add(item);
        }

        SkillOptions = new ObservableCollection<string>(
            new[] { "All skills" }
                .Concat(catalog.Definitions
                    .Select(definition => definition.CraftSkill)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)));

        BoardOptions = new ObservableCollection<string>(
            new[] { "All boards" }
                .Concat(catalog.Definitions
                    .Select(definition => definition.BoardAreaName)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)));

        _view = CollectionViewSource.GetDefaultView(Items);
        _view.Filter = FilterItem;

        SelectAllCommand = new RelayCommand(() =>
        {
            foreach (var item in _view.Cast<WorkOrderSelectionItem>())
            {
                item.IsSelected = true;
            }
        });

        ClearCommand = new RelayCommand(() =>
        {
            foreach (var item in _view.Cast<WorkOrderSelectionItem>())
            {
                if (!item.IsBuiltIn)
                {
                    item.IsSelected = false;
                }
            }
        });
    }

    public ObservableCollection<WorkOrderSelectionItem> Items { get; } = new();
    public ObservableCollection<string> SkillOptions { get; }
    public ObservableCollection<string> BoardOptions { get; }
    public ICollectionView View => _view;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RefreshFilter();
            }
        }
    }

    public string SelectedSkill
    {
        get => _selectedSkill;
        set
        {
            if (SetProperty(ref _selectedSkill, value))
            {
                RefreshFilter();
            }
        }
    }

    public string SelectedBoard
    {
        get => _selectedBoard;
        set
        {
            if (SetProperty(ref _selectedBoard, value))
            {
                RefreshFilter();
            }
        }
    }

    public int SelectedCount => Items.Count(item => item.IsSelected);
    public int VisibleCount => _view.Cast<object>().Count();
    public string AddButtonText => $"Add {SelectedCount} tracked work orders";
    public IReadOnlyList<string> SelectedKeys => Items
        .Where(item => item.IsSelected)
        .Select(item => item.Definition.Key)
        .ToList();

    public ICommand SelectAllCommand { get; }
    public ICommand ClearCommand { get; }

    private bool FilterItem(object value)
    {
        if (value is not WorkOrderSelectionItem item)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchText) &&
            !item.SearchText.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (SelectedSkill != "All skills" &&
            !string.Equals(item.Definition.CraftSkill, SelectedSkill, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (SelectedBoard != "All boards" &&
            !string.Equals(item.Definition.BoardAreaName, SelectedBoard, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private void RefreshFilter()
    {
        _view.Refresh();
        OnPropertyChanged(nameof(VisibleCount));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(AddButtonText));
    }
}
