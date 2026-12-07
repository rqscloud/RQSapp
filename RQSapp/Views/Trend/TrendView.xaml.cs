using Microsoft.Extensions.DependencyInjection;
using ScottPlot;
using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Licensing;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using RQSapp.Views.Reports;
using RQSapp.Views.TrendAnalysis;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class TrendMonitoringView : Page
    {
        public TrendMonitoringView()
        {
            InitializeComponent();

            var vm = App.ServiceProvider.GetRequiredService<TrendMonitoringViewModel>();
            DataContext = vm;

            // 1. Property and Theme Change Listeners
            vm.PropertyChanged += Vm_PropertyChanged;
            ThemeManager.ThemeChanged += RefreshAllPlots;

            // 2. Prevent memory leaks on page unload
            Unloaded += (s, e) =>
            {
                ThemeManager.ThemeChanged -= RefreshAllPlots;
                vm.PropertyChanged -= Vm_PropertyChanged;
            };

            // 3. Initial plot draw
            RefreshAllPlots();
        }
        private void RefreshAllPlots()
        {
            var vm = (TrendMonitoringViewModel)DataContext;
            if (vm == null) return;

            PlotStyleHelper.ApplyTheme(CapabilityTrendPlot.Plot);
            PlotStyleHelper.ApplyTheme(ControlChartPlot.Plot);
            PlotStyleHelper.ApplyTheme(RQSTrendPlot.Plot);

            CapabilityTrendPlot.Plot.Clear();
            ControlChartPlot.Plot.Clear();
            RQSTrendPlot.Plot.Clear();

            DrawCapabilityTrendPlot();
            DrawControlChartPlot();
            DrawRqsTrendPlot();

            SaveTrendPlots();
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TrendMonitoringViewModel.ProcessTrendResult) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.RqsTrend) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.IsPpNormal) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.IsPpkNormal) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowLimitsAndFill) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowRecords) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowRegression) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowPrediction) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowControlLimits) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowProcessMean) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowSpecLimits) ||
                e.PropertyName == nameof(TrendMonitoringViewModel.ShowTarget))
            {
                RefreshAllPlots();
            }
        }

        private void DrawControlChartPlot()
        {
            var vm = (TrendMonitoringViewModel)DataContext;
            if (vm == null || vm.ProcessTrendResult == null) return;

            var options = new ControlChartOptions
            {
                ShowControlLimits = vm.ShowControlLimits,
                ShowProcessMean = vm.ShowProcessMean,
                ShowSpecLimits = vm.ShowSpecLimits,
                ShowTarget = vm.ShowTarget
            };

            ControlChartPlotHelper.Draw(ControlChartPlot.Plot, vm.ProcessTrendResult, options);

            if (vm.ProcessTrendResult.ProcessMeanSeries.Count >= 5)
            {
                ApplyCustomPaddingForControlChart(ControlChartPlot, vm.ProcessTrendResult);
            }

            ControlChartPlot.Refresh();
        }

        private void ApplyCustomPaddingForControlChart(ScottPlot.WPF.WpfPlot plot, ProcessTrendResult trend)
        {
            if (!trend.ProcessMeanSeries.Any()) return;

            var targetStartIndex = Math.Max(0, trend.ProcessMeanSeries.Count - 5);
            double xMinBase = trend.ProcessMeanSeries[targetStartIndex].Date.ToOADate();
            double xMaxBase = trend.ProcessMeanSeries.Last().Date.ToOADate();

            double xRange = xMaxBase - xMinBase;
            if (xRange == 0) xRange = 1.0;

            double xMin = xMinBase - (xRange * 0.10);
            double xMax = xMaxBase + (xRange * 0.10);

            var yValues = trend.ProcessMeanSeries.Select(x => x.Value)
                .Concat(trend.UpperProcessBehaviorSeries.Select(x => x.Value))
                .Concat(trend.LowerProcessBehaviorSeries.Select(x => x.Value))
                .ToList();

            if (trend.USL.HasValue) yValues.Add(trend.USL.Value);
            if (trend.LSL.HasValue) yValues.Add(trend.LSL.Value);
            if (trend.Target.HasValue) yValues.Add(trend.Target.Value);

            double yMinBase = yValues.Min();
            double yMaxBase = yValues.Max();
            double yRange = yMaxBase - yMinBase;
            if (yRange == 0) yRange = 1.0;

            double yMin = yMinBase - (yRange * 0.12);
            double yMax = yMaxBase + (yRange * 0.12);

            plot.Plot.Axes.SetLimits(xMin, xMax, yMin, yMax);
        }

        private void DrawCapabilityTrendPlot()
        {
            var vm = (TrendMonitoringViewModel)DataContext;
            if (vm == null || vm.ProcessTrendResult == null) return;

            var options = new CapabilityTrendOptions
            {
                IsPpNormal = vm.IsPpNormal,
                IsPpkNormal = vm.IsPpkNormal,
                ShowLimits = vm.ShowLimitsAndFill,
                ShowRecords = vm.ShowRecords,
                ShowRegression = vm.ShowRegression,
                ShowPrediction = vm.ShowPrediction,
                CapabilityThreshold = vm.CurrentStudy?.CapabilityMinimumThreshold ?? vm.CapabilityThreshold,
                Target = vm.Target ?? vm.CurrentStudy?.CapabilityTargetThreshold
            };

            CapabilityTrendPlotHelper.PlotTrend(CapabilityTrendPlot.Plot, vm.ProcessTrendResult, options);

            if (vm.ProcessTrendResult.RawPpkSeries.Count >= 5 || vm.ProcessTrendResult.RawPpSeries.Count >= 5)
            {
                ApplyCustomPaddingForProcess(CapabilityTrendPlot, vm.ProcessTrendResult, vm.ShowLimitsAndFill);
            }

            CapabilityTrendPlot.Refresh();
        }

        private void DrawRqsTrendPlot()
        {
            var vm = (TrendMonitoringViewModel)DataContext;
            if (vm == null) return;

            if (vm.RqsTrend != null)
            {
                var options = new RqsTrendOptions
                {
                    ShowLimits = vm.ShowLimitsAndFill,
                    ShowRecords = vm.ShowRecords,
                    ShowRegression = vm.ShowRegression,
                    ShowPrediction = vm.ShowPrediction,
                    RqsThreshold = vm.CurrentStudy?.RQSMinimumThreshold ?? 0.0
                };

                RqsTrendPlotHelper.PlotTrend(RQSTrendPlot.Plot, vm.RqsTrend, options);

                if (vm.RqsTrend.RawSeries.Count >= 5)
                {
                    ApplyCustomPadding(RQSTrendPlot, vm.RqsTrend, vm.ShowLimitsAndFill);
                }
            }

            RQSTrendPlot.Refresh();
        }

        private void ApplyCustomPaddingForProcess(ScottPlot.WPF.WpfPlot plot, ProcessTrendResult trend, bool includeLimits)
        {
            var activeSeries = trend.RawPpkSeries.Any() ? trend.RawPpkSeries : trend.RawPpSeries;
            if (!activeSeries.Any()) return;

            var targetStartIndex = Math.Max(0, activeSeries.Count - 5);
            double xMinBase = activeSeries[targetStartIndex].Date.ToOADate();
            double xMaxBase = trend.MeanTrend.PredictionDate.ToOADate();

            double xRange = xMaxBase - xMinBase;
            double xMin = xMinBase - (xRange * 0.15);
            double xMax = xMaxBase + (xRange * 0.15);

            var yValues = trend.RawPpSeries.Select(x => x.Value)
                .Concat(trend.RawPpkSeries.Select(x => x.Value))
                .Concat(trend.FittedPpLine.Select(x => x.Value))
                .Concat(trend.FittedPpkLine.Select(x => x.Value))
                .ToList();

            if (trend.PredictedPp.HasValue) yValues.Add(trend.PredictedPp.Value);
            if (trend.PredictedPpk.HasValue) yValues.Add(trend.PredictedPpk.Value);

            if (includeLimits)
            {
                yValues.AddRange(trend.UpperPpkPredictionBand.Select(x => x.Value));
                yValues.AddRange(trend.LowerPpkPredictionBand.Select(x => x.Value));
            }

            if (!yValues.Any()) return;

            double yMinBase = yValues.Min();
            double yMaxBase = yValues.Max();
            double yRange = yMaxBase - yMinBase;

            if (yRange == 0) yRange = 1.0;

            double yMin = yMinBase - (yRange * 0.15);
            double yMax = yMaxBase + (yRange * 0.15);

            plot.Plot.Axes.SetLimits(xMin, xMax, yMin, yMax);
        }

        private void ApplyCustomPadding(ScottPlot.WPF.WpfPlot plot, TrendResult trend, bool includeLimits)
        {
            var targetStartIndex = Math.Max(0, trend.RawSeries.Count - 5);
            double xMinBase = trend.RawSeries[targetStartIndex].Date.ToOADate();
            double xMaxBase = trend.PredictionPoint.Date.ToOADate();

            double xRange = xMaxBase - xMinBase;
            double xMin = xMinBase - (xRange * 0.15);
            double xMax = xMaxBase + (xRange * 0.15);

            var yValues = trend.RawSeries.Select(x => x.Value)
                .Concat(trend.FittedLine.Select(x => x.Value))
                .Concat(new[] { trend.PredictionPoint.Value })
                .ToList();

            if (includeLimits)
            {
                yValues.AddRange(trend.UpperPredictionBand.Select(x => x.Value));
                yValues.AddRange(trend.LowerPredictionBand.Select(x => x.Value));
            }

            double yMinBase = yValues.Min();
            double yMaxBase = yValues.Max();
            double yRange = yMaxBase - yMinBase;

            if (yRange == 0) yRange = 1.0;

            double yMin = yMinBase - (yRange * 0.15);
            double yMax = yMaxBase + (yRange * 0.15);

            plot.Plot.Axes.SetLimits(xMin, xMax, yMin, yMax);
        }

        private void Configuration_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not TrendMonitoringViewModel vm) return;

            var window = new TrendConfigurationWindow(vm.CurrentStudy)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                vm.RefreshFromStudy();
            }
        }

        private void DatasetGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
        {
            e.ClipboardRowContent.RemoveAll(cell =>
                cell.Column.Header?.ToString() == "Index" ||
                cell.Column.SortMemberPath == "Index");
        }

        private void PasteCapabilityData()
        {
            string clipboardText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipboardText)) return;

            var vm = (TrendMonitoringViewModel)DataContext;
            var rows = clipboardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            vm.ProcessRecords.Clear();

            foreach (var row in rows)
            {
                var cells = row.Split('\t');
                if (cells.Length < 4) continue;

                if (DateTime.TryParse(cells[0], out DateTime date) &&
                    double.TryParse(cells[1], out double mean) &&
                    double.TryParse(cells[2], out double stdev) &&
                    int.TryParse(cells[3], out int sampleSize))
                {
                    vm.ProcessRecords.Add(new ProcessRecord
                    {
                        Date = date,
                        Mean = mean,
                        StDev = stdev,
                        SampleSize = sampleSize
                    });
                }
            }

            vm.CapabilityDatasetSize = vm.ProcessRecords.Count;
        }

        private void PasteRQSData()
        {
            string clipboardText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipboardText)) return;

            var vm = (TrendMonitoringViewModel)DataContext;
            var rows = clipboardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            vm.RQSRecords.Clear();

            foreach (var row in rows)
            {
                var cells = row.Split('\t');
                if (cells.Length < 2) continue;

                if (DateTime.TryParse(cells[0], out DateTime date) &&
                    double.TryParse(cells[1], out double rqs))
                {
                    vm.RQSRecords.Add(new RQSRecord
                    {
                        Date = date,
                        RQS = rqs
                    });
                }
            }

            vm.RqsDatasetSize = vm.RQSRecords.Count;
        }

        private void CapabilityGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteCapabilityData();
                e.Handled = true;
            }
        }

        private void RQSGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteRQSData();
                e.Handled = true;
            }
        }

        private void CapabilityGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditingElement is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = "0";
            }
        }

        private void RqsGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteRQSData();
                e.Handled = true;
            }
        }

        private void RqsGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditingElement is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = "0";
            }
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
                    {
                        targetPlot.Plot.Axes.Zoom(1.15, 1.15);
                    }
                    else
                    {
                        targetPlot.Plot.Axes.Zoom(0.85, 0.85);
                    }

                    targetPlot.Refresh();
                    e.Handled = true;
                    return;
                }
            }

            base.OnPreviewMouseWheel(e);
        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not TrendMonitoringViewModel vm) return;
            var study = vm.CurrentStudy as TrendStudy;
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

            if (study.RQSRecords == null && study.ProcessRecords == null)
            {
                var errorWin = new NotificationWindow(
                    Application.Current.FindResource("Notify_NoResultTitle") as string ?? "No Results",
                    Application.Current.FindResource("Notify_NoResultMessage") as string ?? "The study has no computed results to generate a report.",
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

        private byte[] CapturePlot(ScottPlot.WPF.WpfPlot plot)
        {
            string temp = Path.GetTempFileName();
            plot.Plot.SavePng(temp, 1000, 600);
            byte[] bytes = File.ReadAllBytes(temp);
            File.Delete(temp);
            return bytes;
        }

        private void SaveTrendPlots()
        {
            var vm = (TrendMonitoringViewModel)DataContext;
            var study = vm.CurrentStudy as TrendStudy;
            if (study == null) return;

            study.PlotImages.Clear();
            study.PlotImages.Add(CapturePlot(CapabilityTrendPlot));
            study.PlotImages.Add(CapturePlot(ControlChartPlot));
            study.PlotImages.Add(CapturePlot(RQSTrendPlot));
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

            if (DateTime.TryParse(text, out result)) return true;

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

        private void BtnImportData_2Click(object sender, RoutedEventArgs e)
        {
            int targetDimensions = 2;
            var importWindow = new DataImportWindow(targetDimensions)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                System.Data.DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is TrendMonitoringViewModel vm)
                {
                    vm.RQSRecords.Clear();

                    foreach (System.Data.DataRow row in resultData.Rows)
                    {
                        if (row.ItemArray.Length >= 2 &&
                            TryParseExcelDate(row[0], out DateTime date) &&
                            double.TryParse(row[1]?.ToString(), out double rqs))
                        {
                            vm.RQSRecords.Add(new RQSRecord
                            {
                                Date = date,
                                RQS = rqs
                            });
                        }
                    }

                    vm.RqsDatasetSize = vm.RQSRecords.Count;
                }
            }
        }

        private void BtnImportData_4Click(object sender, RoutedEventArgs e)
        {
            int targetDimensions = 4;
            var importWindow = new DataImportWindow(targetDimensions)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                System.Data.DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is TrendMonitoringViewModel vm)
                {
                    vm.ProcessRecords.Clear();

                    foreach (System.Data.DataRow row in resultData.Rows)
                    {
                        if (row.ItemArray.Length >= 4 &&
                            TryParseExcelDate(row[0], out DateTime date) &&
                            double.TryParse(row[1]?.ToString(), out double mean) &&
                            double.TryParse(row[2]?.ToString(), out double stdev) &&
                            int.TryParse(row[3]?.ToString(), out int sampleSize))
                        {
                            vm.ProcessRecords.Add(new ProcessRecord
                            {
                                Date = date,
                                Mean = mean,
                                StDev = stdev,
                                SampleSize = sampleSize
                            });
                        }
                    }

                    vm.CapabilityDatasetSize = vm.ProcessRecords.Count;
                }
            }
        }
    }
}