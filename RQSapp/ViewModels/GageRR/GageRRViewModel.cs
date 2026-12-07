using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Engines;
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
using System.Linq;
using System.Windows;
using static RQSapp.Core.Models.GageRrResult;

namespace RQSapp.ViewModels.GageRR
{
    public partial class GageRRViewModel : StudyViewModelBase<GageRrStudy>
    {
        private readonly MetadataTemplateService _templateService;
        private bool _isRefreshingData = false;

        public GageRRViewModel(
            ApplicationStateService appState,
            ILicenseService licenseService,
            MetadataTemplateService templateService)
            : base(appState, licenseService, templateService)
        {
            _templateService = templateService;

            // Initialize default grid layout (3 Operators, 10 Parts, 3 Repetitions)
            GenerateStructure();
        }

        public IEnumerable<GageRrType> AvailableGageTypes =>
            Enum.GetValues(typeof(GageRrType)).Cast<GageRrType>();

        public IEnumerable<PoolingPolicy> AvailablePoolingPolicies =>
            Enum.GetValues(typeof(PoolingPolicy)).Cast<PoolingPolicy>();

        #region Matrix Structure Properties (N, M, K)

        [ObservableProperty]
        private int numOperators = 3;

        [ObservableProperty]
        private int numParts = 10;

        [ObservableProperty]
        private int numRepetitions = 3;

        public ObservableCollection<OperatorSheet> OperatorSheets { get; set; } = new();

        #endregion

        #region Study Configuration Properties

        [ObservableProperty]
        private GageRrType gageType = GageRrType.Crossed;

        [ObservableProperty]
        private PoolingPolicy interactionPolicy = PoolingPolicy.AutoByAlpha;

        [ObservableProperty]
        private double alphaPooling = 0.05;

        [ObservableProperty]
        private double multiplier = 6.0;

        [ObservableProperty]
        private double targetThreshold = 10.0;

        [ObservableProperty]
        private double minimumThreshold = 30.0;

        [ObservableProperty]
        private double? usl;

        [ObservableProperty]
        private double? lsl;

        [ObservableProperty]
        private OperatorSheet? selectedOperatorSheet;

        [ObservableProperty]
        private int measurementCount;

        #endregion

        #region Analysis Results Properties (ObservableCollections for WPF DataGrids)

        [ObservableProperty]
        private bool isInteractionPooled;

        [ObservableProperty]
        private int numberOfDistinctCategories;

        [ObservableProperty]
        private double totalGageRrStdDev;

        [ObservableProperty]
        private double partToPartStdDev;

        [ObservableProperty]
        private double totalStdDev;

        [ObservableProperty]
        private string acceptanceStatus = string.Empty;

        // Dual Summary Percentages (Nullable to allow '-' fallback when USL/LSL missing)
        [ObservableProperty]
        private double percentGageRrStudyVar;

        [ObservableProperty]
        private double? percentGageRrTolerance;

        [ObservableProperty]
        private double percentRepeatabilityStudyVar;

        [ObservableProperty]
        private double? percentRepeatabilityTolerance;

        [ObservableProperty]
        private double percentReproducibilityStudyVar;

        [ObservableProperty]
        private double? percentReproducibilityTolerance;

        [ObservableProperty]
        private double percentPartToPartStudyVar;

        [ObservableProperty]
        private double? percentPartToPartTolerance;

        [ObservableProperty]
        private int ndcTotalVar;

        [ObservableProperty]
        private int? ndcTolerance;

        [ObservableProperty]
        private ObservableCollection<AnovaRow> anovaTable = new();

        [ObservableProperty]
        private ObservableCollection<VarianceComponentRow> varianceComponents = new();

        public ObservableCollection<GageMeasurement> Measurements { get; set; } = new();

        [ObservableProperty]
        private ObservableCollection<SubgroupPoint> subgroupPoints = new();

        [ObservableProperty]
        private GageControlChartLimits controlLimits = new();

        [ObservableProperty]
        private ObservableCollection<CellBoxPlotStats> boxPlotData = new();

        [ObservableProperty]
        private ObservableCollection<OperatorPartMean> interactionMeans = new();

        [ObservableProperty]
        private bool supportsInteractionPlot = true;

        [ObservableProperty]
        private ObservableCollection<OperatorSelectionItem> operatorSelections = new();

        [ObservableProperty]
        private ObservableCollection<Recommendation> recommendations = new();

        #endregion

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

