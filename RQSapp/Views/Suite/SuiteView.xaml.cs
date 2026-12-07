using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using RQSapp.Views.Reports;
using RQSapp.Views.RQS;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class SuiteView : Page
    {
        public SuiteView()
        {
            InitializeComponent();

            var vm = App.ServiceProvider.GetRequiredService<SuiteViewModel>();
            DataContext = vm;

            // 1. Property and Global Theme Change Listeners
            vm.PropertyChanged += Vm_PropertyChanged;
            ThemeManager.ThemeChanged += RefreshAllPlots;

            // 2. Memory leak cleanup on view unload
            Unloaded += (s, e) =>
            {
                ThemeManager.ThemeChanged -= RefreshAllPlots;
                vm.PropertyChanged -= Vm_PropertyChanged;
            };

            // 3. Initial rendering & dynamic column construction
            BuildDataGridColumns();
            RefreshAllPlots();
        }

        private void BuildDataGridColumns()
        {
            if (DataContext is not SuiteViewModel vm || vm.SubgroupTable == null) return;

            SampleDataGrid.Columns.Clear();

            // 1. Part Idx Column (Read-Only)
            var partIdxCol = new DataGridTextColumn
            {
                Header = "Part Idx",
                Binding = new Binding("[0]"),
                IsReadOnly = true,
                Width = new DataGridLength(80),
                MinWidth = 70
            };
            SampleDataGrid.Columns.Add(partIdxCol);

            // 2. Dynamic Subgroup Columns with Editable Header TextBoxes
            for (int i = 0; i < vm.SubgroupHeaders.Count; i++)
            {
                var headerObj = vm.SubgroupHeaders[i];

                if (string.IsNullOrWhiteSpace(headerObj.Name))
                {
                    headerObj.Name = $"Subgroup {headerObj.Index}";
                }

                var headerTextBox = new TextBox
                {
                    Text = headerObj.Name,
                    BorderThickness = new Thickness(0, 0, 0, 1.5),
                    BorderBrush = (Brush)FindResource("AccentColor"),
                    Background = Brushes.Transparent,
                    Foreground = (Brush)FindResource("TextPrimary"),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(4, 1, 4, 1),
                    MinWidth = 70,
                    MinHeight = 24
                };

                // Restore default subgroup name if user clears the text
                headerTextBox.LostFocus += (s, e) =>
                {
                    if (s is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
                    {
                        tb.Text = $"Subgroup {headerObj.Index}";
                        headerObj.Name = tb.Text;
                    }
                };

                var headerBinding = new Binding("Name")
                {
                    Source = headerObj,
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                };
                headerTextBox.SetBinding(TextBox.TextProperty, headerBinding);

                int colIndexInTable = i + 1;
                var col = new DataGridTextColumn
                {
                    Header = headerTextBox,
                    Binding = new Binding($"[{colIndexInTable}]")
                    {
                        Mode = BindingMode.TwoWay,
                        UpdateSourceTrigger = UpdateSourceTrigger.LostFocus
                    },
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    MinWidth = 95
                };

                SampleDataGrid.Columns.Add(col);
            }
        }

        private void RefreshAllPlots()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            // Re-apply current WPF theme palette (Light/Dark) to all 7 plots
            PlotStyleHelper.ApplyTheme(SuiteHistogramPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuitePositionIndicatorPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuiteQuantileComparisonPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuiteQuantileContributionPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuiteCapabilityTrendPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuiteRqsTrendPlot.Plot);
            PlotStyleHelper.ApplyTheme(SuiteControlChartPlot.Plot);

            // Redraw all visual components
            DrawHistogramAndPositionIndicator();
            DrawRqsQuantiles();
            DrawCapabilityTrend();
            DrawRqsTrend();
            DrawControlChart();
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            // Subgroup Data Grid structure update
            if (e.PropertyName == nameof(SuiteViewModel.SubgroupTable))
            {
                BuildDataGridColumns();
            }

            // Re-render plots when module visibility toggles back on
            if (e.PropertyName == nameof(SuiteViewModel.IsBasicStatsEnabled) ||
                e.PropertyName == nameof(SuiteViewModel.IsCapabilityEnabled) ||
                e.PropertyName == nameof(SuiteViewModel.IsRqsEnabled) ||
                e.PropertyName == nameof(SuiteViewModel.IsTrendEnabled))
            {
                RefreshAllPlots();
                return;
            }

            // 1 & 2. Histogram & Position Indicator Plots
            if (e.PropertyName == nameof(SuiteViewModel.SuiteHistogramValues) ||
                e.PropertyName == nameof(SuiteViewModel.Lsl) ||
                e.PropertyName == nameof(SuiteViewModel.Usl) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteMean) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteMedian) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteQ1) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteQ3) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowQ1) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowQ3) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowMean) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowMedian) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowLSL) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowUSL) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowKDE) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowNormalDistribution))
            {
                DrawHistogramAndPositionIndicator();
            }

            // 3 & 4. RQS Quantile Comparison & Contribution Plots
            if (e.PropertyName == nameof(SuiteViewModel.SuiteRqsQuantileLevelsPlot) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteRqsReferenceQuantiles) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteRqsComparisonQuantiles) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteRqsQuantileContributions) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteRqsQuantileContributionLabels) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowReferenceDistribution) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowComparisonDistribution) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowDistributionsDiscrepancy))
            {
                DrawRqsQuantiles();
            }

            // 5. Capability & Process Trend Plot
            if (e.PropertyName == nameof(SuiteViewModel.SuiteProcessTrend) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowLimitsAndFill) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowRecords) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowRegression) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowPrediction) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteVisualizePp) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteVisualizePpk))
            {
                DrawCapabilityTrend();
            }

            // 6. Control Chart Plot Trigger
            if (e.PropertyName == nameof(SuiteViewModel.ProcessTrendResult) ||
                e.PropertyName == nameof(SuiteViewModel.ShowControlLimits) ||
                e.PropertyName == nameof(SuiteViewModel.ShowProcessMean) ||
                e.PropertyName == nameof(SuiteViewModel.ShowSpecLimits) ||
                e.PropertyName == nameof(SuiteViewModel.ShowTarget))
            {
                DrawControlChart();
            }

            // 7. RQS Trend Plot
            if (e.PropertyName == nameof(SuiteViewModel.SuiteRqsTrend) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowLimitsAndFill) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowRecords) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowRegression) ||
                e.PropertyName == nameof(SuiteViewModel.SuiteShowPrediction))
            {
                DrawRqsTrend();
            }
        }

        private void DrawHistogramAndPositionIndicator()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            SuiteHistogramPlot.Plot.Clear();
            SuitePositionIndicatorPlot.Plot.Clear();

            if (vm.SuiteHistogramValues != null && vm.SuiteHistogramValues.Length > 0)
            {
                var options = new HistogramOptions
                {
                    ShowMean = vm.SuiteShowMean,
                    Mean = vm.SuiteMean,
                    ShowMedian = vm.SuiteShowMedian,
                    Median = vm.SuiteMedian,
                    ShowQ1 = vm.SuiteShowQ1,
                    Q1 = vm.SuiteQ1,
                    ShowQ3 = vm.SuiteShowQ3,
                    Q3 = vm.SuiteQ3,
                    ShowP05 = false,
                    ShowP95 = false,
                    ShowKDE = vm.SuiteShowKDE,
                    ShowLSL = vm.IsCapabilityEnabled && vm.SuiteShowLSL,
                    LSL = vm.Lsl ?? 0.0,
                    ShowUSL = vm.IsCapabilityEnabled && vm.SuiteShowUSL,
                    USL = vm.Usl ?? 0.0,
                    ShowNormalDistribution = vm.SuiteShowNormalDistribution,
                    NormalDistributionMean = vm.SuiteMean,
                    StandardDeviation = vm.SuiteStandardDeviation
                };

                HistogramPlot.Draw(SuiteHistogramPlot.Plot, vm.SuiteHistogramValues, options);
            }

            SuiteHistogramPlot.Refresh();

            var positionOptions = new PositionIndicatorOptions
            {
                LSL = vm.Lsl ?? 0.0,
                USL = vm.Usl ?? 0.0,
                ShowQ1 = vm.SuiteShowQ1,
                Q1 = vm.SuiteQ1,
                ShowMean = vm.SuiteShowMean,
                Mean = vm.SuiteMean,
                ShowMedian = vm.SuiteShowMedian,
                Median = vm.SuiteMedian,
                ShowQ3 = vm.SuiteShowQ3,
                Q3 = vm.SuiteQ3
            };

            PositionIndicatorPlot.Draw(SuitePositionIndicatorPlot.Plot, positionOptions);
            SuitePositionIndicatorPlot.Refresh();
        }

        private void DrawRqsQuantiles()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            SuiteQuantileComparisonPlot.Plot.Clear();
            SuiteQuantileContributionPlot.Plot.Clear();

            var comparisonOptions = new QuantileComparisonOptions
            {
                ShowReferenceDistribution = vm.SuiteShowReferenceDistribution,
                ShowComparisonDistribution = vm.SuiteShowComparisonDistribution,
                ShowDistributionsDiscrepancy = vm.SuiteShowDistributionsDiscrepancy,
                QuantileLevelsPlot = vm.SuiteRqsQuantileLevelsPlot,
                ReferenceQuantiles = vm.SuiteRqsReferenceQuantiles,
                ComparisonQuantiles = vm.SuiteRqsComparisonQuantiles
            };
            QuantileComparisonPlotHelper.Draw(SuiteQuantileComparisonPlot.Plot, comparisonOptions);
            SuiteQuantileComparisonPlot.Refresh();

            var contributionOptions = new QuantileContributionOptions
            {
                QuantileContributions = vm.SuiteRqsQuantileContributions,
                QuantileContributionLabels = vm.SuiteRqsQuantileContributionLabels
            };
            QuantileContributionPlotHelper.Draw(SuiteQuantileContributionPlot.Plot, contributionOptions);
            SuiteQuantileContributionPlot.Refresh();
        }

        private void DrawCapabilityTrend()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            SuiteCapabilityTrendPlot.Plot.Clear();

            if (vm.SuiteProcessTrend != null)
            {
                var trendCapOptions = new CapabilityTrendOptions
                {
                    ShowLimits = vm.SuiteShowLimitsAndFill,
                    ShowRecords = vm.SuiteShowRecords,
                    ShowRegression = vm.SuiteShowRegression,
                    ShowPrediction = vm.SuiteShowPrediction,
                    CapabilityThreshold = 1.33
                };

                CapabilityTrendPlotHelper.PlotTrend(SuiteCapabilityTrendPlot.Plot, vm.SuiteProcessTrend, trendCapOptions);
            }

            SuiteCapabilityTrendPlot.Refresh();
        }

        private void DrawRqsTrend()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            SuiteRqsTrendPlot.Plot.Clear();

            if (vm.SuiteRqsTrend != null)
            {
                var trendRqsOptions = new RqsTrendOptions
                {
                    ShowLimits = vm.SuiteShowLimitsAndFill,
                    ShowRecords = vm.SuiteShowRecords,
                    ShowRegression = vm.SuiteShowRegression,
                    ShowPrediction = vm.SuiteShowPrediction,
                    RqsThreshold = 0.0
                };

                RqsTrendPlotHelper.PlotTrend(SuiteRqsTrendPlot.Plot, vm.SuiteRqsTrend, trendRqsOptions);
            }

            SuiteRqsTrendPlot.Refresh();
            SaveTrendPlots();
        }

        private void DrawControlChart()
        {
            var vm = DataContext as SuiteViewModel;
            if (vm == null) return;

            SuiteControlChartPlot.Plot.Clear();

            if (vm.ProcessTrendResult != null)
            {
                var options = new ControlChartOptions
                {
                    ShowControlLimits = vm.ShowControlLimits,
                    ShowProcessMean = vm.ShowProcessMean,
                    ShowSpecLimits = vm.ShowSpecLimits,
                    ShowTarget = vm.ShowTarget
                };

                ControlChartPlotHelper.Draw(SuiteControlChartPlot.Plot, vm.ProcessTrendResult, options);
            }

            SuiteControlChartPlot.Refresh();
        }

        private void Configuration_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SuiteViewModel vm) return;

            var window = new SuiteConfiguration(vm.CurrentStudy);
            window.Owner = Window.GetWindow(this);
            window.ShowDialog();
        }

        private void SaveTrendPlots()
        {
            if (DataContext is SuiteViewModel vm && vm.CurrentStudy != null)
            {
                SaveSuitePlots(vm.CurrentStudy);
            }
        }

        private void DatasetGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
        {
            e.ClipboardRowContent.RemoveAll(cell =>
                cell.Column.Header?.ToString() == "Part Idx" ||
                cell.Column.Header?.ToString() == "Index" ||
                cell.Column.SortMemberPath == "Index");
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (Mouse.DirectlyOver is DependencyObject hoveredElement)
            {
                DependencyObject current = hoveredElement;
                ScottPlot.WPF.WpfPlot targetPlot = null;

                while (current != null)
                {
                    if (current is ScottPlot.WPF.WpfPlot plot)
                    {
                        targetPlot = plot;
                        break;
                    }
                    current = VisualTreeHelper.GetParent(current);
                }

                if (targetPlot != null)
                {
                    if (e.Delta > 0)
                        targetPlot.Plot.Axes.Zoom(1.15, 1.15);
                    else
                        targetPlot.Plot.Axes.Zoom(0.85, 0.85);

                    targetPlot.Refresh();
                    e.Handled = true;
                    return;
                }
            }

            base.OnPreviewMouseWheel(e);
        }

        private void PasteExcelData(DataGrid targetGrid)
        {
            string clipboardText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipboardText)) return;

            if (DataContext is not SuiteViewModel vm) return;

            var rows = clipboardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            if (targetGrid.Name == "SampleDataGrid")
            {
                var measurements = new List<CapabilityMeasurement>();

                for (int r = 0; r < rows.Length; r++)
                {
                    var cells = rows[r].Split('\t');
                    for (int c = 0; c < cells.Length; c++)
                    {
                        if (double.TryParse(cells[c], out double val))
                        {
                            measurements.Add(new CapabilityMeasurement
                            {
                                Subgroup = $"Subgroup {c + 1}",
                                SampleIndex = r + 1,
                                Value = val
                            });
                        }
                    }
                }

                vm.LoadMatrixFromMeasurements(measurements);
            }
            else if (targetGrid.Name == "RqsReferenceDataGrid")
            {
                vm.RqsReferencePoints.Clear();
                int index = 1;

                foreach (var row in rows)
                {
                    var cells = row.Split('\t');
                    foreach (var cell in cells)
                    {
                        if (double.TryParse(cell, out double value))
                        {
                            vm.RqsReferencePoints.Add(new DatasetPoint
                            {
                                Index = index++,
                                Value = value
                            });
                        }
                    }
                }

                vm.SuiteRqsReferenceDatasetSize = vm.RqsReferencePoints.Count;
            }
        }

        private void DatasetGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (sender is DataGrid targetGrid)
                {
                    PasteExcelData(targetGrid);
                    e.Handled = true;
                }
            }
        }

        private void DatasetGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditingElement is TextBox tb)
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.Text = "0";
                }
            }
        }

        private void DatasetSizeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb)
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.Text = "0";
                }
            }
        }

        private byte[] CapturePlot(ScottPlot.WPF.WpfPlot plot)
        {
            if (plot == null) return Array.Empty<byte>();

            string temp = Path.GetTempFileName();
            plot.Plot.SavePng(temp, 1000, 600);

            byte[] bytes = File.ReadAllBytes(temp);
            File.Delete(temp);

            return bytes;
        }

        private void SaveSuitePlots(SuiteStudy suite)
        {
            if (suite == null) return;

            if (suite.IsBasicStatsEnabled && suite.BasicStatistics != null)
            {
                suite.BasicStatistics.PlotImages.Clear();
                suite.BasicStatistics.PlotImages.Add(CapturePlot(SuiteHistogramPlot));
            }

            if (suite.IsCapabilityEnabled && suite.Capability != null)
            {
                suite.Capability.PlotImages.Clear();
                suite.Capability.PlotImages.Add(CapturePlot(SuiteHistogramPlot));
                suite.Capability.PlotImages.Add(CapturePlot(SuitePositionIndicatorPlot));
            }

            if (suite.IsRqsEnabled && suite.Rqs != null)
            {
                suite.Rqs.PlotImages.Clear();
                suite.Rqs.PlotImages.Add(CapturePlot(SuiteQuantileComparisonPlot));
                suite.Rqs.PlotImages.Add(CapturePlot(SuiteQuantileContributionPlot));
            }

            if (suite.IsTrendEnabled && suite.Trend != null)
            {
                suite.Trend.PlotImages.Clear();
                suite.Trend.PlotImages.Add(CapturePlot(SuiteCapabilityTrendPlot));
                suite.Trend.PlotImages.Add(CapturePlot(SuiteRqsTrendPlot));
                suite.Trend.PlotImages.Add(CapturePlot(SuiteControlChartPlot));
            }
        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not SuiteViewModel vm) return;

            var study = vm.CurrentStudy as SuiteStudy;
            var parentWindow = Window.GetWindow(this);

            if (study == null)
            {
                var errorWin = new NotificationWindow(
                    Application.Current.FindResource("Notify_InvalidStudyTitle") as string ?? "Invalid Study",
                    Application.Current.FindResource("Notify_InvalidStudyMessage") as string ?? "The study type is invalid or not selected.",
                    NotificationType.Destructive
                )
                {
                    Owner = parentWindow,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                errorWin.ActionButton.Content = Application.Current.FindResource("Notify_BtnAccept") as string ?? "OK";
                errorWin.ShowDialog();
                return;
            }

            bool hasValidResults = (vm.IsBasicStatsEnabled && study.BasicStatistics?.Result != null)
                                || (vm.IsCapabilityEnabled && study.Capability?.Result != null)
                                || (vm.IsRqsEnabled && study.Rqs?.Result != null)
                                || (vm.IsTrendEnabled && study.Trend != null);

            if (!hasValidResults)
            {
                var errorWin = new NotificationWindow(
                    Application.Current.FindResource("Notify_NoResultTitle") as string ?? "No Results",
                    Application.Current.FindResource("Notify_NoResultMessage") as string ?? "The suite study has no computed results in any enabled module to generate a report.",
                    NotificationType.Destructive
                )
                {
                    Owner = parentWindow,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                errorWin.ActionButton.Content = Application.Current.FindResource("Notify_BtnAccept") as string ?? "OK";
                errorWin.ShowDialog();
                return;
            }

            SaveSuitePlots(study);

            var reportService = App.ServiceProvider.GetRequiredService<ReportService>();
            var report = reportService.GenerateReport(study, key => LocalizedResourceHelper.GetString(key));

            if (report != null)
            {
                var window = new ReportWindow(report, study, vm as IAuditPayloadProvider)
                {
                    Owner = parentWindow
                };
                window.Show();
            }
        }

        private void BtnImportData_ClickSample(object sender, RoutedEventArgs e)
        {
            int targetDims = (DataContext is SuiteViewModel vm && vm.NumSubgroups > 0) ? vm.NumSubgroups : 1;

            var importWindow = new DataImportWindow(targetDimensions: targetDims)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is SuiteViewModel vmContext)
                {
                    var measurements = new List<CapabilityMeasurement>();

                    for (int col = 0; col < resultData.Columns.Count; col++)
                    {
                        string groupName = resultData.Columns[col].ColumnName;
                        for (int row = 0; row < resultData.Rows.Count; row++)
                        {
                            if (resultData.Rows[row][col] != DBNull.Value &&
                                double.TryParse(resultData.Rows[row][col].ToString(), out double val))
                            {
                                measurements.Add(new CapabilityMeasurement
                                {
                                    Subgroup = groupName,
                                    SampleIndex = row + 1,
                                    Value = val
                                });
                            }
                        }
                    }

                    vmContext.LoadMatrixFromMeasurements(measurements);
                }
            }
        }

        private void BtnImportData_RQSClick(object sender, RoutedEventArgs e)
        {
            var importWindow = new DataImportWindow(targetDimensions: 1)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is SuiteViewModel vm)
                {
                    vm.RqsReferencePoints.Clear();
                    int index = 1;

                    foreach (DataRow row in resultData.Rows)
                    {
                        if (row[0] != null && double.TryParse(row[0].ToString(), out double parsedValue))
                        {
                            vm.RqsReferencePoints.Add(new DatasetPoint
                            {
                                Index = index++,
                                Value = parsedValue
                            });
                        }
                    }

                    vm.SuiteRqsReferenceDatasetSize = vm.RqsReferencePoints.Count;
                }
            }
        }

        private static bool TryParseExcelDate(object? cellValue, out DateTime result)
        {
            result = default;
            if (cellValue == null || cellValue == DBNull.Value) return false;

            if (cellValue is DateTime dt)
            {
                result = dt;
                return true;
            }

            string text = cellValue.ToString()?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(text)) return false;

            if (DateTime.TryParse(text, out result))
            {
                return true;
            }

            if (double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double oaDate))
            {
                try
                {
                    if (oaDate > 0 && oaDate < 2958465)
                    {
                        result = DateTime.FromOADate(oaDate);
                        return true;
                    }
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        private void BtnImportData_TrendClick(object sender, RoutedEventArgs e)
        {
            int targetDimensions = 5;

            var importWindow = new DataImportWindow(targetDimensions)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is SuiteViewModel vm)
                {
                    vm.UnifiedTrendHistory.Clear();

                    foreach (DataRow row in resultData.Rows)
                    {
                        if (row.ItemArray.Length >= 5 &&
                            TryParseExcelDate(row[0], out DateTime date))
                        {
                            double? mean = double.TryParse(row[1]?.ToString(), out double meanVal) ? meanVal : null;
                            double? stDev = double.TryParse(row[2]?.ToString(), out double stDevVal) ? stDevVal : null;
                            int? sampleSize = int.TryParse(row[3]?.ToString(), out int nVal) ? nVal : null;
                            double? rqs = double.TryParse(row[4]?.ToString(), out double rqsVal) ? rqsVal : null;

                            vm.UnifiedTrendHistory.Add(new SuiteViewModel.UnifiedTrendRow
                            {
                                Date = date,
                                Mean = mean,
                                StDev = stDev,
                                SampleSize = sampleSize,
                                Rqs = rqs
                            });
                        }
                    }

                    vm.SyncUnifiedHistoryToRecords();
                }
            }
        }

        private void TrendDataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (DataContext is SuiteViewModel vm)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    vm.SyncUnifiedHistoryToRecords();
                    vm.PushToStudy();
                }), System.Windows.Threading.DispatcherPriority.Background);
            }
        }
    }
}