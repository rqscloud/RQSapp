using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;
using RQSapp.Core;
using RQSapp.Core.Engines;
using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Security.Policy;
using System.Windows;
using System.Windows.Input;

namespace RQSapp.ViewModels
{
    public partial class TrendMonitoringViewModel : StudyViewModelBase<TrendStudy>
    {
        private bool _isRefreshingData = false;

        public TrendMonitoringViewModel(
            ApplicationStateService appState,
            ILicenseService licenseService,
            MetadataTemplateService templateService)
            : base(appState, licenseService, templateService)
        {
        }

        private Window? GetActiveOwnerWindow()
        {
            return Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                   ?? Application.Current.MainWindow;
        }

        private void ShowDestructiveNotification(
            string title,
            string message1,
            string? message2 = null,
            string? message3 = null)
        {
            var win = new NotificationWindow(
                title: title,
                message1: message1,
                type: NotificationType.Destructive,
                message2: message2,
                message3: message3,
                actionButtonText: LocalizedResourceHelper.GetString("Notif_Btn_Close")
            );
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
        }

        private bool ShowWarningConfirmation(
            string title,
            string message1,
            string? message2 = null,
            string? message3 = null)
        {
            var win = new NotificationWindow(
                title: title,
                message1: message1,
                type: NotificationType.Warning,
                message2: message2,
                message3: message3,
                showCancelButton: true
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        protected override void OnStudyInitialized()
        {
            OnStudyRefreshed();
        }

        protected override void OnStudyRefreshed()
        {
            RefreshFromStudy();
        }

        public override void PushToStudy()
        {
            if (CurrentStudy == null) return;

            // Sync Process Records
            if (ProcessRecords != null)
            {
                CurrentStudy.ProcessRecords = new ObservableCollection<ProcessRecord>(ProcessRecords);
            }

            // Sync RQS Records
            if (RQSRecords != null)
            {
                CurrentStudy.RQSRecords = new ObservableCollection<RQSRecord>(RQSRecords);
            }

            // Process Specification Limits
            CurrentStudy.USL = USL;
            CurrentStudy.LSL = LSL;
            CurrentStudy.Target = Target;

            // General Parameters
            CurrentStudy.PredictionHorizon = PredictionHorizon;
            CurrentStudy.HalfLife = HalfLife;
            CurrentStudy.ConfidenceMultiplier = ConfidenceMultiplier;

            // Capability Configuration Parameters
            CurrentStudy.CapabilityHighVarianceThreshold = CapabilityHighVarianceThreshold;
            CurrentStudy.CapabilityHighSlopeThreshold = CapabilityHighSlopeThreshold;
            CurrentStudy.CapabilityMinimumEffectiveSampleSize = CapabilityMinimumEffectiveSampleSize;
            CurrentStudy.CapabilityMinimumThreshold = CapabilityThreshold;
            CurrentStudy.CapabilityTargetThreshold = CapabilityTolerance;

            // RQS Configuration Parameters
            CurrentStudy.RQSHighVarianceThreshold = RqsHighVarianceThreshold;
            CurrentStudy.RQSHighSlopeThreshold = RqsHighSlopeThreshold;
            CurrentStudy.RQSMinimumEffectiveSampleSize = RqsMinimumEffectiveSampleSize;
            CurrentStudy.RQSMinimumThreshold = RqsThreshold;
            CurrentStudy.RQSTargetThreshold = RqsTolerance;
        }

        public void RefreshFromStudy()
        {
            if (CurrentStudy == null) return;

            if (!LicenseService.IsFeatureEnabled(LicenseFeature.TrendAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_Trend_FeatureLocked_Msg1")
                );
                return;
            }

            CapabilityRecommendationsVM.Clear();
            RqsRecommendationsVM.Clear();
            ClearTrendResults();

            _isRefreshingData = true;

            try
            {
                ProcessRecords.Clear();
                foreach (var record in CurrentStudy.ProcessRecords) ProcessRecords.Add(record);

                RQSRecords.Clear();
                foreach (var record in CurrentStudy.RQSRecords) RQSRecords.Add(record);

                CapabilityDatasetSize = ProcessRecords.Count;
                RqsDatasetSize = RQSRecords.Count;

                // Process Specification Limits
                USL = CurrentStudy.USL;
                LSL = CurrentStudy.LSL;
                Target = CurrentStudy.Target;

                // General Parameters
                PredictionHorizon = CurrentStudy.PredictionHorizon;
                HalfLife = CurrentStudy.HalfLife;
                ConfidenceMultiplier = CurrentStudy.ConfidenceMultiplier;

                // Capability Configuration Parameters
                CapabilityHighVarianceThreshold = CurrentStudy.CapabilityHighVarianceThreshold;
                CapabilityHighSlopeThreshold = CurrentStudy.CapabilityHighSlopeThreshold;
                CapabilityMinimumEffectiveSampleSize = CurrentStudy.CapabilityMinimumEffectiveSampleSize;
                CapabilityThreshold = CurrentStudy.CapabilityMinimumThreshold;
                CapabilityTolerance = CurrentStudy.CapabilityTargetThreshold;

                // RQS Configuration Parameters
                RqsHighVarianceThreshold = CurrentStudy.RQSHighVarianceThreshold;
                RqsHighSlopeThreshold = CurrentStudy.RQSHighSlopeThreshold;
                RqsMinimumEffectiveSampleSize = CurrentStudy.RQSMinimumEffectiveSampleSize;
                RqsThreshold = CurrentStudy.RQSMinimumThreshold;
                RqsTolerance = CurrentStudy.RQSTargetThreshold;

                // Only re-run automatically on refresh if a previous result exists and at least one track has >= 2 records
                bool hasSavedResult = CurrentStudy.ProcessTrendResult != null || CurrentStudy.RQSTrendResult != null;
                if (hasSavedResult && (ProcessRecords.Count >= 2 || RQSRecords.Count >= 2))
                {
                    RunTrendAnalysis();
                }

                CurrentStudy.IsDirty = false;

                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,
                    new Action(() =>
                    {
                        AppState.CaptureSnapshot();
                    }));
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_Ex_RefreshFromStudy_Title"),
                    ex.Message
                );
            }
            finally
            {
                _isRefreshingData = false;
            }
        }

