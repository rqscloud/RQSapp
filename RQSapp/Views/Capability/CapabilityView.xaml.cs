using Microsoft.Extensions.DependencyInjection;
using ScottPlot.Statistics;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Media.HelpVideos;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using RQSapp.Views.Capability;
using RQSapp.Views.Reports;
using RQSapp.Views.TrendAnalysis;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class CapabilityView : Page
    {
        public CapabilityView()
        {
            InitializeComponent();

            var vm = App.ServiceProvider.GetRequiredService<CapabilityViewModel>();
            DataContext = vm;

            Loaded += CapabilityView_Loaded;
            Unloaded += CapabilityView_Unloaded;

            BuildDataGridColumns();
        }

        private void CapabilityView_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is CapabilityViewModel vm)
            {
                vm.PropertyChanged -= Vm_PropertyChanged;
                vm.PropertyChanged += Vm_PropertyChanged;
            }

            ThemeManager.ThemeChanged -= RefreshAllPlots;
            ThemeManager.ThemeChanged += RefreshAllPlots;

            BuildDataGridColumns();
            RefreshAllPlots();
        }

        private void CapabilityView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is CapabilityViewModel vm)
            {
                vm.PropertyChanged -= Vm_PropertyChanged;
            }

            ThemeManager.ThemeChanged -= RefreshAllPlots;
        }

        private void BuildDataGridColumns()
        {
            var vm = DataContext as CapabilityViewModel;
            if (vm == null || vm.SubgroupTable == null) return;

            SubgroupDataGrid.Columns.Clear();

            // 1. Part Idx Column (Read-Only)
            var partIdxCol = new DataGridTextColumn
            {
                Header = "Part Idx",
                Binding = new Binding("[0]"),
                IsReadOnly = true,
                Width = new DataGridLength(80),
                MinWidth = 70
            };
            SubgroupDataGrid.Columns.Add(partIdxCol);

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

                SubgroupDataGrid.Columns.Add(col);
            }
        }

        private void RefreshAllPlots()
        {
            var vm = (CapabilityViewModel)DataContext;
            if (vm == null) return;

            // Apply current theme palette to canvases
            PlotStyleHelper.ApplyTheme(HistogramPlot.Plot);
            PlotStyleHelper.ApplyTheme(PositionIndicatorPlot.Plot);
            PlotStyleHelper.ApplyTheme(CapabilityScalePlot.Plot);

            HistogramPlot.Plot.Clear();
            PositionIndicatorPlot.Plot.Clear();
            CapabilityScalePlot.Plot.Clear();

            if (vm.HistogramValues != null && vm.HistogramValues.Length > 0)
            {
                DrawHistogram();
                DrawPositionIndicator();
                DrawCapabilityScale();
                SaveCapabilityPlots();
            }
            else
            {
                HistogramPlot.Refresh();
                PositionIndicatorPlot.Refresh();
                CapabilityScalePlot.Refresh();
            }
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CapabilityViewModel.SubgroupTable))
            {
                BuildDataGridColumns();
                RefreshAllPlots();
            }
            else if (e.PropertyName == nameof(CapabilityViewModel.HistogramValues) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowMean) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowLSL) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowUSL) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowNormalDistribution) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowCpIndicator) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowQ1) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowMedian) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowMeanIndicator) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowQ3) ||
                     e.PropertyName == nameof(CapabilityViewModel.ShowCpkIndicator) ||
                     e.PropertyName == nameof(CapabilityViewModel.Lsl) ||
                     e.PropertyName == nameof(CapabilityViewModel.Usl) ||
                     e.PropertyName == nameof(CapabilityViewModel.WithinMethod))
            {
                RefreshAllPlots();
            }
        }

        private void DrawHistogram()
        {
            var vm = (CapabilityViewModel)DataContext;

            if (vm?.HistogramValues == null || vm.HistogramValues.Length == 0)
            {
                HistogramPlot.Plot.Clear();
                HistogramPlot.Refresh();
                return;
            }

            var options = new HistogramOptions
            {
                ShowMean = vm.ShowMean,
                Mean = vm.Mean,
                ShowMedian = false,
                ShowP05 = false,
                ShowP95 = false,
                ShowKDE = true,
                ShowLSL = vm.ShowLSL && vm.Lsl.HasValue,
                LSL = vm.Lsl ?? 0.0,
                ShowUSL = vm.ShowUSL && vm.Usl.HasValue,
                USL = vm.Usl ?? 0.0,
                ShowNormalDistribution = vm.ShowNormalDistribution,
                NormalDistributionMean = vm.Mean,
                StandardDeviation = vm.StandardDeviationWithin
            };

            RQSapp.Helpers.HistogramPlot.Draw(
                HistogramPlot.Plot,
                vm.HistogramValues,
                options
            );

            HistogramPlot.Refresh();
        }

        private void DrawPositionIndicator()
        {
            var vm = (CapabilityViewModel)DataContext;
            if (vm == null) return;

            if (!vm.Lsl.HasValue && !vm.Usl.HasValue)
            {
                PositionIndicatorPlot.Plot.Clear();
                PositionIndicatorPlot.Refresh();
                return;
            }

            var positionOptions = new RQSapp.Helpers.PositionIndicatorOptions
            {
                LSL = vm.Lsl ?? 0.0,
                USL = vm.Usl ?? 0.0,
                ShowQ1 = vm.ShowQ1,
                Q1 = vm.Q1,
                ShowMean = vm.ShowMeanIndicator,
                Mean = vm.Mean,
                ShowMedian = vm.ShowMedian,
                Median = vm.Median,
                ShowQ3 = vm.ShowQ3,
                Q3 = vm.Q3
            };

            RQSapp.Helpers.PositionIndicatorPlot.Draw(PositionIndicatorPlot.Plot, positionOptions);
            PositionIndicatorPlot.Refresh();
        }

        private void DrawCapabilityScale()
        {
            var vm = (CapabilityViewModel)DataContext;
            if (vm == null) return;

            var options = new CapabilityScaleOptions
            {
                ShowCp = vm.ShowCpIndicator,
                Cp = vm.Cp ?? 0,
                ShowCpk = vm.ShowCpkIndicator,
                Cpk = vm.Cpk ?? 0,
                // Optional: Map Pp / Ppk if your ViewModel contains them
                ShowPp = vm.ShowPpIndicator,
                Pp = vm.Pp ?? 0,
                ShowPpk = vm.ShowPpkIndicator,
                Ppk = vm.Ppk ?? 0
            };

            // Use CapabilityScalePlotHelper to draw using active theme settings
            RQSapp.Helpers.CapabilityScalePlot.Draw(CapabilityScalePlot.Plot, options);
            CapabilityScalePlot.Refresh();
        }

        private void DatasetGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
        {
            e.ClipboardRowContent.RemoveAll(cell =>
                cell.Column.Header?.ToString() == "Part Idx");
        }

        private void PasteExcelData()
        {
            string clipboardText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipboardText) || DataContext is not CapabilityViewModel vm) return;

            var rows = clipboardText.Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);

            if (rows.Length == 0) return;

            List<List<double>> parsedMatrix = new();

            foreach (var row in rows)
            {
                var cells = row.Split('\t');
                List<double> parsedRow = new();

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

            int pastedSubgroups = parsedMatrix.Max(r => r.Count);
            int pastedSampleSize = parsedMatrix.Count;

            vm.NumSubgroups = pastedSubgroups;
            vm.SubgroupSize = pastedSampleSize;
            vm.SubgroupHeaders.Clear();

            var table = new DataTable();
            table.Columns.Add("Part Idx", typeof(int));

            for (int g = 1; g <= pastedSubgroups; g++)
            {
                string headerName = $"Subgroup {g}";
                vm.SubgroupHeaders.Add(new SubgroupHeader { Index = g, Name = headerName });
                table.Columns.Add(headerName, typeof(double));
            }

            for (int r = 0; r < pastedSampleSize; r++)
            {
                var newRow = table.NewRow();
                newRow[0] = r + 1;

                for (int c = 0; c < pastedSubgroups; c++)
                {
                    if (c < parsedMatrix[r].Count)
                        newRow[c + 1] = parsedMatrix[r][c];
                    else
                        newRow[c + 1] = 0.0;
                }

                table.Rows.Add(newRow);
            }

            vm.SubgroupTable = table;
            vm.PushToStudy();
            BuildDataGridColumns();
        }

        private void DatasetGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteExcelData();
                e.Handled = true;
            }
        }

        private void DatasetGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditingElement is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = "0";
            }
        }

        private void DatasetSizeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
            {
                tb.Text = "0";
            }
        }

        private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (Mouse.DirectlyOver is DependencyObject hoveredElement)
            {
                DependencyObject current = hoveredElement;
                ScottPlot.WPF.WpfPlot? targetPlot = null;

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

        private void SaveCapabilityPlots()
        {
            var vm = (CapabilityViewModel)DataContext;
            var study = vm.CurrentStudy as CapabilityStudy;

            if (study == null) return;

            study.PlotImages.Clear();
            study.PlotImages.Add(CapturePlot(HistogramPlot));
            study.PlotImages.Add(CapturePlot(PositionIndicatorPlot));
            study.PlotImages.Add(CapturePlot(CapabilityScalePlot));
        }

        private void BtnImportData_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not CapabilityViewModel vm) return;

            // Automatically assign target dimensions based on the chosen number of subgroups (fallback to 1 if unassigned)
            int targetDimensions = vm.NumSubgroups > 0 ? vm.NumSubgroups : 1;

            // Passing "Subgroup" first, then "Measurement" enables the dual-mode tabs and auto-pivots on Accept
            var importWindow = new DataImportWindow(targetDimensions, "Subgroup", "Measurement")
            {
                Owner = Window.GetWindow(this)
            };

            if (importWindow.ShowDialog() == true)
            {
                DataTable resultData = importWindow.ExtractedData;
                if (resultData == null || resultData.Rows.Count == 0) return;

                int importedSubgroups = resultData.Columns.Count;
                int importedSampleSize = resultData.Rows.Count;

                vm.NumSubgroups = importedSubgroups;
                vm.SubgroupSize = importedSampleSize;
                vm.SubgroupHeaders.Clear();

                var table = new DataTable();
                table.Columns.Add("Part Idx", typeof(int));

                for (int c = 0; c < importedSubgroups; c++)
                {
                    string colHeader = string.IsNullOrWhiteSpace(resultData.Columns[c].ColumnName)
                        ? $"Subgroup {c + 1}"
                        : resultData.Columns[c].ColumnName;

                    vm.SubgroupHeaders.Add(new SubgroupHeader { Index = c + 1, Name = colHeader });
                    table.Columns.Add(colHeader, typeof(double));
                }

                for (int r = 0; r < importedSampleSize; r++)
                {
                    var newRow = table.NewRow();
                    newRow[0] = r + 1;

                    for (int c = 0; c < importedSubgroups; c++)
                    {
                        object cellVal = resultData.Rows[r][c];
                        if (cellVal != null && double.TryParse(cellVal.ToString(), out double parsedDouble))
                        {
                            newRow[c + 1] = parsedDouble;
                        }
                        else
                        {
                            newRow[c + 1] = 0.0;
                        }
                    }

                    table.Rows.Add(newRow);
                }

                vm.SubgroupTable = table;
                vm.PushToStudy();
                BuildDataGridColumns();
            }
        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not CapabilityViewModel vm) return;

            var study = vm.CurrentStudy as CapabilityStudy;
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

        private void Configuration_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not CapabilityViewModel vm || vm.CurrentStudy == null)
            {
                return;
            }

            var window = new CapabilityConfiguration(vm.CurrentStudy)
            {
                Owner = Window.GetWindow(this)
            };

            if (window.ShowDialog() == true)
            {
                vm.CurrentStudy.IsDirty = true;
                vm.AnalyzeCapabilityCommand.Execute(null);
            }
        }

        private void PlayHelpVideo_Click(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("CapabilityHelpVideo", "Capacidad");
        }
    }
}