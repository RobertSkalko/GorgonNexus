using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.Core.Models;
using GorgonNexus.VendorRoutes;
using GorgonNexus.VendorRoutes.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class VendorRoutesViewModel : ObservableObject
{
    private readonly AppHost _host;
    private VendorRouteResult? _result;
    private VendorCharacterFilterViewModel? _selectedCharacterFilter;
    private int _minimumVendorMoney;
    private string _statusMessage = "Choose what you want to sell, then search.";
    private bool _isSearching;
    private bool _isRebuildingCharacters;
    private string _itemQuery = string.Empty;
    private VendorItemSuggestionViewModel? _selectedItemSuggestion;
    private int? _selectedItemTypeId;
    private bool _isSyncingItemQuery;
    private bool _suppressItemSuggestions;

    public VendorRoutesViewModel(AppHost host)
    {
        _host = host;
        _minimumVendorMoney = Math.Max(0, host.SettingsService.Settings.VendorMoneyThreshold);

        var settings = host.SettingsService.Settings;
        var hasSavedSelections = settings.VendorCategorySelections.Count > 0;

        foreach (var profile in SellCategoryCatalog.All)
        {
            var key = profile.Category.ToString();
            var filter = new VendorCategoryFilterViewModel
            {
                Category = profile.Category,
                Name = profile.Name,
                Description = profile.Description,
                IsSelected = hasSavedSelections
                    ? settings.VendorCategorySelections.GetValueOrDefault(key)
                    : profile.Category is SellCategory.Books or SellCategory.Gear,
                MinimumValue = settings.VendorCategoryMinimums.GetValueOrDefault(key)
            };
            filter.PropertyChanged += OnCategoryPreferenceChanged;
            Categories.Add(filter);
        }

        SearchCommand = new AsyncRelayCommand(SearchAsync);
        SelectAllCommand = new RelayCommand(() =>
        {
            foreach (var category in Categories)
            {
                category.IsSelected = true;
            }
        });
        ClearCategoriesCommand = new RelayCommand(() =>
        {
            foreach (var category in Categories)
            {
                category.IsSelected = false;
            }
        });

        if (!string.IsNullOrWhiteSpace(settings.VendorCustomItemName))
        {
            ItemQuery = settings.VendorCustomItemName;
        }
    }

    public ObservableCollection<VendorCategoryFilterViewModel> Categories { get; } = new();
    public ObservableCollection<VendorItemSuggestionViewModel> ItemSuggestions { get; } = new();
    public ObservableCollection<VendorCharacterFilterViewModel> CharacterFilters { get; } = new();
    public ObservableCollection<VendorZoneGroup> Zones { get; } = new();
    public ObservableCollection<CharacterVendorResetStatus> ResetStatuses { get; } = new();

    public string ItemQuery
    {
        get => _itemQuery;
        set
        {
            if (!SetProperty(ref _itemQuery, value))
            {
                return;
            }

            if (_isSyncingItemQuery)
            {
                return;
            }

            _selectedItemTypeId = null;
            if (_selectedItemSuggestion is not null)
            {
                _selectedItemSuggestion = null;
                OnPropertyChanged(nameof(SelectedItemSuggestion));
            }

            RefreshItemSuggestions();
        }
    }

    public VendorItemSuggestionViewModel? SelectedItemSuggestion
    {
        get => _selectedItemSuggestion;
        set
        {
            if (!SetProperty(ref _selectedItemSuggestion, value))
            {
                return;
            }

            if (value is null)
            {
                if (!_isSyncingItemQuery)
                {
                    _selectedItemTypeId = null;
                }

                return;
            }

            _selectedItemTypeId = value.TypeId;
            _isSyncingItemQuery = true;
            ItemQuery = value.Name;
            _isSyncingItemQuery = false;
            _suppressItemSuggestions = true;
            OnPropertyChanged(nameof(HasItemSuggestions));

            var custom = Categories.FirstOrDefault(category => category.IsCustom);
            if (custom is not null)
            {
                custom.IsSelected = true;
            }

            PersistVendorPreferences(includeMoneyThreshold: false);
        }
    }

    public bool HasItemSuggestions => !_suppressItemSuggestions && ItemSuggestions.Count > 0;

    public VendorRouteResult? Result
    {
        get => _result;
        private set
        {
            if (SetProperty(ref _result, value))
            {
                OnPropertyChanged(nameof(HasResults));
                OnPropertyChanged(nameof(SummaryText));
                OnPropertyChanged(nameof(FullyResetSummary));
            }
        }
    }

    public int MinimumVendorMoney
    {
        get => _minimumVendorMoney;
        set => SetProperty(ref _minimumVendorMoney, Math.Max(0, value));
    }

    public VendorCharacterFilterViewModel? SelectedCharacterFilter
    {
        get => _selectedCharacterFilter;
        set
        {
            if (!SetProperty(ref _selectedCharacterFilter, value) || _isRebuildingCharacters)
            {
                return;
            }

            ApplyCharacterFilter();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool IsSearching
    {
        get => _isSearching;
        set => SetProperty(ref _isSearching, value);
    }

    public bool HasResults => Zones.Count > 0;
    public int RouteCount => Result?.RouteCount ?? 0;
    public int VisibleRouteCount => Zones.Sum(zone => zone.Routes.Count);
    public int FullyResetCharacters => Result?.FullyResetCharacters.Count ?? 0;
    public bool HasFullyReset => FullyResetCharacters > 0;
    public bool HasResetData => ResetStatuses.Count > 0;

    public string SummaryText
    {
        get
        {
            if (Result is null)
            {
                return "No search run yet";
            }

            var suffix = SelectedCharacterFilter is { IsAll: false }
                ? $" for {SelectedCharacterFilter.DisplayName}"
                : string.Empty;
            return $"{VisibleRouteCount} vendors across {Zones.Count} zones{suffix}";
        }
    }

    public string FullyResetSummary
    {
        get
        {
            var names = ResetStatuses
                .Where(value => value.AllReset && value.VendorsWithActivity > 0)
                .Select(value => value.DisplayName)
                .ToList();
            return names.Count == 0
                ? "No characters have all vendor timers reset."
                : $"Fully reset: {string.Join(", ", names)}";
        }
    }

    public ICommand SearchCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand ClearCategoriesCommand { get; }

    public void RefreshFromHost()
    {
        if (_host.GameData is null)
        {
            Result = null;
            Zones.Clear();
            ResetStatuses.Clear();
            CharacterFilters.Clear();
            _selectedCharacterFilter = null;
            ItemSuggestions.Clear();
            _suppressItemSuggestions = false;
            OnPropertyChanged(nameof(HasItemSuggestions));
            OnPropertyChanged(nameof(SelectedCharacterFilter));
            OnPropertyChanged(nameof(HasResults));
            OnPropertyChanged(nameof(RouteCount));
            OnPropertyChanged(nameof(VisibleRouteCount));
            OnPropertyChanged(nameof(FullyResetCharacters));
            OnPropertyChanged(nameof(HasFullyReset));
            OnPropertyChanged(nameof(HasResetData));
            OnPropertyChanged(nameof(SummaryText));
            OnPropertyChanged(nameof(FullyResetSummary));
            StatusMessage = "Download game data first.";
            return;
        }

        Result = _host.BuildVendorRoutes(BuildQuery());
        RebuildCharacterFilters();
        ApplyCharacterFilter();

        StatusMessage = VisibleRouteCount == 0
            ? SelectedCharacterFilter is { IsAll: false }
                ? $"No vendors match these filters for {SelectedCharacterFilter.DisplayName}."
                : "No vendors match these filters."
            : $"{VisibleRouteCount} vendor matches · searched {Result.GeneratedAt.ToLocalTime():t}";
    }

    private void RebuildCharacterFilters()
    {
        var previousKey = _selectedCharacterFilter?.Key;
        var summaries = Result?.Characters ?? Array.Empty<VendorCharacterSummary>();
        var allRouteCount = summaries.Sum(summary => summary.RouteCount);
        var fullyReset = summaries.Count(summary => summary.AllReset);

        _isRebuildingCharacters = true;
        try
        {
            CharacterFilters.Clear();
            CharacterFilters.Add(new VendorCharacterFilterViewModel
            {
                Key = VendorCharacterFilterViewModel.AllKey,
                DisplayName = "All characters",
                IsAll = true,
                RouteCount = allRouteCount,
                ResetSummary = fullyReset == 0
                    ? "No characters fully reset"
                    : $"{fullyReset} character{(fullyReset == 1 ? string.Empty : "s")} fully reset"
            });

            foreach (var summary in summaries)
            {
                CharacterFilters.Add(new VendorCharacterFilterViewModel
                {
                    Key = CharacterKey(summary.CharacterName, summary.ServerName),
                    DisplayName = summary.DisplayName,
                    CharacterName = summary.CharacterName,
                    ServerName = summary.ServerName,
                    RouteCount = summary.RouteCount,
                    AllReset = summary.AllReset,
                    ResetSummary = summary.ResetSummary
                });
            }

            _selectedCharacterFilter = CharacterFilters.FirstOrDefault(filter =>
                                         string.Equals(filter.Key, previousKey, StringComparison.OrdinalIgnoreCase))
                                     ?? CharacterFilters.Skip(1).FirstOrDefault()
                                     ?? CharacterFilters.First();
            OnPropertyChanged(nameof(SelectedCharacterFilter));
        }
        finally
        {
            _isRebuildingCharacters = false;
        }
    }

    private void ApplyCharacterFilter()
    {
        Zones.Clear();
        var selectedKey = _selectedCharacterFilter?.Key;
        var all = _selectedCharacterFilter is null || _selectedCharacterFilter.IsAll;

        foreach (var zone in Result?.Zones ?? Array.Empty<VendorZoneGroup>())
        {
            var routes = all
                ? zone.Routes
                : zone.Routes
                    .Where(route => string.Equals(
                        CharacterKey(route.CharacterName, route.ServerName),
                        selectedKey,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();

            if (routes.Count == 0)
            {
                continue;
            }

            Zones.Add(new VendorZoneGroup
            {
                AreaKey = zone.AreaKey,
                AreaName = zone.AreaName,
                Routes = routes
            });
        }

        ResetStatuses.Clear();
        foreach (var status in Result?.ResetStatuses ?? Array.Empty<CharacterVendorResetStatus>())
        {
            if (!all &&
                !string.Equals(
                    CharacterKey(status.CharacterName, status.ServerName),
                    selectedKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ResetStatuses.Add(status);
        }

        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(VisibleRouteCount));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(HasResetData));
        OnPropertyChanged(nameof(FullyResetSummary));
    }

    private void RefreshItemSuggestions()
    {
        ItemSuggestions.Clear();
        _suppressItemSuggestions = false;
        var query = _itemQuery.Trim();
        var data = _host.GameData;

        if (query.Length < 2 || data is null)
        {
            OnPropertyChanged(nameof(HasItemSuggestions));
            return;
        }

        var matches = data.Items.Values
            .Where(item =>
                item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.InternalName.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 0 :
                item.InternalName.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Take(8);

        foreach (var item in matches)
        {
            ItemSuggestions.Add(new VendorItemSuggestionViewModel
            {
                TypeId = item.TypeId,
                Name = item.Name,
                Detail = item.InternalName
            });
        }

        OnPropertyChanged(nameof(HasItemSuggestions));
    }

    private bool TryResolveCustomItem()
    {
        if (_selectedItemTypeId.HasValue)
        {
            return true;
        }

        var query = _itemQuery.Trim();
        if (query.Length == 0)
        {
            StatusMessage = "Type an item name to search for.";
            return false;
        }

        var data = _host.GameData;
        var item = data?.Items.Values.FirstOrDefault(value =>
                       string.Equals(value.Name, query, StringComparison.OrdinalIgnoreCase))
                   ?? data?.Items.Values.FirstOrDefault(value =>
                       string.Equals(value.InternalName, query, StringComparison.OrdinalIgnoreCase));

        if (item is not null)
        {
            SelectItem(item);
            return true;
        }

        if (ItemSuggestions.Count == 1)
        {
            SelectedItemSuggestion = ItemSuggestions[0];
            return true;
        }

        StatusMessage = ItemSuggestions.Count == 0
            ? $"No item matches \"{query}\"."
            : "Choose one of the matching items first.";
        return false;
    }

    private void SelectItem(ItemRecord item) =>
        SelectedItemSuggestion = new VendorItemSuggestionViewModel
        {
            TypeId = item.TypeId,
            Name = item.Name,
            Detail = item.InternalName
        };

    private async Task SearchAsync()
    {
        if (Categories.Any(category => category.IsCustom && category.IsSelected) &&
            !TryResolveCustomItem())
        {
            return;
        }

        IsSearching = true;
        try
        {
            PersistVendorPreferences(includeMoneyThreshold: true);
            RefreshFromHost();
            await Task.CompletedTask;
        }
        finally
        {
            IsSearching = false;
        }
    }

    private void OnCategoryPreferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (
                nameof(VendorCategoryFilterViewModel.IsSelected) or
                nameof(VendorCategoryFilterViewModel.MinimumValue)))
        {
            return;
        }

        PersistVendorPreferences(includeMoneyThreshold: false);
    }

    private void PersistVendorPreferences(bool includeMoneyThreshold)
    {
        var settings = _host.SettingsService.Settings;
        settings.VendorCategorySelections = Categories.ToDictionary(
            category => category.Category.ToString(),
            category => category.IsSelected);
        settings.VendorCategoryMinimums = Categories
            .Where(category => category.MinimumValue > 0)
            .ToDictionary(
                category => category.Category.ToString(),
                category => category.MinimumValue);
        settings.VendorCustomItemName = ItemQuery.Trim();

        if (includeMoneyThreshold)
        {
            settings.VendorMoneyThreshold = Math.Max(0, MinimumVendorMoney);
        }

        _host.SettingsService.SaveNow(notify: false);
    }

    private VendorRouteQuery BuildQuery()
    {
        var selected = Categories
            .Where(value => value.IsSelected)
            .Select(value => value.Category)
            .ToHashSet();
        var minimums = Categories
            .Where(value => value.IsSelected && value.MinimumValue > 0)
            .ToDictionary(value => value.Category, value => value.MinimumValue);

        return new VendorRouteQuery
        {
            Categories = selected,
            MinimumVendorMoney = MinimumVendorMoney,
            MinimumCategoryValue = minimums,
            CustomItemTypeId = _selectedItemTypeId,
            CustomItemName = string.IsNullOrWhiteSpace(ItemQuery) ? null : ItemQuery.Trim()
        };
    }

    private static string CharacterKey(string name, string server) => $"{name}\u001f{server}";
}

public sealed class VendorCharacterFilterViewModel
{
    public const string AllKey = "*";

    public string Key { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string CharacterName { get; init; } = string.Empty;
    public string ServerName { get; init; } = string.Empty;
    public bool IsAll { get; init; }
    public bool AllReset { get; init; }
    public int RouteCount { get; init; }
    public string ResetSummary { get; init; } = string.Empty;
    public string RouteCountText => $"{RouteCount} vendor{(RouteCount == 1 ? string.Empty : "s")}";
}

public sealed class VendorCategoryFilterViewModel : ObservableObject
{
    private bool _isSelected;
    private int _minimumValue;

    public SellCategory Category { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool IsCustom => Category == SellCategory.Custom;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public int MinimumValue
    {
        get => _minimumValue;
        set => SetProperty(ref _minimumValue, Math.Max(0, value));
    }
}

public sealed class VendorItemSuggestionViewModel
{
    public int TypeId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
}
