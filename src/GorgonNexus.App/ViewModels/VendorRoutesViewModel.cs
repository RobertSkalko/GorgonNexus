using System.Collections.ObjectModel;
using System.Windows.Input;
using GorgonNexus.App.Services;
using GorgonNexus.VendorRoutes;
using GorgonNexus.VendorRoutes.Models;

namespace GorgonNexus.App.ViewModels;

public sealed class VendorRoutesViewModel : ObservableObject
{
    private readonly AppHost _host;
    private VendorRouteResult? _result;
    private int _minimumVendorMoney;
    private string _statusMessage = "Choose what you want to sell, then search.";
    private bool _isSearching;

    public VendorRoutesViewModel(AppHost host)
    {
        _host = host;
        _minimumVendorMoney = Math.Max(0, host.SettingsService.Settings.VendorMoneyThreshold);

        foreach (var profile in SellCategoryCatalog.All)
        {
            Categories.Add(new VendorCategoryFilterViewModel
            {
                Category = profile.Category,
                Name = profile.Name,
                Description = profile.Description,
                IsSelected = profile.Category is SellCategory.Books or SellCategory.Gear
            });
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
    }

    public ObservableCollection<VendorCategoryFilterViewModel> Categories { get; } = new();
    public ObservableCollection<VendorZoneGroup> Zones { get; } = new();
    public ObservableCollection<CharacterVendorResetStatus> ResetStatuses { get; } = new();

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
    public int FullyResetCharacters => Result?.FullyResetCharacters.Count ?? 0;
    public bool HasFullyReset => FullyResetCharacters > 0;
    public bool HasResetData => ResetStatuses.Count > 0;

    public string SummaryText =>
        Result is null
            ? "No search run yet"
            : $"{Result.RouteCount} vendors across {Result.Zones.Count} zones";

    public string FullyResetSummary
    {
        get
        {
            var names = Result?.FullyResetCharacters
                .Select(value => value.DisplayName)
                .ToList() ?? new List<string>();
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
            OnPropertyChanged(nameof(HasResults));
            OnPropertyChanged(nameof(RouteCount));
            OnPropertyChanged(nameof(FullyResetCharacters));
            OnPropertyChanged(nameof(HasFullyReset));
            OnPropertyChanged(nameof(HasResetData));
            StatusMessage = "Download game data first.";
            return;
        }

        var query = BuildQuery();
        Result = _host.BuildVendorRoutes(query);

        Zones.Clear();
        foreach (var zone in Result.Zones)
        {
            Zones.Add(zone);
        }

        ResetStatuses.Clear();
        foreach (var status in Result.ResetStatuses)
        {
            ResetStatuses.Add(status);
        }

        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(RouteCount));
        OnPropertyChanged(nameof(FullyResetCharacters));
        OnPropertyChanged(nameof(HasFullyReset));
        OnPropertyChanged(nameof(HasResetData));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(FullyResetSummary));

        StatusMessage = Result.RouteCount == 0
            ? "No vendors match these filters."
            : $"{Result.RouteCount} vendor matches · searched {Result.GeneratedAt.ToLocalTime():t}";
    }

    private async Task SearchAsync()
    {
        IsSearching = true;
        try
        {
            RefreshFromHost();
            await Task.CompletedTask;
        }
        finally
        {
            IsSearching = false;
        }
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
            MinimumCategoryValue = minimums
        };
    }
}

public sealed class VendorCategoryFilterViewModel : ObservableObject
{
    private bool _isSelected;
    private int _minimumValue;

    public SellCategory Category { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;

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
