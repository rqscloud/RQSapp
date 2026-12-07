using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace RQSapp.ViewModels;

public class ReportViewModel : INotifyPropertyChanged
{
    private static readonly HashSet<string> AllowedLogoExtensions = new(StringComparer.OrdinalIgnoreCase)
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

    private readonly IAuditPayloadProvider? _auditProvider;
    private readonly int? _originStudyId;

    public ReportModel ReportModel { get; }

    private BitmapImage? _corporateLogo;
    public BitmapImage? CorporateLogo
    {
        get => _corporateLogo;
        private set => SetProperty(ref _corporateLogo, value);
    }

    private bool _isCorrectiveRecommended;
    public bool IsCorrectiveRecommended
    {
        get => _isCorrectiveRecommended;
        private set => SetProperty(ref _isCorrectiveRecommended, value);
    }

    private bool _isPreventiveRecommended;
    public bool IsPreventiveRecommended
    {
        get => _isPreventiveRecommended;
        private set => SetProperty(ref _isPreventiveRecommended, value);
    }

    public bool HasAuditProvider => _auditProvider != null;

    // Commands
    public ICommand ImportLogoCommand { get; }
    public ICommand ExportReportCommand { get; }
    public ICommand GenerateDefenseCommand { get; }
    public ICommand CreateCorrectiveActionCommand { get; }
    public ICommand CreatePreventiveActionCommand { get; }

    // View Interaction Hooks (Handled by ReportWindow)
    public event Action? RenderRequested;
    public event Action? PrintRequested;
    public event Func<string?>? OpenLogoFileRequested;
    public event Func<string, string?>? SavePlotFileRequested;
    public event Action<AuditDraftPayload>? OpenDefenseWindowRequested;
    public event Action<string, string, NotificationType, string?>? NotificationRequested;
    public event Action<string, string, MessageBoxImage>? AlertRequested;

    public ReportViewModel(
        ReportModel model,
        IAuditPayloadProvider? auditProvider = null,
        int? originStudyId = null)
    {
        ReportModel = model ?? throw new ArgumentNullException(nameof(model));
        _auditProvider = auditProvider;
        _originStudyId = originStudyId;

        EnsureSourceStudyAttached();

        ImportLogoCommand = new RelayCommand(ExecuteImportLogo);
        ExportReportCommand = new RelayCommand(ExecuteExportReport);
        GenerateDefenseCommand = new RelayCommand(ExecuteGenerateDefense);
        CreateCorrectiveActionCommand = new RelayCommand(() => ExecuteCreateAction(CapaActionType.Corrective));
        CreatePreventiveActionCommand = new RelayCommand(() => ExecuteCreateAction(CapaActionType.Preventive));

        EvaluateRecommendedActionState();
    }

    public void InitializeOnLoaded()
    {
        EvaluateRecommendedActionState();
        RenderRequested?.Invoke();
    }

    private void EvaluateRecommendedActionState()
    {
        bool hasFailures = CorrectiveActionGeneratorService.HasRequiredFailures(ReportModel);
        IsCorrectiveRecommended = hasFailures;
        IsPreventiveRecommended = !hasFailures;
    }

    private void EnsureSourceStudyAttached()
    {
        if (ReportModel.SourceStudy != null) return;

        IStudy? studyFromProvider = TryExtractStudyFromProvider(_auditProvider);
        if (studyFromProvider != null)
        {
            ReportModel.AttachSourceStudy(studyFromProvider);
        }
    }

    private static IStudy? TryExtractStudyFromProvider(IAuditPayloadProvider? provider)
    {
        if (provider == null) return null;
        if (provider is IStudy directStudy) return directStudy;

        var type = provider.GetType();
        foreach (string propName in new[] { "CurrentStudy", "Study", "ActiveStudy" })
        {
            var prop = type.GetProperty(propName);
            if (prop != null && typeof(IStudy).IsAssignableFrom(prop.PropertyType))
            {
                if (prop.GetValue(provider) is IStudy extracted)
                    return extracted;
            }
        }

        return null;
    }