        private bool ShowWarningConfirmation(string title, string message)
        {
            var win = new NotificationWindow(title, message, NotificationType.Warning, showCancelButton: true);
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        protected override void OnStudyInitialized() => OnStudyRefreshed();

        protected override void OnStudyRefreshed() => RefreshFromStudy();

        [RelayCommand]
        public void GenerateStructure()
        {
            if (NumOperators < 1 || NumParts < 1 || NumRepetitions < 1 ||
                NumOperators > 50 || NumParts > 500 || NumRepetitions > 50)
            {
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidMatrixDim_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidMatrixDim_Msg1")
                    );
                }
                return;
            }

            var oldSheets = OperatorSheets.ToList();
            string? previousSelectedOperator = SelectedOperatorSheet?.OperatorName;

            OperatorSheets.Clear();

            for (int op = 1; op <= NumOperators; op++)
            {
                var oldSheet = (op - 1 < oldSheets.Count) ? oldSheets[op - 1] : null;
                var oldTable = oldSheet?.DataSheet;

                if (oldTable != null)
                {
                    foreach (DataRow oldRow in oldTable.Rows)
                    {
                        if (oldRow.RowState == DataRowState.Modified || oldRow.HasVersion(DataRowVersion.Proposed))
                        {
                            oldRow.EndEdit();
                        }
                    }
                }

                string operatorName = !string.IsNullOrWhiteSpace(oldSheet?.OperatorName)
                    ? oldSheet.OperatorName
                    : $"Operator {op}";

                var newTable = new DataTable();
                newTable.Columns.Add("Part", typeof(string));

                for (int k = 1; k <= NumRepetitions; k++)
                {
                    newTable.Columns.Add($"Trial {k}", typeof(double));
                }

                for (int p = 1; p <= NumParts; p++)
                {
                    var row = newTable.NewRow();
                    int oldRowIdx = p - 1;
                    bool hasOldRow = oldTable != null && oldRowIdx < oldTable.Rows.Count;

                    string? existingPartName = hasOldRow && oldTable!.Columns.Contains("Part")
                        ? oldTable.Rows[oldRowIdx]["Part"]?.ToString()
                        : null;

                    row["Part"] = !string.IsNullOrWhiteSpace(existingPartName)
                        ? existingPartName
                        : $"Part {p}";

                    for (int k = 1; k <= NumRepetitions; k++)
                    {
                        string colName = $"Trial {k}";
                        if (hasOldRow && oldTable!.Columns.Contains(colName) &&
                            oldTable.Rows[oldRowIdx][colName] != DBNull.Value)
                        {
                            row[colName] = oldTable.Rows[oldRowIdx][colName];
                        }
                        else
                        {
                            row[colName] = 0.0;
                        }
                    }

                    newTable.Rows.Add(row);
                }

                OperatorSheets.Add(new OperatorSheet
                {
                    OperatorName = operatorName,
                    DataSheet = newTable
                });
            }

            SelectedOperatorSheet = OperatorSheets.FirstOrDefault(s => s.OperatorName == previousSelectedOperator)
                                    ?? OperatorSheets.FirstOrDefault();

            if (!_isRefreshingData && CurrentStudy != null)
            {
                PushToStudy();
                CurrentStudy.IsDirty = true;
            }
        }

        public void LoadDataIntoOperatorSheet(OperatorSheet sheet, DataTable importedData)
        {
            if (sheet == null || importedData == null || importedData.Rows.Count == 0) return;

            int importedParts = importedData.Rows.Count;
            int importedReps = importedData.Columns.Count;

            // Remember which operator tab was targeted before GenerateStructure() rebuilds the collection
            int sheetIndex = OperatorSheets.IndexOf(sheet);

            if (importedParts != NumParts || importedReps != NumRepetitions)
            {
                NumParts = importedParts;
                NumRepetitions = importedReps;
                GenerateStructure();

                // Re-grab the newly created OperatorSheet instance
                if (sheetIndex >= 0 && sheetIndex < OperatorSheets.Count)
                {
                    sheet = OperatorSheets[sheetIndex];
                }
                else
                {
                    sheet = SelectedOperatorSheet;
                }
            }

            if (sheet?.DataSheet == null) return;

            int rowsToFill = Math.Min(importedParts, sheet.DataSheet.Rows.Count);
            int colsToFill = Math.Min(importedReps, sheet.DataSheet.Columns.Count - 1);

            for (int r = 0; r < rowsToFill; r++)
            {
                for (int c = 0; c < colsToFill; c++)
                {
                    if (double.TryParse(importedData.Rows[r][c]?.ToString(), out double val))
                    {
                        sheet.DataSheet.Rows[r][c + 1] = val;
                    }
                }
            }

            if (CurrentStudy != null)
            {
                PushToStudy();
                CurrentStudy.IsDirty = true;
            }
        }