        public ObservableCollection<ProcessRecord> ProcessRecords { get; } = new();

        public ObservableCollection<RQSRecord> RQSRecords { get; } = new();

        private bool _isPpNormal = true;
        public bool IsPpNormal
        {
            get => _isPpNormal;
            set
            {
                _isPpNormal = value;
                OnPropertyChanged(nameof(IsPpNormal));
            }
        }

        private bool _isPpkNormal = true;
        public bool IsPpkNormal
        {
            get => _isPpkNormal;
            set
            {
                _isPpkNormal = value;
                OnPropertyChanged(nameof(IsPpkNormal));
            }
        }

        private bool _showLimitsAndFill = true;
        public bool ShowLimitsAndFill
        {
            get => _showLimitsAndFill;
            set
            {
                _showLimitsAndFill = value;
                OnPropertyChanged(nameof(ShowLimitsAndFill));
            }
        }

        private bool _showRecords = true;
        public bool ShowRecords
        {
            get => _showRecords;
            set
            {
                _showRecords = value;
                OnPropertyChanged(nameof(ShowRecords));
            }
        }

        private bool _showRegression = true;
        public bool ShowRegression
        {
            get => _showRegression;
            set
            {
                _showRegression = value;
                OnPropertyChanged(nameof(ShowRegression));
            }
        }

        private bool _showPrediction = true;
        public bool ShowPrediction
        {
            get => _showPrediction;
            set
            {
                _showPrediction = value;
                OnPropertyChanged(nameof(ShowPrediction));
            }
        }

        // Specification Limits
        [ObservableProperty]
        private double? uSL;

        [ObservableProperty]
        private double? lSL;

        [ObservableProperty]
        private double? target;

        [ObservableProperty]
        private int capabilityDatasetSize;

        [ObservableProperty]
        private int rqsDatasetSize;

        [ObservableProperty]
        private bool capabilityImportMode;

        [ObservableProperty]
        private bool rqsImportMode;

        [ObservableProperty]
        private bool hasTrendResults;

        [ObservableProperty]
        private int predictionHorizon = 30;

        [ObservableProperty]
        private double halfLife = 15.0;

        [ObservableProperty]
        private double confidenceMultiplier = 2.0;

        // Capability Configuration Properties (Aligned with TrendStudy defaults)
        [ObservableProperty]
        private double capabilityHighVarianceThreshold = 0.015;

        [ObservableProperty]
        private double capabilityHighSlopeThreshold = 0.002;

        [ObservableProperty]
        private int capabilityMinimumEffectiveSampleSize = 10;

        [ObservableProperty]
        private double capabilityThreshold = 1.33;

        [ObservableProperty]
        private double capabilityTolerance = 1.67;

        // RQS Configuration Properties (Aligned with TrendStudy defaults)
        [ObservableProperty]
        private double rqsHighVarianceThreshold = 0.015;

        [ObservableProperty]
        private double rqsHighSlopeThreshold = 0.002;

        [ObservableProperty]
        private int rqsMinimumEffectiveSampleSize = 10;

        [ObservableProperty]
        private double rqsThreshold = 0.70;

        [ObservableProperty]
        private double rqsTolerance = 0.90;

        [ObservableProperty]
        private ProcessTrendResult? processTrendResult;

        [ObservableProperty]
        private TrendResult? rqsTrend;

        [ObservableProperty]
        private bool showControlLimits = true;

        [ObservableProperty]
        private bool showProcessMean = true;

        [ObservableProperty]
        private bool showSpecLimits = true;

        [ObservableProperty]
        private bool showTarget = true;

        public ObservableCollection<Recommendation> CapabilityRecommendationsVM { get; set; } = new();
        public ObservableCollection<Recommendation> RqsRecommendationsVM { get; set; } = new();

        private string _errorMessage = string.Empty;
        public string ErrorMessage
        {
            get => _errorMessage;
            set
            {
                _errorMessage = value;
                OnPropertyChanged(nameof(ErrorMessage));
            }
        }

