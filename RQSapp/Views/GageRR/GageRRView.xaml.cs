using Microsoft.Extensions.DependencyInjection;
using ScottPlot.Plottables;
using ScottPlot.WPF;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Media.HelpVideos;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels.GageRR;
using RQSapp.Views.Reports;
using System;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views.GageRR
{
    public partial class GageRRView : Page
    {
        public GageRRView()
        {
            InitializeComponent();

            var vm = App.ServiceProvider.GetRequiredService<GageRRViewModel>();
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

        #region Plot Refresh & Lifecycle Management

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(GageRRViewModel.AnovaTable) ||
                e.PropertyName == nameof(GageRRViewModel.VarianceComponents) ||
                e.PropertyName == nameof(GageRRViewModel.SubgroupPoints) ||
                e.PropertyName == nameof(GageRRViewModel.OperatorSelections) || // Listener for checkbox toggles
                e.PropertyName == nameof(GageRRViewModel.CurrentStudy))
            {
                RefreshAllPlots();
            }
        }

        /// <summary>
        /// Re-applies active WPF theme colors, clears canvas, and redraws all 5 Gage R&R plots.
        /// </summary>
        private void RefreshAllPlots()
        {
            if (DataContext is not GageRRViewModel vm) return;

            // Re-apply active theme colors to ScottPlot instances
            PlotStyleHelper.ApplyTheme(ComponentsPlot.Plot);
            PlotStyleHelper.ApplyTheme(RangePlot.Plot);
            PlotStyleHelper.ApplyTheme(InteractionPlot.Plot);
            PlotStyleHelper.ApplyTheme(XBarPlot.Plot);
            PlotStyleHelper.ApplyTheme(BoxplotsPlot.Plot);

            ComponentsPlot.Plot.Clear();
            RangePlot.Plot.Clear();
            InteractionPlot.Plot.Clear();
            XBarPlot.Plot.Clear();
            BoxplotsPlot.Plot.Clear();

            DrawComponentsPlot(vm);
            DrawRangeChartPlot(vm);
            DrawInteractionPlot(vm);
            DrawXBarChartPlot(vm);
            DrawPartBoxplotsPlot(vm);

            SaveGageRRPlots();
        }

        private HashSet<string> GetSelectedOperatorNames()
        {
            if (DataContext is GageRRViewModel vm && vm.OperatorSelections != null)
            {
                return vm.OperatorSelections.Where(o => o.IsSelected).Select(o => o.Name).ToHashSet();
            }
            return new HashSet<string>();
        }

        #endregion

        #region Individual Plot Renderers

        private void DrawComponentsPlot(GageRRViewModel vm)
        {
            if (vm.CurrentStudy?.Result == null)
            {
                ComponentsPlot.Plot.Clear();
                ComponentsPlot.Refresh();
                return;
            }

            ComponentsOfVariationPlot.Render(ComponentsPlot.Plot, vm.CurrentStudy.Result);
            ComponentsPlot.Refresh();
        }

        private void DrawRangeChartPlot(GageRRViewModel vm)
        {
            if (vm.CurrentStudy?.Result == null) { RangePlot.Plot.Clear(); RangePlot.Refresh(); return; }
            RangeChartPlot.Render(RangePlot.Plot, vm.CurrentStudy.Result, GetSelectedOperatorNames());
            RangePlot.Refresh();
        }

        private void DrawInteractionPlot(GageRRViewModel vm)
        {
            if (vm.CurrentStudy?.Result == null) { InteractionPlot.Plot.Clear(); InteractionPlot.Refresh(); return; }
            PartOperatorInteractionPlot.Render(InteractionPlot.Plot, vm.CurrentStudy.Result, GetSelectedOperatorNames());
            InteractionPlot.Refresh();
        }

        private void DrawXBarChartPlot(GageRRViewModel vm)
        {
            if (vm.CurrentStudy?.Result == null) { XBarPlot.Plot.Clear(); XBarPlot.Refresh(); return; }
            XBarChartPlot.Render(XBarPlot.Plot, vm.CurrentStudy.Result, GetSelectedOperatorNames());
            XBarPlot.Refresh();
        }

        private void DrawPartBoxplotsPlot(GageRRViewModel vm)
        {
            if (vm.CurrentStudy?.Result == null) { BoxplotsPlot.Plot.Clear(); BoxplotsPlot.Refresh(); return; }
            PartBoxplotsPlot.Render(BoxplotsPlot.Plot, vm.CurrentStudy.Result, GetSelectedOperatorNames());
            BoxplotsPlot.Refresh();
        }

        #endregion

        #region Image Capture & Report Saving

        private byte[] CapturePlot(WpfPlot plot)
        {
            string temp = Path.GetTempFileName();
            plot.Plot.SavePng(temp, 1000, 600);

            byte[] bytes = File.ReadAllBytes(temp);
            File.Delete(temp);

            return bytes;
        }

        private void SaveGageRRPlots()
        {
            if (DataContext is not GageRRViewModel vm) return;
            var study = vm.CurrentStudy as GageRrStudy;

            if (study?.Result == null) return;

            study.PlotImages.Clear();

            study.PlotImages.Add(CapturePlot(ComponentsPlot));
            study.PlotImages.Add(CapturePlot(RangePlot));
            study.PlotImages.Add(CapturePlot(XBarPlot));
            study.PlotImages.Add(CapturePlot(InteractionPlot));
            study.PlotImages.Add(CapturePlot(BoxplotsPlot));
        }

        #endregion

        #region Mouse Wheel Zoom & View Interactions

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (Mouse.DirectlyOver is DependencyObject hoveredElement)
            {
                DependencyObject current = hoveredElement;
                WpfPlot targetPlot = null;

                // Walk up visual tree to detect if cursor is hovering over a ScottPlot control
                while (current != null)
                {
                    if (current is WpfPlot plot)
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

        private void BtnImportOperatorData_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is GageRRViewModel vm && vm.SelectedOperatorSheet != null)
            {
                int targetDimensions = vm.NumRepetitions;

                var importWindow = new DataImportWindow(targetDimensions, categoriesAsColumns: false, "Parte", "Measurement")
                {
                    Owner = Window.GetWindow(this)
                };

                if (importWindow.ShowDialog() == true)
                {
                    DataTable resultData = importWindow.ExtractedData;
                    if (resultData == null || resultData.Rows.Count == 0) return;

                    vm.LoadDataIntoOperatorSheet(vm.SelectedOperatorSheet, resultData);
                }
            }
        }

        private void Configuration_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GageRRViewModel vm || vm.CurrentStudy == null)
                return;

            var window = new GageRRConfiguration(vm.CurrentStudy)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                vm.CurrentStudy.IsDirty = true;
                vm.RefreshFromStudy();
                vm.AnalyzeGageRRCommand.Execute(null);
            }
        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not GageRRViewModel vm) return;

            var study = vm.CurrentStudy as GageRrStudy;
            if (study?.Result == null) return;

            // Force plot PNG update prior to generating report document
            SaveGageRRPlots();

            var reportService = App.ServiceProvider.GetRequiredService<ReportService>();
            var report = reportService.GenerateReport(study, key => LocalizedResourceHelper.GetString(key));

            if (report != null)
            {
                var window = new ReportWindow(report);
                window.Show();
            }
        }

        private void OperatorDataGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (DataContext is GageRRViewModel vm && vm.CurrentStudy != null)
            {
                vm.CurrentStudy.IsDirty = true;
            }
        }

        private void OperatorDataGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteExcelData();
                e.Handled = true;
            }
        }

        private void PasteExcelData()
        {
            string clipboardText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipboardText) || DataContext is not GageRRViewModel vm || vm.SelectedOperatorSheet == null)
                return;

            var rows = clipboardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (rows.Length == 0) return;

            var parsedMatrix = new List<List<double>>();

            foreach (var row in rows)
            {
                var cells = row.Split('\t');
                var parsedRow = new List<double>();

                foreach (var cell in cells)
                {
                    if (double.TryParse(cell, out double val))
                    {
                        parsedRow.Add(val);
                    }
                }

                if (parsedRow.Count > 0)
                {
                    parsedMatrix.Add(parsedRow);
                }
            }

            if (parsedMatrix.Count == 0) return;

            int pastedParts = parsedMatrix.Count;
            int pastedReps = parsedMatrix.Max(r => r.Count);

            if (pastedParts != vm.NumParts || pastedReps != vm.NumRepetitions)
            {
                vm.NumParts = pastedParts;
                vm.NumRepetitions = pastedReps;
                vm.GenerateStructure();
            }

            var sheet = vm.SelectedOperatorSheet;
            if (sheet?.DataSheet == null) return;

            for (int r = 0; r < pastedParts; r++)
            {
                for (int c = 0; c < pastedReps; c++)
                {
                    sheet.DataSheet.Rows[r][c + 1] = c < parsedMatrix[r].Count
                        ? parsedMatrix[r][c]
                        : 0.0;
                }
            }

            if (vm.CurrentStudy != null)
            {
                vm.PushToStudy();
                vm.CurrentStudy.IsDirty = true;
            }
        }

        private void OperatorDataGrid_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (e.NewFocus is DependencyObject newFocus && OperatorDataGrid.IsAncestorOf(newFocus))
                return;

            OperatorDataGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            OperatorDataGrid.CommitEdit(DataGridEditingUnit.Row, true);
        }

        #endregion

        private void PlayHelpVideo_Click(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("RRHelpVideo", "RR% contra VT y tolerancia");
        }
    }
}