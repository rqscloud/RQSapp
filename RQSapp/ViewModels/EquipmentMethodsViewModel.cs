using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Studies;
using RQSapp.Persistence;
using RQSapp.Resources.Languages;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;

namespace RQSapp.ViewModels;

public class EquipmentMethodsViewModel : INotifyPropertyChanged
{
    private readonly StudyRepository _repository = new();
    private List<IStudy> _allCatalogItems = new();

    private string AllOption => Application.Current?.TryFindResource("Filter_All") as string ?? "All";
    private string OpenStatusOption => Application.Current?.TryFindResource("Catalog_StatusOpen") as string ?? "Open";
    private string CompletedStatusOption => Application.Current?.TryFindResource("Catalog_StatusCompleted") as string ?? "Completed";

    public ObservableCollection<IStudy> FilteredItems { get; } = new();

    // Instrument filter & lookup collections
    public ObservableCollection<string> AvailableInstrumentTypes { get; } = new();
    public ObservableCollection<string> AvailableCalibrationStatuses { get; } = new();
    public ObservableCollection<string> AvailableUnits { get; } = new();
    public ObservableCollection<string> AvailableSavedInstrumentIds { get; } = new();

    // Corrective Action filter collections
    public ObservableCollection<string> AvailableCapaStatuses { get; } = new();
    public ObservableCollection<string> AvailableMethodologies { get; } = new();
    public ObservableCollection<object> AvailableActionTypes { get; } = new();
    public IReadOnlyList<CapaActionType> AvailableEditableActionTypes { get; } = Enum.GetValues<CapaActionType>();

    private bool _isInstrumentsSelected = true;
    public bool IsInstrumentsSelected
    {
        get => _isInstrumentsSelected;
        set
        {
            if (SetProperty(ref _isInstrumentsSelected, value) && value)
            {
                IsCorrectiveActionsSelected = false;
                CloseFlyout();
                ApplyFilters();
            }
        }
    }

    private bool _isCorrectiveActionsSelected;
    public bool IsCorrectiveActionsSelected
    {
        get => _isCorrectiveActionsSelected;
        set
        {
            if (SetProperty(ref _isCorrectiveActionsSelected, value) && value)
            {
                IsInstrumentsSelected = false;
                CloseFlyout();
                ApplyFilters();
            }
        }
    }

