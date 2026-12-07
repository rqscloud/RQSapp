using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Persistence;
using RQSapp.Reports;
using RQSapp.Services;
using RQSapp.Views;
using System;
using System.IO;
using System.Windows;

public abstract partial class StudyViewModelBase<TStudy> : ObservableObject, IAuditPayloadProvider
    where TStudy : class, IStudy, new()
{
    protected readonly ApplicationStateService AppState;
    protected readonly ILicenseService LicenseService;
    protected readonly MetadataTemplateService TemplateService;

    private TStudy _currentStudy = null!;

    public TStudy CurrentStudy
    {
        get => _currentStudy;
        set
        {
            if (SetProperty(ref _currentStudy, value))
            {
                OnPropertyChanged(nameof(CurrentStudy));
                UpdateLocalProperties();
                OnStudyRefreshed();
            }
        }
    }

    #region Flattened Properties for Two-Way Binding
    [ObservableProperty] private string organizationName = string.Empty;
    [ObservableProperty] private string departmentName = string.Empty;
    [ObservableProperty] private string responsible = string.Empty;
    [ObservableProperty] private string project = string.Empty;
    [ObservableProperty] private string characteristic = string.Empty;
    [ObservableProperty] private string units = string.Empty;
    [ObservableProperty] private string instrument1 = string.Empty;
    [ObservableProperty] private string resolution1 = string.Empty;
    [ObservableProperty] private string instrument2 = string.Empty;
    [ObservableProperty] private string resolution2 = string.Empty;
    [ObservableProperty] private string studyNotes = string.Empty;
    [ObservableProperty] private DateTime studyDate = DateTime.Now;
    #endregion

    /// <summary>
    /// Pass an existing study (e.g. when opening a file) or leave null to instantiate a fresh study instance.
    /// </summary>
    protected StudyViewModelBase(
        ApplicationStateService appState,
        ILicenseService licenseService,
        MetadataTemplateService templateService,
        TStudy? existingStudy = null)
    {
        AppState = appState;
        LicenseService = licenseService;
        TemplateService = templateService;

        // Guarantee a UNIQUE instance per ViewModel!
        _currentStudy = existingStudy ?? new TStudy { StudyName = "Untitled Study" };

        if (_currentStudy.Metadata == null)
        {
            _currentStudy.Metadata = new StudyMetadata();
        }

        // Register snapshot for this specific instance
        AppState.CaptureSnapshot(_currentStudy);

        UpdateLocalProperties();
        OnStudyInitialized();
    }

    public abstract void PushToStudy();

    protected virtual void OnStudyInitialized()
    {
        OnStudyRefreshed();
    }

    protected abstract void OnStudyRefreshed();

    protected virtual void UpdateLocalProperties()
    {
        if (CurrentStudy?.Metadata == null) return;



        OrganizationName = CurrentStudy.Metadata.OrganizationName;
        DepartmentName = CurrentStudy.Metadata.DepartmentName;
        Responsible = CurrentStudy.Metadata.Responsible;
        Project = CurrentStudy.Metadata.Project;
        Characteristic = CurrentStudy.Metadata.Characteristic;
        Units = CurrentStudy.Metadata.Units;
        Instrument1 = CurrentStudy.Metadata.Instrument1;
        Resolution1 = CurrentStudy.Metadata.Resolution1;
        StudyNotes = CurrentStudy.Metadata.StudyNotes;
        StudyDate = CurrentStudy.Metadata.StudyDate;

        if (string.IsNullOrWhiteSpace(CurrentStudy.StudyName) && !string.IsNullOrWhiteSpace(CurrentStudy.Metadata.StudyName))
        {
            CurrentStudy.StudyName = CurrentStudy.Metadata.StudyName;
        }

        // Restore lock state when loading a study
        IsInstrumentLocked = CurrentStudy.Metadata.IsInstrumentLocked;

        if (SelectedInstrument == null && !string.IsNullOrWhiteSpace(Instrument1))
        {
            string equipmentIdPrefix = Instrument1.Split(" - ", 2)[0].Trim();
            var repo = new RQSapp.Persistence.StudyRepository();
            SelectedInstrument = repo.LoadByType<InstrumentStudy>("Instrument")
                .FirstOrDefault(i => i.EquipmentId.Equals(equipmentIdPrefix, StringComparison.OrdinalIgnoreCase));
        }
        else if (string.IsNullOrWhiteSpace(Instrument1))
        {
            SelectedInstrument = null;
        }
    }

    protected virtual void SyncLocalToMetadata()
    {
        if (CurrentStudy?.Metadata == null) return;

        CurrentStudy.Metadata.OrganizationName = OrganizationName;
        CurrentStudy.Metadata.DepartmentName = DepartmentName;
        CurrentStudy.Metadata.Responsible = Responsible;
        CurrentStudy.Metadata.Project = Project;
        CurrentStudy.Metadata.Characteristic = Characteristic;
        CurrentStudy.Metadata.Units = Units;
        CurrentStudy.Metadata.Instrument1 = Instrument1;
        CurrentStudy.Metadata.Resolution1 = Resolution1;
        CurrentStudy.Metadata.StudyNotes = StudyNotes;
        CurrentStudy.Metadata.StudyDate = StudyDate;

        CurrentStudy.Metadata.StudyName = CurrentStudy.StudyName;

        // Save lock state into metadata
        CurrentStudy.Metadata.IsInstrumentLocked = IsInstrumentLocked;
    }

    #region Generalized Template Logic Commands

    [RelayCommand]
    private void SaveGeneralTemplate(string templateName)
    {
        SyncLocalToMetadata();

        SaveFileDialog saveFileDialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RQSapp", "Templates", "GeneralDetails"),
            FileName = templateName
        };

        if (saveFileDialog.ShowDialog() == true)
        {
            string chosenName = Path.GetFileNameWithoutExtension(saveFileDialog.FileName);

            var template = new StudyMetadata
            {
                OrganizationName = CurrentStudy.Metadata.OrganizationName,
                DepartmentName = CurrentStudy.Metadata.DepartmentName,
                Responsible = CurrentStudy.Metadata.Responsible,
                Project = CurrentStudy.Metadata.Project
            };

            TemplateService.SaveTemplate("GeneralDetails", chosenName, template);
            ShowSuccessNotification(chosenName);
        }
    }

    [RelayCommand]
    private void SaveTechnicalTemplate(string templateName)
    {
        SyncLocalToMetadata();

        SaveFileDialog saveFileDialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RQSapp", "Templates", "TechnicalParameters"),
            FileName = templateName
        };

        if (saveFileDialog.ShowDialog() == true)
        {
            string chosenName = Path.GetFileNameWithoutExtension(saveFileDialog.FileName);

            var template = new StudyMetadata
            {
                Characteristic = CurrentStudy.Metadata.Characteristic,
                Units = CurrentStudy.Metadata.Units,
                Instrument1 = CurrentStudy.Metadata.Instrument1,
                Resolution1 = CurrentStudy.Metadata.Resolution1,
                MsaVersion = CurrentStudy.Metadata.MsaVersion
            };

            TemplateService.SaveTemplate("TechnicalParameters", chosenName, template);
            ShowSuccessNotification(chosenName);
        }
    }

    [RelayCommand]
    private void LoadGeneralTemplate()
    {
        OpenFileDialog openFileDialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RQSapp", "Templates", "GeneralDetails")
        };

        if (openFileDialog.ShowDialog() == true)
        {
            string chosenName = Path.GetFileNameWithoutExtension(openFileDialog.FileName);
            var template = TemplateService.LoadTemplate("GeneralDetails", chosenName);

            if (template != null)
            {
                CurrentStudy.Metadata.OrganizationName = template.OrganizationName;
                CurrentStudy.Metadata.DepartmentName = template.DepartmentName;
                CurrentStudy.Metadata.Responsible = template.Responsible;
                CurrentStudy.Metadata.Project = template.Project;

                UpdateLocalProperties();
                OnPropertyChanged(nameof(CurrentStudy));
            }
        }
    }

    [RelayCommand]
    private void LoadTechnicalTemplate()
    {
        OpenFileDialog openFileDialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RQSapp", "Templates", "TechnicalParameters")
        };

        if (openFileDialog.ShowDialog() == true)
        {
            string chosenName = Path.GetFileNameWithoutExtension(openFileDialog.FileName);
            var template = TemplateService.LoadTemplate("TechnicalParameters", chosenName);

            if (template != null)
            {
                CurrentStudy.Metadata.Characteristic = template.Characteristic;
                CurrentStudy.Metadata.Units = template.Units;
                CurrentStudy.Metadata.Instrument1 = template.Instrument1;
                CurrentStudy.Metadata.Resolution1 = template.Resolution1;
                CurrentStudy.Metadata.MsaVersion = template.MsaVersion;

                UpdateLocalProperties();
                OnPropertyChanged(nameof(CurrentStudy));
            }
        }
    }

    private void ShowSuccessNotification(string templateName)
    {
        var win = new NotificationWindow("Template Saved", $"Template '{templateName}' saved successfully!", NotificationType.Informative);
        if (Application.Current.MainWindow != null)
        {
            win.Owner = Application.Current.MainWindow;
        }
        win.ShowDialog();
    }

    #endregion

    #region Instrument Selection & Field Locking

    [ObservableProperty]
    private bool _isInstrumentLocked;
    [ObservableProperty]
    private InstrumentStudy? _selectedInstrument;

    [RelayCommand]
    private void SelectInstrument()
    {
        var activeWindow = System.Windows.Application.Current.Windows
            .OfType<System.Windows.Window>()
            .FirstOrDefault(w => w.IsActive)
            ?? System.Windows.Application.Current.MainWindow;

        var selectionWindow = new InstrumentSelectionWindow
        {
            Owner = activeWindow
        };

        if (selectionWindow.ShowDialog() == true && selectionWindow.SelectedInstrument is InstrumentStudy selected)
        {
            // 0. Keep full instrument reference for Auditor Mode context
            SelectedInstrument = selected;

            // 1. Fill metadata fields
            CurrentStudy.Metadata.Instrument1 = $"{selected.EquipmentId} - {selected.StudyName}";
            CurrentStudy.Metadata.Resolution1 = selected.Resolution.ToString();
            CurrentStudy.Metadata.Units = selected.Units;

            // 2. Sync flattened properties
            Instrument1 = CurrentStudy.Metadata.Instrument1;
            Resolution1 = CurrentStudy.Metadata.Resolution1;
            Units = CurrentStudy.Metadata.Units;

            // 3. Save lock status to metadata & local property
            CurrentStudy.Metadata.IsInstrumentLocked = true;
            IsInstrumentLocked = true;

            // 4. Notify UI
            OnPropertyChanged(nameof(CurrentStudy));
        }
    }

    [RelayCommand]
    private void ClearInstrument()
    {
        // 0. Clear full instrument reference
        SelectedInstrument = null;

        // 1. Wipe metadata values
        CurrentStudy.Metadata.Instrument1 = string.Empty;
        CurrentStudy.Metadata.Resolution1 = string.Empty;
        CurrentStudy.Metadata.Units = string.Empty;

        // 2. Clear flattened local properties
        Instrument1 = string.Empty;
        Resolution1 = string.Empty;
        Units = string.Empty;

        // 3. Reset lock status on metadata & local property
        CurrentStudy.Metadata.IsInstrumentLocked = false;
        IsInstrumentLocked = false;

        // 4. Notify UI
        OnPropertyChanged(nameof(CurrentStudy));
    }

    #endregion

    #region Auditor Mode Payload Generation

    // Overridden by statistical ViewModels (Capability, RQS, Trend, Suite).
    // Kept virtual (not abstract) so non-statistical ViewModels (Instrument, CAPA) still compile cleanly.
    protected virtual StatisticalAnalysisDto BuildStatisticalAnalysisPayload()
    {
        throw new NotSupportedException($"Study type '{CurrentStudy?.StudyType}' does not generate statistical audit payloads.");
    }

    private static string? NullIfBlank(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Overridden by child ViewModels that define USL/LSL or tolerance limits
    protected virtual string BuildSpecificationLimitsText() => "N/A";

    // Overridden by child ViewModels that produce failure recommendations
    protected virtual string? GetDefaultTriggerEvent() => null;

    // Public interface method called by your Report Window when opening DefenseWindow
    public AuditDraftPayload BuildAuditDraftPayload()
    {
        SyncLocalToMetadata();
        PushToStudy();

        var stats = BuildStatisticalAnalysisPayload();

        return new AuditDraftPayload
        {
            StatisticalAnalysis = stats,
            OperationalMeasurementContext = BuildOperationalContextPayload(),
            CorrectiveActions = BuildDefaultCorrectiveActionPayload(stats),
            SoftwareStatus = BuildSoftwareStatusPayload()
        };
    }

    protected virtual OperationalContextDto BuildOperationalContextPayload()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var inst = SelectedInstrument;

        string calStatus = "NO_APLICA";
        if (inst != null)
        {
            if (inst.CalibrationStatus.Equals("NO_APLICA", StringComparison.OrdinalIgnoreCase))
            {
                calStatus = "NO_APLICA";
            }
            else
            {
                bool isExpiredByDate = inst.NextCalibrationDate.HasValue && inst.NextCalibrationDate.Value.Date < DateTime.Today;
                bool isMarkedValid = inst.CalibrationStatus.Equals("VIGENTE", StringComparison.OrdinalIgnoreCase)
                                || inst.CalibrationStatus.Equals("Valid", StringComparison.OrdinalIgnoreCase)
                                || inst.CalibrationStatus.Equals("Calibrated", StringComparison.OrdinalIgnoreCase);

                calStatus = (!isExpiredByDate && isMarkedValid) ? "VIGENTE" : "VENCIDO";
            }
        }

        string? formattedResolution = inst != null
            ? NullIfBlank($"{inst.Resolution.ToString("0.####", inv)} {inst.Units}")
            : NullIfBlank($"{Resolution1} {Units}");

        string? instrumentType = inst != null
            ? NullIfBlank(!string.IsNullOrWhiteSpace(inst.InstrumentType) ? inst.InstrumentType : inst.StudyName)
            : NullIfBlank(Instrument1);

        return new OperationalContextDto
        {
            CalibrationStatus = calStatus,
            ProcessEvaluated = NullIfBlank(string.IsNullOrWhiteSpace(Project) ? DepartmentName : Project),
            MeasuredCharacteristic = NullIfBlank(Characteristic),
            MeasurementMethod = NullIfBlank(inst?.MeasurementProcedure),
            SpecificationLimits = NullIfBlank(BuildSpecificationLimitsText()),
            Resolution = formattedResolution,
            InstrumentType = instrumentType,
            EquipmentId = NullIfBlank(inst?.EquipmentId),
            CalibrationCertificate = NullIfBlank(inst?.CalibrationCertificate),
            AccreditationBody = NullIfBlank(inst?.AccreditationBody)
        };
    }

    protected virtual CorrectiveActionsDto BuildDefaultCorrectiveActionPayload(StatisticalAnalysisDto stats)
    {
        return new CorrectiveActionsDto
        {
            State = "NO_ACTIVADO",
            ActionType = "CORRECTIVE",
            TriggerEvent = NullIfBlank(GetDefaultTriggerEvent())
        };
    }

    public static bool HasAnyFailedStudy(AuditDraftPayload? payload)
    {
        var stats = payload?.StatisticalAnalysis;
        if (stats is null) return false;

        if (string.Equals(stats.Status, "FALLADO", StringComparison.OrdinalIgnoreCase))
            return true;

        var studies = stats.Studies;
        if (studies is null) return false;

        return string.Equals(studies.Capability?.Status, "FALLADO", StringComparison.OrdinalIgnoreCase)
            || string.Equals(studies.Rqs?.Status, "FALLADO", StringComparison.OrdinalIgnoreCase)
            || string.Equals(studies.Trend?.Status, "FALLADO", StringComparison.OrdinalIgnoreCase);
    }

    protected virtual SoftwareStatusDto BuildSoftwareStatusPayload()
    {
        bool isReleased = LicenseService != null && LicenseService.IsLicensed && !LicenseService.IsTrial;

        string rawMachineId = LicenseService?.CurrentMachineId ?? string.Empty;
        string machineHash = string.IsNullOrWhiteSpace(rawMachineId)
            ? string.Empty
            : (rawMachineId.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? rawMachineId : $"sha256:{rawMachineId}");

        string version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

        return new SoftwareStatusDto
        {
            ReleaseState = isReleased ? "RELEASED" : "TESTER",
            SoftwareVersion = $"v{version}",
            LicenseId = isReleased && !string.IsNullOrWhiteSpace(LicenseService?.CurrentLicenseNumber)
                ? LicenseService.CurrentLicenseNumber
                : null,
            MachineHash = machineHash,
            ExecutionId = $"EXEC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}"
        };
    }

    #endregion
}