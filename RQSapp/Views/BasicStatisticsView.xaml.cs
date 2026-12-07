using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Datasets;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Media.HelpVideos;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.ViewModels;
using RQSapp.Views.Reports;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RQSapp.Views
{
    public partial class BasicStatisticsView : Page
    {
        public BasicStatisticsView()
        {
            InitializeComponent();

            DataContext = App.ServiceProvider.GetRequiredService<BasicStatisticsViewModel>();

            PlotStyleHelper.ApplyDarkTheme(HistogramPlot.Plot);
            var vm = (BasicStatisticsViewModel)DataContext;
            vm.PropertyChanged += Vm_PropertyChanged;

            HistogramPlot.Plot.Clear();
            HistogramPlot.Refresh();
            DrawHistogram();
        }

        private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName ==
                nameof(BasicStatisticsViewModel.HistogramValues)
                ||
                e.PropertyName ==
                nameof(BasicStatisticsViewModel.ShowMean)
                ||
                e.PropertyName ==
                nameof(BasicStatisticsViewModel.ShowMedian)
                ||
                e.PropertyName ==
                nameof(BasicStatisticsViewModel.ShowP05)
                ||
                e.PropertyName ==
                nameof(BasicStatisticsViewModel.ShowP95)
                ||
                e.PropertyName ==
                nameof(BasicStatisticsViewModel.ShowKDE))
            {
                HistogramPlot.Plot.Clear();
                HistogramPlot.Refresh();
                DrawHistogram();
            }
        }

        private void DrawHistogram()
        {
            var vm =
                (BasicStatisticsViewModel)DataContext;

            if (vm.HistogramValues.Length == 0)
                return;

            Helpers.HistogramPlot.Draw(
                HistogramPlot.Plot,
                vm.HistogramValues,
                new HistogramOptions
                {
                    ShowMean = vm.ShowMean,
                    ShowMedian = vm.ShowMedian,
                    ShowP05 = vm.ShowP05,
                    ShowP95 = vm.ShowP95,
                    ShowKDE = vm.ShowKDE,

                    Mean = vm.Mean,
                    Median = vm.Median,
                    P05 = vm.P5,
                    P95 = vm.P95
                });

            HistogramPlot.Refresh();
            var image = HistogramPlot.Plot.GetImageBytes(1000, 600);
            SavePlotToStudy(vm);
        }

        private void SavePlotToStudy(BasicStatisticsViewModel vm)
        {
            var study = vm.CurrentStudy;

            if (study == null)
                return;

            string temp = Path.GetTempFileName();

            HistogramPlot.Plot.SavePng(temp, 1000, 600);

            var bytes = File.ReadAllBytes(temp);

            File.Delete(temp);

            study.PlotImages.Clear();
            study.PlotImages.Add(bytes);
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (Mouse.DirectlyOver is DependencyObject hoveredElement)
            {
                DependencyObject current = hoveredElement;
                ScottPlot.WPF.WpfPlot targetPlot = null;

                // Walk up the visual tree to find the plot under the mouse
                while (current != null)
                {
                    if (current is ScottPlot.WPF.WpfPlot plot)
                    {
                        targetPlot = plot;
                        break;
                    }
                    current = VisualTreeHelper.GetParent(current);
                }

                // If the mouse is hovering over a plot...
                // Si encontramos el gráfico bajo el cursor...
                // Si encontramos el gráfico bajo el cursor...
                if (targetPlot != null)
                {
                    if (e.Delta > 0)
                    {
                        // Zoom In (Acercar ejes X e Y a un 115%)
                        targetPlot.Plot.Axes.Zoom(1.15, 1.15);
                    }
                    else
                    {
                        // Zoom Out (Alejar ejes X e Y a un 0.85%)
                        targetPlot.Plot.Axes.Zoom(0.85, 0.85);
                    }

                    // Refrescamos el control para pintar los cambios en la pantalla
                    targetPlot.Refresh();

                    // Bloqueamos el scroll del layout para que no se mueva la pantalla
                    e.Handled = true;
                    return;
                }
            }

            // Allow normal layout scrolling everywhere else
            base.OnPreviewMouseWheel(e);
        }

        private void DatasetGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
        {
            // Remove the cell data corresponding to the "Index" column
            e.ClipboardRowContent.RemoveAll(cell =>
                cell.Column.Header?.ToString() == "Index" ||
                cell.Column.SortMemberPath == "Index");
        }

        private void PasteExcelData()
        {
            string clipboardText =
                Clipboard.GetText();

            if (string.IsNullOrWhiteSpace(
                clipboardText))
            {
                return;
            }

            var vm =
                (BasicStatisticsViewModel)
                DataContext;

            var rows =
                clipboardText.Split(
                    new[] { "\r\n", "\n" },
                    StringSplitOptions.RemoveEmptyEntries);

            vm.DatasetPoints.Clear();

            int index = 1;

            foreach (var row in rows)
            {
                var cells =
                    row.Split('\t');

                foreach (var cell in cells)
                {
                    if (double.TryParse(
                        cell,
                        out double value))
                    {
                        vm.DatasetPoints.Add(
                            new DatasetPoint
                            {
                                Index = index++,
                                Value = value
                            });
                    }
                }
            }

            vm.DatasetSize =
                vm.DatasetPoints.Count;
        }

        private void DatasetGrid_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.V &&
                Keyboard.Modifiers == ModifierKeys.Control)
            {
                PasteExcelData();

                e.Handled = true;
            }
        }


        private void DatasetGrid_CellEditEnding(
            object sender,
            DataGridCellEditEndingEventArgs e)
        {
            if (e.EditingElement is TextBox tb)
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.Text = "0";
                }
            }
        }

        private void DatasetSizeTextBox_LostFocus(
        object sender,
        RoutedEventArgs e)
        {
            if (sender is TextBox tb)
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.Text = "0";
                }
            }
        }

        private void BtnImportData_Click(object sender, RoutedEventArgs e)
        {
            // 1. BasicStatisticsView expects exactly 1 factor/variable
            int targetDimensions = 1;

            // 2. Open the DataImportWindow configured strictly for 1 factor slot
            var importWindow = new DataImportWindow(targetDimensions)
            {
                Owner = Window.GetWindow(this)
            };

            // 3. Extract and load data into ViewModel upon accepting
            if (importWindow.ShowDialog() == true)
            {
                System.Data.DataTable resultData = importWindow.ExtractedData;

                if (resultData == null || resultData.Rows.Count == 0) return;

                if (DataContext is BasicStatisticsViewModel vm)
                {
                    vm.DatasetPoints.Clear();

                    int index = 1;

                    // Iterate over each row in the selected factor column
                    foreach (System.Data.DataRow row in resultData.Rows)
                    {
                        if (row[0] != null && double.TryParse(row[0].ToString(), out double parsedValue))
                        {
                            vm.DatasetPoints.Add(new DatasetPoint
                            {
                                Index = index++,
                                Value = parsedValue
                            });
                        }
                    }

                    // Sync the dataset size property with the new row count
                    vm.DatasetSize = vm.DatasetPoints.Count;
                }
            }
        }

        private void DataSetGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {

        }

        private void Report_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not BasicStatisticsViewModel vm)
                return;

            var study = vm.CurrentStudy as BasicStatisticsStudy;

            // Obtener la ventana actual para centrar la notificación sobre ella
            var parentWindow = Window.GetWindow(this);

            // 1. Validaciones previas en la vista antes de intentar procesar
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

            // 2. Si todo está bien, procedemos normalmente
            var reportService = App.ServiceProvider.GetRequiredService<ReportService>();
            var report = reportService.GenerateReport(study, key => LocalizedResourceHelper.GetString(key));

            if (report != null)
            {
                var window = new ReportWindow(report);
                window.Show();
            }
        }

        private void PlayHelpVideo_Click(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("BasicHelpVideo", "Forma de la distribucion");
        }
    }
}