    private void ExecuteCreateAction(CapaActionType actionType)
    {
        try
        {
            int? resolvedStudyId = _originStudyId ?? ResolveStudyIdFromContext();
            var result = CorrectiveActionGeneratorService.CreateFromReport(
                ReportModel,
                actionType,
                resolvedStudyId);

            if (result.WasCreated && result.Study != null)
            {
                string titleKey = actionType == CapaActionType.Corrective
                    ? "Notif_Rep_CorrectiveCreated_Title"
                    : "Notif_Rep_PreventiveCreated_Title";

                string msgKey = actionType == CapaActionType.Corrective
                    ? "Notif_Rep_CorrectiveCreated_Msg1"
                    : "Notif_Rep_PreventiveCreated_Msg1";

                NotificationRequested?.Invoke(
                    LocalizedResourceHelper.GetString(titleKey),
                    string.Format(LocalizedResourceHelper.GetString(msgKey), result.Study.CapaId),
                    NotificationType.Informative,
                    result.Study.TriggerEvent);
            }
            else if (result.AlreadyExists && result.Study != null)
            {
                NotificationRequested?.Invoke(
                    LocalizedResourceHelper.GetString("Notif_Rep_ActionExists_Title"),
                    string.Format(LocalizedResourceHelper.GetString("Notif_Rep_ActionExists_Msg1"), result.Study.CapaId),
                    NotificationType.Warning,
                    result.Study.TriggerEvent);
            }
        }
        catch (Exception ex)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_Ex_CreateAction_Title"),
                ex.Message,
                NotificationType.Destructive,
                null);
        }
    }

    private void ExecuteImportLogo()
    {
        string? filePath = OpenLogoFileRequested?.Invoke();
        if (string.IsNullOrWhiteSpace(filePath)) return;

        string extension = Path.GetExtension(filePath);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedLogoExtensions.Contains(extension))
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_UnsupportedImage_Title"),
                LocalizedResourceHelper.GetString("Notif_Rep_UnsupportedImage_Msg1"),
                NotificationType.Destructive,
                null);
            return;
        }

        if (!File.Exists(filePath))
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_LogoNotFound_Title"),
                LocalizedResourceHelper.GetString("Notif_Rep_LogoNotFound_Msg1"),
                NotificationType.Destructive,
                null);
            return;
        }

        try
        {
            var logo = new BitmapImage();
            logo.BeginInit();
            logo.UriSource = new Uri(filePath, UriKind.Absolute);
            logo.CacheOption = BitmapCacheOption.OnLoad;
            logo.EndInit();
            logo.Freeze();

            if (logo.PixelWidth <= 0 || logo.PixelHeight <= 0)
            {
                NotificationRequested?.Invoke(
                    LocalizedResourceHelper.GetString("Notif_Rep_InvalidLogoDim_Title"),
                    LocalizedResourceHelper.GetString("Notif_Rep_InvalidLogoDim_Msg1"),
                    NotificationType.Destructive,
                    null);
                return;
            }

            CorporateLogo = logo;
            RenderRequested?.Invoke();
        }
        catch (Exception ex)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_Ex_ImportLogo_Title"),
                ex.Message,
                NotificationType.Destructive,
                null);
        }
    }

    private void ExecuteExportReport()
    {
        try
        {
            if (!ReportModel.GetRenderableBlocks().Any())
            {
                NotificationRequested?.Invoke(
                    LocalizedResourceHelper.GetString("Notif_Rep_EmptyReport_Title"),
                    LocalizedResourceHelper.GetString("Notif_Rep_EmptyReport_Msg1"),
                    NotificationType.Warning,
                    null);
                return;
            }

            PrintRequested?.Invoke();
        }
        catch (Exception ex)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_Ex_ExportReport_Title"),
                ex.Message,
                NotificationType.Destructive,
                null);
        }
    }

    private void ExecuteGenerateDefense()
    {
        if (_auditProvider == null)
        {
            AlertRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_AuditorMode_Title"),
                LocalizedResourceHelper.GetString("Notif_Rep_AuditorModeNoContext_Msg1"),
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            AuditDraftPayload payload = _auditProvider.BuildAuditDraftPayload();
            OpenDefenseWindowRequested?.Invoke(payload);
        }
        catch (InvalidOperationException ex)
        {
            AlertRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_AnalysisRequired_Title"),
                ex.Message,
                MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_Ex_GenerateDefense_Title"),
                ex.Message,
                NotificationType.Destructive,
                null);
        }
    }

    public void SavePlotToPng(byte[] imageBytes, string defaultFileName)
    {
        if (imageBytes == null || imageBytes.Length == 0)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_EmptyPlotImage_Title"),
                LocalizedResourceHelper.GetString("Notif_Rep_EmptyPlotImage_Msg1"),
                NotificationType.Destructive,
                null);
            return;
        }

        string? targetPath = SavePlotFileRequested?.Invoke(defaultFileName);
        if (string.IsNullOrWhiteSpace(targetPath)) return;

        try
        {
            File.WriteAllBytes(targetPath, imageBytes);
            AlertRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_ExportComplete_Title"),
                LocalizedResourceHelper.GetString("Notif_Rep_PlotExported_Msg1"),
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            NotificationRequested?.Invoke(
                LocalizedResourceHelper.GetString("Notif_Rep_Ex_SavePlotToPng_Title"),
                ex.Message,
                NotificationType.Destructive,
                null);
        }
    }

    private int? ResolveStudyIdFromContext()
    {
        foreach (object? candidate in new object?[] { ReportModel, _auditProvider })
        {
            if (candidate == null) continue;
            var prop = candidate.GetType().GetProperty("StudyId") ?? candidate.GetType().GetProperty("Id");
            if (prop != null && prop.PropertyType == typeof(int))
            {
                int val = (int)(prop.GetValue(candidate) ?? 0);
                if (val > 0) return val;
            }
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

    public void ApplyNormRelationBlock(NormRelationBlock block)
    {
        if (block == null) return;

        // Replace any existing NORM RELATION section so re-including updates cleanly
        ReportModel.Blocks.RemoveAll(b => b is NormRelationBlock);

        int maxOrder = ReportModel.Blocks.Count > 0
            ? ReportModel.Blocks.Max(b => b.Order)
            : 0;

        block.Order = maxOrder + 1;
        ReportModel.Blocks.Add(block);

        RenderRequested?.Invoke();
    }
}