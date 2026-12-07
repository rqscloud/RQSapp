using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using NUnit.Util;
using RQSapp.Core.Datasets;
using RQSapp.Core.Engines;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Reports;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.Views;
using RQSapp.Views.Reports;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.Metrics;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Windows;
using System.Windows.Controls;

namespace RQSapp.ViewModels
{
    public partial class BasicStatisticsViewModel : StudyViewModelBase<BasicStatisticsStudy>
    {
        private readonly MetadataTemplateService _templateService;
        private bool _isRefreshingData = false;

        public BasicStatisticsViewModel(
            ApplicationStateService appState,
            ILicenseService licenseService,
            MetadataTemplateService templateService)
            : base(appState, licenseService, templateService)
        {
            _templateService = templateService;
        }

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

        /// Automatically fires when the ViewModel is created and setup.
        protected override void OnStudyInitialized()
        {
            // Initial load behavior
            OnStudyRefreshed();
            //AnalyzeData();
        }

        /// Fires whenever AppState.CurrentStudy changes dynamically.
        protected override void OnStudyRefreshed()
        {
            RefreshFromStudy();
        }

        public override void PushToStudy()
        {
            if (CurrentStudy == null) return;

            CurrentStudy.Dataset ??= new Core.Datasets.Dataset();
            CurrentStudy.Dataset.Points = new System.Collections.ObjectModel.ObservableCollection
                <RQSapp.Core.Datasets.DatasetPoint>(DatasetPoints);
        }

        private void RefreshFromStudy()
        {
            if (CurrentStudy == null) return;

            if (!LicenseService.IsFeatureEnabled(LicenseFeature.BasicStatisticsAnalysis))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_BasicStats_FeatureLocked_Title"),
                    LocalizedResourceHelper.GetString("Notif_BasicStats_FeatureLocked_Msg1")
                );
                return;
            }

            _isRefreshingData = true;

