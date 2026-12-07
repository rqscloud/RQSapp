using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Media.HelpVideos;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.ViewModels;
using RQSapp.Views.Reports;
using RQSapp.Views.RQS;
using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class RQSView : Page
    {
        public RQSView()
        {
            InitializeComponent();

            var vm = App.ServiceProvider.GetRequiredService<RQSViewModel>();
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

            // 3. Initial draw
            RefreshAllPlots();
        }

        /// <summary>
        /// Re-applies active WPF theme colors, clears canvas, and redraws all RQS plots.
        /// </summary>
        private void RefreshAllPlots()
        {
            if (DataContext is not RQSViewModel vm) return;

            // Re-apply current WPF theme palette (Light/Dark) to plots
            PlotStyleHelper.ApplyTheme(QuantileComparisonPlot.Plot);
            PlotStyleHelper.ApplyTheme(QuantileContributionPlot.Plot);

            QuantileComparisonPlot.Plot.Clear();
            QuantileContributionPlot.Plot.Clear();

            DrawQuantileComparisonPlot();
            DrawQuantileContributionPlot();

            SaveRQSPlots();
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(RQSViewModel.QuantileLevelsPlot) ||
                e.PropertyName == nameof(RQSViewModel.ReferenceQuantiles) ||
                e.PropertyName == nameof(RQSViewModel.ComparisonQuantiles) ||
                e.PropertyName == nameof(RQSViewModel.ShowReferenceDistribution) ||
                e.PropertyName == nameof(RQSViewModel.ShowComparisonDistribution) ||
                e.PropertyName == nameof(RQSViewModel.ShowDistributionsDiscrepancy) ||
                e.PropertyName == nameof(RQSViewModel.QuantileContributions) ||
                e.PropertyName == nameof(RQSViewModel.QuantileContributionLabels) ||
                e.PropertyName == nameof(ApplicationStateService.CurrentStudy))
            {
                RefreshAllPlots();
            }
        }

        private void DrawQuantileComparisonPlot()
        {
            var vm = (RQSViewModel)DataContext;

            // Check actual dataset collection counts instead of the TextBox ReferenceDatasetSize/ComparisonDatasetSize properties
            if (vm == null ||
                vm.QuantileLevelsPlot == null || vm.QuantileLevelsPlot.Length == 0 ||
                vm.ReferenceQuantiles == null || vm.ReferenceQuantiles.Length == 0 ||
                vm.ComparisonQuantiles == null || vm.ComparisonQuantiles.Length == 0 ||
                vm.ReferenceDatasetPoints == null || vm.ReferenceDatasetPoints.Count == 0 ||
                vm.ComparisonDatasetPoints == null || vm.ComparisonDatasetPoints.Count == 0)
            {
                QuantileComparisonPlot.Plot.Clear();
                QuantileComparisonPlot.Refresh();
                return;
            }

            var options = new QuantileComparisonOptions
            {
                ShowReferenceDistribution = vm.ShowReferenceDistribution,
                ShowComparisonDistribution = vm.ShowComparisonDistribution,
                ShowDistributionsDiscrepancy = vm.ShowDistributionsDiscrepancy,

                QuantileLevelsPlot = vm.QuantileLevelsPlot,
                ReferenceQuantiles = vm.ReferenceQuantiles,
                ComparisonQuantiles = vm.ComparisonQuantiles
            };

            RQSapp.Helpers.QuantileComparisonPlotHelper.Draw(
                QuantileComparisonPlot.Plot,
                options
            );

            QuantileComparisonPlot.Refresh();
        }

        private void DrawQuantileContributionPlot()
        {
            var vm = (RQSViewModel)DataContext;

            // Check actual dataset collection counts instead of the TextBox ReferenceDatasetSize/ComparisonDatasetSize properties
            if (vm == null ||
                vm.QuantileContributions == null ||
                vm.QuantileContributionLabels == null ||
                vm.QuantileContributions.Length == 0 ||
                vm.QuantileContributionLabels.Length == 0 ||
                vm.QuantileContributions.Length != vm.QuantileContributionLabels.Length ||
                vm.ReferenceDatasetPoints == null || vm.ReferenceDatasetPoints.Count == 0 ||
                vm.ComparisonDatasetPoints == null || vm.ComparisonDatasetPoints.Count == 0)
            {
                QuantileContributionPlot.Plot.Clear();
                QuantileContributionPlot.Refresh();
                return;
            }

            var options = new QuantileContributionOptions
            {
                QuantileContributions = vm.QuantileContributions,
                QuantileContributionLabels = vm.QuantileContributionLabels
            };

            RQSapp.Helpers.QuantileContributionPlotHelper.Draw(
                QuantileContributionPlot.Plot,
                options
            );

            QuantileContributionPlot.Refresh();
        }

        private void ReferenceGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V &&
                Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteReferenceDataset();
                e.Handled = true;
            }
        }

        private void ComparisonGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V &&
                Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteComparisonDataset();
                e.Handled = true;
            }
        }

        private void DatasetGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
        {
            e.ClipboardRowContent.RemoveAll(cell =>
                cell.Column.Header?.ToString() == "Index" ||
                cell.Column.SortMemberPath == "Index");
        }

        private void PasteReferenceDataset()
        {
            string clipboardText = Clipboard.GetText();

            if (string.IsNullOrWhiteSpace(clipboardText))
            {
                return;
            }

            var vm = (RQSViewModel)DataContext;
            vm.ReferenceDatasetPoints.Clear();

            int index = 1;

            var rows = clipboardText.Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (var row in rows)
            {
                var cells = row.Split('\t');

                foreach (var cell in cells)
                {
                    if (double.TryParse(cell, out double value))
                    {
                        vm.ReferenceDatasetPoints.Add(
                            new DatasetPoint
                            {
                                Index = index++,
                                Value = value
                            });
                    }
                }
            }

            vm.ReferenceDatasetSize = vm.ReferenceDatasetPoints.Count;
        }

        private void PasteComparisonDataset()
        {
            string clipboardText = Clipboard.GetText();

            if (string.IsNullOrWhiteSpace(clipboardText))
            {
                return;
            }

            var vm = (RQSViewModel)DataContext;
            vm.ComparisonDatasetPoints.Clear();

            int index = 1;

            var rows = clipboardText.Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (var row in rows)
            {
                var cells = row.Split('\t');

                foreach (var cell in cells)
                {
                    if (double.TryParse(cell, out double value))
                    {
                        vm.ComparisonDatasetPoints.Add(
                            new DatasetPoint
                            {
                                Index = index++,
                                Value = value
                            });
                    }
                }
            }

            vm.ComparisonDatasetSize = vm.ComparisonDatasetPoints.Count;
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

        private void ReferenceGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        private void Configuration_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (DataContext is not RQSViewModel vm)
            {
                return;
            }

            var window = new RQSConfigurationWindow(vm.CurrentStudy);

            if (window.ShowDialog() == true)
            {
                vm.RefreshFromRQSStudy();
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

        private byte[] CapturePlot(ScottPlot.WPF.WpfPlot plot)
        {
            string temp = Path.GetTempFileName();

            plot.Plot.SavePng(temp, 1000, 600);

            byte[] bytes = File.ReadAllBytes(temp);
            File.Delete(temp);

            return bytes;
        }

        private void SaveRQSPlots()
        {
            var vm = (RQSViewModel)DataContext;
            var study = vm.CurrentStudy as RQSStudy;

            if (study == null)
                return;

            study.PlotImages.Clear();

            study.PlotImages.Add(CapturePlot(QuantileComparisonPlot));
            study.PlotImages.Add(CapturePlot(QuantileContributionPlot));
        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not RQSViewModel vm)
                return;

            var study = vm.CurrentStudy as RQSStudy;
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

            if (study.Result == null)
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

        private void BtnImportData_Click(object sender, RoutedEventArgs e)
        {
            int targetDimensions = 1;

            var importWindow = new DataImportWindow(targetDimensions)
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                System.Data.DataTable resultData = importWindow.ExtractedData;

                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is RQSViewModel vm)
                {
                    vm.ComparisonDatasetPoints.Clear();

                    int index = 1;

                    foreach (System.Data.DataRow row in resultData.Rows)
                    {
                        if (row[0] != null && double.TryParse(row[0].ToString(), out double parsedValue))
                        {
                            vm.ComparisonDatasetPoints.Add(new DatasetPoint
                            {
                                Index = index++,
                                Value = parsedValue
                            });
                        }
                    }

                    vm.ComparisonDatasetSize = vm.ComparisonDatasetPoints.Count;
                }
            }
        }

        private void PlayHelpVideo_Click(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("RQSHelpVideo", "Calidad de datos contra la referencia");
        }
    }
}