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

public partial class InstrumentSelectionWindow : Window, INotifyPropertyChanged
{
    private readonly StudyRepository _repository = new();
    private List<InstrumentStudy> _allInstruments = new();

    private string AllOption => GetLocalizedString("Filter_All", "All");

    public ObservableCollection<InstrumentStudy> FilteredInstruments { get; } = new();

    // Dropdown items
    public ObservableCollection<string> AvailableTypes { get; } = new();
    public ObservableCollection<string> AvailableStatuses { get; } = new();
    public ObservableCollection<string> AvailableUnits { get; } = new();

    #region Filter Properties

    private string _searchQuery = string.Empty;
    public string SearchQuery
    {
        get => _searchQuery;
        set { if (SetProperty(ref _searchQuery, value)) ApplyFilter(); }
    }

    private string _selectedType = string.Empty;
    public string SelectedType
    {
        get => _selectedType;
        set { if (SetProperty(ref _selectedType, value)) ApplyFilter(); }
    }

    private string _selectedStatus = string.Empty;
    public string SelectedStatus
    {
        get => _selectedStatus;
        set { if (SetProperty(ref _selectedStatus, value)) ApplyFilter(); }
    }

    private string _selectedUnits = string.Empty;
    public string SelectedUnits
    {
        get => _selectedUnits;
        set { if (SetProperty(ref _selectedUnits, value)) ApplyFilter(); }
    }

    private InstrumentStudy? _selectedInstrument;
    public InstrumentStudy? SelectedInstrument
    {
        get => _selectedInstrument;
        set => SetProperty(ref _selectedInstrument, value);
    }

    #endregion

    public ICommand OpenCatalogManagementCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public InstrumentSelectionWindow()
    {
        InitializeComponent();
        DataContext = this;

        _selectedType = AllOption;
        _selectedStatus = AllOption;
        _selectedUnits = AllOption;

        OpenCatalogManagementCommand = new RelayCommand(OpenCatalogManagement);
        ClearFiltersCommand = new RelayCommand(ClearFilters);

        LoadData();
    }

    public void LoadData()
    {
        // Capture current state before reloading
        int? previousId = SelectedInstrument?.Id;
        string? previousEquipmentId = SelectedInstrument?.EquipmentId;
        string prevType = SelectedType;
        string prevStatus = SelectedStatus;
        string prevUnits = SelectedUnits;

        try
        {
            _allInstruments = _repository.LoadAll().OfType<InstrumentStudy>().ToList();
        }
        catch (Exception ex)
        {
            _allInstruments = new List<InstrumentStudy>();
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_InstSel_Ex_LoadData_Title"),
                ex.Message,
                NotificationType.Destructive);
        }

        PopulateFilterDropdowns();

        // Restore valid filter selections (or fall back to "All" if an option was removed)
        _selectedType = AvailableTypes.Contains(prevType) ? prevType : AllOption;
        _selectedStatus = AvailableStatuses.Contains(prevStatus) ? prevStatus : AllOption;
        _selectedUnits = AvailableUnits.Contains(prevUnits) ? prevUnits : AllOption;

        OnPropertyChanged(nameof(SelectedType));
        OnPropertyChanged(nameof(SelectedStatus));
        OnPropertyChanged(nameof(SelectedUnits));

        ApplyFilter();