        public override void PushToStudy()
        {
            if (CurrentStudy == null) return;

            // 1. Save Study Configurations
            CurrentStudy.GageType = GageType;
            CurrentStudy.InteractionPolicy = InteractionPolicy;
            CurrentStudy.AlphaPooling = AlphaPooling;
            CurrentStudy.Multiplier = Multiplier;
            CurrentStudy.TargetThreshold = TargetThreshold;
            CurrentStudy.MinimumThreshold = MinimumThreshold;
            CurrentStudy.USL = Usl;
            CurrentStudy.LSL = Lsl;

            // 2. Save Matrix Dimensions
            CurrentStudy.NumOperators = NumOperators;
            CurrentStudy.NumParts = NumParts;
            CurrentStudy.NumRepetitions = NumRepetitions;

            // 3. Extract Grid Measurements from DataTables
            UpdateMeasurementsFromSheets();

            // 4. Assign Measurements collection to CurrentStudy
            CurrentStudy.Measurements = Measurements.ToList();
        }

        public void RefreshFromStudy()
        {
            if (CurrentStudy == null) return;

            if (!LicenseService.IsFeatureEnabled(LicenseFeature.GageRRAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_GageRR_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_GageRR_FeatureLocked_Msg1")
                );
                return;
            }

            _isRefreshingData = true;

            try
            {
                Recommendations = new();

                AnovaTable.Clear();
                VarianceComponents.Clear();

                // 1. Restore Configurations
                GageType = CurrentStudy.GageType;
                InteractionPolicy = CurrentStudy.InteractionPolicy;
                AlphaPooling = CurrentStudy.AlphaPooling;
                Multiplier = CurrentStudy.Multiplier;
                TargetThreshold = CurrentStudy.TargetThreshold;
                MinimumThreshold = CurrentStudy.MinimumThreshold;
                Usl = CurrentStudy.USL;
                Lsl = CurrentStudy.LSL;

                // 2. Restore Matrix Dimensions
                if (CurrentStudy.NumOperators > 0) NumOperators = CurrentStudy.NumOperators;
                if (CurrentStudy.NumParts > 0) NumParts = CurrentStudy.NumParts;
                if (CurrentStudy.NumRepetitions > 0) NumRepetitions = CurrentStudy.NumRepetitions;

                // 3. Generate DataGrid UI Table Structure
                GenerateStructure();

                // 4. Populate Saved Cell Values into DataGrids
                if (CurrentStudy.Measurements != null && CurrentStudy.Measurements.Count > 0)
                {
                    PopulateSheetsFromMeasurements(CurrentStudy.Measurements);
                    UpdateMeasurementsFromSheets();
                }

                // 5. Restore Results
                if (CurrentStudy.Result != null)
                {
                    MapResultsToViewModel(CurrentStudy.Result);
                }

                CurrentStudy.IsDirty = false;

                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,
                    new Action(() =>
                    {
                        AppState.CaptureSnapshot(CurrentStudy);
                    }));
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_GageRR_Ex_RefreshFromStudy_Title"),
                    ex.Message
                );
            }
            finally
            {
                _isRefreshingData = false;
            }
        }

        private void UpdateMeasurementsFromSheets()
        {
            Measurements.Clear();

            foreach (var sheet in OperatorSheets)
            {
                if (sheet.DataSheet == null) continue;

                // Force-commit active row edits in WPF DataGrid
                foreach (System.Data.DataRow row in sheet.DataSheet.Rows)
                {
                    if (row.RowState == System.Data.DataRowState.Modified || row.HasVersion(System.Data.DataRowVersion.Proposed))
                    {
                        row.EndEdit();
                    }
                }

                string opName = sheet.OperatorName;

                for (int r = 0; r < sheet.DataSheet.Rows.Count; r++)
                {
                    var row = sheet.DataSheet.Rows[r];
                    string partName = row["Part"]?.ToString() ?? $"Part {r + 1}";

                    for (int k = 1; k <= NumRepetitions; k++)
                    {
                        string colName = $"Trial {k}";
                        if (sheet.DataSheet.Columns.Contains(colName))
                        {
                            var cellVal = row[colName];

                            if (cellVal != null && cellVal != DBNull.Value)
                            {
                                double val = 0.0;
                                bool parsed = false;

                                if (cellVal is double dVal)
                                {
                                    val = dVal;
                                    parsed = true;
                                }
                                else if (cellVal is int iVal)
                                {
                                    val = iVal;
                                    parsed = true;
                                }
                                else
                                {
                                    string strVal = cellVal.ToString() ?? "";
                                    parsed = double.TryParse(strVal, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out val) ||
                                             double.TryParse(strVal, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.CurrentCulture, out val);
                                }

                                if (parsed)
                                {
                                    Measurements.Add(new GageMeasurement
                                    {
                                        Operator = opName,
                                        Part = partName,
                                        Trial = k,
                                        Value = val
                                    });
                                }
                            }
                        }
                    }
                }
            }

            MeasurementCount = Measurements.Count;
        }

        private bool HasEmptyOrMissingCells()
        {
            if (OperatorSheets == null || OperatorSheets.Count == 0)
                return true;

            foreach (var sheet in OperatorSheets)
            {
                if (sheet.DataSheet == null || sheet.DataSheet.Rows.Count == 0)
                    return true;

                for (int r = 0; r < sheet.DataSheet.Rows.Count; r++)
                {
                    var row = sheet.DataSheet.Rows[r];
                    for (int k = 1; k <= NumRepetitions; k++)
                    {
                        string colName = $"Trial {k}";
                        if (!sheet.DataSheet.Columns.Contains(colName))
                            return true;

                        var rawVal = row[colName];
                        if (rawVal == null || rawVal == DBNull.Value || string.IsNullOrWhiteSpace(rawVal.ToString()))
                            return true;
                    }
                }
            }

            return false;
        }

        private void PopulateSheetsFromMeasurements(List<GageMeasurement> measurements)
        {
            if (measurements == null || measurements.Count == 0) return;

            var opGroups = measurements.GroupBy(m => m.Operator).ToList();

            for (int i = 0; i < Math.Min(OperatorSheets.Count, opGroups.Count); i++)
            {
                var sheet = OperatorSheets[i];
                var group = opGroups[i];

                sheet.OperatorName = group.Key;

                foreach (var m in group)
                {
                    System.Data.DataRow? targetRow = null;

                    for (int r = 0; r < sheet.DataSheet.Rows.Count; r++)
                    {
                        if (sheet.DataSheet.Rows[r]["Part"]?.ToString() == m.Part)
                        {
                            targetRow = sheet.DataSheet.Rows[r];
                            break;
                        }
                    }

                    if (targetRow == null && int.TryParse(m.Part.Replace("Part", "").Trim(), out int partIdx) && partIdx > 0 && partIdx <= sheet.DataSheet.Rows.Count)
                    {
                        targetRow = sheet.DataSheet.Rows[partIdx - 1];
                    }

                    if (targetRow != null)
                    {
                        string colName = $"Trial {m.Trial}";
                        if (sheet.DataSheet.Columns.Contains(colName))
                        {
                            targetRow[colName] = m.Value;
                        }
                    }
                }

                sheet.DataSheet.AcceptChanges();
            }
        }

        [RelayCommand]
        private void AnalyzeGageRR()
        {
            try
            {
                // 1. License Check
                if (!LicenseService.IsFeatureEnabled(LicenseFeature.GageRRAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_FeatureLocked_Msg1")
                    );
                    return;
                }

                // 2. Hard Matrix Bounds & Minimum Repetitions Check
                if (NumOperators < 1 || NumParts < 1 || NumRepetitions < 2 ||
                    NumOperators > 50 || NumParts > 500 || NumRepetitions > 50)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidAnalysisDim_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidAnalysisDim_Msg1")
                    );
                    return;
                }

                // 3. Duplicate or Blank Operator Names Check
                var normalizedOperatorNames = OperatorSheets
                    .Select(s => s.OperatorName?.Trim() ?? string.Empty)
                    .ToList();

                if (normalizedOperatorNames.Any(string.IsNullOrWhiteSpace) ||
                    normalizedOperatorNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalizedOperatorNames.Count)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidOperatorNames_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidOperatorNames_Msg1")
                    );
                    return;
                }

                UpdateMeasurementsFromSheets();

                // 4. Empty / Missing Cells & Unbalanced Design Check
                int expectedTotalMeasurements = NumOperators * NumParts * NumRepetitions;
                if (HasEmptyOrMissingCells() || Measurements.Count != expectedTotalMeasurements)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_IncompleteData_Title"),
                        string.Format(
                            LocalizedResourceHelper.GetString("Notif_GageRR_IncompleteData_Msg1"),
                            expectedTotalMeasurements,
                            Measurements.Count
                        )
                    );
                    return;
                }

                // 5. Minimum Sample Size Check
                if (Measurements.Count < 4)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InsufficientData_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InsufficientData_Msg1")
                    );
                    return;
                }

                // 6. All-Zero Dataset Check (Unedited Default Grid)
                if (Measurements.All(m => m.Value == 0.0))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_AllZeros_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_AllZeros_Msg1")
                    );
                    return;
                }

                // 7. Zero Total Variance Check (Constant Data)
                if (Measurements.Select(m => m.Value).Distinct().Count() <= 1)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_ZeroTotalVariation_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_ZeroTotalVariation_Msg1")
                    );
                    return;
                }

                // 8. Specification Limits Check (Optional in Gage R&R; both must be provided if used, and USL > LSL)
                if (Usl.HasValue != Lsl.HasValue)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_IncompleteSpecLimits_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_IncompleteSpecLimits_Msg1")
                    );
                    return;
                }

                if (Usl.HasValue && Lsl.HasValue)
                {
                    double uslVal = Usl.Value;
                    double lslVal = Lsl.Value;

                    // Guard against NaN / Infinity and floating-point equality (USL <= LSL)
                    double scale = Math.Max(Math.Abs(uslVal), Math.Abs(lslVal));
                    double epsilon = Math.Max(1e-12, 1e-9 * scale);

                    if (double.IsNaN(uslVal) || double.IsInfinity(uslVal) ||
                        double.IsNaN(lslVal) || double.IsInfinity(lslVal) ||
                        (uslVal - lslVal) <= epsilon)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_GageRR_WrongSpecLimits_Title"),
                            LocalizedResourceHelper.GetString("Notif_GageRR_WrongSpecLimits_Msg1")
                        );
                        return;
                    }
                }

                // 9. Alpha Pooling Significance Check
                if (double.IsNaN(AlphaPooling) || double.IsInfinity(AlphaPooling) || AlphaPooling <= 0.0 || AlphaPooling >= 1.0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidAlphaPooling_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidAlphaPooling_Msg1")
                    );
                    return;
                }

                // 10. Acceptance Thresholds Check
                if (double.IsNaN(TargetThreshold) || double.IsNaN(MinimumThreshold) ||
                    TargetThreshold <= 0.0 || MinimumThreshold >= 100.0 || TargetThreshold >= MinimumThreshold)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidThresholds_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_InvalidThresholds_Msg1")
                    );
                    return;
                }

                // 11. Single-Operator / Single-Part Design Warning (Repeatability-only or Reproducibility-only check)
                if (NumOperators < 2 || NumParts < 2)
                {
                    bool proceedSingleDesign = ShowWarningConfirmation(
                        LocalizedResourceHelper.GetString("Notif_GageRR_LimitedDesignWarning_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_LimitedDesignWarning_Msg1")
                    );
                    if (!proceedSingleDesign) return;
                }

                // 12. Zero Within-Cell Variance Warning (All repeated trials identical for every Operator-Part pair)
                bool allCellsZeroVariance = Measurements
                    .GroupBy(m => new { m.Operator, m.Part })
                    .All(g => g.Select(x => x.Value).Distinct().Count() <= 1);

                if (allCellsZeroVariance)
                {
                    bool proceedZeroRepeatability = ShowWarningConfirmation(
                        LocalizedResourceHelper.GetString("Notif_GageRR_ZeroRepeatabilityWarning_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageRR_ZeroRepeatabilityWarning_Msg1")
                    );
                    if (!proceedZeroRepeatability) return;
                }

                PushToStudy();

                GageRrEngine engine = new();
                var result = engine.Analyze(
                    Measurements,
                    GageType,
                    InteractionPolicy,
                    AlphaPooling,
                    Multiplier,
                    TargetThreshold,
                    MinimumThreshold,
                    Usl,
                    Lsl);

                CurrentStudy.Result = result;

                if (!_isRefreshingData && CurrentStudy != null)
                {
                    CurrentStudy.IsDirty = true;
                }

                MapResultsToViewModel(result);
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_GageRR_Ex_AnalyzeGageRR_Title"),
                    ex.Message
                );
            }
        }

        private void MapResultsToViewModel(GageRrResult result)
        {
            // Re-instantiate ObservableCollections so WPF DataGrid receives direct change notification
            AnovaTable = new ObservableCollection<AnovaRow>(result.AnovaTable ?? Enumerable.Empty<AnovaRow>());
            VarianceComponents = new ObservableCollection<VarianceComponentRow>(result.VarianceComponents ?? Enumerable.Empty<VarianceComponentRow>());

            NumberOfDistinctCategories = result.NumberOfDistinctCategories;
            TotalGageRrStdDev = result.TotalGageRrStdDev;
            PartToPartStdDev = result.PartToPartStdDev;
            TotalStdDev = result.TotalStdDev;
            IsInteractionPooled = result.IsInteractionPooled;
            PercentGageRrStudyVar = result.PercentGageRrStudyVar;
            AcceptanceStatus = result.AcceptanceStatus;
            NdcTotalVar = result.NumberOfDistinctCategories;
            NdcTolerance = result.NdcTolerance;
            SubgroupPoints = new ObservableCollection<SubgroupPoint>(result.SubgroupPoints ?? Enumerable.Empty<SubgroupPoint>());
            ControlLimits = result.ControlLimits ?? new GageControlChartLimits();
            BoxPlotData = new ObservableCollection<CellBoxPlotStats>(result.BoxPlotData ?? Enumerable.Empty<CellBoxPlotStats>());
            InteractionMeans = new ObservableCollection<OperatorPartMean>(result.InteractionMeans ?? Enumerable.Empty<OperatorPartMean>());
            SupportsInteractionPlot = result.SupportsInteractionPlot;

            bool hasToleranceData = Usl.HasValue && Lsl.HasValue;

            if (CurrentStudy != null)
            {
                CurrentStudy.RRrecommendations = GageRrRecommendationEngine.GetGageRrRecommendations(result, CurrentStudy, LocalizedResourceHelper.GetString);
                Recommendations = new ObservableCollection<Recommendation>(CurrentStudy.RRrecommendations ?? Enumerable.Empty<Recommendation>());
            }

            // Extract dual summary percentages from Variance Components
            if (VarianceComponents.Count > 0)
            {
                var grrRow = VarianceComponents.FirstOrDefault(r =>
                    r.Source.Contains("Gage R&R", StringComparison.OrdinalIgnoreCase) ||
                    r.Source.Contains("Gage RR", StringComparison.OrdinalIgnoreCase));
                var evRow = VarianceComponents.FirstOrDefault(r =>
                    r.Source.Contains("Repeatability", StringComparison.OrdinalIgnoreCase));
                var avRow = VarianceComponents.FirstOrDefault(r =>
                    r.Source.Contains("Reproducibility", StringComparison.OrdinalIgnoreCase));
                var pvRow = VarianceComponents.FirstOrDefault(r =>
                    r.Source.Contains("Part-to-Part", StringComparison.OrdinalIgnoreCase) ||
                    r.Source.Contains("Part To Part", StringComparison.OrdinalIgnoreCase));
                PercentGageRrStudyVar = grrRow?.PercentStudyVar ?? result.PercentGageRrStudyVar;
                PercentGageRrTolerance = hasToleranceData ? grrRow?.PercentTolerance : null;

                PercentRepeatabilityStudyVar = evRow?.PercentStudyVar ?? 0;
                PercentRepeatabilityTolerance = hasToleranceData ? evRow?.PercentTolerance : null;

                PercentReproducibilityStudyVar = avRow?.PercentStudyVar ?? 0;
                PercentReproducibilityTolerance = hasToleranceData ? avRow?.PercentTolerance : null;

                PercentPartToPartStudyVar = pvRow?.PercentStudyVar ?? 0;
                PercentPartToPartTolerance = hasToleranceData ? pvRow?.PercentTolerance : null;

                var currentOps = result.SubgroupPoints?.Select(p => p.Operator).Distinct().ToList() ?? new List<string>();
                var existingSel = OperatorSelections.ToDictionary(o => o.Name, o => o.IsSelected);

                OperatorSelections.Clear();
                foreach (var op in currentOps)
                {
                    var item = new OperatorSelectionItem
                    {
                        Name = op,
                        IsSelected = existingSel.TryGetValue(op, out bool sel) ? sel : true
                    };
                    item.PropertyChanged += (s, e) => OnPropertyChanged(nameof(OperatorSelections));
                    OperatorSelections.Add(item);
                }
            }
            else
            {
                PercentGageRrTolerance = null;
                PercentRepeatabilityTolerance = null;
                PercentReproducibilityTolerance = null;
                PercentPartToPartTolerance = null;
            }
        }
    }
}