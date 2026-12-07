using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core;
using RQSapp.Core.Datasets;
using RQSapp.Core.Engines;
using RQSapp.Core.Models;
using RQSapp.Core.Records;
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
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace RQSapp.ViewModels
{
    public partial class SuiteViewModel : StudyViewModelBase<SuiteStudy>
    {
        public SuiteViewModel(
            ApplicationStateService appState,
            ILicenseService licenseService,
            MetadataTemplateService templateService)
            : base(appState, licenseService, templateService)
        {
            if (AppState.CurrentStudy is SuiteStudy suiteStudy)
            {
                CurrentStudy = suiteStudy;
            }
            else
            {
                AppState.CurrentStudy = CurrentStudy;
            }

            SyncModuleFlagsFromStudy();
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

        private bool ShowDestructiveConfirmation(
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
                showCancelButton: true
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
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

        // ===================================================================
        // MODULE ENABLE/DISABLE OBSERVABLE TOGGLES (UI + MODEL SYNC)
        // ===================================================================
        [ObservableProperty] private bool _isBasicStatsEnabled = true;
        [ObservableProperty] private bool _isCapabilityEnabled = true;
        [ObservableProperty] private bool _isRqsEnabled = true;
        [ObservableProperty] private bool _isTrendEnabled = true;

        partial void OnIsBasicStatsEnabledChanged(bool value)
        {
            if (CurrentStudy != null && CurrentStudy.IsBasicStatsEnabled != value)
            {
                CurrentStudy.IsBasicStatsEnabled = value;
                CurrentStudy.IsDirty = true;
            }
            NotifyModuleVisibilityChanged();
            RefreshRecommendations();
        }

        partial void OnIsCapabilityEnabledChanged(bool value)
        {
            if (CurrentStudy != null && CurrentStudy.IsCapabilityEnabled != value)
            {
                CurrentStudy.IsCapabilityEnabled = value;
                CurrentStudy.IsDirty = true;
            }
            NotifyModuleVisibilityChanged();
            RefreshRecommendations();
        }

        partial void OnIsRqsEnabledChanged(bool value)
        {
            if (CurrentStudy != null && CurrentStudy.IsRqsEnabled != value)
            {
                CurrentStudy.IsRqsEnabled = value;
                CurrentStudy.IsDirty = true;
            }
            NotifyModuleVisibilityChanged();
            RefreshRecommendations();
        }

        partial void OnIsTrendEnabledChanged(bool value)
        {
            if (CurrentStudy != null && CurrentStudy.IsTrendEnabled != value)
            {
                CurrentStudy.IsTrendEnabled = value;
                CurrentStudy.IsDirty = true;
            }
            NotifyModuleVisibilityChanged();
            RefreshRecommendations();
        }

        private void SyncModuleFlagsFromStudy()
        {
            if (CurrentStudy == null) return;

            IsBasicStatsEnabled = CurrentStudy.IsBasicStatsEnabled;
            IsCapabilityEnabled = CurrentStudy.IsCapabilityEnabled;
            IsRqsEnabled = CurrentStudy.IsRqsEnabled;
            IsTrendEnabled = CurrentStudy.IsTrendEnabled;

            NotifyModuleVisibilityChanged();
        }

        // ===================================================================
        // MODULE VISIBILITY COMPUTED PROPERTIES (UI ONLY - PRESERVES DATA)
        // ===================================================================
        public bool IsSummarySectionVisible =>
            IsBasicStatsEnabled || IsCapabilityEnabled || IsRqsEnabled || IsTrendEnabled;

        public bool IsHistogramVisible =>
            IsBasicStatsEnabled || IsCapabilityEnabled;

        public bool IsPositionIndicatorVisible =>
            IsCapabilityEnabled;

        public bool IsRqsPlotsVisible =>
            IsRqsEnabled;

        public bool IsCapabilityTrendPlotVisible =>
            IsTrendEnabled;

        public bool IsRqsTrendPlotVisible =>
            IsTrendEnabled && IsRqsEnabled;

        private void NotifyModuleVisibilityChanged()
        {
            OnPropertyChanged(nameof(IsSummarySectionVisible));
            OnPropertyChanged(nameof(IsHistogramVisible));
            OnPropertyChanged(nameof(IsPositionIndicatorVisible));
            OnPropertyChanged(nameof(IsRqsPlotsVisible));
            OnPropertyChanged(nameof(IsCapabilityTrendPlotVisible));
            OnPropertyChanged(nameof(IsRqsTrendPlotVisible));
        }

        // ===================================================================
        // INPUT & CONFIGURATION PROPERTIES
        // ===================================================================
        [ObservableProperty] private int _suiteSampleSize = 10;
        [ObservableProperty] private int _suiteRqsReferenceDatasetSize = 10;
        [ObservableProperty] private int _suiteSubgroupSize = 5;

        [ObservableProperty] private double? _usl;
        [ObservableProperty] private double? _lsl;
        [ObservableProperty] private double? _target;
        [ObservableProperty] private int _predictionHorizon = 30;
        [ObservableProperty] private double _gageRR;

        // Capability Method Selection
        [ObservableProperty] private WithinStdDevMethod _selectedWithinMethod = WithinStdDevMethod.Pooled;

        // Trend Parameters
        [ObservableProperty] private bool _suiteHasTrendResults;
        [ObservableProperty] private DateTime _suiteSuiteRecordDate = DateTime.Today;

        // UI Feedback
        [ObservableProperty] private string _errorMessage = string.Empty;

        // ===================================================================
        // RESULT PROPERTIES (BASIC STATS & CAPABILITY)
        // ===================================================================
        [ObservableProperty] private double _suiteMean;
        [ObservableProperty] private double _suiteStandardDeviation;
        [ObservableProperty] private double _suiteStandardDeviationWithin;
        [ObservableProperty] private double _suiteStandardDeviationOverall;
        [ObservableProperty] private double _suiteVariance;
        [ObservableProperty] private double _suiteMinimum;
        [ObservableProperty] private double _suiteMaximum;
        [ObservableProperty] private double _suiteMedian;
        [ObservableProperty] private double _suiteMad;
        [ObservableProperty] private double _suiteQ1;
        [ObservableProperty] private double _suiteQ3;
        [ObservableProperty] private double _suiteIqr;
        [ObservableProperty] private double _suiteRange;
        [ObservableProperty] private double _suiteP5;
        [ObservableProperty] private double _suiteP95;
        [ObservableProperty] private double _suiteSkewness;
        [ObservableProperty] private double _suiteKurtosis;
        [ObservableProperty] private int _suiteSamplesize;

        // Within-Subgroup Capability Indices
        [ObservableProperty] private double? _suiteCp;
        [ObservableProperty] private double? _suiteCpk;
        [ObservableProperty] private double? _suiteCpu;
        [ObservableProperty] private double? _suiteCpl;

        // Overall Performance Indices
        [ObservableProperty] private double? _suitePp;
        [ObservableProperty] private double? _suitePpk;
        [ObservableProperty] private double? _suitePpu;
        [ObservableProperty] private double? _suitePpl;

        [ObservableProperty] private double _suiteObservedDefects;
        [ObservableProperty] private double _suiteExpectedPPMWithin;
        [ObservableProperty] private double _suiteExpectedPPMOverall;

        [ObservableProperty] private double[] _suiteHistogramValues = Array.Empty<double>();

        // ===================================================================
        // RESULT PROPERTIES (RQS)
        // ===================================================================
        [ObservableProperty] private string _suiteRqsInterpretationText = "";
        [ObservableProperty] private string _suiteRqsLargestContributorText = "";
        [ObservableProperty] private string _suiteRqsMaximumQuantileErrorText = "";
        [ObservableProperty] private string _suiteRqsMedianShiftText = "";
        [ObservableProperty] private string _suiteRqsResultText = "";

        [ObservableProperty] private double[] _suiteRqsQuantileLevelsPlot = Array.Empty<double>();
        [ObservableProperty] private double[] _suiteRqsReferenceQuantiles = Array.Empty<double>();
        [ObservableProperty] private double[] _suiteRqsComparisonQuantiles = Array.Empty<double>();
        [ObservableProperty] private double[] _suiteRqsQuantileContributions = Array.Empty<double>();
        [ObservableProperty] private string[] _suiteRqsQuantileContributionLabels = Array.Empty<string>();

        // ===================================================================
        // RESULT PROPERTIES (TREND ENGINES)
        // ===================================================================
        [ObservableProperty] private ProcessTrendResult? _suiteProcessTrend;
        [ObservableProperty] private TrendResult? _suiteRqsTrend;

        public ProcessTrendResult? ProcessTrendResult => SuiteProcessTrend;

        partial void OnSuiteProcessTrendChanged(ProcessTrendResult? value)
        {
            OnPropertyChanged(nameof(ProcessTrendResult));
        }

        // ===================================================================
        // DATA COLLECTIONS & SUBGROUP MATRIX STORAGE
        // ===================================================================
        [ObservableProperty] private DataTable _subgroupTable = new();

        public ObservableCollection<SubgroupHeader> SubgroupHeaders { get; set; } = new();

        [ObservableProperty] private int _numSubgroups = 5;
        [ObservableProperty] private int _subgroupSize = 15;

        // RQS Datasets
        public ObservableCollection<DatasetPoint> RqsReferencePoints { get; set; } = new();
        public ObservableCollection<DatasetPoint> RqsComparisonPoints { get; set; } = new();

        // Historical Trend Records & Unified Display
        public ObservableCollection<ProcessRecord> TrendProcessRecords { get; set; } = new();
        public ObservableCollection<RQSRecord> TrendRqsRecords { get; set; } = new();
        public ObservableCollection<UnifiedTrendRow> UnifiedTrendHistory { get; set; } = new();
        [ObservableProperty] private UnifiedTrendRow? _selectedTrendRow;

        public ObservableCollection<Recommendation> SuiteRecommendations { get; set; } = new();

        // ===================================================================
        // UI VISIBILITY FLAGS
        // ===================================================================
        [ObservableProperty] private bool _suiteShowMean = true;
        [ObservableProperty] private bool _suiteShowMedian = true;
        [ObservableProperty] private bool _suiteShowLSL = true;
        [ObservableProperty] private bool _suiteShowUSL = true;
        [ObservableProperty] private bool _suiteShowKDE = true;
        [ObservableProperty] private bool _suiteShowNormalDistribution = true;
        [ObservableProperty] private bool _suiteShowQ1 = true;
        [ObservableProperty] private bool _suiteShowQ3 = true;

        [ObservableProperty] private bool _suiteShowReferenceDistribution = true;
        [ObservableProperty] private bool _suiteShowComparisonDistribution = true;
        [ObservableProperty] private bool _suiteShowDistributionsDiscrepancy = true;

        [ObservableProperty] private bool _suiteShowLimitsAndFill = true;
        [ObservableProperty] private bool _suiteShowRecords = true;
        [ObservableProperty] private bool _suiteShowRegression = true;
        [ObservableProperty] private bool _suiteShowPrediction = true;
        [ObservableProperty] private bool _suiteVisualizePp = true;
        [ObservableProperty] private bool _suiteVisualizePpk = true;

        [ObservableProperty]
        private bool _showControlLimits = true;

        [ObservableProperty]
        private bool _showProcessMean = true;

        [ObservableProperty]
        private bool _showSpecLimits = true;

        [ObservableProperty]
        private bool _showTarget = true;

        // ===================================================================
        // DATA ACCESS HELPERS
        // ===================================================================

        [RelayCommand]
        public void GenerateDataset()
        {
            if (NumSubgroups < 1 || SubgroupSize < 1 || NumSubgroups > 500 || SubgroupSize > 100)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidSubgroupDim_Title"),
                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidSubgroupDim_Msg1")
                );
                return;
            }

            SubgroupHeaders.Clear();
            var table = new DataTable();
            table.Columns.Add("Part Idx", typeof(int));

            for (int g = 1; g <= NumSubgroups; g++)
            {
                string headerName = $"Subgroup {g}";
                SubgroupHeaders.Add(new SubgroupHeader { Index = g, Name = headerName });
                table.Columns.Add(headerName, typeof(double));
            }

            for (int s = 1; s <= SubgroupSize; s++)
            {
                var row = table.NewRow();
                row[0] = s;
                for (int g = 1; g <= NumSubgroups; g++)
                {
                    row[g] = 0.0;
                }
                table.Rows.Add(row);
            }

            SubgroupTable = table;
            SuiteSampleSize = ExtractMeasurementsFromTable().Count;
        }

        [RelayCommand]
        private void GenerateSampleRows() => GenerateDataset();

        public void LoadMatrixFromMeasurements(List<CapabilityMeasurement> measurements)
        {
            if (measurements == null || measurements.Count == 0) return;

            var grouped = measurements.GroupBy(m => m.Subgroup).ToList();
            NumSubgroups = grouped.Count;
            SubgroupSize = grouped.Max(g => g.Max(m => m.SampleIndex));

            SubgroupHeaders.Clear();
            var table = new DataTable();
            table.Columns.Add("Part Idx", typeof(int));

            int colIndex = 1;
            foreach (var group in grouped)
            {
                string name = string.IsNullOrWhiteSpace(group.Key) ? $"Subgroup {colIndex}" : group.Key;
                SubgroupHeaders.Add(new SubgroupHeader { Index = colIndex, Name = name });
                table.Columns.Add(name, typeof(double));
                colIndex++;
            }

            for (int s = 1; s <= SubgroupSize; s++)
            {
                var row = table.NewRow();
                row[0] = s;

                for (int g = 0; g < grouped.Count; g++)
                {
                    var sample = grouped[g].FirstOrDefault(m => m.SampleIndex == s);
                    row[g + 1] = sample != null ? sample.Value : DBNull.Value;
                }
                table.Rows.Add(row);
            }

            SubgroupTable = table;
            SuiteSampleSize = measurements.Count;
        }

        private bool HasEmptyMatrixCells()
        {
            if (SubgroupTable == null || SubgroupTable.Columns.Count <= 1 || SubgroupTable.Rows.Count == 0)
                return true;

            for (int row = 0; row < SubgroupTable.Rows.Count; row++)
            {
                for (int col = 1; col < SubgroupTable.Columns.Count; col++)
                {
                    object rawVal = SubgroupTable.Rows[row][col];
                    if (rawVal == DBNull.Value || rawVal == null || string.IsNullOrWhiteSpace(rawVal.ToString()))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public List<CapabilityMeasurement> ExtractMeasurementsFromTable()
        {
            var list = new List<CapabilityMeasurement>();
            if (SubgroupTable == null || SubgroupTable.Columns.Count <= 1) return list;

            for (int col = 1; col < SubgroupTable.Columns.Count; col++)
            {
                string subgroupName = (col - 1 < SubgroupHeaders.Count)
                    ? SubgroupHeaders[col - 1].Name
                    : SubgroupTable.Columns[col].ColumnName;

                if (string.IsNullOrWhiteSpace(subgroupName))
                {
                    subgroupName = $"Subgroup {col}";
                }

                for (int row = 0; row < SubgroupTable.Rows.Count; row++)
                {
                    int sampleIdx = Convert.ToInt32(SubgroupTable.Rows[row][0]);
                    object rawVal = SubgroupTable.Rows[row][col];

                    if (rawVal == DBNull.Value || rawVal == null || string.IsNullOrWhiteSpace(rawVal.ToString()))
                        continue;

                    if (double.TryParse(rawVal.ToString(), out double val))
                    {
                        list.Add(new CapabilityMeasurement
                        {
                            Subgroup = subgroupName,
                            SampleIndex = sampleIdx,
                            Value = val
                        });
                    }
                }
            }

            return list;
        }

        public List<double> GetFlatValues() => ExtractMeasurementsFromTable().Select(m => m.Value).ToList();
        public List<CapabilityMeasurement> GetCapabilityMeasurements() => ExtractMeasurementsFromTable();

        // ===================================================================
        // REFERENCE DATA & ROW GENERATION COMMANDS
        // ===================================================================
        [RelayCommand]
        private void GenerateReferenceRows()
        {
            int current = RqsReferencePoints.Count;
            int target = SuiteRqsReferenceDatasetSize;

            if (target < 1 || target > 10000)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidRefSize_Title"),
                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidRefSize_Msg1")
                );
                return;
            }

            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    RqsReferencePoints.Add(new DatasetPoint { Index = i + 1, Value = 0 });
                }
            }
            else if (target < current)
            {
                for (int i = current - 1; i >= target; i--)
                {
                    RqsReferencePoints.RemoveAt(i);
                }
            }

            for (int i = 0; i < RqsReferencePoints.Count; i++)
            {
                RqsReferencePoints[i].Index = i + 1;
            }
        }

        [RelayCommand]
        private void ImportRqsReference()
        {
            if (CurrentStudy == null) return;

            var importWindow = new OpenStudyWindow(isImportMode: true)
            {
                Owner = Application.Current.MainWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            bool? dialogResult = importWindow.ShowDialog();

            if (dialogResult == true && importWindow.SelectedRecord != null)
            {
                try
                {
                    string rawJson = importWindow.SelectedRecord.DataJson;

                    CurrentStudy.Rqs.ReferenceDataset.Points.Clear();
                    RqsReferencePoints.Clear();

                    using (JsonDocument doc = JsonDocument.Parse(rawJson))
                    {
                        JsonElement root = doc.RootElement;

                        if (root.TryGetProperty("ReferenceDataset", out JsonElement datasetProp) &&
                            datasetProp.TryGetProperty("Points", out JsonElement pointsProp) &&
                            pointsProp.ValueKind == JsonValueKind.Array)
                        {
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

                                CurrentStudy.Rqs.ReferenceDataset.Points.Add(newPoint);
                                RqsReferencePoints.Add(newPoint);
                                indexCounter++;
                            }
                        }
                    }

                    SuiteRqsReferenceDatasetSize = RqsReferencePoints.Count;
                    OnPropertyChanged(nameof(RqsReferencePoints));
                    ErrorMessage = string.Empty;
                }
                catch (Exception ex)
                {
                    ErrorMessage = $"An error occurred while importing reference data: {ex.Message}";
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_Ex_ImportRqsReference_Title"),
                        ex.Message
                    );
                }
            }
        }

        [RelayCommand]
        private void SaveRqsReference()
        {
            if (RqsReferencePoints == null || RqsReferencePoints.Count == 0)
            {
                ShowWarningConfirmation(
                    title: LocalizedResourceHelper.GetString("Notif_Suite_EmptyRef_Title"),
                    message1: LocalizedResourceHelper.GetString("Notif_Suite_EmptyRef_Msg1"),
                    showCancelButton: false
                );
                return;
            }

            string referenceName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter a name to save this RQS Reference template:",
                "Save RQS Reference",
                $"RQS_Ref_{DateTime.Now:yyyyMMdd_HHmm}");

            if (string.IsNullOrWhiteSpace(referenceName)) return;

            try
            {
                var referenceTemplate = new ReferenceData
                {
                    StudyName = referenceName,
                    CreatedAt = DateTime.Now,
                    Metadata = new StudyMetadata { }
                };

                foreach (var point in RqsReferencePoints)
                {
                    referenceTemplate.ReferenceDataset.Points.Add(new DatasetPoint { Value = point.Value });
                }

                var repository = App.ServiceProvider.GetRequiredService<StudyRepository>();
                IStudy studyToSave = referenceTemplate;
                repository.Save(studyToSave);

                ShowInformativeNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_SaveRefSuccess_Title"),
                    string.Format(LocalizedResourceHelper.GetString("Notif_Suite_SaveRefSuccess_Msg1"), referenceName)
                );
                ErrorMessage = string.Empty;
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save reference template: {ex.Message}";
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_Ex_SaveRqsReference_Title"),
                    ex.Message
                );
            }
        }

        // ===================================================================
        // DATA MODEL PUSH & SYNC
        // ===================================================================
        public override void PushToStudy()
        {
            if (CurrentStudy == null) return;

            CurrentStudy.IsBasicStatsEnabled = IsBasicStatsEnabled;
            CurrentStudy.IsCapabilityEnabled = IsCapabilityEnabled;
            CurrentStudy.IsRqsEnabled = IsRqsEnabled;
            CurrentStudy.IsTrendEnabled = IsTrendEnabled;

            SyncUnifiedHistoryToRecords();

            var measurements = ExtractMeasurementsFromTable();
            var flatValues = measurements.Select(m => m.Value).ToList();

            // Capability Configuration & Structured Measurements
            CurrentStudy.Capability.USL = Usl;
            CurrentStudy.Capability.LSL = Lsl;
            CurrentStudy.Capability.NumSubgroups = NumSubgroups;
            CurrentStudy.Capability.SubgroupSize = SubgroupSize;
            CurrentStudy.Capability.WithinMethod = SelectedWithinMethod;
            CurrentStudy.Capability.Measurements = measurements;

            
            CurrentStudy.Trend.PredictionHorizon = PredictionHorizon;
            CurrentStudy.Trend.Target = Target;
            CurrentStudy.GageRR = GageRR;

            // Sync flat points for Basic Statistics engine backward compatibility
            var flatDatasetPoints = flatValues.Select((val, idx) => new DatasetPoint { Index = idx + 1, Value = val });
            CurrentStudy.BasicStatistics.Dataset.Points = new ObservableCollection<DatasetPoint>(flatDatasetPoints);

            // Sync RQS Datasets
            CurrentStudy.Rqs.ReferenceDataset.Points = new ObservableCollection<DatasetPoint>(RqsReferencePoints);
            CurrentStudy.Rqs.ComparisonDataset.Points = new ObservableCollection<DatasetPoint>(flatDatasetPoints);

            if (CurrentStudy.Trend != null)
            {
                CurrentStudy.Trend.ProcessRecords = new ObservableCollection<ProcessRecord>(TrendProcessRecords);
                CurrentStudy.Trend.RQSRecords = new ObservableCollection<RQSRecord>(TrendRqsRecords);
            }
        }

        // ===================================================================
        // EDITABLE UNIFIED TREND ROW MODEL
        // ===================================================================
        public partial class UnifiedTrendRow : ObservableObject
        {
            [ObservableProperty] private DateTime _date = DateTime.Today;
            [ObservableProperty] private double? _mean;
            [ObservableProperty] private double? _stDev;
            [ObservableProperty] private int? _sampleSize;
            [ObservableProperty] private double? _rqs;

            partial void OnMeanChanged(double? value) => OnRowUpdated();
            partial void OnStDevChanged(double? value) => OnRowUpdated();
            partial void OnSampleSizeChanged(int? value) => OnRowUpdated();
            partial void OnRqsChanged(double? value) => OnRowUpdated();
            partial void OnDateChanged(DateTime value) => OnRowUpdated();

            public Action? OnRowChangedAction { get; set; }

            private void OnRowUpdated()
            {
                OnRowChangedAction?.Invoke();
            }
        }

        public void SyncUnifiedHistoryToRecords()
        {
            if (CurrentStudy == null) return;

            TrendProcessRecords.Clear();
            TrendRqsRecords.Clear();

            string studyName = CurrentStudy.StudyName ?? "Suite Study";

            foreach (var row in UnifiedTrendHistory)
            {
                if (row.Mean.HasValue && row.StDev.HasValue)
                {
                    TrendProcessRecords.Add(new ProcessRecord
                    {
                        StudyName = studyName,
                        Date = row.Date,
                        Mean = row.Mean.Value,
                        StDev = row.StDev.Value,
                        SampleSize = row.SampleSize ?? 1
                    });
                }

                if (row.Rqs.HasValue)
                {
                    TrendRqsRecords.Add(new RQSRecord
                    {
                        StudyName = studyName,
                        Date = row.Date,
                        RQS = row.Rqs.Value
                    });
                }
            }

            if (CurrentStudy.Trend != null)
            {
                CurrentStudy.Trend.ProcessRecords = new ObservableCollection<ProcessRecord>(TrendProcessRecords);
                CurrentStudy.Trend.RQSRecords = new ObservableCollection<RQSRecord>(TrendRqsRecords);
            }
        }

        // ===================================================================
        // MAIN SUITE EXECUTION ENGINE
        // ===================================================================
        [RelayCommand]
        private void RunSuiteAnalysis()
        {
            try
            {
                if (CurrentStudy == null) return;

                // 1. License Check
                if (!LicenseService.IsFeatureEnabled(LicenseFeature.SuiteAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_Suite_FeatureLocked_Msg1")
                    );
                    return;
                }

                ErrorMessage = string.Empty;

                // 2. Check That At Least One Module Is Enabled
                if (!IsBasicStatsEnabled && !IsCapabilityEnabled && !IsRqsEnabled && !IsTrendEnabled)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_NoModulesEnabled_Title"),
                        LocalizedResourceHelper.GetString("Notif_Suite_NoModulesEnabled_Msg1")
                    );
                    return;
                }

                bool requiresMatrixData = IsBasicStatsEnabled || IsCapabilityEnabled || IsRqsEnabled;
                List<CapabilityMeasurement> measurements = new();
                List<double> flatValues = new();

                // 3. Shared Subgroup Matrix Validations (when Basic Stats, Capability, or RQS is active)
                if (requiresMatrixData)
                {
                    if (NumSubgroups < 1 || SubgroupSize < 1 || NumSubgroups > 500 || SubgroupSize > 100)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidSubgroupConfig_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidSubgroupConfig_Msg1")
                        );
                        return;
                    }

                    if (HasEmptyMatrixCells())
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_IncompleteTable_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_IncompleteTable_Msg1")
                        );
                        return;
                    }

                    measurements = GetCapabilityMeasurements();
                    flatValues = measurements.Select(m => m.Value).ToList();

                    if (flatValues.Count < 4)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InsufficientData_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InsufficientData_Msg1")
                        );
                        return;
                    }

                    if (flatValues.Any(v => double.IsNaN(v) || double.IsInfinity(v)))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidNumeric_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidNumeric_Msg1")
                        );
                        return;
                    }

                    if (flatValues.All(v => v == 0.0))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_AllZeros_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_AllZeros_Msg1")
                        );
                        return;
                    }

                    if (flatValues.Distinct().Count() <= 1)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_ZeroVariation_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_ZeroVariation_Msg1")
                        );
                        return;
                    }
                }

                // 4. Capability Module Validations (when IsCapabilityEnabled)
                if (IsCapabilityEnabled)
                {
                    if (!Usl.HasValue && !Lsl.HasValue)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_MissingSpecLimits_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_MissingSpecLimits_Msg1")
                        );
                        return;
                    }

                    if (Usl.HasValue && Lsl.HasValue && Usl.Value <= Lsl.Value)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_WrongSpecLimits_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_WrongSpecLimits_Msg1")
                        );
                        return;
                    }

                    if (Target.HasValue && ((Usl.HasValue && Target.Value > Usl.Value) || (Lsl.HasValue && Target.Value < Lsl.Value)))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidTarget_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidTarget_Msg1")
                        );
                        return;
                    }
                }

                // 5. RQS Module Validations (when IsRqsEnabled)
                if (IsRqsEnabled)
                {
                    if (RqsReferencePoints == null || RqsReferencePoints.Count <= 2)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InsufficientRqsRef_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InsufficientRqsRef_Msg1")
                        );
                        return;
                    }

                    var refVals = RqsReferencePoints.Select(p => p.Value).ToList();

                    if (refVals.Any(v => double.IsNaN(v) || double.IsInfinity(v)))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidRqsRefNumeric_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidRqsRefNumeric_Msg1")
                        );
                        return;
                    }

                    if (refVals.All(v => v == 0.0))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_RqsRefAllZeros_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_RqsRefAllZeros_Msg1")
                        );
                        return;
                    }

                    if (refVals.Distinct().Count() <= 1)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_ZeroRqsRefDispersion_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_ZeroRqsRefDispersion_Msg1")
                        );
                        return;
                    }

                    double gamma = CurrentStudy.Rqs.GammaValue;
                    if (double.IsNaN(gamma) || double.IsInfinity(gamma) || gamma <= 0.0)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidGamma_Title"),
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidGamma_Msg1")
                        );
                        return;
                    }
                }

                // 6. Trend Module Validations (when IsTrendEnabled)
                if (IsTrendEnabled)
                {
                    if (PredictionHorizon < 1 || PredictionHorizon > 31)
                    {
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_InvalidHorizon_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidHorizon_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    double halfLife = CurrentStudy.Trend.HalfLife;
                    if (double.IsNaN(halfLife) || double.IsInfinity(halfLife) || halfLife <= 0.0)
                    {
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_InvalidHalfLife_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendParam_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    double confidenceMultiplier = CurrentStudy.Trend.ConfidenceMultiplier;
                    if (double.IsNaN(confidenceMultiplier) || double.IsInfinity(confidenceMultiplier) ||
                        confidenceMultiplier < 1.0 || confidenceMultiplier > 4.0)
                    {
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_InvalidConfidenceMult_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendParam_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    if (Target.HasValue && ((Usl.HasValue && Target.Value > Usl.Value) || (Lsl.HasValue && Target.Value < Lsl.Value)))
                    {
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_InvalidTarget_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_InvalidTarget_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    // Validate manual rows inside UnifiedTrendHistory
                    foreach (var row in UnifiedTrendHistory)
                    {
                        if (row.Mean.HasValue || row.StDev.HasValue || row.SampleSize.HasValue)
                        {
                            if (!row.Mean.HasValue || !row.StDev.HasValue ||
                                double.IsNaN(row.Mean.Value) || double.IsInfinity(row.Mean.Value) ||
                                double.IsNaN(row.StDev.Value) || double.IsInfinity(row.StDev.Value) ||
                                row.StDev.Value <= 0.0 || (row.SampleSize.HasValue && row.SampleSize.Value < 1))
                            {
                                SuiteHasTrendResults = false;
                                ErrorMessage = string.Format(
                                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendProcEntry_Msg1"),
                                    row.Date
                                );
                                ShowDestructiveNotification(
                                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendEntry_Title"),
                                    ErrorMessage
                                );
                                return;
                            }
                        }

                        if (row.Rqs.HasValue)
                        {
                            if (double.IsNaN(row.Rqs.Value) || double.IsInfinity(row.Rqs.Value) ||
                                row.Rqs.Value <= 0.0 || row.Rqs.Value > 1.0)
                            {
                                SuiteHasTrendResults = false;
                                ErrorMessage = string.Format(
                                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendRqsEntry_Msg1"),
                                    row.Date
                                );
                                ShowDestructiveNotification(
                                    LocalizedResourceHelper.GetString("Notif_Suite_InvalidTrendEntry_Title"),
                                    ErrorMessage
                                );
                                return;
                            }
                        }
                    }
                }

                // 7. Low Sample Size Warning (for active matrix / RQS reference datasets)
                if ((requiresMatrixData && flatValues.Count <= 15) ||
                    (IsRqsEnabled && RqsReferencePoints.Count <= 15))
                {
                    var lowDetails = new List<string>();
                    if (requiresMatrixData && flatValues.Count <= 15)
                    {
                        lowDetails.Add(string.Format(
                            LocalizedResourceHelper.GetString("Notif_Suite_LowDataWarning_MatrixDetail"),
                            flatValues.Count
                        ));
                    }
                    if (IsRqsEnabled && RqsReferencePoints.Count <= 15)
                    {
                        lowDetails.Add(string.Format(
                            LocalizedResourceHelper.GetString("Notif_Suite_LowDataWarning_RqsRefDetail"),
                            RqsReferencePoints.Count
                        ));
                    }

                    bool confirmed = ShowWarningConfirmation(
                        title: LocalizedResourceHelper.GetString("Notif_Suite_LowDataWarning_Title"),
                        message1: LocalizedResourceHelper.GetString("Notif_Suite_LowDataWarning_Msg1"),
                        message2: lowDetails.ElementAtOrDefault(0),
                        message3: lowDetails.ElementAtOrDefault(1)
                    );

                    if (!confirmed) return;
                }

                PushToStudy();
                SyncUnifiedHistoryToRecords();

                // 1. BASIC STATISTICS ENGINE (Whole Dataset)
                if (IsBasicStatsEnabled || IsCapabilityEnabled)
                {
                    StatisticsEngine statsEngine = new();
                    var precalculatedStats = statsEngine.Analyze(flatValues);

                    SuiteHistogramValues = flatValues.ToArray();

                    if (IsBasicStatsEnabled)
                    {
                        CurrentStudy.BasicStatistics.Result = precalculatedStats;

                        SuiteMean = precalculatedStats.Mean;
                        SuiteStandardDeviation = precalculatedStats.StandardDeviation;
                        SuiteVariance = precalculatedStats.Variance;
                        SuiteMinimum = precalculatedStats.Minimum;
                        SuiteMaximum = precalculatedStats.Maximum;
                        SuiteMedian = precalculatedStats.Median;
                        SuiteMad = precalculatedStats.MAD;
                        SuiteQ1 = precalculatedStats.Q1;
                        SuiteQ3 = precalculatedStats.Q3;
                        SuiteIqr = precalculatedStats.IQR;
                        SuiteRange = precalculatedStats.Rang;
                        SuiteP5 = precalculatedStats.P5;
                        SuiteP95 = precalculatedStats.P95;
                        SuiteSkewness = precalculatedStats.Skewness;
                        SuiteKurtosis = precalculatedStats.Kurtosis;
                        SuiteSamplesize = precalculatedStats.SampleSize;
                    }
                }

                // 2. CAPABILITY ENGINE (Subgroup Sheet Structure & Method Selection)
                if (IsCapabilityEnabled)
                {
                    CurrentStudy.Capability.NumSubgroups = NumSubgroups;
                    CurrentStudy.Capability.SubgroupSize = SubgroupSize;
                    CurrentStudy.Capability.WithinMethod = SelectedWithinMethod;
                    CurrentStudy.Capability.Measurements = measurements;

                    CapabilityEngine capEngine = new();
                    CapabilityResult capResult = capEngine.Analyze(
                        measurements,
                        Usl,
                        Lsl,
                        SelectedWithinMethod);

                    SuiteMean = capResult.Mean;
                    SuiteStandardDeviationWithin = capResult.StandardDeviationWithin;
                    SuiteStandardDeviationOverall = capResult.StandardDeviationOverall;
                    SuiteStandardDeviation = capResult.StandardDeviationOverall;
                    SuiteMinimum = capResult.Minimum;
                    SuiteMaximum = capResult.Maximum;
                    SuiteSamplesize = capResult.TotalSampleSize;
                    SuiteQ1 = capResult.Q1;
                    SuiteMedian = capResult.Median;
                    SuiteQ3 = capResult.Q3;

                    SuiteCp = capResult.Cp;
                    SuiteCpk = capResult.Cpk;
                    SuiteCpu = capResult.Cpu;
                    SuiteCpl = capResult.Cpl;

                    SuitePp = capResult.Pp;
                    SuitePpk = capResult.Ppk;
                    SuitePpu = capResult.Ppu;
                    SuitePpl = capResult.Ppl;

                    SuiteObservedDefects = capResult.ObservedDefects;
                    SuiteExpectedPPMWithin = capResult.ExpectedPPMWithin;
                    SuiteExpectedPPMOverall = capResult.ExpectedPPMOverall;

                    CurrentStudy.Capability.Result = capResult;
                }

                // 3. RQS ENGINE (Flat Comparison vs Reference Data)
                if (IsRqsEnabled)
                {
                    var referenceValues = RqsReferencePoints.Select(p => p.Value).ToList();

                    if (referenceValues.Count > 0 && flatValues.Count > 0)
                    {
                        CBIEngine engine = new();

                        CurrentStudy.Rqs.QuantileLevels = CurrentStudy.Rqs.QuantileLevels.ToList();

                        var result = engine.Analyze(
                            flatValues,
                            referenceValues,
                            CurrentStudy.Rqs.QuantileLevels,
                            CurrentStudy.Rqs.GammaValue,
                            CurrentStudy.Rqs.QuantileWeights);

                        CurrentStudy.Rqs.Result = result;

                        SuiteRqsInterpretationText = result.Interpretation;
                        SuiteRqsLargestContributorText = $"P{result.LargestContributionLevel * 100:0} ({result.LargestContributionPercentage:F1}%)";
                        SuiteRqsMaximumQuantileErrorText = $"{result.MaximumQuantileError:F3} P{result.MaximumQuantileLevel * 100:0}";
                        SuiteRqsMedianShiftText = $"{result.MedianShift:+0.###;-0.###;0}";
                        SuiteRqsResultText = $"RQS = {result.RQSValue:F4}";

                        SuiteRqsQuantileLevelsPlot = result.QuantileLevels.ToArray();
                        SuiteRqsReferenceQuantiles = result.QuantilesReference.ToArray();
                        SuiteRqsComparisonQuantiles = result.QuantilesData.ToArray();
                        SuiteRqsQuantileContributions = result.QuantileContributions.ToArray();
                        SuiteRqsQuantileContributionLabels = result.QuantileLevels.Select(q => $"P{q * 100:0}").ToArray();
                    }
                }

                // 4. TREND ENGINE (Process & RQS Trends)
                if (IsTrendEnabled)
                {
                    SyncUnifiedHistoryToRecords();

                    DateTime targetDate = SuiteSuiteRecordDate.Date;

                    double? currentMean = IsCapabilityEnabled && CurrentStudy.Capability.Result != null
                        ? CurrentStudy.Capability.Result.Mean
                        : (IsBasicStatsEnabled ? SuiteMean : (double?)null);

                    double? currentStDev = IsCapabilityEnabled && CurrentStudy.Capability.Result != null
                        ? CurrentStudy.Capability.Result.StandardDeviationOverall
                        : (IsBasicStatsEnabled ? SuiteStandardDeviation : (double?)null);

                    int? currentSampleSize = IsCapabilityEnabled && CurrentStudy.Capability.Result != null
                        ? CurrentStudy.Capability.Result.TotalSampleSize
                        : (IsBasicStatsEnabled ? SuiteSamplesize : (int?)null);

                    double? currentRqs = IsRqsEnabled && CurrentStudy.Rqs.Result != null
                        ? CurrentStudy.Rqs.Result.RQSValue
                        : (double?)null;

                    if (currentMean.HasValue || currentRqs.HasValue)
                    {
                        var existingRow = UnifiedTrendHistory.FirstOrDefault(r => r.Date.Date == targetDate);
                        bool bypassRegistration = false;

                        if (existingRow != null)
                        {
                            bool confirmedOverwrite = ShowWarningConfirmation(
                                LocalizedResourceHelper.GetString("Notif_Suite_RecordExists_Title"),
                                string.Format(
                                    LocalizedResourceHelper.GetString("Notif_Suite_RecordExists_Msg1"),
                                    targetDate
                                )
                            );

                            if (!confirmedOverwrite)
                            {
                                bypassRegistration = true;
                            }
                        }

                        if (!bypassRegistration)
                        {
                            if (existingRow != null)
                            {
                                existingRow.Mean = currentMean;
                                existingRow.StDev = currentStDev;
                                existingRow.SampleSize = currentSampleSize;
                                existingRow.Rqs = currentRqs;
                            }
                            else
                            {
                                UnifiedTrendHistory.Add(new UnifiedTrendRow
                                {
                                    Date = targetDate,
                                    Mean = currentMean,
                                    StDev = currentStDev,
                                    SampleSize = currentSampleSize,
                                    Rqs = currentRqs,
                                    OnRowChangedAction = () =>
                                    {
                                        SyncUnifiedHistoryToRecords();
                                        PushToStudy();
                                    }
                                });
                            }

                            var sortedRows = UnifiedTrendHistory.OrderBy(r => r.Date).ToList();
                            UnifiedTrendHistory.Clear();
                            foreach (var row in sortedRows)
                            {
                                UnifiedTrendHistory.Add(row);
                            }

                            SyncUnifiedHistoryToRecords();
                            OnPropertyChanged(nameof(UnifiedTrendHistory));
                        }
                    }

                    bool hasProcData = (IsCapabilityEnabled || IsBasicStatsEnabled) && TrendProcessRecords.Count >= 2;
                    bool hasRqsData = IsRqsEnabled && TrendRqsRecords.Count >= 2;

                    // Validate distinct timestamps for active trend tracks
                    if (hasProcData && TrendProcessRecords.Select(r => r.Date.Date).Distinct().Count() < 2)
                    {
                        SuiteProcessTrend = null;
                        SuiteRqsTrend = null;
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_DupTrendProcDates_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_DupTrendDates_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    if (hasRqsData && TrendRqsRecords.Select(r => r.Date.Date).Distinct().Count() < 2)
                    {
                        SuiteProcessTrend = null;
                        SuiteRqsTrend = null;
                        SuiteHasTrendResults = false;
                        ErrorMessage = LocalizedResourceHelper.GetString("Notif_Suite_DupTrendRqsDates_Msg1");
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_Suite_DupTrendDates_Title"),
                            ErrorMessage
                        );
                        return;
                    }

                    if (hasProcData || hasRqsData)
                    {
                        TrendEngine trendEngine = new();

                        if (hasProcData)
                        {
                            DateTime procPredDate = TrendProcessRecords.Max(x => x.Date).AddDays(PredictionHorizon);
                            SuiteProcessTrend = trendEngine.AnalyzeProcessPerformance(
                                TrendProcessRecords,
                                procPredDate,
                                Usl,
                                Lsl,
                                Target,
                                CurrentStudy.Trend.HalfLife,
                                CurrentStudy.Trend.ConfidenceMultiplier);
                        }
                        else
                        {
                            SuiteProcessTrend = null;
                        }
                            
                        if (hasRqsData)
                        {
                            DateTime rqsPredDate = TrendRqsRecords.Max(x => x.Date).AddDays(PredictionHorizon);
                            SuiteRqsTrend = trendEngine.AnalyzeRQS(
                                TrendRqsRecords,
                                rqsPredDate,
                                CurrentStudy.Trend,
                                CurrentStudy.Trend.HalfLife,
                                CurrentStudy.Trend.ConfidenceMultiplier);
                        }
                        else
                        {
                            SuiteRqsTrend = null;
                        }

                        SuiteHasTrendResults = SuiteProcessTrend != null || SuiteRqsTrend != null;

                        CurrentStudy.Trend.ProcessTrendResult = SuiteProcessTrend;
                        CurrentStudy.Trend.RQSTrendResult = SuiteRqsTrend;
                        CurrentStudy.Trend.PredictionHorizon = PredictionHorizon;
                    }
                    else
                    {
                        ErrorMessage = "Trend analysis requires at least 2 historical records on distinct dates.";
                    }
                }

                CurrentStudy.IsDirty = true;
                RefreshRecommendations();

                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,
                    new Action(() =>
                    {
                        PushToStudy();
                        AppState.CaptureSnapshot();
                    }));

                //MessageBox.Show("Suite Analysis execution completed successfully!");
            }
            catch (Exception ex)
            {
                SuiteProcessTrend = null;
                SuiteRqsTrend = null;
                SuiteHasTrendResults = false;
                ErrorMessage = $"An error occurred during Suite analysis: {ex.Message}";
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_Ex_RunSuiteAnalysis_Title"),
                    ex.Message
                );
            }
        }

        public void RefreshRecommendations()
        {
            if (CurrentStudy == null) return;

            SuiteRecommendations.Clear();

            var recs = SuiteRecommendationEngine.GetAllRecommendations(
                CurrentStudy,
                SuiteProcessTrend,
                SuiteRqsTrend,
                LocalizedResourceHelper.GetString);

            CurrentStudy.Recommendations = recs?.ToList() ?? new List<Recommendation>();

            if (recs != null)
            {
                foreach (var rec in recs)
                {
                    SuiteRecommendations.Add(rec);
                }
            }

            OnPropertyChanged(nameof(SuiteRecommendations));
        }

        protected override void OnStudyInitialized()
        {
            OnStudyRefreshed();
        }

        protected override void OnStudyRefreshed()
        {
            try
            {
                if (CurrentStudy == null) return;

                if (!LicenseService.IsFeatureEnabled(LicenseFeature.SuiteAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_Suite_FeatureLocked_Msg1")
                    );
                    return;
                }

                // 1. Restore Matrix Data Grid Structure from Capability Measurements
                if (CurrentStudy.Capability?.Measurements != null && CurrentStudy.Capability.Measurements.Count > 0)
                {
                    LoadMatrixFromMeasurements(CurrentStudy.Capability.Measurements);
                }
                else
                {
                    GenerateDataset();
                }

                // 2. Restore RQS Reference & Comparison Datasets
                RqsReferencePoints.Clear();
                if (CurrentStudy.Rqs?.ReferenceDataset?.Points != null)
                {
                    int index = 1;
                    foreach (var p in CurrentStudy.Rqs.ReferenceDataset.Points)
                    {
                        p.Index = index++;
                        RqsReferencePoints.Add(p);
                    }
                }
                SuiteRqsReferenceDatasetSize = RqsReferencePoints.Count;

                RqsComparisonPoints.Clear();
                if (CurrentStudy.Rqs?.ComparisonDataset?.Points != null)
                {
                    int index = 1;
                    foreach (var p in CurrentStudy.Rqs.ComparisonDataset.Points)
                    {
                        p.Index = index++;
                        RqsComparisonPoints.Add(p);
                    }
                }

                // 3. Restore Historical Trend Records
                TrendProcessRecords.Clear();
                if (CurrentStudy.Trend?.ProcessRecords != null)
                {
                    foreach (var record in CurrentStudy.Trend.ProcessRecords)
                        TrendProcessRecords.Add(record);
                }

                TrendRqsRecords.Clear();
                if (CurrentStudy.Trend?.RQSRecords != null)
                {
                    foreach (var record in CurrentStudy.Trend.RQSRecords)
                        TrendRqsRecords.Add(record);
                }

                UnifiedTrendHistory.Clear();
                var allDates = TrendProcessRecords.Select(r => r.Date.Date)
                    .Union(TrendRqsRecords.Select(r => r.Date.Date))
                    .OrderBy(d => d);

                foreach (var date in allDates)
                {
                    var proc = TrendProcessRecords.FirstOrDefault(r => r.Date.Date == date);
                    var rqs = TrendRqsRecords.FirstOrDefault(r => r.Date.Date == date);

                    var row = new UnifiedTrendRow
                    {
                        Date = date,
                        Mean = proc?.Mean,
                        StDev = proc?.StDev,
                        SampleSize = proc?.SampleSize,
                        Rqs = rqs?.RQS,
                        OnRowChangedAction = () =>
                        {
                            SyncUnifiedHistoryToRecords();
                            PushToStudy();
                        }
                    };

                    UnifiedTrendHistory.Add(row);
                }

                // 4. Restore Configuration Properties
                GageRR = CurrentStudy.GageRR;
                Usl = CurrentStudy.Capability.USL;
                Lsl = CurrentStudy.Capability.LSL;
                NumSubgroups = CurrentStudy.Capability.NumSubgroups > 0 ? CurrentStudy.Capability.NumSubgroups : 5;
                SubgroupSize = CurrentStudy.Capability.SubgroupSize > 0 ? CurrentStudy.Capability.SubgroupSize : 15;
                SuiteSubgroupSize = SubgroupSize;
                SelectedWithinMethod = CurrentStudy.Capability.WithinMethod;
                PredictionHorizon = CurrentStudy.Trend.PredictionHorizon;

                // 5. Restore Trend Results & Parameters
                if (CurrentStudy.Trend != null)
                {
                    SuiteProcessTrend = CurrentStudy.Trend.ProcessTrendResult;
                    SuiteRqsTrend = CurrentStudy.Trend.RQSTrendResult;
                    SuiteHasTrendResults = SuiteProcessTrend != null || SuiteRqsTrend != null;

                    if (CurrentStudy.Trend.Target.HasValue)
                        Target = CurrentStudy.Trend.Target;
                }

                OnPropertyChanged(nameof(CurrentStudy));
                SyncModuleFlagsFromStudy();
                RefreshRecommendations();
                OnPropertyChanged(nameof(SubgroupTable));
                OnPropertyChanged(nameof(UnifiedTrendHistory));
                OnPropertyChanged(nameof(RqsReferencePoints));
                OnPropertyChanged(nameof(SuiteSampleSize));
                OnPropertyChanged(nameof(SuiteRqsReferenceDatasetSize));

                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,
                    new Action(() =>
                    {
                        PushToStudy();
                        AppState.CaptureSnapshot();
                    }));
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Suite_Ex_OnStudyRefreshed_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void RemoveSelectedTrendRecord()
        {
            if (SelectedTrendRow == null || CurrentStudy == null) return;

            DateTime targetDate = SelectedTrendRow.Date;

            bool confirmedDelete = ShowDestructiveConfirmation(
                LocalizedResourceHelper.GetString("Notif_Suite_ConfirmDeleteRecord_Title"),
                string.Format(
                    LocalizedResourceHelper.GetString("Notif_Suite_ConfirmDeleteRecord_Msg1"),
                    targetDate
                )
            );

            if (!confirmedDelete) return;

            UnifiedTrendHistory.Remove(SelectedTrendRow);
            SelectedTrendRow = null;

            SyncUnifiedHistoryToRecords();
            CurrentStudy.IsDirty = true;

            RecalculateTrendsFromHistory();
        }

        private void RecalculateTrendsFromHistory()
        {
            if (CurrentStudy == null || !IsTrendEnabled) return;

            bool hasValidHorizon = PredictionHorizon >= 1 && PredictionHorizon <= 31;

            bool hasProcData = hasValidHorizon &&
                               (IsCapabilityEnabled || IsBasicStatsEnabled) &&
                               TrendProcessRecords.Count >= 2 &&
                               TrendProcessRecords.Select(r => r.Date.Date).Distinct().Count() >= 2;

            bool hasRqsData = hasValidHorizon &&
                              IsRqsEnabled &&
                              TrendRqsRecords.Count >= 2 &&
                              TrendRqsRecords.Select(r => r.Date.Date).Distinct().Count() >= 2;

            if (hasProcData || hasRqsData)
            {
                try
                {
                    TrendEngine trendEngine = new();

                    SuiteProcessTrend = hasProcData
                        ? trendEngine.AnalyzeProcessPerformance(
                            TrendProcessRecords,
                            TrendProcessRecords.Max(x => x.Date).AddDays(PredictionHorizon),
                            Usl,
                            Lsl,
                            Target,
                            CurrentStudy.Trend.HalfLife,
                            CurrentStudy.Trend.ConfidenceMultiplier)
                        : null;

                    SuiteRqsTrend = hasRqsData
                        ? trendEngine.AnalyzeRQS(
                            TrendRqsRecords,
                            TrendRqsRecords.Max(x => x.Date).AddDays(PredictionHorizon),
                            CurrentStudy.Trend,
                            CurrentStudy.Trend.HalfLife,
                            CurrentStudy.Trend.ConfidenceMultiplier)
                        : null;

                    SuiteHasTrendResults = SuiteProcessTrend != null || SuiteRqsTrend != null;
                    CurrentStudy.Trend.ProcessTrendResult = SuiteProcessTrend;
                    CurrentStudy.Trend.RQSTrendResult = SuiteRqsTrend;
                    CurrentStudy.Trend.PredictionHorizon = PredictionHorizon;
                    RefreshRecommendations();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error updating trends automatically: {ex.Message}");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_Ex_ExecuteAutoSaveToTrend_Title"),
                        ex.Message
                    );
                }
            }
            else
            {
                SuiteProcessTrend = null;
                SuiteRqsTrend = null;
                SuiteHasTrendResults = false;
                CurrentStudy.Trend.ProcessTrendResult = null;
                CurrentStudy.Trend.RQSTrendResult = null;
                RefreshRecommendations();
            }
        }

        private void ExecuteAutoSaveToTrend()
        {
            if (CurrentStudy == null || !IsTrendEnabled) return;

            var flatValues = GetFlatValues();
            if (flatValues.Count == 0) return;

            DateTime targetDate = SuiteSuiteRecordDate.Date;
            string studyName = CurrentStudy.StudyName ?? "Suite Study";

            if (IsCapabilityEnabled && CurrentStudy.Capability.Result != null)
            {
                var oldProc = TrendProcessRecords.FirstOrDefault(r => r.Date.Date == targetDate);
                if (oldProc != null) TrendProcessRecords.Remove(oldProc);

                TrendProcessRecords.Add(new ProcessRecord
                {
                    StudyName = studyName,
                    Date = SuiteSuiteRecordDate,
                    Mean = CurrentStudy.Capability.Result.Mean,
                    StDev = CurrentStudy.Capability.Result.StandardDeviationOverall,
                    SampleSize = CurrentStudy.Capability.Result.TotalSampleSize
                });
            }

            if (IsRqsEnabled && CurrentStudy.Rqs.Result != null)
            {
                var oldRqs = TrendRqsRecords.FirstOrDefault(r => r.Date.Date == targetDate);
                if (oldRqs != null) TrendRqsRecords.Remove(oldRqs);

                TrendRqsRecords.Add(new RQSRecord
                {
                    StudyName = studyName,
                    Date = SuiteSuiteRecordDate,
                    RQS = CurrentStudy.Rqs.Result.RQSValue
                });
            }

            if (CurrentStudy.Trend != null)
            {
                CurrentStudy.Trend.ProcessRecords = new ObservableCollection<ProcessRecord>(TrendProcessRecords);
                CurrentStudy.Trend.RQSRecords = new ObservableCollection<RQSRecord>(TrendRqsRecords);
            }

            OnStudyRefreshed();

            if (PredictionHorizon < 1 || PredictionHorizon > 31) return;

            bool hasProcData = (IsCapabilityEnabled || IsBasicStatsEnabled) &&
                               TrendProcessRecords.Count >= 2 &&
                               TrendProcessRecords.Select(r => r.Date.Date).Distinct().Count() >= 2;

            bool hasRqsData = IsRqsEnabled &&
                              TrendRqsRecords.Count >= 2 &&
                              TrendRqsRecords.Select(r => r.Date.Date).Distinct().Count() >= 2;

            if (hasProcData || hasRqsData)
            {
                try
                {
                    TrendEngine trendEngine = new();

                    SuiteProcessTrend = hasProcData
                        ? trendEngine.AnalyzeProcessPerformance(
                            TrendProcessRecords,
                            TrendProcessRecords.Max(x => x.Date).AddDays(PredictionHorizon),
                            Usl,
                            Lsl,
                            Target,
                            CurrentStudy.Trend.HalfLife,
                            CurrentStudy.Trend.ConfidenceMultiplier)
                        : null;

                    SuiteRqsTrend = hasRqsData
                        ? trendEngine.AnalyzeRQS(
                            TrendRqsRecords,
                            TrendRqsRecords.Max(x => x.Date).AddDays(PredictionHorizon),
                            CurrentStudy.Trend,
                            CurrentStudy.Trend.HalfLife,
                            CurrentStudy.Trend.ConfidenceMultiplier)
                        : null;

                    RefreshRecommendations();
                    SuiteHasTrendResults = SuiteProcessTrend != null || SuiteRqsTrend != null;

                    CurrentStudy.Trend.ProcessTrendResult = SuiteProcessTrend;
                    CurrentStudy.Trend.RQSTrendResult = SuiteRqsTrend;
                    CurrentStudy.Trend.PredictionHorizon = PredictionHorizon;
                    CurrentStudy.Trend.HalfLife = CurrentStudy.Trend.HalfLife;
                    CurrentStudy.Trend.ConfidenceMultiplier = CurrentStudy.Trend.ConfidenceMultiplier;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Error updating trends automatically: {ex.Message}");
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Suite_Ex_ExecuteAutoSaveToTrend_Title"),
                        ex.Message
                    );
                }
            }
            else
            {
                SuiteProcessTrend = null;
                SuiteRqsTrend = null;
                SuiteHasTrendResults = false;
                RefreshRecommendations();
            }
        }

        #region Auditor Mode Payload Overrides

        protected override string BuildSpecificationLimitsText()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string unitSuffix = string.IsNullOrWhiteSpace(Units) ? string.Empty : $" {Units}";

            if (Lsl.HasValue && Usl.HasValue)
                return $"LSL: {Lsl.Value.ToString("0.###", inv)}{unitSuffix} | USL: {Usl.Value.ToString("0.###", inv)}{unitSuffix}";

            if (Usl.HasValue)
                return $"USL: {Usl.Value.ToString("0.###", inv)}{unitSuffix}";

            if (Lsl.HasValue)
                return $"LSL: {Lsl.Value.ToString("0.###", inv)}{unitSuffix}";

            return "Sin límites de especificación";
        }

        protected override string? GetDefaultTriggerEvent()
        {
            return SuiteRecommendations.FirstOrDefault()?.MainLine;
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
            if (CurrentStudy == null)
            {
                throw new InvalidOperationException("No Suite study is loaded.");
            }

            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var studiesDto = new SuiteStudiesDto();

            // 1. CAPABILITY SUB-STUDY
            if (IsCapabilityEnabled && CurrentStudy.Capability?.Result != null)
            {
                var r = CurrentStudy.Capability.Result;
                double minReq = CurrentStudy.Capability.minimumThreshold;

                var failed = new List<string>();
                if (r.Cpk.HasValue && r.Cpk.Value < minReq) failed.Add("Cpk");
                if (r.Ppk.HasValue && r.Ppk.Value < minReq) failed.Add("Ppk");

                studiesDto.Capability = new SuiteSubStudyDto
                {
                    Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
                    SampleSize = r.TotalSampleSize,
                    CalculatedMetrics = new Dictionary<string, object>
                    {
                        ["Cp"] = r.Cp.HasValue ? r.Cp.Value.ToString("F2", inv) : "N/A",
                        ["Cpk"] = r.Cpk.HasValue ? r.Cpk.Value.ToString("F2", inv) : "N/A",
                        ["Pp"] = r.Pp.HasValue ? r.Pp.Value.ToString("F2", inv) : "N/A",
                        ["Ppk"] = r.Ppk.HasValue ? r.Ppk.Value.ToString("F2", inv) : "N/A"
                    },
                    AcceptanceThresholds = new Dictionary<string, string>
                    {
                        ["Cpk"] = $">= {minReq.ToString("F2", inv)}",
                        ["Ppk"] = $">= {minReq.ToString("F2", inv)}"
                    },
                    FailedMetrics = failed
                };
            }

            // 2. RQS SUB-STUDY
            if (IsRqsEnabled && CurrentStudy.Rqs?.Result != null)
            {
                var r = CurrentStudy.Rqs.Result;
                double minReq = 0.85;

                var failed = new List<string>();
                if (r.RQSValue < minReq)
                {
                    failed.Add("RQS");
                }

                var levels = r.QuantileLevels?.Count > 0 ? r.QuantileLevels : CurrentStudy.Rqs.QuantileLevels;
                var weights = r.QuantileWeights?.Count > 0 ? r.QuantileWeights : CurrentStudy.Rqs.QuantileWeights;

                studiesDto.Rqs = new SuiteSubStudyDto
                {
                    Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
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

            // 3. TREND SUB-STUDY
            var procTrend = CurrentStudy.Trend?.ProcessTrendResult;
            var rqsTrend = CurrentStudy.Trend?.RQSTrendResult;

            if (IsTrendEnabled && (procTrend != null || rqsTrend != null))
            {
                var trendStudy = CurrentStudy.Trend!;
                double capMinReq = trendStudy.CapabilityMinimumThreshold;
                double rqsMinReq = trendStudy.RQSMinimumThreshold;

                var failed = new List<string>();
                var calculatedMetrics = new Dictionary<string, object>();
                var acceptanceThresholds = new Dictionary<string, string>();

                if (procTrend != null)
                {
                    calculatedMetrics["Predicted_Pp"] = procTrend.PredictedPp.HasValue
                        ? procTrend.PredictedPp.Value.ToString("F2", inv)
                        : "N/A";

                    calculatedMetrics["Predicted_Ppk"] = procTrend.PredictedPpk.HasValue
                        ? procTrend.PredictedPpk.Value.ToString("F2", inv)
                        : "N/A";

                    acceptanceThresholds["Predicted_Ppk"] = $">= {capMinReq.ToString("F2", inv)}";

                    if (procTrend.PredictedPpk.HasValue && procTrend.PredictedPpk.Value < capMinReq)
                    {
                        failed.Add("Predicted_Ppk");
                    }
                }

                if (rqsTrend != null)
                {
                    calculatedMetrics["Predicted_RQS"] = rqsTrend.PredictedValue.ToString("F2", inv);
                    acceptanceThresholds["Predicted_RQS"] = $">= {rqsMinReq.ToString("F2", inv)}";

                    if (rqsTrend.PredictedValue < rqsMinReq)
                    {
                        failed.Add("Predicted_RQS");
                    }
                }

                int totalSampleSize = trendStudy.ProcessRecords?.Sum(p => p.SampleSize) ?? 0;
                if (totalSampleSize == 0 && trendStudy.RQSRecords != null)
                {
                    totalSampleSize = trendStudy.RQSRecords.Count;
                }

                var distinctDates = new HashSet<DateTime>();
                if (trendStudy.ProcessRecords != null)
                {
                    foreach (var p in trendStudy.ProcessRecords) distinctDates.Add(p.Date.Date);
                }
                if (trendStudy.RQSRecords != null)
                {
                    foreach (var r in trendStudy.RQSRecords) distinctDates.Add(r.Date.Date);
                }

                DateTime predictionDate = procTrend?.MeanTrend?.PredictionDate is DateTime pd && pd != default
                    ? pd
                    : (rqsTrend?.PredictionDate is DateTime rd && rd != default
                        ? rd
                        : trendStudy.PredictionDate);

                List<double>? trendQuantiles = null;
                string? trendQuantilesWeigh = null;
                if (rqsTrend != null && CurrentStudy.Rqs?.QuantileLevels?.Count > 0)
                {
                    trendQuantiles = CurrentStudy.Rqs.QuantileLevels.Select(q => Math.Round(q, 2)).ToList();
                    trendQuantilesWeigh = ResolveQuantileWeightLabel(
                        CurrentStudy.Rqs.QuantileLevels,
                        CurrentStudy.Rqs.QuantileWeights);
                }

                studiesDto.Trend = new SuiteSubStudyDto
                {
                    Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
                    SampleSize = totalSampleSize,
                    DaysRegistered = distinctDates.Count,
                    PredictionDay = predictionDate.ToString("dd/MMM/yy", inv),
                    QuantilesAnalyzed = trendQuantiles,
                    QuantilesWeigh = trendQuantilesWeigh,
                    CalculatedMetrics = calculatedMetrics,
                    AcceptanceThresholds = acceptanceThresholds,
                    FailedMetrics = failed
                };
            }

            if (studiesDto.Capability == null && studiesDto.Rqs == null && studiesDto.Trend == null)
            {
                throw new InvalidOperationException("Run at least one statistical analysis (Capability, RQS, or Trend) in the Suite before generating the Auditor Defense.");
            }

            bool hasSpecLimits = Usl.HasValue || Lsl.HasValue;

            string characteristicLabel = string.IsNullOrWhiteSpace(Characteristic)
                ? CurrentStudy.StudyName
                : (hasSpecLimits
                    ? $"{Characteristic.Trim()} ({BuildSpecificationLimitsText()})"
                    : Characteristic.Trim());

            return new StatisticalAnalysisDto
            {
                AnalysisType = "SUITE",
                CharacteristicEvaluated = characteristicLabel,
                SpecificationLimits = hasSpecLimits,
                Studies = studiesDto
            };
        }

        #endregion
    }
}