        // Restore selected instrument instance if it still exists in the filtered view
        if (previousId.HasValue || !string.IsNullOrEmpty(previousEquipmentId))
        {
            SelectedInstrument = FilteredInstruments.FirstOrDefault(i =>
                (previousId.HasValue && previousId.Value != 0 && i.Id == previousId.Value) ||
                (!string.IsNullOrEmpty(previousEquipmentId) && i.EquipmentId == previousEquipmentId));
        }
    }

    private void PopulateFilterDropdowns()
    {
        PopulateDropdown(AvailableTypes, _allInstruments.Select(i => i.InstrumentType));
        PopulateDropdown(AvailableStatuses, _allInstruments.Select(i => i.CalibrationStatus));
        PopulateDropdown(AvailableUnits, _allInstruments.Select(i => i.Units));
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
        var query = _allInstruments.AsEnumerable();

        // 1. Search Query Filter
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            string q = SearchQuery.ToLowerInvariant();
            query = query.Where(i =>
                (i.EquipmentId != null && i.EquipmentId.ToLowerInvariant().Contains(q)) ||
                (i.StudyName != null && i.StudyName.ToLowerInvariant().Contains(q)));
        }

        // 2. Type Filter
        if (!string.IsNullOrEmpty(SelectedType) && SelectedType != all)
        {
            query = query.Where(i => i.InstrumentType == SelectedType);
        }

        // 3. Status Filter
        if (!string.IsNullOrEmpty(SelectedStatus) && SelectedStatus != all)
        {
            query = query.Where(i => i.CalibrationStatus == SelectedStatus);
        }

        // 4. Units Filter
        if (!string.IsNullOrEmpty(SelectedUnits) && SelectedUnits != all)
        {
            query = query.Where(i => i.Units == SelectedUnits);
        }

        FilteredInstruments.Clear();
        foreach (var item in query)
            FilteredInstruments.Add(item);
    }

    private void ClearFilters()
    {
        string all = AllOption;
        _searchQuery = string.Empty;
        _selectedType = all;
        _selectedStatus = all;
        _selectedUnits = all;

        OnPropertyChanged(nameof(SearchQuery));
        OnPropertyChanged(nameof(SelectedType));
        OnPropertyChanged(nameof(SelectedStatus));
        OnPropertyChanged(nameof(SelectedUnits));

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
            LoadData();
        }
        catch (Exception ex)
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_InstSel_Ex_OpenCatalog_Title"),
                ex.Message,
                NotificationType.Destructive);
        }
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedInstrument != null)
        {
            ConfirmAndAcceptInstrument(SelectedInstrument);
        }
        else
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_InstSel_NoSelection_Title"),
                LocalizedResourceHelper.GetString("Notif_InstSel_NoSelection_Msg1"),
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

        // Ignore double-clicks on column headers, scrollbars, or empty grid space
        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.Item is InstrumentStudy selected)
        {
            SelectedInstrument = selected;
            ConfirmAndAcceptInstrument(selected);
        }
    }

    private void ConfirmAndAcceptInstrument(InstrumentStudy instrument)
    {
        string status = instrument.CalibrationStatus?.Trim() ?? string.Empty;
        bool isExpiredStatus =
            string.Equals(status, "VENCIDO", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "EXPIRED", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "OUT OF CALIBRATION", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "FUERA DE CALIBRACIÓN", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "FUERA DE CALIBRACION", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "INACTIVE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "INACTIVO", StringComparison.OrdinalIgnoreCase);

        bool isPastDueDate = instrument.NextCalibrationDate.HasValue &&
                             instrument.NextCalibrationDate.Value.Date < DateTime.Today;

        if (isExpiredStatus || isPastDueDate)
        {
            string label = string.IsNullOrWhiteSpace(instrument.EquipmentId)
                ? instrument.StudyName
                : instrument.EquipmentId;

            string message1 = isPastDueDate && isExpiredStatus
                ? string.Format(
                    LocalizedResourceHelper.GetString("Notif_InstSel_OutOfCalStatusAndDate_Msg1"),
                    label,
                    status,
                    instrument.NextCalibrationDate!.Value)
                : isPastDueDate
                    ? string.Format(
                        LocalizedResourceHelper.GetString("Notif_InstSel_OutOfCalDateOnly_Msg1"),
                        label,
                        instrument.NextCalibrationDate!.Value)
                    : string.Format(
                        LocalizedResourceHelper.GetString("Notif_InstSel_OutOfCalStatusOnly_Msg1"),
                        label,
                        status);

            bool? confirmed = ShowNotification(
                LocalizedResourceHelper.GetString("Notif_InstSel_OutOfCal_Title"),
                message1,
                NotificationType.Warning,
                LocalizedResourceHelper.GetString("Notif_InstSel_OutOfCal_Msg2"),
                showCancelButton: true);

            if (confirmed != true)
            {
                return;
            }
        }

        DialogResult = true;
        Close();
    }

    private bool? ShowNotification(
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

        return notifyWin.ShowDialog();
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