    private string _searchQuery = "";
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                ApplyFilters();
        }
    }

    #region Instrument Filter Properties

    private string _selectedInstrumentType = string.Empty;
    public string SelectedInstrumentType
    {
        get => _selectedInstrumentType;
        set
        {
            if (SetProperty(ref _selectedInstrumentType, value))
                ApplyFilters();
        }
    }

    private string _selectedCalibrationStatus = string.Empty;
    public string SelectedCalibrationStatus
    {
        get => _selectedCalibrationStatus;
        set
        {
            if (SetProperty(ref _selectedCalibrationStatus, value))
                ApplyFilters();
        }
    }

    private string _selectedUnits = string.Empty;
    public string SelectedUnits
    {
        get => _selectedUnits;
        set
        {
            if (SetProperty(ref _selectedUnits, value))
                ApplyFilters();
        }
    }

    #endregion

    #region Corrective Action Filter Properties

    private string _selectedCapaStatus = string.Empty;
    public string SelectedCapaStatus
    {
        get => _selectedCapaStatus;
        set
        {
            if (SetProperty(ref _selectedCapaStatus, value))
                ApplyFilters();
        }
    }

    private string _selectedMethodology = string.Empty;
    public string SelectedMethodology
    {
        get => _selectedMethodology;
        set
        {
            if (SetProperty(ref _selectedMethodology, value))
                ApplyFilters();
        }
    }

    private object _selectedActionType = string.Empty;
    public object SelectedActionType
    {
        get => _selectedActionType;
        set
        {
            if (SetProperty(ref _selectedActionType, value))
                ApplyFilters();
        }
    }

    #endregion

    private IStudy? _selectedItem;
    public IStudy? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value) && value != null)
            {
                OpenEditFlyout(value);
            }
        }
    }

    private bool _isFlyoutOpen;
    public bool IsFlyoutOpen
    {
        get => _isFlyoutOpen;
        set => SetProperty(ref _isFlyoutOpen, value);
    }

    private string _flyoutTitle = "";
    public string FlyoutTitle
    {
        get => _flyoutTitle;
        set => SetProperty(ref _flyoutTitle, value);
    }

    private bool _isEditingInstrument;
    public bool IsEditingInstrument
    {
        get => _isEditingInstrument;
        set => SetProperty(ref _isEditingInstrument, value);
    }

    private bool _isEditingCorrectiveAction;
    public bool IsEditingCorrectiveAction
    {
        get => _isEditingCorrectiveAction;
        set
        {
            if (SetProperty(ref _isEditingCorrectiveAction, value))
                OnPropertyChanged(nameof(IsNewManualCorrectiveAction));
        }
    }

    private bool _isEditingExistingItem;
    public bool IsEditingExistingItem
    {
        get => _isEditingExistingItem;
        set
        {
            if (SetProperty(ref _isEditingExistingItem, value))
                OnPropertyChanged(nameof(IsNewManualCorrectiveAction));
        }
    }

    public bool IsNewManualCorrectiveAction => IsEditingCorrectiveAction && !IsEditingExistingItem;

    public InstrumentStudy EditingInstrument { get; private set; } = new();
    public CorrectiveActionStudy EditingCorrectiveAction { get; private set; } = new();

    public ICommand OpenCreateFlyoutCommand { get; }
    public ICommand CloseFlyoutCommand { get; }
    public ICommand SaveItemCommand { get; }
    public ICommand DeleteItemCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    public EquipmentMethodsViewModel()
    {
        string all = AllOption;
        _selectedInstrumentType = all;
        _selectedCalibrationStatus = all;
        _selectedUnits = all;
        _selectedCapaStatus = all;
        _selectedMethodology = all;
        _selectedActionType = all;

        OpenCreateFlyoutCommand = new RelayCommand(CreateNewItem);
        CloseFlyoutCommand = new RelayCommand(CloseFlyout);
        SaveItemCommand = new RelayCommand(SaveCurrentItem);
        DeleteItemCommand = new RelayCommand(DeleteCurrentItem);
        ClearFiltersCommand = new RelayCommand(ClearFilters);

        LoadCatalogData();
    }

    public void LoadCatalogData()
    {
        try
        {
            // Snapshot current filter state before reloading
            string prevType = SelectedInstrumentType;
            string prevStatus = SelectedCalibrationStatus;
            string prevUnits = SelectedUnits;
            string prevCapaStatus = SelectedCapaStatus;
            string prevMethodology = SelectedMethodology;
            object prevActionType = SelectedActionType;

            _allCatalogItems = _repository.LoadAll();
            PopulateFilterDropdowns();

            // Restore valid filter selections (or fall back to "All" if an option was removed)
            string all = AllOption;
            _selectedInstrumentType = AvailableInstrumentTypes.Contains(prevType) ? prevType : all;
            _selectedCalibrationStatus = AvailableCalibrationStatuses.Contains(prevStatus) ? prevStatus : all;
            _selectedUnits = AvailableUnits.Contains(prevUnits) ? prevUnits : all;
            _selectedCapaStatus = AvailableCapaStatuses.Contains(prevCapaStatus) ? prevCapaStatus : all;
            _selectedMethodology = AvailableMethodologies.Contains(prevMethodology) ? prevMethodology : all;
            _selectedActionType = AvailableActionTypes.Contains(prevActionType) ? prevActionType : all;

            OnPropertyChanged(nameof(SelectedInstrumentType));
            OnPropertyChanged(nameof(SelectedCalibrationStatus));
            OnPropertyChanged(nameof(SelectedUnits));
            OnPropertyChanged(nameof(SelectedCapaStatus));
            OnPropertyChanged(nameof(SelectedMethodology));
            OnPropertyChanged(nameof(SelectedActionType));

            ApplyFilters();
        }
        catch (Exception ex)
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_Equip_Ex_LoadCatalog_Title"),
                ex.Message,
                Views.NotificationType.Destructive);
        }
    }

    private void PopulateFilterDropdowns()
    {
        var instruments = _allCatalogItems.OfType<InstrumentStudy>().ToList();
        PopulateDropdown(AvailableInstrumentTypes, instruments.Select(i => i.InstrumentType));
        PopulateDropdown(AvailableCalibrationStatuses, instruments.Select(i => i.CalibrationStatus));
        PopulateDropdown(AvailableUnits, instruments.Select(i => i.Units));

        AvailableSavedInstrumentIds.Clear();
        foreach (var eqId in instruments
            .Select(i => i.EquipmentId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .OrderBy(id => id))
        {
            AvailableSavedInstrumentIds.Add(eqId);
        }

        AvailableCapaStatuses.Clear();
        AvailableCapaStatuses.Add(AllOption);
        AvailableCapaStatuses.Add(OpenStatusOption);
        AvailableCapaStatuses.Add(CompletedStatusOption);

        var correctiveActions = _allCatalogItems.OfType<CorrectiveActionStudy>().ToList();
        PopulateDropdown(AvailableMethodologies, correctiveActions.Select(ca => ca.RootCauseMethodology));

        AvailableActionTypes.Clear();
        AvailableActionTypes.Add(AllOption);
        foreach (var actionType in Enum.GetValues<CapaActionType>())
            AvailableActionTypes.Add(actionType);
    }

    private void PopulateDropdown(ObservableCollection<string> collection, IEnumerable<string?> items)
    {
        collection.Clear();
        collection.Add(AllOption);

        var distinctItems = items
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .OrderBy(x => x);

        foreach (var item in distinctItems)
        {
            if (item != null)
                collection.Add(item);
        }
    }

    private void ApplyFilters()
    {
        string all = AllOption;
        IEnumerable<IStudy> query;

        if (IsInstrumentsSelected)
        {
            var instQuery = _allCatalogItems.OfType<InstrumentStudy>();

            if (!string.IsNullOrEmpty(SelectedInstrumentType) && SelectedInstrumentType != all)
                instQuery = instQuery.Where(i => i.InstrumentType == SelectedInstrumentType);

            if (!string.IsNullOrEmpty(SelectedCalibrationStatus) && SelectedCalibrationStatus != all)
                instQuery = instQuery.Where(i => i.CalibrationStatus == SelectedCalibrationStatus);

            if (!string.IsNullOrEmpty(SelectedUnits) && SelectedUnits != all)
                instQuery = instQuery.Where(i => i.Units == SelectedUnits);

            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                string q = SearchQuery.ToLowerInvariant();
                instQuery = instQuery.Where(i =>
                    (i.StudyName != null && i.StudyName.ToLowerInvariant().Contains(q)) ||
                    (i.EquipmentId != null && i.EquipmentId.ToLowerInvariant().Contains(q)) ||
                    (i.InstrumentType != null && i.InstrumentType.ToLowerInvariant().Contains(q)) ||
                    (i.CalibrationCertificate != null && i.CalibrationCertificate.ToLowerInvariant().Contains(q)) ||
                    (i.AccreditationBody != null && i.AccreditationBody.ToLowerInvariant().Contains(q)));
            }

            query = instQuery;
        }
        else
        {
            var caQuery = _allCatalogItems.OfType<CorrectiveActionStudy>();

            if (!string.IsNullOrEmpty(SelectedCapaStatus) && SelectedCapaStatus != all)
            {
                if (SelectedCapaStatus == CompletedStatusOption)
                    caQuery = caQuery.Where(ca => ca.IsCompleted);
                else if (SelectedCapaStatus == OpenStatusOption)
                    caQuery = caQuery.Where(ca => !ca.IsCompleted);
            }

            if (!string.IsNullOrEmpty(SelectedMethodology) && SelectedMethodology != all)
                caQuery = caQuery.Where(ca => ca.RootCauseMethodology == SelectedMethodology);

            if (SelectedActionType is CapaActionType filterType)
                caQuery = caQuery.Where(ca => ca.ActionType == filterType);

            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                string q = SearchQuery.ToLowerInvariant();
                caQuery = caQuery.Where(ca =>
                    (ca.StudyName != null && ca.StudyName.ToLowerInvariant().Contains(q)) ||
                    (ca.CapaId != null && ca.CapaId.ToLowerInvariant().Contains(q)) ||
                    (ca.ExternalId != null && ca.ExternalId.ToLowerInvariant().Contains(q)) ||
                    (ca.StudyOriginId != null && ca.StudyOriginId.ToLowerInvariant().Contains(q)) ||
                    (ca.InstrumentId != null && ca.InstrumentId.ToLowerInvariant().Contains(q)) ||
                    (ca.TriggerEvent != null && ca.TriggerEvent.ToLowerInvariant().Contains(q)) ||
                    (ca.RootCauseMethodology != null && ca.RootCauseMethodology.ToLowerInvariant().Contains(q)) ||
                    (ca.ActionTaken != null && ca.ActionTaken.ToLowerInvariant().Contains(q)));
            }

            query = caQuery.OrderByDescending(ca => ca.ActivationDate);
        }

        FilteredItems.Clear();
        foreach (var item in query)
            FilteredItems.Add(item);
    }

    private void ClearFilters()
    {
        string all = AllOption;
        _searchQuery = string.Empty;
        _selectedInstrumentType = all;
        _selectedCalibrationStatus = all;
        _selectedUnits = all;
        _selectedCapaStatus = all;
        _selectedMethodology = all;
        _selectedActionType = all;

        OnPropertyChanged(nameof(SearchQuery));
        OnPropertyChanged(nameof(SelectedInstrumentType));
        OnPropertyChanged(nameof(SelectedCalibrationStatus));
        OnPropertyChanged(nameof(SelectedUnits));
        OnPropertyChanged(nameof(SelectedCapaStatus));
        OnPropertyChanged(nameof(SelectedMethodology));
        OnPropertyChanged(nameof(SelectedActionType));

        ApplyFilters();
    }

    private void CreateNewItem()
    {
        SelectedItem = null;
        IsEditingExistingItem = false;

        if (IsInstrumentsSelected)
        {
            FlyoutTitle = "Add New Instrument";
            EditingInstrument = new InstrumentStudy
            {
                CalibrationStatus = "VIGENTE",
                NextCalibrationDate = DateTime.Now.AddYears(1)
            };
            IsEditingInstrument = true;
            IsEditingCorrectiveAction = false;
        }
        else
        {
            var existingCapas = _allCatalogItems.OfType<CorrectiveActionStudy>();
            DateTime now = DateTime.Now;
            string generatedCapaId = RQSapp.Reports.CorrectiveActionGeneratorService
                .GenerateNextCapaId("Manual", now, existingCapas);

            FlyoutTitle = $"New Action ({generatedCapaId})";
            EditingCorrectiveAction = new CorrectiveActionStudy
            {
                ActionType = CapaActionType.Corrective,
                CapaId = generatedCapaId,
                StudyOriginId = "0 - Manual",
                InstrumentId = "",
                ActivationDate = now,
                CutOffDate = null,
                ExternalId = "",
                TriggerEvent = "",
                RootCauseMethodology = PresetMethodologies[0]
            };
            SyncMethodologyEditorState(EditingCorrectiveAction.RootCauseMethodology);
            IsEditingInstrument = false;
            IsEditingCorrectiveAction = true;
        }

        OnPropertyChanged(nameof(EditingInstrument));
        OnPropertyChanged(nameof(EditingCorrectiveAction));
        OnPropertyChanged(nameof(IsNewManualCorrectiveAction));
        IsFlyoutOpen = true;
    }

    private void OpenEditFlyout(IStudy item)
    {
        IsEditingExistingItem = item.Id > 0;

        if (IsOtherMethodologySelected)
        {
            EditingCorrectiveAction.RootCauseMethodology = CustomRootCauseMethodology?.Trim() ?? string.Empty;
        }

        if (item is InstrumentStudy inst)
        {
            FlyoutTitle = $"Edit {inst.EquipmentId}";
            EditingInstrument = new InstrumentStudy
            {
                Id = inst.Id,
                StudyName = inst.StudyName,
                EquipmentId = inst.EquipmentId,
                InstrumentType = inst.InstrumentType,
                Resolution = inst.Resolution,
                Units = inst.Units,
                MeasurementProcedure = inst.MeasurementProcedure,
                CalibrationCertificate = inst.CalibrationCertificate,
                CalibrationStatus = inst.CalibrationStatus,
                AccreditationBody = inst.AccreditationBody,
                NextCalibrationDate = inst.NextCalibrationDate,
                CreatedAt = inst.CreatedAt
            };
            IsEditingInstrument = true;
            IsEditingCorrectiveAction = false;
        }
        else if (item is CorrectiveActionStudy ca)
        {
            FlyoutTitle = ca.CapaId;
            EditingCorrectiveAction = new CorrectiveActionStudy
            {
                Id = ca.Id,
                StudyName = ca.StudyName,
                CapaId = ca.CapaId,
                ExternalId = ca.ExternalId,
                StudyOriginId = ca.StudyOriginId,
                InstrumentId = ca.InstrumentId,
                ActivationDate = ca.ActivationDate,
                CutOffDate = ca.CutOffDate,
                TriggerEvent = ca.TriggerEvent,
                ActionType = ca.ActionType,
                RootCauseMethodology = ca.RootCauseMethodology,
                ActionTaken = ca.ActionTaken,
                EffectivenessVerification = ca.EffectivenessVerification,
                Description = ca.Description,
                CreatedAt = ca.CreatedAt,
                Metadata = ca.Metadata
            };
            SyncMethodologyEditorState(EditingCorrectiveAction.RootCauseMethodology);
            IsEditingInstrument = false;
            IsEditingCorrectiveAction = true;
        }

        OnPropertyChanged(nameof(EditingInstrument));
        OnPropertyChanged(nameof(EditingCorrectiveAction));
        OnPropertyChanged(nameof(IsNewManualCorrectiveAction));
        IsFlyoutOpen = true;
    }

    private void SaveCurrentItem()
    {
        // 1. Validation & lifecycle completion check
        if (IsEditingInstrument)
        {
            if (string.IsNullOrWhiteSpace(EditingInstrument.EquipmentId) || string.IsNullOrWhiteSpace(EditingInstrument.StudyName))
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_MissingInfo_Title"),
                    LocalizedResourceHelper.GetString("Notif_Equip_InstMissingFields_Msg1"),
                    Views.NotificationType.Warning,
                    LocalizedResourceHelper.GetString("Notif_Equip_InstMissingFields_Msg2"));
                return;
            }

            string normalizedEquipmentId = EditingInstrument.EquipmentId.Trim();
            bool isDuplicateEquipmentId = _allCatalogItems
                .OfType<InstrumentStudy>()
                .Any(i => i.Id != EditingInstrument.Id &&
                          string.Equals(i.EquipmentId?.Trim(), normalizedEquipmentId, StringComparison.OrdinalIgnoreCase));

            if (isDuplicateEquipmentId)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_DuplicateId_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Equip_DuplicateId_Msg1"),
                        normalizedEquipmentId),
                    Views.NotificationType.Destructive,
                    LocalizedResourceHelper.GetString("Notif_Equip_DuplicateId_Msg2"));
                return;
            }

            DateTime? nextCalDate = EditingInstrument.NextCalibrationDate;
            string status = EditingInstrument.CalibrationStatus?.Trim() ?? string.Empty;
            bool isActiveStatus = string.Equals(status, "VIGENTE", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(status, "Valid", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);

            if (nextCalDate.HasValue && nextCalDate.Value.Date < DateTime.Today && isActiveStatus)
            {
                bool? confirmedExpired = ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_ExpiredCal_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Equip_ExpiredCal_Msg1"),
                        nextCalDate.Value,
                        status),
                    Views.NotificationType.Warning,
                    LocalizedResourceHelper.GetString("Notif_Equip_ExpiredCal_Msg2"),
                    showCancelButton: true);

                if (confirmedExpired != true)
                {
                    return;
                }
            }
        }
        else if (IsEditingCorrectiveAction)
        {
            if (IsOtherMethodologySelected && string.IsNullOrWhiteSpace(CustomRootCauseMethodology))
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_MissingInfo_Title"),
                    LocalizedResourceHelper.GetString("Notif_Equip_CustomMethMissing_Msg1"),
                    Views.NotificationType.Warning,
                    LocalizedResourceHelper.GetString("Notif_Equip_CustomMethMissing_Msg2"));
                return;
            }

            EditingCorrectiveAction.RootCauseMethodology = IsOtherMethodologySelected
                ? (CustomRootCauseMethodology?.Trim() ?? string.Empty)
                : (SelectedMethodologyOption ?? string.Empty);

            if (!IsEditingExistingItem && string.IsNullOrWhiteSpace(EditingCorrectiveAction.TriggerEvent))
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_MissingInfo_Title"),
                    LocalizedResourceHelper.GetString("Notif_Equip_TriggerMissing_Msg1"),
                    Views.NotificationType.Warning,
                    LocalizedResourceHelper.GetString("Notif_Equip_TriggerMissing_Msg2"));
                return;
            }

            if (string.IsNullOrWhiteSpace(EditingCorrectiveAction.StudyName))
            {
                EditingCorrectiveAction.StudyName = EditingCorrectiveAction.CapaId;
            }

            // Auto-generate CutOffDate once all three manual fields are filled; clear if incomplete
            if (EditingCorrectiveAction.AreManualFieldsComplete)
            {
                EditingCorrectiveAction.CutOffDate ??= DateTime.Now;
            }
            else
            {
                EditingCorrectiveAction.CutOffDate = null;
            }
        }

        // 2. Persist to SQLite
        IStudy itemToSave = IsEditingInstrument ? EditingInstrument : EditingCorrectiveAction;
        try
        {
            _repository.Save(itemToSave);
        }
        catch (Exception ex)
        {
            ShowNotification(
                LocalizedResourceHelper.GetString("Notif_Equip_Ex_SaveItem_Title"),
                ex.Message,
                Views.NotificationType.Destructive);
            return;
        }

        // 3. Informative success notification
        string successMsgKey = IsEditingInstrument
            ? "Notif_Equip_InstSaved_Msg1"
            : "Notif_Equip_CapaSaved_Msg1";

        ShowNotification(
            LocalizedResourceHelper.GetString("Notif_Equip_ItemSaved_Title"),
            LocalizedResourceHelper.GetString(successMsgKey),
            Views.NotificationType.Informative);

        CloseFlyout();
        LoadCatalogData();
    }

    private void DeleteCurrentItem()
    {
        int idToDelete = IsEditingInstrument ? EditingInstrument.Id : EditingCorrectiveAction.Id;
        string itemIdentifier = IsEditingInstrument ? EditingInstrument.EquipmentId : EditingCorrectiveAction.CapaId;

        if (idToDelete <= 0) return;

        // Confirmation dialog with Destructive NotificationWindow
        bool? confirmed = ShowNotification(
            LocalizedResourceHelper.GetString("Notif_Equip_ConfirmDelete_Title"),
            string.Format(
                LocalizedResourceHelper.GetString("Notif_Equip_ConfirmDelete_Msg1"),
                itemIdentifier),
            Views.NotificationType.Destructive,
            LocalizedResourceHelper.GetString("Notif_Equip_ConfirmDelete_Msg2"),
            showCancelButton: true);

        if (confirmed == true)
        {
            try
            {
                _repository.Delete(idToDelete);
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Equip_Ex_DeleteItem_Title"),
                    ex.Message,
                    Views.NotificationType.Destructive);
                return;
            }

            CloseFlyout();
            LoadCatalogData();
        }
    }

    private bool? ShowNotification(
        string title,
        string message1,
        Views.NotificationType type,
        string? message2 = null,
        bool showCancelButton = false)
    {
        var activeWindow = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                           ?? Application.Current.MainWindow;

        var notifyWin = new Views.NotificationWindow(title, message1, type, message2, null, showCancelButton)
        {
            Owner = activeWindow
        };

        return notifyWin.ShowDialog();
    }

    private void CloseFlyout()
    {
        IsFlyoutOpen = false;
        SelectedItem = null;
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

    private static readonly string[] PresetMethodologies =
    [
        "5 Whys",
        "Ishikawa (Fishbone)",
        "8D Problem Solving",
        "FMEA",
        "Pareto Analysis",
        "Fault Tree Analysis"
    ];

    public IReadOnlyList<string> AvailablePresetMethodologies { get; } = PresetMethodologies;

    public IReadOnlyList<string> AvailableMethodologyOptions =>
        PresetMethodologies
            .Concat(new[] { OtherMethodologyOption })
            .Distinct()
            .ToList();

    private string OtherMethodologyOption =>
        Application.Current?.TryFindResource("Catalog_Methodology_Other") as string ?? "Other";

    private string _selectedMethodologyOption = string.Empty;
    public string SelectedMethodologyOption
    {
        get => _selectedMethodologyOption;
        set
        {
            if (SetProperty(ref _selectedMethodologyOption, value))
            {
                OnPropertyChanged(nameof(IsOtherMethodologySelected));

                if (EditingCorrectiveAction != null)
                {
                    if (IsOtherMethodologySelected)
                    {
                        // Start blank when switching to Other so the user can type their custom methodology
                        _customRootCauseMethodology = string.Empty;
                        OnPropertyChanged(nameof(CustomRootCauseMethodology));
                        EditingCorrectiveAction.RootCauseMethodology = string.Empty;
                    }
                    else
                    {
                        _customRootCauseMethodology = string.Empty;
                        OnPropertyChanged(nameof(CustomRootCauseMethodology));
                        EditingCorrectiveAction.RootCauseMethodology = value ?? string.Empty;
                    }
                }
            }
        }
    }

    public bool IsOtherMethodologySelected =>
        string.Equals(SelectedMethodologyOption, OtherMethodologyOption, StringComparison.OrdinalIgnoreCase);

    private string _customRootCauseMethodology = string.Empty;
    public string CustomRootCauseMethodology
    {
        get => _customRootCauseMethodology;
        set
        {
            if (SetProperty(ref _customRootCauseMethodology, value))
            {
                if (IsOtherMethodologySelected && EditingCorrectiveAction != null)
                {
                    EditingCorrectiveAction.RootCauseMethodology = value ?? string.Empty;
                }
            }
        }
    }

    private static string SanitizeMethodologyValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        const string prefix = "System.Windows.Controls.ComboBoxItem:";
        string trimmed = value.Trim();
        if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return trimmed[prefix.Length..].Trim();

        return trimmed;
    }

    private void SyncMethodologyEditorState(string? currentMethodology)
    {
        var options = AvailableMethodologyOptions;
        string otherOption = SanitizeMethodologyValue(OtherMethodologyOption);
        string cleaned = SanitizeMethodologyValue(currentMethodology);

        if (string.IsNullOrEmpty(cleaned))
        {
            _selectedMethodologyOption = options.FirstOrDefault() ?? string.Empty;
            _customRootCauseMethodology = string.Empty;
            if (EditingCorrectiveAction != null && string.IsNullOrWhiteSpace(EditingCorrectiveAction.RootCauseMethodology))
            {
                EditingCorrectiveAction.RootCauseMethodology = _selectedMethodologyOption;
            }
        }
        else if (PresetMethodologies.Any(m => string.Equals(m, cleaned, StringComparison.OrdinalIgnoreCase)))
        {
            string matchedPreset = PresetMethodologies.First(m =>
                string.Equals(m, cleaned, StringComparison.OrdinalIgnoreCase));
            _selectedMethodologyOption = options.FirstOrDefault(o =>
                string.Equals(o, matchedPreset, StringComparison.OrdinalIgnoreCase)) ?? matchedPreset;
            _customRootCauseMethodology = string.Empty;
        }
        else if (string.Equals(cleaned, otherOption, StringComparison.OrdinalIgnoreCase))
        {
            // Saved value was literally "Other" (or "ComboBoxItem: Other") with no custom text yet
            _selectedMethodologyOption = options.FirstOrDefault(o =>
                string.Equals(o, otherOption, StringComparison.OrdinalIgnoreCase)) ?? otherOption;
            _customRootCauseMethodology = string.Empty;
        }
        else
        {
            _selectedMethodologyOption = options.FirstOrDefault(o =>
                string.Equals(o, otherOption, StringComparison.OrdinalIgnoreCase)) ?? otherOption;
            _customRootCauseMethodology = cleaned;
        }

        OnPropertyChanged(nameof(AvailableMethodologyOptions));
        OnPropertyChanged(nameof(SelectedMethodologyOption));
        OnPropertyChanged(nameof(IsOtherMethodologySelected));
        OnPropertyChanged(nameof(CustomRootCauseMethodology));
    }
}