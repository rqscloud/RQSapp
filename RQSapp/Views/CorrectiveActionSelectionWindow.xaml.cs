using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Studies;
using RQSapp.Persistence;
using RQSapp.Resources.Languages;

namespace RQSapp.Views;

public partial class CorrectiveActionSelectionWindow : Window, INotifyPropertyChanged
{
    private readonly StudyRepository _repository = new();
    private readonly List<CorrectiveActionStudy>? _injectedCapas;
    private List<CorrectiveActionStudy> _allCorrectiveActions = new();

    private string AllOption => GetLocalizedString("Filter_All", "All");
    private string StatusOpenOption => GetLocalizedString("Catalog_StatusOpen", "Open");
    private string StatusCompletedOption => GetLocalizedString("Catalog_StatusCompleted", "Completed");

    public ObservableCollection<CorrectiveActionStudy> FilteredCorrectiveActions { get; } = new();

    // Dropdown items
    public ObservableCollection<object> AvailableActionTypes { get; } = new();
    public ObservableCollection<string> AvailableStatuses { get; } = new();
    public ObservableCollection<string> AvailableMethodologies { get; } = new();

    #region Filter Properties

    private string _searchQuery = string.Empty;
    public string SearchQuery
    {
        get => _searchQuery;
        set { if (SetProperty(ref _searchQuery, value)) ApplyFilter(); }
    }

    private object _selectedActionType = string.Empty;
    public object SelectedActionType
    {
        get => _selectedActionType;
        set { if (SetProperty(ref _selectedActionType, value)) ApplyFilter(); }
    }

    private string _selectedStatus = string.Empty;
    public string SelectedStatus
    {
        get => _selectedStatus;
        set { if (SetProperty(ref _selectedStatus, value)) ApplyFilter(); }
    }

    private string _selectedMethodology = string.Empty;
    public string SelectedMethodology
    {
        get => _selectedMethodology;
        set { if (SetProperty(ref _selectedMethodology, value)) ApplyFilter(); }
    }

    private CorrectiveActionStudy? _selectedCorrectiveAction;
    public CorrectiveActionStudy? SelectedCorrectiveAction
    {
        get => _selectedCorrectiveAction;
        set => SetProperty(ref _selectedCorrectiveAction, value);
    }

    #endregion

    public ICommand OpenCatalogManagementCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public CorrectiveActionSelectionWindow(
        IEnumerable<CorrectiveActionStudy>? preloadedCapas = null,
        CorrectiveActionStudy? initialSelection = null)
    {
        InitializeComponent();
        DataContext = this;

        _injectedCapas = preloadedCapas?.ToList();

        _selectedActionType = AllOption;
        _selectedStatus = AllOption;
        _selectedMethodology = AllOption;

        OpenCatalogManagementCommand = new RelayCommand(OpenCatalogManagement);
        ClearFiltersCommand = new RelayCommand(ClearFilters);

        LoadData(useInjectedOnFirstLoad: true);

        if (initialSelection != null)
        {
            SelectedCorrectiveAction = FilteredCorrectiveActions.FirstOrDefault(c =>
                (initialSelection.Id != 0 && c.Id == initialSelection.Id) ||
                (!string.IsNullOrWhiteSpace(initialSelection.CapaId) && c.CapaId == initialSelection.CapaId));
        }
    }

    public void LoadData(bool useInjectedOnFirstLoad = false)
    {
        int? previousId = SelectedCorrectiveAction?.Id;
        string? previousCapaId = SelectedCorrectiveAction?.CapaId;
        object prevActionType = SelectedActionType;
        string prevStatus = SelectedStatus;
        string prevMethodology = SelectedMethodology;

        try
        {
            _allCorrectiveActions = useInjectedOnFirstLoad && _injectedCapas != null
                ? new List<CorrectiveActionStudy>(_injectedCapas)
                : _repository.LoadByType<CorrectiveActionStudy>("CorrectiveAction");
        }
        catch (Exception ex)
        {
            _allCorrectiveActions = new List<CorrectiveActionStudy>();
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_CapaSel_Ex_LoadData_Title"),
                ex.Message,
                NotificationType.Destructive);
        }

        PopulateFilterDropdowns();

        _selectedActionType = AvailableActionTypes.Contains(prevActionType) ? prevActionType : AllOption;
        _selectedStatus = AvailableStatuses.Contains(prevStatus) ? prevStatus : AllOption;
        _selectedMethodology = AvailableMethodologies.Contains(prevMethodology) ? prevMethodology : AllOption;

        OnPropertyChanged(nameof(SelectedActionType));
        OnPropertyChanged(nameof(SelectedStatus));
        OnPropertyChanged(nameof(SelectedMethodology));

        ApplyFilter();

