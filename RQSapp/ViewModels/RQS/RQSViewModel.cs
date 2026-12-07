using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework.Constraints;
using RQSapp.Core;
using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Persistence;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace RQSapp.ViewModels
{
    public partial class RQSViewModel : StudyViewModelBase<RQSStudy>
    {
        private bool _isRefreshingData = false;

        public RQSViewModel(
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

        private void ShowInformativeNotification(
            string title,
            string message1,
            string? message2 = null,
            string? message3 = null)
        {
            var win = new NotificationWindow(
                title: title,
                message1: message1,
                type: NotificationType.Informative,
                message2: message2,
                message3: message3
            );
            win.Owner = GetActiveOwnerWindow();
            win.ShowDialog();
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
            string? message3 = null,
            bool showCancelButton = true)
        {
            var win = new NotificationWindow(
                title: title,
                message1: message1,
                type: NotificationType.Warning,
                message2: message2,
                message3: message3,
                showCancelButton: showCancelButton
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        protected override void OnStudyInitialized()
        {
            if (CurrentStudy?.QuantileLevels != null)
            {
                QuantileLevels = new ObservableCollection<double>(CurrentStudy.QuantileLevels);
            }

            if (CurrentStudy?.QuantileWeights != null)
            {
                QuantileWeights = new ObservableCollection<double>(CurrentStudy.QuantileWeights);
            }

            OnStudyRefreshed();
        }

        /// Fires automatically whenever AppState.CurrentStudy switches at runtime.
        protected override void OnStudyRefreshed()
        {
            RefreshFromRQSStudy();
        }

        public override void PushToStudy()
        {
            if (CurrentStudy == null) return;

            CurrentStudy.GammaValue = GammaValue;
            CurrentStudy.QuantileLevels = QuantileLevels?.ToList() ?? new List<double>();
            CurrentStudy.QuantileWeights = QuantileWeights?.ToList() ?? new List<double>();

            // Aseguramos que el Dataset de Referencia esté inicializado y sincronizado
            if (CurrentStudy.ReferenceDataset == null)
            {
                CurrentStudy.ReferenceDataset = new RQSapp.Core.Datasets.Dataset();
            }
            CurrentStudy.ReferenceDataset.Points = new System.Collections.ObjectModel.ObservableCollection<RQSapp.Core.Datasets.DatasetPoint>(ReferenceDatasetPoints);

            // Aseguramos que el Dataset de Comparación esté inicializado y sincronizado
            if (CurrentStudy.ComparisonDataset == null)
            {
                CurrentStudy.ComparisonDataset = new RQSapp.Core.Datasets.Dataset();
            }
            CurrentStudy.ComparisonDataset.Points = new System.Collections.ObjectModel.ObservableCollection<RQSapp.Core.Datasets.DatasetPoint>(ComparisonDatasetPoints);
        }

        public void RefreshFromRQSStudy()
        {
            if (!LicenseService.IsFeatureEnabled(LicenseFeature.RQSAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RQS_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_RQS_FeatureLocked_Msg1")
                );
                return;
            }

            if (CurrentStudy == null)
                return;

            _isRefreshingData = true;

            try
            {
                // RESET EVERYTHING
                ReferenceDatasetSize = 0;
                ComparisonDatasetSize = 0;

                Recommendations = new List<Recommendation>();

                InterpretationText = "";
                LargestContributorText = "";
                MaximumQuantileErrorText = "";
                MedianShiftText = "";
                ResultText = "No RQS analysis yet";

                QuantileLevelsPlot = [];
                ReferenceQuantiles = [];
                ComparisonQuantiles = [];
                QuantileContributions = [];
                QuantileContributionLabels = [];

                GammaValue = CurrentStudy.GammaValue;

                // Restore datasets
                ReferenceDatasetPoints.Clear();
                if (CurrentStudy.ReferenceDataset?.Points != null)
                {
                    foreach (var point in CurrentStudy.ReferenceDataset.Points)
                    {
                        ReferenceDatasetPoints.Add(point);
                    }
                }

                ComparisonDatasetPoints.Clear();
                if (CurrentStudy.ComparisonDataset?.Points != null)
                {
                    foreach (var point in CurrentStudy.ComparisonDataset.Points)
                    {
                        ComparisonDatasetPoints.Add(point);
                    }
                }

                ReferenceDatasetSize = ReferenceDatasetPoints.Count;
                ComparisonDatasetSize = ComparisonDatasetPoints.Count;

                // Restore quantiles
                if (CurrentStudy.QuantileLevels != null && CurrentStudy.QuantileLevels.Count > 0)
                {
                    QuantileLevels = new ObservableCollection<double>(CurrentStudy.QuantileLevels);
                    QuantileWeights = new ObservableCollection<double>(CurrentStudy.QuantileWeights ?? new List<double>());
                }

                // Restore result only if a previous valid result exists and both datasets have valid sample counts
                if (CurrentStudy.Result != null && ReferenceDatasetSize > 2 && ComparisonDatasetSize > 2)
                {
                    RunRQSAnalysis();
                }

                CurrentStudy.IsDirty = false;
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RQS_Ex_RefreshFromRQSStudy_Title"),
                    ex.Message
                );
            }
            finally
            {
                _isRefreshingData = false;
            }
        }

        [ObservableProperty]
        private bool showReferenceQuantiles = true;

        [ObservableProperty]
        private bool showReferenceDistribution = true;

        [ObservableProperty]
        private bool showComparisonDistribution = true;

        [ObservableProperty]
        private bool showDistributionsDiscrepancy = true;

        [ObservableProperty]
        private bool referenceDistribution = true;

        [ObservableProperty]
        private bool comparisonDistribution = true;

        [ObservableProperty]
        private bool distributionsDiscrepancy = true;

        [ObservableProperty]
        private int referenceDatasetSize;

        [ObservableProperty]
        private int comparisonDatasetSize;

        [ObservableProperty]
        private RQSResult? rqsResult;

        [ObservableProperty]
        private double gammaValue;

        [ObservableProperty]
        private List<Recommendation> recommendations = new();

        [ObservableProperty]
        private ObservableCollection<double> quantileLevels =
        [
            0.10,
            0.20,
            0.35,
            0.45,
            0.55,
            0.65,
            0.80,
            0.90
        ];

        public ObservableCollection<double> QuantileWeights
        {
            get;
            set;
        } = new();

        [ObservableProperty]
        private double[] quantileLevelsPlot = [];

        [ObservableProperty]
        private double[] referenceQuantiles = [];

        [ObservableProperty]
        private double[] comparisonQuantiles = [];

        [ObservableProperty]
        private double[] quantileContributions = [];

        [ObservableProperty]
        private string[] quantileContributionLabels = [];

        [ObservableProperty]
        private string largestContributorText = "";

        [ObservableProperty]
        private string maximumQuantileErrorText = "";

        [ObservableProperty]
        private string medianShiftText = "";

        [ObservableProperty]
        private string interpretationText = "";

        public ObservableCollection<DatasetPoint> ReferenceDatasetPoints { get; set; } = new();
        public ObservableCollection<DatasetPoint> ComparisonDatasetPoints { get; set; } = new();

        [RelayCommand]
        private void GenerateReferenceDataset()
        {
            int current = ReferenceDatasetPoints.Count;
            int target = ReferenceDatasetSize;

            if (target < 1 || target > 10000)
            {
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidRefSize_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidRefSize_Msg1")
                    );
                }
                return;
            }

            // EXPAND
            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    ReferenceDatasetPoints.Add(new DatasetPoint
                    {
                        Index = i + 1,
                        Value = 0
                    });
                }
            }
            // SHRINK
            else if (target < current)
            {
                for (int i = current - 1; i >= target; i--)
                {
                    ReferenceDatasetPoints.RemoveAt(i);
                }
            }

            // FIX INDEXES (important)
            for (int i = 0; i < ReferenceDatasetPoints.Count; i++)
            {
                ReferenceDatasetPoints[i].Index = i + 1;
            }

            if (!_isRefreshingData && CurrentStudy != null)
            {
                PushToStudy();
                CurrentStudy.IsDirty = true;
            }
        }

        [RelayCommand]
        private void GenerateComparisonDataset()
        {
            int current = ComparisonDatasetPoints.Count;
            int target = ComparisonDatasetSize;

            if (target < 1 || target > 10000)
            {
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidCompSize_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidCompSize_Msg1")
                    );
                }
                return;
            }

            // EXPAND
            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    ComparisonDatasetPoints.Add(new DatasetPoint
                    {
                        Index = i + 1,
                        Value = 0
                    });
                }
            }
            // SHRINK
            else if (target < current)
            {
                for (int i = current - 1; i >= target; i--)
                {
                    ComparisonDatasetPoints.RemoveAt(i);
                }
            }

            // FIX INDEXES (important)
            for (int i = 0; i < ComparisonDatasetPoints.Count; i++)
            {
                ComparisonDatasetPoints[i].Index = i + 1;
            }

            if (!_isRefreshingData && CurrentStudy != null)
            {
                PushToStudy();
                CurrentStudy.IsDirty = true;
            }
        }

        [ObservableProperty]
        private string resultText = "No RQS analysis yet";

        [RelayCommand]
        private void RunRQSAnalysis()
        {
            try
            {
                // 1. License Check
                if (!LicenseService.IsFeatureEnabled(LicenseFeature.RQSAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_FeatureLocked_Msg1")
                    );
                    return;
                }

                // 2. Minimum Sample Size Check
                if ((ReferenceDatasetPoints.Count <= 2) || (ComparisonDatasetPoints.Count <= 2))
                {
                    var details = new List<string>();

                    if (ComparisonDatasetPoints.Count <= 2)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_InsufficientData_CompDetail"));
                    if (ReferenceDatasetPoints.Count <= 2)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_InsufficientData_RefDetail"));

                    ShowDestructiveNotification(
                        title: LocalizedResourceHelper.GetString("Notif_RQS_InsufficientData_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_RQS_InsufficientData_Msg1"),
                        message2: details.ElementAtOrDefault(0),
                        message3: details.ElementAtOrDefault(1)
                    );
                    return;
                }

                ReferenceDatasetSize = ReferenceDatasetPoints.Count;
                ComparisonDatasetSize = ComparisonDatasetPoints.Count;

                // 3. NaN or Infinity Values Check
                bool refHasInvalidNum = ReferenceDatasetPoints.Any(p => double.IsNaN(p.Value) || double.IsInfinity(p.Value));
                bool compHasInvalidNum = ComparisonDatasetPoints.Any(p => double.IsNaN(p.Value) || double.IsInfinity(p.Value));
                if (refHasInvalidNum || compHasInvalidNum)
                {
                    var details = new List<string>();
                    if (refHasInvalidNum)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_InvalidNumeric_RefDetail"));
                    if (compHasInvalidNum)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_InvalidNumeric_CompDetail"));

                    ShowDestructiveNotification(
                        title: LocalizedResourceHelper.GetString("Notif_RQS_InvalidNumeric_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_RQS_InvalidNumeric_Msg1"),
                        message2: details.ElementAtOrDefault(0),
                        message3: details.ElementAtOrDefault(1)
                    );
                    return;
                }

                // 4. All-Zero Dataset Check (Unedited Default Grids)
                bool refAllZero = ReferenceDatasetPoints.All(p => p.Value == 0.0);
                bool compAllZero = ComparisonDatasetPoints.All(p => p.Value == 0.0);
                if (refAllZero || compAllZero)
                {
                    var details = new List<string>();
                    if (refAllZero)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_AllZeros_RefDetail"));
                    if (compAllZero)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_AllZeros_CompDetail"));

                    ShowDestructiveNotification(
                        title: LocalizedResourceHelper.GetString("Notif_RQS_AllZeros_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_RQS_AllZeros_Msg1"),
                        message2: details.ElementAtOrDefault(0),
                        message3: details.ElementAtOrDefault(1)
                    );
                    return;
                }

                // 5. Zero Reference Dispersion Check (Prevents division by zero in RQS denominator)
                if (ReferenceDatasetPoints.Select(p => p.Value).Distinct().Count() <= 1)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_ZeroRefDispersion_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_ZeroRefDispersion_Msg1")
                    );
                    return;
                }

                // 6. Zero Variance in Comparison Dataset Check
                if (ComparisonDatasetPoints.Select(p => p.Value).Distinct().Count() <= 1)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_ZeroCompVariation_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_ZeroCompVariation_Msg1")
                    );
                    return;
                }

                // 7. Sensitivity Parameter (Gamma > 0) Check
                if (double.IsNaN(GammaValue) || double.IsInfinity(GammaValue) || GammaValue <= 0.0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidGamma_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidGamma_Msg1")
                    );
                    return;
                }

                // 8. Quantile Levels Validation: p_k in (0, 1)
                if (QuantileLevels == null || QuantileLevels.Count == 0 ||
                    QuantileLevels.Any(p => double.IsNaN(p) || double.IsInfinity(p) || p <= 0.0 || p >= 1.0))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidQuantileLevels_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidQuantileLevels_Msg1")
                    );
                    return;
                }

                // 9. Quantile Weights Sum Check: Sum(w_k) > 0
                if (QuantileWeights == null || QuantileWeights.Count == 0 ||
                    QuantileWeights.Any(w => double.IsNaN(w) || double.IsInfinity(w)) ||
                    QuantileWeights.Sum() <= 0.0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidQuantileWeights_Title"),
                        LocalizedResourceHelper.GetString("Notif_RQS_InvalidQuantileWeights_Msg1")
                    );
                    return;
                }

                // 10. Low Sample Size Warning (Skip interactive prompt during silent refresh)
                if (!_isRefreshingData && ((ReferenceDatasetPoints.Count <= 15) || (ComparisonDatasetPoints.Count <= 15)))
                {
                    var details = new List<string>();

                    if (ComparisonDatasetPoints.Count <= 15)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_LowDataWarning_CompDetail"));
                    if (ReferenceDatasetPoints.Count <= 15)
                        details.Add(LocalizedResourceHelper.GetString("Notif_RQS_LowDataWarning_RefDetail"));

                    bool userConfirmed = ShowWarningConfirmation(
                        title: LocalizedResourceHelper.GetString("Notif_RQS_LowDataWarning_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_RQS_LowDataWarning_Msg1"),
                        message2: details.ElementAtOrDefault(0),
                        message3: details.ElementAtOrDefault(1)
                    );

                    if (!userConfirmed)
                    {
                        return;
                    }
                }

                CBIEngine engine = new();

                if (CurrentStudy != null)
                {
                    CurrentStudy.QuantileLevels = QuantileLevels.ToList();
                    CurrentStudy.QuantileWeights = QuantileWeights.ToList();
                    CurrentStudy.GammaValue = GammaValue;
                }

                var referenceValues = ReferenceDatasetPoints.Select(p => p.Value);
                var comparisonValues = ComparisonDatasetPoints.Select(p => p.Value);

                var result = engine.Analyze(
                    comparisonValues,
                    referenceValues,
                    QuantileLevels,
                    GammaValue,
                    QuantileWeights);

                Recommendations = new List<Recommendation>();

                if (CurrentStudy != null)
                {
                    CurrentStudy.Result = result;
                }

                if (ComparisonDatasetPoints.Any() || ReferenceDatasetPoints.Any())
                {
                    if (CurrentStudy != null)
                    {
                        CurrentStudy.RQSRecommendations =
                            RQSRecommendationEngine.GetRQSRecommendations(result, LocalizedResourceHelper.GetString);

                        Recommendations = CurrentStudy.RQSRecommendations;

                        if (!_isRefreshingData)
                        {
                            CurrentStudy.IsDirty = true;
                        }
                    }

                    InterpretationText = result.Interpretation;

                    LargestContributorText =
                        $"P{result.LargestContributionLevel * 100:0} ({result.LargestContributionPercentage:F1}%)";

                    MaximumQuantileErrorText =
                        $"{result.MaximumQuantileError:F3} P{result.MaximumQuantileLevel * 100:0}";

                    MedianShiftText =
                        $"{result.MedianShift:+0.###;-0.###;0}";

                    ResultText =
                        $"RQS = {result.RQSValue:F4}";

                    QuantileLevelsPlot =
                        result.QuantileLevels.ToArray();

                    ReferenceQuantiles =
                        result.QuantilesReference.ToArray();

                    ComparisonQuantiles =
                        result.QuantilesData.ToArray();

                    QuantileContributions =
                        result.QuantileContributions.ToArray();

                    QuantileContributionLabels =
                        result.QuantileLevels
                        .Select(q => $"P{q * 100:0}")
                        .ToArray();
                }

                if (!_isRefreshingData)
                {
                    System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                        System.Windows.Threading.DispatcherPriority.ContextIdle,
                        new Action(() =>
                        {
                            PushToStudy(); // Asegura que los datasets estén volcados en el modelo
                            AppState.CaptureSnapshot(); // Sella el estado calculado como el nuevo "limpio"
                        }));
                }
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RQS_Ex_RunRQSAnalysis_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void PlayRQSHelpVideo()
        {
            Window videoWindow = new Window
            {
                Title = "RQS",
                Width = 800,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = System.Windows.Media.Brushes.Black,
                Content = new MediaElement
                {
                    Source = new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media/RQSScore_Video.mp4")),
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Stop
                }
            };

            videoWindow.Loaded += (s, e) => ((MediaElement)videoWindow.Content).Play();
            videoWindow.ShowDialog();
        }

        [ObservableProperty] private string _errorMessage = string.Empty;

        [RelayCommand]
        private void ImportRqsReference()
        {
            Debug.WriteLine($"Import Rqs Reference");
            if (CurrentStudy == null) return;

            var importWindow = new OpenStudyWindow(isImportMode: true)
            {
                Owner = Application.Current.MainWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            bool? dialogResult = importWindow.ShowDialog();

            Debug.WriteLine($"ImportWindow.showDialog() {dialogResult}");
            Debug.WriteLine($"importWindow.SelectedRecord {importWindow.SelectedRecord}");

            if (dialogResult == true && importWindow.SelectedRecord != null)
            {
                Debug.WriteLine($"2. Mostrar la ventana de forma modal y evaluar si el usuario aceptó la selección");
                try
                {
                    string rawJson = importWindow.SelectedRecord.DataJson;
                    Debug.WriteLine($"Raw JSON recuperado: {rawJson}");

                    ReferenceDatasetPoints.Clear();

                    using (JsonDocument doc = JsonDocument.Parse(rawJson))
                    {
                        JsonElement root = doc.RootElement;

                        if (root.TryGetProperty("ReferenceDataset", out JsonElement datasetProp) &&
                            datasetProp.TryGetProperty("Points", out JsonElement pointsProp) &&
                            pointsProp.ValueKind == JsonValueKind.Array)
                        {
                            Debug.WriteLine($"4. Volcar de forma segura los datos en el sub-estudio compuesto y en la lista visual de la UI");

                            int indexCounter = 1;

                            foreach (JsonElement pointElement in pointsProp.EnumerateArray())
                            {
                                double extractValue = 0.0;

                                if (pointElement.TryGetProperty("Value", out JsonElement valProp))
                                {
                                    extractValue = valProp.GetDouble();
                                }
                                else if (pointElement.TryGetProperty("value", out valProp))
                                {
                                    extractValue = valProp.GetDouble();
                                }

                                var newPoint = new DatasetPoint
                                {
                                    Index = indexCounter,
                                    Value = extractValue
                                };

                                ReferenceDatasetPoints.Add(newPoint);

                                Debug.WriteLine($"Imported Reference Point [{indexCounter}]: {extractValue}");

                                indexCounter++;
                            }
                        }
                    }

                    ReferenceDatasetSize = ReferenceDatasetPoints.Count;

                    OnPropertyChanged(nameof(ReferenceDatasetPoints));
                    ErrorMessage = string.Empty;
                }
                catch (Exception ex)
                {
                    ErrorMessage = $"An error occurred while importing reference data: {ex.Message}";
                    Debug.WriteLine($"Error crítico en extracción: {ex.Message}");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_RQS_Ex_ImportRqsReference_Title"),
                        ex.Message
                    );
                }
            }
        }

        [RelayCommand]
        private void SaveRqsReference()
        {
            if (ReferenceDatasetPoints == null || ReferenceDatasetPoints.Count == 0)
            {
                ShowWarningConfirmation(
                    title: LocalizedResourceHelper.GetString("Notif_RQS_EmptyRef_Title"),
                    message1: LocalizedResourceHelper.GetString("Notif_RQS_EmptyRef_Msg1"),
                    showCancelButton: false
                );
                return;
            }

            string referenceName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter a name to save this RQS Reference template:",
                "Save RQS Reference",
                $"RQS_Ref_{DateTime.Now:yyyyMMdd_HHmm}");

            if (string.IsNullOrWhiteSpace(referenceName))
            {
                return;
            }

            try
            {
                var referenceTemplate = new ReferenceData
                {
                    StudyName = referenceName,
                    CreatedAt = DateTime.Now,
                    Metadata = new StudyMetadata { }
                };

                foreach (var point in ReferenceDatasetPoints)
                {
                    referenceTemplate.ReferenceDataset.Points.Add(new DatasetPoint { Value = point.Value });
                }

                var repository = App.ServiceProvider.GetRequiredService<StudyRepository>();

                IStudy studyToSave = referenceTemplate;
                repository.Save(studyToSave);

                ShowInformativeNotification(
                    LocalizedResourceHelper.GetString("Notif_RQS_SaveRefSuccess_Title"),
                    string.Format(LocalizedResourceHelper.GetString("Notif_RQS_SaveRefSuccess_Msg1"), referenceName)
                );

                ErrorMessage = string.Empty;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save reference template: {ex.Message}";
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RQS_Ex_SaveRqsReference_Title"),
                    ex.Message
                );
            }
        }

        #region Auditor Mode Payload Overrides

        protected override string? GetDefaultTriggerEvent()
        {
            return !string.IsNullOrWhiteSpace(CurrentStudy?.Result?.Interpretation)
                ? CurrentStudy.Result.Interpretation
                : CurrentStudy?.RQSRecommendations?.FirstOrDefault()?.MainLine;
        }

        private static string ResolveQuantileWeightLabel(IReadOnlyList<double>? levels, IReadOnlyList<double>? weights)
        {
            if (levels == null || weights == null || levels.Count == 0 || levels.Count != weights.Count)
                return "Specified by the user";

            const double tolerance = 1e-6;
            for (int i = 0; i < levels.Count; i++)
            {
                double expectedDefaultWeight = levels[i] * (1.0 - levels[i]);
                if (Math.Abs(weights[i] - expectedDefaultWeight) > tolerance)
                {
                    return "Specified by the user";
                }
            }

            return "Proporcional centrado";
        }

        protected override StatisticalAnalysisDto BuildStatisticalAnalysisPayload()
        {
            if (CurrentStudy?.Result == null)
            {
                throw new InvalidOperationException("Run the RQS analysis before generating the Auditor Defense.");
            }

            var r = CurrentStudy.Result;
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            double minReq = 0.85;

            var failed = new List<string>();
            if (r.RQSValue < minReq)
            {
                failed.Add("RQS");
            }

            string characteristicLabel = string.IsNullOrWhiteSpace(Characteristic)
                ? CurrentStudy.StudyName
                : Characteristic.Trim();

            var levels = r.QuantileLevels?.Count > 0 ? r.QuantileLevels : CurrentStudy.QuantileLevels;
            var weights = r.QuantileWeights?.Count > 0 ? r.QuantileWeights : CurrentStudy.QuantileWeights;

            return new StatisticalAnalysisDto
            {
                AnalysisType = "RQS",
                Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
                CharacteristicEvaluated = characteristicLabel,
                SampleSize = (int)Math.Round(r.DataSizeComparison),
                QuantilesAnalyzed = levels?.Select(q => Math.Round(q, 2)).ToList(),
                QuantilesWeigh = ResolveQuantileWeightLabel(levels, weights),
                CalculatedMetrics = new Dictionary<string, object>
                {
                    ["RQS"] = r.RQSValue.ToString("F2", inv),
                    ["Major_quantile_deviation"] = r.MaximumQuantileLevel.ToString("F2", inv)
                },
                AcceptanceThresholds = new Dictionary<string, string>
                {
                    ["RQS"] = $">= {minReq.ToString("F2", inv)}"
                },
                FailedMetrics = failed
            };
        }

        #endregion
    }
}