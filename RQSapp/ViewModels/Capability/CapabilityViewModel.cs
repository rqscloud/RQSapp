using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace RQSapp.ViewModels
{
    public partial class SubgroupHeader : ObservableObject
    {
        [ObservableProperty]
        private int index;

        [ObservableProperty]
        private string name = string.Empty;
    }

    public partial class CapabilityViewModel : StudyViewModelBase<CapabilityStudy>
    {
        private readonly MetadataTemplateService _templateService;
        private bool _isRefreshingData = false;

        public CapabilityViewModel(
            ApplicationStateService appState,
            ILicenseService licenseService,
            MetadataTemplateService templateService)
            : base(appState, licenseService, templateService)
        {
            _templateService = templateService;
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

            CurrentStudy.Measurements = ExtractMeasurementsFromTable();
            CurrentStudy.USL = Usl;
            CurrentStudy.LSL = Lsl;
            CurrentStudy.NumSubgroups = NumSubgroups;
            CurrentStudy.SubgroupSize = SubgroupSize;
            CurrentStudy.WithinMethod = WithinMethod;
        }

        // Subgroup Matrix Grid Storage
        [ObservableProperty]
        private DataTable subgroupTable = new();

        public ObservableCollection<SubgroupHeader> SubgroupHeaders { get; set; } = new();

        // Subgroup Configuration
        [ObservableProperty]
        private int numSubgroups = 5;

        [ObservableProperty]
        private int subgroupSize = 15;

        [ObservableProperty]
        private WithinStdDevMethod withinMethod = WithinStdDevMethod.Pooled;

        // Specification Limits
        [ObservableProperty]
        private double? lsl;

        [ObservableProperty]
        private double? usl;

        // Process Summary & Standard Deviations
        [ObservableProperty]
        private double mean;

        [ObservableProperty]
        private double median;

        [ObservableProperty]
        private double standardDeviationWithin;

        [ObservableProperty]
        private double standardDeviationOverall;

        // Within-Subgroup Capability Indices
        [ObservableProperty]
        private double? cp;

        [ObservableProperty]
        private double? cpk;

        [ObservableProperty]
        private double? cpu;

        [ObservableProperty]
        private double? cpl;

        // Overall Performance Indices
        [ObservableProperty]
        private double? pp;

        [ObservableProperty]
        private double? ppk;

        [ObservableProperty]
        private double? ppu;

        [ObservableProperty]
        private double? ppl;

        // Distribution Metrics & Quartiles
        [ObservableProperty]
        private double q1;

        [ObservableProperty]
        private double q3;

        [ObservableProperty]
        private int totalSampleSize;

        [ObservableProperty]
        private int numberOfSubgroups;

        [ObservableProperty]
        private int observedDefects;

        [ObservableProperty]
        private double expectedPPMWithin;

        [ObservableProperty]
        private double expectedPPMOverall;

        [ObservableProperty]
        private double[] histogramValues = [];

        // UI Display Controls
        [ObservableProperty]
        private bool showMean = true;

        [ObservableProperty]
        private bool showLSL = true;

        [ObservableProperty]
        private bool showUSL = true;

        [ObservableProperty]
        private bool showNormalDistribution = true;

        [ObservableProperty]
        private bool showQ1 = true;

        [ObservableProperty]
        private bool showMedian = true;

        [ObservableProperty]
        private bool showQ3 = true;

        [ObservableProperty]
        private bool showMeanIndicator = true;

        [ObservableProperty]
        private bool showCpIndicator = true;

        [ObservableProperty]
        private bool showCpkIndicator = true;

        [ObservableProperty]
        private bool showPpIndicator = true;

        [ObservableProperty]
        private bool showPpkIndicator = true;

        [ObservableProperty]
        private List<Recommendation> recommendations = new();

        private Window? GetActiveOwnerWindow()
        {
            return Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                   ?? Application.Current.MainWindow;
        }

        private void ShowDestructiveNotification(string title, string message)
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

        private void RefreshFromStudy()
        {
            if (CurrentStudy == null) return;

            if (!LicenseService.IsFeatureEnabled(LicenseFeature.CapabilityAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_Cap_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_Cap_FeatureLocked_Msg1")
                );
                return;
            }

            _isRefreshingData = true;

            try
            {
                Recommendations = new();

                Usl = CurrentStudy.USL;
                Lsl = CurrentStudy.LSL;
                NumSubgroups = CurrentStudy.NumSubgroups > 0 ? CurrentStudy.NumSubgroups : 10;
                SubgroupSize = CurrentStudy.SubgroupSize > 0 ? CurrentStudy.SubgroupSize : 5;
                WithinMethod = CurrentStudy.WithinMethod;

                Mean = 0;
                Median = 0;
                StandardDeviationWithin = 0;
                StandardDeviationOverall = 0;

                Cp = null;
                Cpk = null;
                Cpu = null;
                Cpl = null;

                Pp = null;
                Ppk = null;
                Ppu = null;
                Ppl = null;

                Q1 = 0;
                Q3 = 0;

                TotalSampleSize = 0;
                NumberOfSubgroups = 0;

                ObservedDefects = 0;
                ExpectedPPMWithin = 0;
                ExpectedPPMOverall = 0;

                HistogramValues = [];

                if (CurrentStudy.Measurements != null && CurrentStudy.Measurements.Count > 0)
                {
                    LoadMatrixFromMeasurements(CurrentStudy.Measurements);
                }
                else
                {
                    GenerateDataset();
                }

                if (CurrentStudy.Result != null)
                {
                    var r = CurrentStudy.Result;
                    Mean = r.Mean;
                    Median = r.Median;
                    StandardDeviationWithin = r.StandardDeviationWithin;
                    StandardDeviationOverall = r.StandardDeviationOverall;

                    Cp = r.Cp;
                    Cpk = r.Cpk;
                    Cpu = r.Cpu;
                    Cpl = r.Cpl;

                    Pp = r.Pp;
                    Ppk = r.Ppk;
                    Ppu = r.Ppu;
                    Ppl = r.Ppl;

                    Q1 = r.Q1;
                    Q3 = r.Q3;

                    TotalSampleSize = r.TotalSampleSize;
                    NumberOfSubgroups = r.NumberOfSubgroups;
                    ObservedDefects = r.ObservedDefects;
                    ExpectedPPMWithin = r.ExpectedPPMWithin;
                    ExpectedPPMOverall = r.ExpectedPPMOverall;

                    HistogramValues = ExtractMeasurementsFromTable().Select(x => x.Value).ToArray();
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
                    LocalizedResourceHelper.GetString("Notif_Cap_Ex_RefreshFromStudy_Title"),
                    ex.Message
                );
            }
            finally
            {
                _isRefreshingData = false;
            }
        }

        [RelayCommand]
        public void GenerateDataset()
        {
            if (NumSubgroups < 1 || SubgroupSize < 1 || NumSubgroups > 500 || SubgroupSize > 100)
            {
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidSubgroupDim_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidSubgroupDim_Msg1")
                    );
                }
                return;
            }

            var oldTable = SubgroupTable;
            var oldHeaders = SubgroupHeaders.ToList();

            SubgroupHeaders.Clear();
            var newTable = new DataTable();
            newTable.Columns.Add("Part Idx", typeof(int));

            // 1. Build columns, preserving existing custom header names
            for (int g = 1; g <= NumSubgroups; g++)
            {
                string headerName = (g - 1 < oldHeaders.Count && !string.IsNullOrWhiteSpace(oldHeaders[g - 1].Name))
                    ? oldHeaders[g - 1].Name
                    : $"Subgroup {g}";

                SubgroupHeaders.Add(new SubgroupHeader { Index = g, Name = headerName });
                newTable.Columns.Add(headerName, typeof(double));
            }

            // 2. Build rows, copying existing cell values where coordinates overlap
            for (int s = 1; s <= SubgroupSize; s++)
            {
                var row = newTable.NewRow();
                row[0] = s;

                int oldRowIdx = s - 1;
                bool hasOldRow = oldTable != null && oldRowIdx < oldTable.Rows.Count;

                for (int g = 1; g <= NumSubgroups; g++)
                {
                    if (hasOldRow && g < oldTable!.Columns.Count)
                    {
                        row[g] = oldTable.Rows[oldRowIdx][g];
                    }
                    else
                    {
                        row[g] = 0.0;
                    }
                }

                newTable.Rows.Add(row);
            }

            SubgroupTable = newTable;
            PushToStudy();

            if (!_isRefreshingData && CurrentStudy != null)
            {
                CurrentStudy.IsDirty = true;
            }
        }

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
        }

        private bool HasEmptyCells()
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

        private void UpdateStudyFromView()
        {
            if (CurrentStudy == null) return;

            CurrentStudy.Measurements = ExtractMeasurementsFromTable();
            CurrentStudy.USL = Usl;
            CurrentStudy.LSL = Lsl;
            CurrentStudy.NumSubgroups = NumSubgroups;
            CurrentStudy.SubgroupSize = SubgroupSize;
            CurrentStudy.WithinMethod = WithinMethod;
        }

        [RelayCommand]
        private void AnalyzeCapability()
        {
            try
            {
                if (!LicenseService.IsFeatureEnabled(LicenseFeature.CapabilityAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_FeatureLocked_Msg1")
                    );
                    return;
                }

                // 1. Validate Subgroup Configuration
                if (NumSubgroups < 1 || SubgroupSize < 1 || NumSubgroups > 500 || SubgroupSize > 100)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidSubgroupConfig_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidSubgroupConfig_Msg1")
                    );
                    return;
                }

                // 2. Validate Empty Cells
                if (HasEmptyCells())
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_IncompleteTable_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_IncompleteTable_Msg1")
                    );
                    return;
                }

                var measurements = ExtractMeasurementsFromTable();

                // 3. Validate Minimum Sample Size
                if (measurements.Count <= 2)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_InsufficientData_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_InsufficientData_Msg1")
                    );
                    return;
                }

                // 4. Validate All-Zero Dataset (Unedited Default Grid)
                if (measurements.All(m => m.Value == 0.0))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_AllZeros_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_AllZeros_Msg1")
                    );
                    return;
                }

                // 5. Validate Zero Variance (Constant Values)
                if (measurements.Select(m => m.Value).Distinct().Count() <= 1)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_ZeroVariation_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_ZeroVariation_Msg1")
                    );
                    return;
                }

                // 6. Validate Presence of Specification Limits
                if (!Usl.HasValue && !Lsl.HasValue)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_MissingSpecLimits_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_MissingSpecLimits_Msg1")
                    );
                    return;
                }

                // 7. Validate Specification Limits Order & Equality
                if (Usl.HasValue && Lsl.HasValue && Usl.Value <= Lsl.Value)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_WrongSpecLimits_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_WrongSpecLimits_Msg1")
                    );
                    return;
                }

                // 8. Validate Alpha Significance Level
                double alpha = CurrentStudy?.Alpha ?? 0.05;
                if (double.IsNaN(alpha) || double.IsInfinity(alpha) || alpha <= 0.0 || alpha >= 1.0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidAlpha_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_InvalidAlpha_Msg1")
                    );
                    return;
                }

                // 9. Low Data Warning
                if (measurements.Count <= 15)
                {
                    var lowDataWarnWin = new NotificationWindow(
                        LocalizedResourceHelper.GetString("Notif_Cap_LowDataWarning_Title"),
                        LocalizedResourceHelper.GetString("Notif_Cap_LowDataWarning_Msg1"),
                        NotificationType.Warning,
                        showCancelButton: true
                    );

                    lowDataWarnWin.Owner = GetActiveOwnerWindow();

                    bool? userConfirmed = lowDataWarnWin.ShowDialog();
                    if (userConfirmed != true)
                    {
                        return;
                    }
                }

                UpdateStudyFromView();

                // Retrieve Normality settings from CurrentStudy with standard fallbacks
                bool performNormalityCheck = CurrentStudy?.AutomaticNormalityCheck ?? true;
                NormalityTest normalityTest = CurrentStudy?.NormalityTest ?? NormalityTest.AndersonDarling;

                // Safety check: ensure NormalityTest does not pass 'None' to the engine
                if (normalityTest.ToString().Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    normalityTest = NormalityTest.AndersonDarling;
                }

                // Call updated engine signature
                CapabilityEngine engine = new();
                var result = engine.Analyze(
                    measurements,
                    Usl,
                    Lsl,
                    WithinMethod,
                    performNormalityCheck,
                    normalityTest,
                    alpha
                );

                CurrentStudy.Result = result;

                CurrentStudy.recommendations = CapabilityRecommendationEngine.GetCapabilityRecommendations(
                    result,
                    CurrentStudy,
                    LocalizedResourceHelper.GetString
                );

                Recommendations = CurrentStudy.recommendations;

                //var firstRec = CurrentStudy.recommendations?.FirstOrDefault();
                //if (firstRec != null)
                //{
                //    MessageBox.Show(
                //        $"MainLine: {firstRec.MainLine}\n" +
                //        $"SuppLine 1: {firstRec.SupportingLines.FirstOrDefault()}",
                //        "3. ViewModel Result Debug"
                //    );
                //}

                if (!_isRefreshingData && CurrentStudy != null)
                {
                    CurrentStudy.IsDirty = true;
                }

                Mean = result.Mean;
                Median = result.Median;
                StandardDeviationWithin = result.StandardDeviationWithin;
                StandardDeviationOverall = result.StandardDeviationOverall;

                Cp = result.Cp;
                Cpk = result.Cpk;
                Cpu = result.Cpu;
                Cpl = result.Cpl;

                Pp = result.Pp;
                Ppk = result.Ppk;
                Ppu = result.Ppu;
                Ppl = result.Ppl;

                Lsl = result.LSL;
                Usl = result.USL;

                Q1 = result.Q1;
                Q3 = result.Q3;

                TotalSampleSize = result.TotalSampleSize;
                NumberOfSubgroups = result.NumberOfSubgroups;
                ObservedDefects = result.ObservedDefects;
                ExpectedPPMWithin = result.ExpectedPPMWithin;
                ExpectedPPMOverall = result.ExpectedPPMOverall;

                HistogramValues = measurements.Select(m => m.Value).ToArray();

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
                    LocalizedResourceHelper.GetString("Notif_Cap_Ex_AnalyzeCapability_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void PlayCapabilityHelpVideo()
        {
            Window videoWindow = new Window
            {
                Title = "Capability Indices",
                Width = 800,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = System.Windows.Media.Brushes.Black,
                Content = new MediaElement
                {
                    Source = new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media/CapabilityIndeces_Video.mp4")),
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Stop
                }
            };

            videoWindow.Loaded += (s, e) => ((MediaElement)videoWindow.Content).Play();
            videoWindow.ShowDialog();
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
            return CurrentStudy?.recommendations?.FirstOrDefault()?.MainLine;
        }

        protected override StatisticalAnalysisDto BuildStatisticalAnalysisPayload()
        {
            if (CurrentStudy?.Result == null)
            {
                throw new InvalidOperationException("Run the Capability analysis before generating the Auditor Defense.");
            }

            var r = CurrentStudy.Result;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double minReq = CurrentStudy.minimumThreshold;

            var failed = new List<string>();
            if (r.Cpk.HasValue && r.Cpk.Value < minReq) failed.Add("Cpk");
            if (r.Ppk.HasValue && r.Ppk.Value < minReq) failed.Add("Ppk");

            string characteristicLabel = string.IsNullOrWhiteSpace(Characteristic)
                ? CurrentStudy.StudyName
                : $"{Characteristic} ({BuildSpecificationLimitsText()})";

            return new StatisticalAnalysisDto
            {
                AnalysisType = "CAPABILITY",
                Status = failed.Count == 0 ? "APROBADO" : "FALLADO",
                CharacteristicEvaluated = characteristicLabel,
                SampleSize = r.TotalSampleSize,
                SpecificationLimits = r.USL.HasValue || r.LSL.HasValue,
                CalculatedMetrics = new Dictionary<string, object>
                {
                    ["Cp"] = r.Cp.HasValue ? Math.Round(r.Cp.Value, 2) : "N/A",
                    ["Cpk"] = r.Cpk.HasValue ? Math.Round(r.Cpk.Value, 2) : "N/A",
                    ["Pp"] = r.Pp.HasValue ? Math.Round(r.Pp.Value, 2) : "N/A",
                    ["Ppk"] = r.Ppk.HasValue ? Math.Round(r.Ppk.Value, 2) : "N/A"
                },
                AcceptanceThresholds = new Dictionary<string, string>
                {
                    ["Cpk"] = $">= {minReq.ToString("F2", inv)}",
                    ["Ppk"] = $">= {minReq.ToString("F2", inv)}"
                },
                FailedMetrics = failed
            };
        }

        #endregion
    }
}