        [RelayCommand]
        private void RunTrendAnalysis()
        {
            // 1. License Check
            if (!LicenseService.IsFeatureEnabled(LicenseFeature.TrendAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_Trend_FeatureLocked_Msg1")
                );
                return;
            }

            ErrorMessage = string.Empty;

            // 2. General Model Parameters Validation
            if (PredictionHorizon < 1 || PredictionHorizon > 31)
            {
                ClearTrendResults();
                ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidHorizon_Msg1");
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidHorizon_Title"),
                    ErrorMessage
                );
                return;
            }

            if (double.IsNaN(HalfLife) || double.IsInfinity(HalfLife) || HalfLife <= 0.0)
            {
                ClearTrendResults();
                ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidHalfLife_Msg1");
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidParam_Title"),
                    ErrorMessage
                );
                return;
            }

            if (double.IsNaN(ConfidenceMultiplier) || double.IsInfinity(ConfidenceMultiplier) ||
                ConfidenceMultiplier < 1.0 || ConfidenceMultiplier > 4.0)
            {
                ClearTrendResults();
                ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidConfidenceMult_Msg1");
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidParam_Title"),
                    ErrorMessage
                );
                return;
            }

            // 3. Determine Active Tracks (Either Capability, RQS, or Both can run independently)
            bool hasCapabilityTrack = ProcessRecords != null && ProcessRecords.Count >= 2;
            bool hasRqsTrack = RQSRecords != null && RQSRecords.Count >= 2;

            // Block if neither track has at least 2 records
            if (!hasCapabilityTrack && !hasRqsTrack)
            {
                ClearTrendResults();
                ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InsufficientData_Msg1");
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InsufficientData_Title"),
                    ErrorMessage
                );
                return;
            }

            // Block if a track has exactly 1 incomplete record (cannot form a trend line)
            if ((ProcessRecords != null && ProcessRecords.Count == 1) ||
                (RQSRecords != null && RQSRecords.Count == 1))
            {
                var singleDetails = new List<string>();
                if (ProcessRecords?.Count == 1)
                    singleDetails.Add(LocalizedResourceHelper.GetString("Notif_Trend_IncompleteDataset_CapDetail"));
                if (RQSRecords?.Count == 1)
                    singleDetails.Add(LocalizedResourceHelper.GetString("Notif_Trend_IncompleteDataset_RqsDetail"));

                ClearTrendResults();
                ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_IncompleteDataset_Msg1");
                ShowDestructiveNotification(
                    title: LocalizedResourceHelper.GetString("Notif_Trend_IncompleteDataset_Title"),
                    message1: ErrorMessage,
                    message2: singleDetails.ElementAtOrDefault(0),
                    message3: singleDetails.ElementAtOrDefault(1)
                );
                return;
            }

            // 4. Conditional Validation for Process Capability Track (only when ProcessRecords.Count >= 2)
            if (hasCapabilityTrack)
            {
                // 4a. Capability Thresholds & Constraints
                if (CapabilityMinimumEffectiveSampleSize <= 3 ||
                    CapabilityThreshold <= 0 || CapabilityThreshold >= CapabilityTolerance ||
                    CapabilityHighVarianceThreshold <= 0 || CapabilityHighSlopeThreshold <= 0)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidCapConfig_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_InvalidCapConfig_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 4b. Specification Limits Required for Pp/Ppk Forecasting
                if (!USL.HasValue && !LSL.HasValue)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_MissingSpecLimits_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_MissingSpecLimits_Title"),
                        ErrorMessage
                    );
                    return;
                }

                if (USL.HasValue && LSL.HasValue && USL.Value <= LSL.Value)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_WrongSpecLimits_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_WrongSpecLimits_Title"),
                        ErrorMessage
                    );
                    return;
                }

                if (Target.HasValue && ((USL.HasValue && Target.Value > USL.Value) || (LSL.HasValue && Target.Value < LSL.Value)))
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidTarget_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_InvalidTarget_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 4c. Record Values Integrity (Finite numbers, StDev > 0, SampleSize >= 1)
                if (ProcessRecords!.Any(r =>
                    double.IsNaN(r.Mean) || double.IsInfinity(r.Mean) ||
                    double.IsNaN(r.StDev) || double.IsInfinity(r.StDev) ||
                    r.StDev <= 0.0 || r.SampleSize < 1))
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidProcessValues_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_InvalidProcessValues_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 4d. All-Zero / Unedited Default Records
                if (ProcessRecords!.All(r => r.Mean == 0.0))
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_CapAllZeros_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_CapAllZeros_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 4e. Duplicate / Zero Time Span
                if (ProcessRecords!.Select(r => r.Date).Distinct().Count() < 2)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_CapZeroTimeSpan_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_ZeroTimeSpan_Title"),
                        ErrorMessage
                    );
                    return;
                }
            }

            // 5. Conditional Validation for RQS Track (only when RQSRecords.Count >= 2)
            if (hasRqsTrack)
            {
                // 5a. RQS Thresholds & Constraints
                if (RqsMinimumEffectiveSampleSize <= 3 ||
                    RqsThreshold <= 0 || RqsThreshold >= RqsTolerance || RqsTolerance > 1.0 ||
                    RqsHighVarianceThreshold <= 0 || RqsHighSlopeThreshold <= 0)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsConfig_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsConfig_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 5b. All-Zero / Unedited Default Records
                if (RQSRecords!.All(r => r.RQS == 0.0))
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_RqsAllZeros_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_RqsAllZeros_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 5c. Record Values Integrity: RQS in (0, 1]
                if (RQSRecords!.Any(r =>
                    double.IsNaN(r.RQS) || double.IsInfinity(r.RQS) ||
                    r.RQS <= 0.0 || r.RQS > 1.0))
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsValues_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsValues_Title"),
                        ErrorMessage
                    );
                    return;
                }

                // 5d. Duplicate / Zero Time Span
                if (RQSRecords!.Select(r => r.Date).Distinct().Count() < 2)
                {
                    ClearTrendResults();
                    ErrorMessage = LocalizedResourceHelper.GetString("Notif_Trend_RqsZeroTimeSpan_Msg1");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_ZeroTimeSpan_Title"),
                        ErrorMessage
                    );
                    return;
                }
            }

            // 6. Low Record Count / Effective Sample Size Warning (Skip interactive prompt during silent refresh)
            if (!_isRefreshingData)
            {
                var lowCountWarnings = new List<string>();

                if (hasCapabilityTrack && ProcessRecords!.Count < Math.Max(5, CapabilityMinimumEffectiveSampleSize))
                {
                    lowCountWarnings.Add(string.Format(
                        LocalizedResourceHelper.GetString("Notif_Trend_LowDataWarning_CapDetail"),
                        ProcessRecords.Count,
                        Math.Max(5, CapabilityMinimumEffectiveSampleSize)
                    ));
                }

                if (hasRqsTrack && RQSRecords!.Count < Math.Max(5, RqsMinimumEffectiveSampleSize))
                {
                    lowCountWarnings.Add(string.Format(
                        LocalizedResourceHelper.GetString("Notif_Trend_LowDataWarning_RqsDetail"),
                        RQSRecords.Count,
                        Math.Max(5, RqsMinimumEffectiveSampleSize)
                    ));
                }

                if (lowCountWarnings.Count > 0)
                {
                    bool userConfirmed = ShowWarningConfirmation(
                        title: LocalizedResourceHelper.GetString("Notif_Trend_LowDataWarning_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_Trend_LowDataWarning_Msg1"),
                        message2: lowCountWarnings.ElementAtOrDefault(0),
                        message3: lowCountWarnings.ElementAtOrDefault(1)
                    );

                    if (!userConfirmed)
                    {
                        return;
                    }
                }
            }

            try
            {
                TrendEngine engine = new();

                if (hasCapabilityTrack)
                {
                    DateTime processBaseDate = ProcessRecords!.Max(x => x.Date);
                    DateTime processPredictionDate = processBaseDate.AddDays(PredictionHorizon);

                    ProcessTrendResult = engine.AnalyzeProcessPerformance(
                        ProcessRecords,
                        processPredictionDate,
                        USL,
                        LSL,
                        Target,
                        HalfLife,
                        ConfidenceMultiplier);
                }
                else
                {
                    ProcessTrendResult = null;
                }

                if (hasRqsTrack)
                {
                    DateTime rqsBaseDate = RQSRecords!.Max(x => x.Date);
                    DateTime rqsPredictionDate = rqsBaseDate.AddDays(PredictionHorizon);

                    RqsTrend = engine.AnalyzeRQS(
                        RQSRecords,
                        rqsPredictionDate,
                        CurrentStudy,
                        HalfLife,
                        ConfidenceMultiplier);
                }
                else
                {
                    RqsTrend = null;
                }

                // Clear existing collections
                CapabilityRecommendationsVM.Clear();
                RqsRecommendationsVM.Clear();

                if (CurrentStudy != null)
                {
                    CurrentStudy.CapabilityRecommendations = new List<Recommendation>();
                    CurrentStudy.RQSRecommendations = new List<Recommendation>();
                }

                // Populate Capability Recommendations
                if (ProcessTrendResult != null && CurrentStudy != null)
                {
                    CurrentStudy.CapabilityRecommendations = TrendRecommendationEngine.GetCapabilityRecommendations(
                        ProcessTrendResult,
                        CurrentStudy,
                        LocalizedResourceHelper.GetString);

                    if (CurrentStudy.CapabilityRecommendations != null)
                    {
                        foreach (var recommendation in CurrentStudy.CapabilityRecommendations)
                        {
                            CapabilityRecommendationsVM.Add(recommendation);
                        }
                    }
                }

                // Populate RQS Recommendations (Fixed bug: writes to CurrentStudy.RQSRecommendations)
                if (RqsTrend != null && CurrentStudy != null)
                {
                    CurrentStudy.RQSRecommendations = TrendRecommendationEngine.GenerateRQSRecommendations(
                        RqsTrend,
                        CurrentStudy,
                        LocalizedResourceHelper.GetString);

                    if (CurrentStudy.RQSRecommendations != null)
                    {
                        foreach (var recommendation in CurrentStudy.RQSRecommendations)
                        {
                            RqsRecommendationsVM.Add(recommendation);
                        }
                    }
                }

                HasTrendResults = ProcessTrendResult != null || RqsTrend != null;

                if (!HasTrendResults)
                {
                    ErrorMessage = "Analysis completed, but no statistical trends could be calculated.";
                }

                if (CurrentStudy != null)
                {
                    CurrentStudy.ProcessRecords = new ObservableCollection<ProcessRecord>(ProcessRecords ?? Enumerable.Empty<ProcessRecord>());
                    CurrentStudy.RQSRecords = new ObservableCollection<RQSRecord>(RQSRecords ?? Enumerable.Empty<RQSRecord>());

                    CurrentStudy.ProcessTrendResult = ProcessTrendResult;
                    CurrentStudy.RQSTrendResult = RqsTrend;

                    CurrentStudy.USL = USL;
                    CurrentStudy.LSL = LSL;
                    CurrentStudy.Target = Target;

                    CurrentStudy.PredictionHorizon = PredictionHorizon;
                    CurrentStudy.HalfLife = HalfLife;
                    CurrentStudy.ConfidenceMultiplier = ConfidenceMultiplier;

                    CurrentStudy.CapabilityHighVarianceThreshold = CapabilityHighVarianceThreshold;
                    CurrentStudy.CapabilityHighSlopeThreshold = CapabilityHighSlopeThreshold;
                    CurrentStudy.CapabilityMinimumEffectiveSampleSize = CapabilityMinimumEffectiveSampleSize;
                    CurrentStudy.CapabilityMinimumThreshold = CapabilityThreshold;
                    CurrentStudy.CapabilityTargetThreshold = CapabilityTolerance;

                    CurrentStudy.RQSHighVarianceThreshold = RqsHighVarianceThreshold;
                    CurrentStudy.RQSHighSlopeThreshold = RqsHighSlopeThreshold;
                    CurrentStudy.RQSMinimumEffectiveSampleSize = RqsMinimumEffectiveSampleSize;
                    CurrentStudy.RQSMinimumThreshold = RqsThreshold;
                    CurrentStudy.RQSTargetThreshold = RqsTolerance;

                    if (!_isRefreshingData)
                    {
                        CurrentStudy.IsDirty = true;
                    }
                }
            }
            catch (Exception ex)
            {
                ClearTrendResults();
                ErrorMessage = $"Trend calculation failed: {ex.Message}";
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Trend_Ex_RunTrendAnalysis_Title"),
                        ex.Message
                    );
                }
            }
        }

        private void ClearTrendResults()
        {
            ProcessTrendResult = null;
            RqsTrend = null;
            HasTrendResults = false;
        }

        [RelayCommand]
        private void GenerateCapabilityDataset()
        {
            int current = ProcessRecords.Count;
            int target = CapabilityDatasetSize;

            if (target < 0 || target > 5000)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidCapSize_Title"),
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidCapSize_Msg1")
                );
                return;
            }

            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    ProcessRecords.Add(
                        new ProcessRecord
                        {
                            Date = DateTime.Today.AddDays(i),
                            Mean = 0.0,
                            StDev = 1.0,
                            SampleSize = 10
                        });
                }
            }
            else
            {
                for (int i = current - 1; i >= target; i--)
                {
                    ProcessRecords.RemoveAt(i);
                }
            }

            if (CurrentStudy != null)
            {
                CurrentStudy.ProcessRecords = new ObservableCollection<ProcessRecord>(ProcessRecords);
            }
        }

        [RelayCommand]
        private void GenerateRqsDataset()
        {
            int current = RQSRecords.Count;
            int target = RqsDatasetSize;

            if (target < 0 || target > 5000)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsSize_Title"),
                    LocalizedResourceHelper.GetString("Notif_Trend_InvalidRqsSize_Msg1")
                );
                return;
            }

            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    RQSRecords.Add(
                        new RQSRecord
                        {
                            Date = DateTime.Today.AddDays(i),
                            RQS = 0.0
                        });
                }
            }
            else
            {
                for (int i = current - 1; i >= target; i--)
                {
                    RQSRecords.RemoveAt(i);
                }
            }

            if (CurrentStudy != null)
            {
                CurrentStudy.RQSRecords = new ObservableCollection<RQSRecord>(RQSRecords);
            }
        }

        [RelayCommand]
        private void ImportCapabilityStudies()
        {

        }

        [RelayCommand]
        private void ImportRqsStudies()
        {
            RQSRecords.Clear();

            foreach (var study in TrendStudyRepository.RQSStudies)
            {
                if (study.Result == null) continue;

                RQSRecords.Add(
                    new RQSRecord
                    {
                        StudyName = study.StudyName,
                        Date = study.CreatedAt,
                        RQS = study.Result.RQSValue
                    });
            }

            RqsDatasetSize = RQSRecords.Count;

            var ordered = RQSRecords.OrderBy(x => x.Date).ToList();
            RQSRecords.Clear();

            foreach (var record in ordered)
            {
                RQSRecords.Add(record);
            }
        }

        #region Auditor Mode Payload Overrides

        protected override string BuildSpecificationLimitsText()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string unitSuffix = string.IsNullOrWhiteSpace(Units) ? string.Empty : $" {Units}";

            if (LSL.HasValue && USL.HasValue)
                return $"LSL: {LSL.Value.ToString("0.###", inv)}{unitSuffix} | USL: {USL.Value.ToString("0.###", inv)}{unitSuffix}";

            if (USL.HasValue)
                return $"USL: {USL.Value.ToString("0.###", inv)}{unitSuffix}";

            if (LSL.HasValue)
                return $"LSL: {LSL.Value.ToString("0.###", inv)}{unitSuffix}";

            return "Sin límites de especificación";
        }

        protected override string? GetDefaultTriggerEvent()
        {
            return CapabilityRecommendationsVM.FirstOrDefault()?.MainLine
                ?? RqsRecommendationsVM.FirstOrDefault()?.MainLine
                ?? CurrentStudy?.CapabilityRecommendations?.FirstOrDefault()?.MainLine
                ?? CurrentStudy?.RQSRecommendations?.FirstOrDefault()?.MainLine;
        }

        protected override StatisticalAnalysisDto BuildStatisticalAnalysisPayload()
        {
            var proc = CurrentStudy?.ProcessTrendResult;
            var rqs = CurrentStudy?.RQSTrendResult;

            if (proc == null && rqs == null)
            {
                throw new InvalidOperationException("Run the Trend analysis before generating the Auditor Defense.");
            }

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double capMinReq = CurrentStudy!.CapabilityMinimumThreshold;
            double rqsMinReq = CurrentStudy.RQSMinimumThreshold;

            var failed = new List<string>();
            var calculatedMetrics = new Dictionary<string, object>();
            var acceptanceThresholds = new Dictionary<string, string>();

            if (proc != null)
            {
                calculatedMetrics["Predicted_Pp"] = proc.PredictedPp.HasValue
                    ? proc.PredictedPp.Value.ToString("F2", inv)
                    : "N/A";

                calculatedMetrics["Predicted_Ppk"] = proc.PredictedPpk.HasValue
                    ? proc.PredictedPpk.Value.ToString("F2", inv)
                    : "N/A";

                acceptanceThresholds["Predicted_Ppk"] = $">= {capMinReq.ToString("F2", inv)}";

                if (proc.PredictedPpk.HasValue && proc.PredictedPpk.Value < capMinReq)
                {
                    failed.Add("Predicted_Ppk");
                }
            }

            if (rqs != null)
            {
                calculatedMetrics["Predicted_RQS"] = rqs.PredictedValue.ToString("F2", inv);
                acceptanceThresholds["Predicted_RQS"] = $">= {rqsMinReq.ToString("F2", inv)}";

                if (rqs.PredictedValue < rqsMinReq)
                {
                    failed.Add("Predicted_RQS");
                }
            }

            // Sample size: total samples across ProcessRecords (or fallback to RQS records count)
            int totalSampleSize = CurrentStudy.ProcessRecords?.Sum(p => p.SampleSize) ?? 0;
            if (totalSampleSize == 0 && CurrentStudy.RQSRecords != null)
            {
                totalSampleSize = CurrentStudy.RQSRecords.Count;
            }

            // Distinct dates registered across ProcessRecords and RQSRecords
            var distinctDates = new HashSet<DateTime>();
            if (CurrentStudy.ProcessRecords != null)
            {
                foreach (var p in CurrentStudy.ProcessRecords) distinctDates.Add(p.Date.Date);
            }
            if (CurrentStudy.RQSRecords != null)
            {
                foreach (var r in CurrentStudy.RQSRecords) distinctDates.Add(r.Date.Date);
            }

            // Prediction date from whichever trend model was computed
            DateTime predictionDate = proc?.MeanTrend?.PredictionDate is DateTime pd && pd != default
                ? pd
                : (rqs?.PredictionDate is DateTime rd && rd != default
                    ? rd
                    : CurrentStudy.PredictionDate);

            string characteristicLabel = string.IsNullOrWhiteSpace(Characteristic)
                ? CurrentStudy.StudyName
                : (USL.HasValue || LSL.HasValue
                    ? $"{Characteristic.Trim()} ({BuildSpecificationLimitsText()})"
                    : Characteristic.Trim());

            return new StatisticalAnalysisDto
            {
                AnalysisType = "TREND",
                Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
                CharacteristicEvaluated = characteristicLabel,
                SampleSize = totalSampleSize,
                DaysRegistered = distinctDates.Count,
                PredictionDay = predictionDate.ToString("dd/MMM/yy", inv),
                CalculatedMetrics = calculatedMetrics,
                AcceptanceThresholds = acceptanceThresholds,
                FailedMetrics = failed
            };
        }

        #endregion
    }

    public partial class TrendConfigurationViewModel : ObservableObject
    {
        private readonly TrendStudy _study;

        [ObservableProperty] private double halfLife;
        [ObservableProperty] private double confidenceMultiplier;

        // Process Capability Dual-Thresholds & Constraints
        [ObservableProperty] private double capabilityMinimumThreshold;
        [ObservableProperty] private double capabilityTargetThreshold;
        [ObservableProperty] private double capabilityHighVarianceThreshold;
        [ObservableProperty] private double capabilityHighSlopeThreshold;
        [ObservableProperty] private int capabilityMinimumEffectiveSampleSize;

        // RQS Dual-Thresholds & Constraints
        [ObservableProperty] private double rqsMinimumThreshold;
        [ObservableProperty] private double rqsTargetThreshold;
        [ObservableProperty] private double rqsHighVarianceThreshold;
        [ObservableProperty] private double rqsHighSlopeThreshold;
        [ObservableProperty] private int rqsMinimumEffectiveSampleSize;

        public TrendConfigurationViewModel(TrendStudy study)
        {
            _study = study;

            if (study != null)
            {
                HalfLife = study.HalfLife;
                ConfidenceMultiplier = study.ConfidenceMultiplier;

                CapabilityMinimumThreshold = study.CapabilityMinimumThreshold;
                CapabilityTargetThreshold = study.CapabilityTargetThreshold;
                CapabilityHighVarianceThreshold = study.CapabilityHighVarianceThreshold;
                CapabilityHighSlopeThreshold = study.CapabilityHighSlopeThreshold;
                CapabilityMinimumEffectiveSampleSize = study.CapabilityMinimumEffectiveSampleSize;

                RqsMinimumThreshold = study.RQSMinimumThreshold;
                RqsTargetThreshold = study.RQSTargetThreshold;
                RqsHighVarianceThreshold = study.RQSHighVarianceThreshold;
                RqsHighSlopeThreshold = study.RQSHighSlopeThreshold;
                RqsMinimumEffectiveSampleSize = study.RQSMinimumEffectiveSampleSize;
            }
        }

        private Window? GetActiveOwnerWindow()
        {
            return Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                   ?? Application.Current.MainWindow;
        }

        private void ShowDestructiveNotification(string title, string message)
        {
            var win = new NotificationWindow(title, message, NotificationType.Destructive);
            win.ActionButton.Content = "Close";
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
        }

        private bool ShowWarningNotification(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Warning,
                showCancelButton: true
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        private bool HasInvalidFloatingPointValues()
        {
            return double.IsNaN(HalfLife) || double.IsInfinity(HalfLife) ||
                   double.IsNaN(ConfidenceMultiplier) || double.IsInfinity(ConfidenceMultiplier) ||
                   double.IsNaN(CapabilityMinimumThreshold) || double.IsInfinity(CapabilityMinimumThreshold) ||
                   double.IsNaN(CapabilityTargetThreshold) || double.IsInfinity(CapabilityTargetThreshold) ||
                   double.IsNaN(CapabilityHighVarianceThreshold) || double.IsInfinity(CapabilityHighVarianceThreshold) ||
                   double.IsNaN(CapabilityHighSlopeThreshold) || double.IsInfinity(CapabilityHighSlopeThreshold) ||
                   double.IsNaN(RqsMinimumThreshold) || double.IsInfinity(RqsMinimumThreshold) ||
                   double.IsNaN(RqsTargetThreshold) || double.IsInfinity(RqsTargetThreshold) ||
                   double.IsNaN(RqsHighVarianceThreshold) || double.IsInfinity(RqsHighVarianceThreshold) ||
                   double.IsNaN(RqsHighSlopeThreshold) || double.IsInfinity(RqsHighSlopeThreshold);
        }

        public bool Validate(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (HasInvalidFloatingPointValues())
            {
                errorMessage = "All numeric configuration values must be valid finite numbers.";
                return false;
            }

            if (HalfLife <= 0)
            {
                errorMessage = "Half-Life must be greater than zero.";
                return false;
            }

            if (ConfidenceMultiplier < 1.0 || ConfidenceMultiplier > 4.0)
            {
                errorMessage = "Confidence Multiplier (k) must be between 1.0 and 4.0.";
                return false;
            }

            // Effective sample size strictly > 3
            if (CapabilityMinimumEffectiveSampleSize <= 3 || RqsMinimumEffectiveSampleSize <= 3)
            {
                errorMessage = "Minimum Effective Sample Size must be strictly greater than 3.";
                return false;
            }

            if (CapabilityMinimumThreshold <= 0 || CapabilityMinimumThreshold >= CapabilityTargetThreshold)
            {
                errorMessage = "Capability Minimum Threshold must be greater than 0 and less than Target Threshold.";
                return false;
            }

            if (RqsMinimumThreshold <= 0 || RqsMinimumThreshold >= RqsTargetThreshold || RqsTargetThreshold > 1.0)
            {
                errorMessage = "RQS Minimum Threshold must be greater than 0 and less than Target Threshold (max 1.0).";
                return false;
            }

            if (CapabilityHighVarianceThreshold <= 0 || RqsHighVarianceThreshold <= 0 ||
                CapabilityHighSlopeThreshold <= 0 || RqsHighSlopeThreshold <= 0)
            {
                errorMessage = "Variance and Slope thresholds must be strictly greater than zero.";
                return false;
            }

            return true;
        }

        public bool Save()
        {
            // 1. Null Study Guard
            if (_study == null)
            {
                ShowDestructiveNotification(
                    "Missing Study Reference",
                    "Cannot save configuration because no active Trend Study is loaded."
                );
                return false;
            }

            // 2. NaN / Infinity Checks
            if (HasInvalidFloatingPointValues())
            {
                ShowDestructiveNotification(
                    "Invalid Numeric Value",
                    "All configuration parameters must be valid finite numbers."
                );
                return false;
            }

            // 3. Enforced Existing Validate Rules
            if (HalfLife <= 0)
            {
                ShowDestructiveNotification(
                    "Invalid Half-Life",
                    "Half-Life must be strictly greater than zero."
                );
                return false;
            }

            if (ConfidenceMultiplier < 1.0 || ConfidenceMultiplier > 4.0)
            {
                ShowDestructiveNotification(
                    "Invalid Confidence Multiplier",
                    "Confidence Multiplier (k) must be between 1.0 and 4.0."
                );
                return false;
            }

            if (CapabilityMinimumEffectiveSampleSize <= 3 || RqsMinimumEffectiveSampleSize <= 3)
            {
                ShowDestructiveNotification(
                    "Invalid Minimum Effective Sample Size",
                    "Minimum Effective Sample Size must be strictly greater than 3 for both Capability and RQS."
                );
                return false;
            }

            if (CapabilityMinimumThreshold <= 0 || CapabilityMinimumThreshold >= CapabilityTargetThreshold)
            {
                ShowDestructiveNotification(
                    "Invalid Capability Thresholds",
                    "Capability Minimum Threshold must be greater than 0 and strictly less than Target Threshold."
                );
                return false;
            }

            if (RqsMinimumThreshold <= 0 || RqsMinimumThreshold >= RqsTargetThreshold || RqsTargetThreshold > 1.0)
            {
                ShowDestructiveNotification(
                    "Invalid RQS Thresholds",
                    "RQS Minimum Threshold must be greater than 0 and strictly less than Target Threshold (maximum 1.0)."
                );
                return false;
            }

            if (CapabilityHighVarianceThreshold <= 0 || RqsHighVarianceThreshold <= 0 ||
                CapabilityHighSlopeThreshold <= 0 || RqsHighSlopeThreshold <= 0)
            {
                ShowDestructiveNotification(
                    "Invalid Variance or Slope Threshold",
                    "All Variance and Slope thresholds must be strictly greater than zero."
                );
                return false;
            }

            // 4. Very Short HalfLife Warning
            if (HalfLife < 2.0)
            {
                bool confirmedHalfLife = ShowWarningNotification(
                    "Very Short Half-Life",
                    $"A Half-Life of {HalfLife} causes exponential weights to decay very rapidly, making trend estimates highly sensitive to the most recent observations. Do you want to save anyway?"
                );
                if (!confirmedHalfLife)
                {
                    return false;
                }
            }

            _study.HalfLife = HalfLife;
            _study.ConfidenceMultiplier = ConfidenceMultiplier;

            _study.CapabilityMinimumThreshold = CapabilityMinimumThreshold;
            _study.CapabilityTargetThreshold = CapabilityTargetThreshold;
            _study.CapabilityHighVarianceThreshold = CapabilityHighVarianceThreshold;
            _study.CapabilityHighSlopeThreshold = CapabilityHighSlopeThreshold;
            _study.CapabilityMinimumEffectiveSampleSize = CapabilityMinimumEffectiveSampleSize;

            _study.RQSMinimumThreshold = RqsMinimumThreshold;
            _study.RQSTargetThreshold = RqsTargetThreshold;
            _study.RQSHighVarianceThreshold = RqsHighVarianceThreshold;
            _study.RQSHighSlopeThreshold = RqsHighSlopeThreshold;
            _study.RQSMinimumEffectiveSampleSize = RqsMinimumEffectiveSampleSize;

            return true;
        }

        [RelayCommand]
        private void RestoreDefaults()
        {
            bool confirmed = ShowWarningNotification(
                "Restore Default Settings",
                "Are you sure you want to reset all Trend configuration parameters to their default values?"
            );
            if (!confirmed)
            {
                return;
            }

            HalfLife = 15.0;
            ConfidenceMultiplier = 2.0;

            CapabilityMinimumThreshold = 1.33;
            CapabilityTargetThreshold = 1.67;
            CapabilityHighVarianceThreshold = 0.015;
            CapabilityHighSlopeThreshold = 0.002;
            CapabilityMinimumEffectiveSampleSize = 10;

            RqsMinimumThreshold = 0.70;
            RqsTargetThreshold = 0.90;
            RqsHighVarianceThreshold = 0.015;
            RqsHighSlopeThreshold = 0.002;
            RqsMinimumEffectiveSampleSize = 10;
        }
    }
}