        if (previousId.HasValue || !string.IsNullOrEmpty(previousCapaId))
        {
            SelectedCorrectiveAction = FilteredCorrectiveActions.FirstOrDefault(c =>
                (previousId.HasValue && previousId.Value != 0 && c.Id == previousId.Value) ||
                (!string.IsNullOrEmpty(previousCapaId) && c.CapaId == previousCapaId));
        }
    }

    private void PopulateFilterDropdowns()
    {
        AvailableActionTypes.Clear();
        AvailableActionTypes.Add(AllOption);
        foreach (var actionType in Enum.GetValues<CapaActionType>())
            AvailableActionTypes.Add(actionType);

        AvailableStatuses.Clear();
        AvailableStatuses.Add(AllOption);
        AvailableStatuses.Add(StatusOpenOption);
        AvailableStatuses.Add(StatusCompletedOption);

        PopulateDropdown(AvailableMethodologies, _allCorrectiveActions.Select(c => c.RootCauseMethodology));
    }

    private void PopulateDropdown(ObservableCollection<string> collection, IEnumerable<string?> items)
    {
        collection.Clear();
        collection.Add(AllOption);

        var distinctItems = items.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => x);
        foreach (var item in distinctItems)
        {
            if (item != null)
                collection.Add(item);
        }
    }

    private void ApplyFilter()
    {
        string all = AllOption;
        var query = _allCorrectiveActions.AsEnumerable();

        // 1. Search Query Filter
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            string q = SearchQuery.ToLowerInvariant();
            query = query.Where(c =>
                (c.CapaId != null && c.CapaId.ToLowerInvariant().Contains(q)) ||
                (c.ExternalId != null && c.ExternalId.ToLowerInvariant().Contains(q)) ||
                (c.StudyOriginId != null && c.StudyOriginId.ToLowerInvariant().Contains(q)) ||
                (c.InstrumentId != null && c.InstrumentId.ToLowerInvariant().Contains(q)) ||
                (c.TriggerEvent != null && c.TriggerEvent.ToLowerInvariant().Contains(q)) ||
                (c.RootCauseMethodology != null && c.RootCauseMethodology.ToLowerInvariant().Contains(q)) ||
                (c.StudyName != null && c.StudyName.ToLowerInvariant().Contains(q)));
        }

        // 2. Action Type Filter
        if (SelectedActionType is CapaActionType filterType)
        {
            query = query.Where(c => c.ActionType == filterType);
        }

        // 3. Status Filter
        if (!string.IsNullOrEmpty(SelectedStatus) && SelectedStatus != all)
        {
            if (SelectedStatus == StatusOpenOption)
                query = query.Where(c => !c.IsCompleted);
            else if (SelectedStatus == StatusCompletedOption)
                query = query.Where(c => c.IsCompleted);
        }

        // 4. Root Cause Methodology Filter
        if (!string.IsNullOrEmpty(SelectedMethodology) && SelectedMethodology != all)
        {
            query = query.Where(c => c.RootCauseMethodology == SelectedMethodology);
        }

        FilteredCorrectiveActions.Clear();
        foreach (var item in query)
            FilteredCorrectiveActions.Add(item);
    }

    private void ClearFilters()
    {
        string all = AllOption;
        _searchQuery = string.Empty;
        _selectedActionType = all;
        _selectedStatus = all;
        _selectedMethodology = all;

        OnPropertyChanged(nameof(SearchQuery));
        OnPropertyChanged(nameof(SelectedActionType));
        OnPropertyChanged(nameof(SelectedStatus));
        OnPropertyChanged(nameof(SelectedMethodology));

        ApplyFilter();
    }

    private void OpenCatalogManagement()
    {
        try
        {
            var managementWin = new EquipmentMethodsWindow
            {
                Owner = this
            };
            managementWin.ShowDialog();
            LoadData(useInjectedOnFirstLoad: false);
        }
        catch (Exception ex)
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_CapaSel_Ex_OpenCatalog_Title"),
                ex.Message,
                NotificationType.Destructive);
        }
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCorrectiveAction != null)
        {
            DialogResult = true;
            Close();
        }
        else
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_CapaSel_NoSelection_Title"),
                LocalizedResourceHelper.GetString("Notif_CapaSel_NoSelection_Msg1"),
                NotificationType.Warning);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void DataGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is CorrectiveActionStudy selected)
        {
            SelectedCorrectiveAction = selected;
            DialogResult = true;
            Close();
        }
    }

    private void ShowNotification(
        string title,
        string message1,
        NotificationType type,
        string? message2 = null,
        bool showCancelButton = false)
    {
        var ownerWindow = IsLoaded
            ? this
            : Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
              ?? Application.Current?.MainWindow;

        var notifyWin = new NotificationWindow(title, message1, type, message2, null, showCancelButton)
        {
            Owner = ownerWindow
        };

        notifyWin.ShowDialog();
    }

    private string GetLocalizedString(string key, string fallback)
    {
        return TryFindResource(key) as string ?? fallback;
    }

    private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child != null)
        {
            if (child is T parent)
                return parent;

            child = VisualTreeHelper.GetParent(child);
        }
        return null;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}