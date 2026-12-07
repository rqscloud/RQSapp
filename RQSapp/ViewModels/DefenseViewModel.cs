using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Cloud;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Resources.Languages;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace RQSapp.ViewModels;

public class DefenseViewModel : INotifyPropertyChanged
{
    private static readonly HashSet<string> AllowedSignatureExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".bmp",
        ".gif",
        ".tif",
        ".tiff",
        ".webp"
    };

    private static readonly JsonSerializerOptions PrettyJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly ICloudApiManager _cloudApiManager;
    private readonly OperationalContextDto? _initialOperationalContext;
    private readonly string? _initialTriggerEvent;
    private readonly List<string> _selectedNormPaths = new();
    private readonly string _auditSessionId = Guid.NewGuid().ToString("N");
    private readonly AsyncRelayCommand _generateDraftCommand;
    private int _draftIteration;

    public IEnumerable<CorrectiveActionStudy>? AvailableCapas { get; }
    public IReadOnlyList<LanguageInfo> SupportedLanguages => LanguageManager.SupportedLanguages;
    public IReadOnlyList<string> SelectedNormPaths => _selectedNormPaths;
    public IReadOnlyList<string> SelectedVaultPaths => _selectedNormPaths
        .Where(p => p.EndsWith(".isovault", StringComparison.OrdinalIgnoreCase))
        .ToList();

    private string _remainingSentencesBadgeText = "300 sentences remaining";
    public string RemainingSentencesBadgeText
    {
        get => _remainingSentencesBadgeText;
        private set => SetProperty(ref _remainingSentencesBadgeText, value);
    }

    private bool _isUsingCourtesySentences;
    public bool IsUsingCourtesySentences
    {
        get => _isUsingCourtesySentences;
        private set => SetProperty(ref _isUsingCourtesySentences, value);
    }

    private string _draftStatusText = "Uploading audit context...";
    public string DraftStatusText
    {
        get => _draftStatusText;
        set => SetProperty(ref _draftStatusText, value);
    }

    public AuditDraftPayload AuditPayload { get; }

    public bool IncludeStatisticalAnalysis => true;
    public bool IncludeSoftwareStatus => true;

    private bool _isGeneratingDraft;
    public bool IsGeneratingDraft
    {
        get => _isGeneratingDraft;
        private set
        {
            if (SetProperty(ref _isGeneratingDraft, value))
                _generateDraftCommand.NotifyCanExecuteChanged();
        }
    }

    private bool _hasGeneratedDraft;
    public bool HasGeneratedDraft
    {
        get => _hasGeneratedDraft;
        private set => SetProperty(ref _hasGeneratedDraft, value);
    }

    private bool _includeMeasurementContext;
    public bool IncludeMeasurementContext
    {
        get => _includeMeasurementContext;
        set
        {
            if (SetProperty(ref _includeMeasurementContext, value))
            {
                AuditPayload.OperationalMeasurementContext = value ? _initialOperationalContext : null;
                PayloadUpdated?.Invoke();
            }
        }
    }

    private bool _includeCorrectiveAction;
    public bool IncludeCorrectiveAction
    {
        get => _includeCorrectiveAction;
        set
        {
            if (SetProperty(ref _includeCorrectiveAction, value))
            {
                SyncCorrectiveActionPayload();
                PayloadUpdated?.Invoke();
            }
        }
    }

    public string MeasurementContextSummary
    {
        get
        {
            var ctx = _initialOperationalContext;
            if (ctx is null) return "Metadata & Instrument Context";

            if (!string.IsNullOrWhiteSpace(ctx.EquipmentId) && !string.IsNullOrWhiteSpace(ctx.InstrumentType))
                return $"{ctx.EquipmentId} — {ctx.InstrumentType}";

            return !string.IsNullOrWhiteSpace(ctx.EquipmentId)
                ? ctx.EquipmentId
                : (!string.IsNullOrWhiteSpace(ctx.InstrumentType) ? ctx.InstrumentType : "Metadata & Instrument Context");
        }
    }

    private CorrectiveActionStudy? _selectedCorrectiveAction;
    public CorrectiveActionStudy? SelectedCorrectiveAction
    {
        get => _selectedCorrectiveAction;
        private set
        {
            if (SetProperty(ref _selectedCorrectiveAction, value))
            {
                OnPropertyChanged(nameof(HasSelectedCorrectiveAction));
                OnPropertyChanged(nameof(SelectedCapaSummary));
            }
        }
    }

    public bool HasSelectedCorrectiveAction => SelectedCorrectiveAction != null;

    public string SelectedCapaSummary
    {
        get
        {
            if (SelectedCorrectiveAction == null) return "No action selected";

            string origin = string.IsNullOrWhiteSpace(SelectedCorrectiveAction.StudyOriginId)
                ? string.Empty
                : $" • {SelectedCorrectiveAction.StudyOriginId}";

            return $"{SelectedCorrectiveAction.CapaId} ({SelectedCorrectiveAction.ActionType}){origin}";
        }
    }

    private LanguageInfo? _selectedLanguage;
    public LanguageInfo? SelectedLanguage
    {
        get => _selectedLanguage;
        set => SetProperty(ref _selectedLanguage, value);
    }

    private string _relevantSentences = "2";
    public string RelevantSentences
    {
        get => _relevantSentences;
        set => SetProperty(ref _relevantSentences, value);
    }

    public IReadOnlyList<string> OutputLanguages { get; } = new[] { "es", "en" };

    private string _outputLanguage = "es";
    public string OutputLanguage
    {
        get => _outputLanguage;
        set => SetProperty(ref _outputLanguage, value);
    }

    private string _approverName = string.Empty;
    public string ApproverName
    {
        get => _approverName;
        set => SetProperty(ref _approverName, value);
    }

    private string? _signatureFilePath;
    public string? SignatureFilePath
    {
        get => _signatureFilePath;
        private set
        {
            if (SetProperty(ref _signatureFilePath, value))
            {
                OnPropertyChanged(nameof(HasSignatureAttached));
                OnPropertyChanged(nameof(SignatureFileName));
            }
        }
    }

    public bool HasSignatureAttached => !string.IsNullOrWhiteSpace(SignatureFilePath);
    public string SignatureFileName => HasSignatureAttached ? Path.GetFileName(SignatureFilePath)! : string.Empty;

    private string _generatedDefenseText = string.Empty;
    public string GeneratedDefenseText
    {
        get => _generatedDefenseText;
        set => SetProperty(ref _generatedDefenseText, value);
    }

    public ICommand SelectCorrectiveActionCommand { get; }
    public ICommand ClearCorrectiveActionCommand { get; }
    public ICommand GenerateDraftCommand => _generateDraftCommand;
    public ICommand IncludeDefenseCommand { get; }

    public event Action? PayloadUpdated;
    public event Action? SelectCorrectiveActionRequested;
    public event Action<string>? DraftGenerated;
    public event Action<int>? DefenseIncluded;
    public event Action? StageAnimationStarted;
    public event Func<Task>? StageAnimationStopRequested;

    public DefenseViewModel(
        ICloudApiManager cloudApiManager,
        AuditDraftPayload? auditPayload = null,
        IEnumerable<CorrectiveActionStudy>? availableCapas = null,
        bool? defaultIncludeCorrectiveAction = null)
    {
        _cloudApiManager = cloudApiManager ?? throw new ArgumentNullException(nameof(cloudApiManager));
        _cloudApiManager.TelemetryUpdated += OnCloudTelemetryUpdated;
        if (_cloudApiManager.LatestTelemetry is not null)
        {
            ApplySentenceTelemetry(_cloudApiManager.LatestTelemetry);
        }
        AuditPayload = auditPayload ?? new AuditDraftPayload();
        AvailableCapas = availableCapas;

        _initialOperationalContext = AuditPayload.OperationalMeasurementContext;
        _initialTriggerEvent = AuditPayload.CorrectiveActions?.TriggerEvent;

        _includeMeasurementContext = _initialOperationalContext is not null &&
            (!string.IsNullOrWhiteSpace(_initialOperationalContext.EquipmentId) ||
             !string.IsNullOrWhiteSpace(_initialOperationalContext.InstrumentType) ||
             !string.IsNullOrWhiteSpace(_initialOperationalContext.MeasuredCharacteristic));

        AuditPayload.OperationalMeasurementContext = _includeMeasurementContext ? _initialOperationalContext : null;

        _includeCorrectiveAction = defaultIncludeCorrectiveAction
            ?? StudyViewModelBase<CapabilityStudy>.HasAnyFailedStudy(AuditPayload);

        SyncCorrectiveActionPayload();

        _selectedLanguage = LanguageManager.CurrentLanguage ?? LanguageManager.SupportedLanguages.FirstOrDefault();
        _outputLanguage = (_selectedLanguage?.Code ?? "es").Trim().ToLowerInvariant();

        SelectCorrectiveActionCommand = new RelayCommand(() => SelectCorrectiveActionRequested?.Invoke());
        ClearCorrectiveActionCommand = new RelayCommand(ExecuteClearCorrectiveAction);
        _generateDraftCommand = new AsyncRelayCommand(ExecuteGenerateDraftAsync, () => !IsGeneratingDraft);
        IncludeDefenseCommand = new RelayCommand(ExecuteIncludeDefense);
    }

    private static Window? GetActiveOwnerWindow()
    {
        return Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
               ?? Application.Current?.MainWindow;
    }

    private static void ShowDestructiveNotification(string title, string message)
    {
        var win = new NotificationWindow(
            title,
            message,
            NotificationType.Destructive,
            actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
        );
        win.Owner = GetActiveOwnerWindow();
        win.ShowDialog();
    }

    private static void ShowWarningNotification(string title, string message)
    {
        var win = new NotificationWindow(
            title,
            message,
            NotificationType.Warning,
            actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
        );
        win.Owner = GetActiveOwnerWindow();
        win.ShowDialog();
    }

    private static void ShowInfoNotification(string title, string message)
    {
        var win = new NotificationWindow(
            title,
            message,
            NotificationType.Informative,
            actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
        );
        win.Owner = GetActiveOwnerWindow();
        win.ShowDialog();
    }

    public void ApplySelectedCorrectiveAction(CorrectiveActionStudy? capa)
    {
        SelectedCorrectiveAction = capa;
        _includeCorrectiveAction = capa != null;
        OnPropertyChanged(nameof(IncludeCorrectiveAction));
        SyncCorrectiveActionPayload();
        PayloadUpdated?.Invoke();
    }

    private void ExecuteClearCorrectiveAction()
    {
        SelectedCorrectiveAction = null;
        _includeCorrectiveAction = false;
        OnPropertyChanged(nameof(IncludeCorrectiveAction));
        SyncCorrectiveActionPayload();
        PayloadUpdated?.Invoke();
    }

    private void SyncCorrectiveActionPayload()
    {
        if (!_includeCorrectiveAction)
        {
            AuditPayload.CorrectiveActions = null;
            return;
        }

        AuditPayload.CorrectiveActions = SelectedCorrectiveAction != null
            ? CorrectiveActionsDto.FromStudy(
                SelectedCorrectiveAction,
                _initialTriggerEvent,
                _initialOperationalContext?.EquipmentId)
            : CorrectiveActionsDto.CreateInactive(_initialTriggerEvent);
    }

    public void SetNormSelection(string filePath, bool isSelected)
    {
        if (isSelected)
        {
            if (!_selectedNormPaths.Contains(filePath))
                _selectedNormPaths.Add(filePath);
        }
        else
        {
            _selectedNormPaths.Remove(filePath);
        }
    }

    public void ClearNormSelections() => _selectedNormPaths.Clear();

    public void AttachSignature(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            SignatureFilePath = null;
            return;
        }

        string extension = Path.GetExtension(filePath);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedSignatureExtensions.Contains(extension))
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_UnsupportedSigFormat_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_UnsupportedSigFormat_Msg1"));
            return;
        }

        if (!File.Exists(filePath))
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_SigNotFound_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_SigNotFound_Msg1"));
            return;
        }

        try
        {
            using var stream = File.OpenRead(filePath);
            if (stream.Length == 0)
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_EmptySigFile_Title"),
                    LocalizedResourceHelper.GetString("Notif_Def_EmptySigFile_Msg1"));
                return;
            }
        }
        catch (Exception ex)
        {
            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_Def_UnreadableSigFile_Title"),
                string.Format(LocalizedResourceHelper.GetString("Notif_Def_UnreadableSigFile_Msg1"), ex.Message));
            return;
        }

        SignatureFilePath = filePath;
    }

    public string GetSerializedPayload() => JsonSerializer.Serialize(AuditPayload, PrettyJsonOptions);

    private async Task ExecuteGenerateDraftAsync()
    {
        var vaults = SelectedVaultPaths;
        if (vaults.Count == 0)
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_ValidationWarning_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_SelectNorm_Msg1"));
            return;
        }

        var missingVaults = vaults.Where(p => !File.Exists(p)).ToList();
        if (missingVaults.Count > 0)
        {
            string missingNames = string.Join(", ", missingVaults.Select(Path.GetFileName));
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_MissingNormFile_Title"),
                string.Format(LocalizedResourceHelper.GetString("Notif_Def_MissingNormFile_Msg1"), missingNames));
            return;
        }

        if (!int.TryParse(RelevantSentences?.Trim(), out int nSentences) || nSentences < 1 || nSentences > 20)
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_InvalidSentences_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_InvalidSentences_Msg1"));
            return;
        }

        var telemetry = _cloudApiManager.LatestTelemetry;
        if (telemetry is not null)
        {
            int standardRemaining = Math.Max(0, telemetry.SentencesLimit - telemetry.SentencesUsed);
            int graceRemaining = Math.Max(0, telemetry.SentencesGraceRemaining);
            if (standardRemaining == 0 && graceRemaining == 0)
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_QuotaExhausted_Title"),
                    LocalizedResourceHelper.GetString("Notif_Def_QuotaExhausted_Msg1"));
                return;
            }
        }

        string outputLanguage = string.IsNullOrWhiteSpace(OutputLanguage) ? "es" : OutputLanguage.Trim().ToLowerInvariant();
        int nextIteration = _draftIteration + 1;

        var input = new AuditorRunInput
        {
            VaultFilePaths = vaults,
            AuditPayload = AuditPayload,
            NSentences = nSentences,
            OutputLanguage = outputLanguage,
            MinSimilarity = 0.50,
            AuditSessionId = _auditSessionId,
            DraftIteration = nextIteration
        };

        IsGeneratingDraft = true;
        DraftStatusText = "Uploading audit context...";
        StageAnimationStarted?.Invoke();

        try
        {
            CloudApiResult<AuditorRunResult> result = await _cloudApiManager.RunAuditAsync(input);

            if (StageAnimationStopRequested != null)
            {
                await StageAnimationStopRequested.Invoke();
            }

            if (!result.IsSuccess || result.Data is null)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_AuditFailed_Title"),
                    string.IsNullOrWhiteSpace(result.UserMessage)
                        ? LocalizedResourceHelper.GetString("Notif_Def_AuditFailed_Msg1")
                        : result.UserMessage);
                return;
            }

            _draftIteration = nextIteration;
            string draftOutput = ExtractDraftOutput(result.Data.RawResponse);
            GeneratedDefenseText = draftOutput;
            HasGeneratedDraft = true;
            DraftGenerated?.Invoke(draftOutput);
        }
        catch (Exception ex)
        {
            if (StageAnimationStopRequested != null)
            {
                await StageAnimationStopRequested.Invoke();
            }

            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_Def_Ex_GenerateDraft_Title"),
                string.Format(LocalizedResourceHelper.GetString("Notif_Def_Ex_GenerateDraft_Msg1"), ex.Message));
        }
        finally
        {
            if (StageAnimationStopRequested != null)
            {
                await StageAnimationStopRequested.Invoke();
            }

            IsGeneratingDraft = false;
        }
    }

    private static string ExtractDraftOutput(JsonElement rawResponse)
    {
        if (rawResponse.ValueKind == JsonValueKind.Undefined || rawResponse.ValueKind == JsonValueKind.Null)
            return "{}";

        if (rawResponse.TryGetProperty("llm_draft", out var draftObj) &&
            draftObj.TryGetProperty("draft_text", out var draftTextEl) &&
            draftTextEl.ValueKind == JsonValueKind.String)
        {
            return draftTextEl.GetString() ?? string.Empty;
        }

        if (rawResponse.TryGetProperty("raw_output", out var rawOutEl) &&
            rawOutEl.ValueKind == JsonValueKind.String)
        {
            return rawOutEl.GetString() ?? string.Empty;
        }

        return JsonSerializer.Serialize(rawResponse, PrettyJsonOptions);
    }

    private void ExecuteIncludeDefense()
    {
        if (_selectedNormPaths.Count == 0)
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_ValidationWarning_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_SelectAnyNorm_Msg1"));
            return;
        }

        if (string.IsNullOrWhiteSpace(GeneratedDefenseText))
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_ValidationWarning_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_NoDefenseContent_Msg1"));
            return;
        }

        if (string.IsNullOrWhiteSpace(ApproverName) && !HasSignatureAttached)
        {
            ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_Def_ValidationWarning_Title"),
                LocalizedResourceHelper.GetString("Notif_Def_MissingApproverOrSig_Msg1"));
            return;
        }

        if (HasSignatureAttached)
        {
            if (!File.Exists(SignatureFilePath))
            {
                ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_AttachedSigMissing_Title"),
                    LocalizedResourceHelper.GetString("Notif_Def_AttachedSigMissing_Msg1"));
                return;
            }

            try
            {
                using var stream = File.OpenRead(SignatureFilePath!);
                if (stream.Length == 0)
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Def_EmptySigFile_Title"),
                        LocalizedResourceHelper.GetString("Notif_Def_AttachedSigEmpty_Msg1"));
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_UnreadableSigFile_Title"),
                    string.Format(LocalizedResourceHelper.GetString("Notif_Def_AttachedSigUnreadable_Msg1"), ex.Message));
                return;
            }
        }

        ShowInfoNotification(
            LocalizedResourceHelper.GetString("Notif_Def_DefenseIncluded_Title"),
            string.Format(LocalizedResourceHelper.GetString("Notif_Def_DefenseIncluded_Msg1"), _selectedNormPaths.Count));

        DefenseIncluded?.Invoke(_selectedNormPaths.Count);
    }

    public RQSapp.Reports.NormRelationBlock BuildNormRelationBlock(int order)
    {
        byte[]? signatureBytes = null;
        if (!string.IsNullOrWhiteSpace(SignatureFilePath))
        {
            try
            {
                if (File.Exists(SignatureFilePath))
                {
                    signatureBytes = File.ReadAllBytes(SignatureFilePath);
                }
                else
                {
                    ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_Def_AttachedSigMissing_Title"),
                        LocalizedResourceHelper.GetString("Notif_Def_ReportSigMissing_Msg1"));
                }
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Def_UnreadableSigFile_Title"),
                    string.Format(LocalizedResourceHelper.GetString("Notif_Def_ReportSigUnreadable_Msg1"), ex.Message));
            }
        }

        return new RQSapp.Reports.NormRelationBlock
        {
            Title = "NORM RELATION",
            Order = order,
            DefenseContent = GeneratedDefenseText.Trim(),
            ApproverName = string.IsNullOrWhiteSpace(ApproverName) ? null : ApproverName.Trim(),
            SignatureImageBytes = signatureBytes,
            SelectedNormNames = _selectedNormPaths
                .Select(p => Path.GetFileNameWithoutExtension(p))
                .ToList()
        };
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

    private void OnCloudTelemetryUpdated(object? sender, CloudTelemetrySnapshot snapshot)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => ApplySentenceTelemetry(snapshot));
            return;
        }

        ApplySentenceTelemetry(snapshot);
    }

    private void ApplySentenceTelemetry(CloudTelemetrySnapshot snapshot)
    {
        int standardRemaining = Math.Max(0, snapshot.SentencesLimit - snapshot.SentencesUsed);
        if (standardRemaining > 0)
        {
            IsUsingCourtesySentences = false;
            RemainingSentencesBadgeText = $"{standardRemaining} of {snapshot.SentencesLimit} sentences remaining";
        }
        else
        {
            IsUsingCourtesySentences = true;
            RemainingSentencesBadgeText = $"Courtesy buffer active • {snapshot.SentencesGraceRemaining} extra sentences remaining";
        }
    }
}