            try
            {
                // RESET EVERYTHING
                Mean = 0;
                StandardDeviation = 0;
                Variance = 0;
                Minimum = 0;
                Maximum = 0;
                Median = 0;
                Mad = 0;
                Q1 = 0;
                Q3 = 0;
                Iqr = 0;
                Rang = 0;
                P5 = 0;
                P95 = 0;
                Skewness = 0;
                Kurtosis = 0;
                Samplesize = 0;

                HistogramValues = [];

                DatasetPoints.Clear();

                if (CurrentStudy.Dataset != null && CurrentStudy.Dataset.Points != null)
                {
                    foreach (var point in CurrentStudy.Dataset.Points)
                    {
                        DatasetPoints.Add(new DatasetPoint
                        {
                            Index = point.Index,
                            Value = point.Value
                        });
                    }

                    DatasetSize = DatasetPoints.Count;
                }

                if (CurrentStudy.Result != null)
                {
                    Mean = CurrentStudy.Result.Mean;
                    StandardDeviation = CurrentStudy.Result.StandardDeviation;
                    Variance = CurrentStudy.Result.Variance;
                    Minimum = CurrentStudy.Result.Minimum;
                    Maximum = CurrentStudy.Result.Maximum;
                    Median = CurrentStudy.Result.Median;
                    Mad = CurrentStudy.Result.MAD;
                    Q1 = CurrentStudy.Result.Q1;
                    Q3 = CurrentStudy.Result.Q3;
                    Iqr = CurrentStudy.Result.IQR;
                    Rang = CurrentStudy.Result.Rang;
                    P5 = CurrentStudy.Result.P5;
                    P95 = CurrentStudy.Result.P95;
                    Skewness = CurrentStudy.Result.Skewness;
                    Kurtosis = CurrentStudy.Result.Kurtosis;
                    Samplesize = CurrentStudy.Result.SampleSize;

                    HistogramValues = CurrentStudy.Dataset?.Points
                        .Select(x => x.Value)
                        .ToArray() ?? [];
                }

                //AnalyzeData();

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
                    LocalizedResourceHelper.GetString("Notif_BasicStats_Ex_RefreshFromStudy_Title"),
                    ex.Message
                );
            }
            finally
            {
                _isRefreshingData = false;
            }
        }

        private void UpdateStudyFromView()
        {
            if (CurrentStudy?.Dataset == null) return;

            CurrentStudy.Dataset.Points.Clear();

            foreach (var point in DatasetPoints)
            {
                CurrentStudy.Dataset.Points.Add(
                    new DatasetPoint
                    {
                        Index = point.Index,
                        Value = point.Value
                    });
            }
        }

        [ObservableProperty] private ObservableCollection<string> _generalTemplatesList = new();
        [ObservableProperty] private ObservableCollection<string> _technicalTemplatesList = new();

        // Currently typed or selected names
        [ObservableProperty] private string _selectedGeneralTemplate = "DefaultGeneral";
        [ObservableProperty] private string _selectedTechnicalTemplate = "DefaultTechnical";

        public ObservableCollection<DatasetPoint> DatasetPoints
        { get; set; } = new();

        [ObservableProperty]
        private int datasetSize;

        [ObservableProperty]
        private double mean;

        [ObservableProperty]
        private double standardDeviation;

        [ObservableProperty]
        private double variance;

        [ObservableProperty]
        private double minimum;

        [ObservableProperty]
        private double maximum;

        [ObservableProperty]
        private double median;

        [ObservableProperty]
        private double mad;

        [ObservableProperty]
        private double q1;

        [ObservableProperty]
        private double q3;

        [ObservableProperty]
        private double iqr;

        [ObservableProperty]
        private double rang;

        [ObservableProperty]
        private double p5;

        [ObservableProperty]
        private double p95;

        [ObservableProperty]
        private double skewness;

        [ObservableProperty]
        private double kurtosis;

        [ObservableProperty]
        private double samplesize;

        [ObservableProperty]
        private double[] histogramValues = [];

        [ObservableProperty]
        private BasicStatisticsResult? result;

        [ObservableProperty] private string organizationName = "";
        [ObservableProperty] private string departmentName = "";
        [ObservableProperty] private string studyName = "";
        [ObservableProperty] private string responsible = "";
        [ObservableProperty] private string project = "";

        [ObservableProperty] private string characteristic = "";
        [ObservableProperty] private string units = "";

        [ObservableProperty] private string instrument1 = "";
        [ObservableProperty] private string resolution1 = "";

        [ObservableProperty] private string instrument2 = "";
        [ObservableProperty] private string resolution2 = "";

        [ObservableProperty] private string studyNotes = "";
        [ObservableProperty]
        private DateTime studyDate;

        [ObservableProperty]
        private bool showMean = true;

        [ObservableProperty]
        private bool showMedian = true;

        [ObservableProperty]
        private bool showP95 = true;

        [ObservableProperty]
        private bool showP05 = true;

        [ObservableProperty]
        private bool showKDE = true;

        [RelayCommand]
        private void GenerateDataset()
        {
            int current = DatasetPoints.Count;
            int target = DatasetSize;

            if (target < 1 || target > 10000)
            {
                if (!_isRefreshingData)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InvalidDatasetSize_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InvalidDatasetSize_Msg1")
                    );
                }
                return;
            }

            // EXPAND
            if (target > current)
            {
                for (int i = current; i < target; i++)
                {
                    DatasetPoints.Add(new DatasetPoint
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
                    DatasetPoints.RemoveAt(i);
                }
            }

            // FIX INDEXES (important)
            for (int i = 0; i < DatasetPoints.Count; i++)
            {
                DatasetPoints[i].Index = i + 1;
            }

            PushToStudy();

            if (!_isRefreshingData && CurrentStudy != null)
            {
                CurrentStudy.IsDirty = true;
            }
        }

        [RelayCommand]
        private void AnalyzeData()
        {
            try
            {
                // 1. License Check
                if (!LicenseService.IsFeatureEnabled(LicenseFeature.BasicStatisticsAnalysis))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_FeatureLocked_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_FeatureLocked_Msg1")
                    );
                    return;
                }

                // 2. Minimum Sample Size Check (N >= 4 required for unbiased sample kurtosis & shape metrics)
                if (DatasetPoints.Count < 4)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InsufficientData_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InsufficientData_Msg1")
                    );
                    return;
                }

                // 3. NaN / Infinity Check
                if (DatasetPoints.Any(p => double.IsNaN(p.Value) || double.IsInfinity(p.Value)))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InvalidNumeric_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_InvalidNumeric_Msg1")
                    );
                    return;
                }

                // 4. All-Zero Dataset Check (Unedited Default Grid)
                if (DatasetPoints.All(p => p.Value == 0.0))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_AllZeros_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_AllZeros_Msg1")
                    );
                    return;
                }

                // 5. Zero Variance / Constant Data Check
                if (DatasetPoints.Select(p => p.Value).Distinct().Count() <= 1)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_ZeroVariation_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_ZeroVariation_Msg1")
                    );
                    return;
                }

                // 6. Low Sample Size Warning
                if (DatasetPoints.Count <= 15)
                {
                    bool userConfirmed = ShowWarningConfirmation(
                        LocalizedResourceHelper.GetString("Notif_BasicStats_LowDataWarning_Title"),
                        LocalizedResourceHelper.GetString("Notif_BasicStats_LowDataWarning_Msg1")
                    );

                    if (!userConfirmed)
                    {
                        return;
                    }
                }

                UpdateStudyFromView();

                StatisticsEngine engine = new();

                var values = DatasetPoints.Select(p => p.Value);

                var result = engine.Analyze(values);

                CurrentStudy.Result = result;

                if (!_isRefreshingData && CurrentStudy != null)
                {
                    CurrentStudy.IsDirty = true;
                }

                Mean = result.Mean;
                StandardDeviation = result.StandardDeviation;
                Variance = result.Variance;
                Minimum = result.Minimum;
                Maximum = result.Maximum;
                Median = result.Median;
                Mad = result.MAD;
                Q1 = result.Q1;
                Q3 = result.Q3;
                Iqr = result.IQR;
                Rang = result.Rang;
                P5 = result.P5;
                P95 = result.P95;
                Skewness = result.Skewness;
                Kurtosis = result.Kurtosis;
                Samplesize = result.SampleSize;

                // HISTOGRAM LOGIC
                var valueList = values.ToList();
                HistogramValues = valueList.ToArray();

                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,
                    new Action(() =>
                    {
                        PushToStudy(); // Sincroniza la colección del Grid al modelo de datos
                        AppState.CaptureSnapshot(); // Sella la instantánea limpia de este estado calculado
                    }));
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_BasicStats_Ex_AnalyzeData_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void PlayHelpVideo()
        {
            Window videoWindow = new Window
            {
                Title = "Distribution Shape",
                Width = 800,
                Height = 480,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = System.Windows.Media.Brushes.Black,
                Content = new MediaElement
                {
                    Source = new Uri(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media/DistributionShape_Video.mp4")),
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Stop
                }
            };

            // Auto-start playing when the window opens
            videoWindow.Loaded += (s, e) => ((MediaElement)videoWindow.Content).Play();
            videoWindow.ShowDialog();
        }
    }
}