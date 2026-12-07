using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using RQSapp.Services;
using RQSapp.Views; 
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RQSapp
{
    public partial class StudySelectionWindow : Window
    {
        private readonly ApplicationStateService _appState;

        public StudySelectionWindow()
        {
            InitializeComponent();

            // Obtenemos de forma segura el estado global de la aplicación
            _appState = App.ServiceProvider.GetRequiredService<ApplicationStateService>();
        }

        #region EVENTOS DE SELECCIÓN DE ESTUDIOS (Mockup Matriz)

        private void SuiteAnalysisCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new SuiteStudy { StudyName = "New Suite Study" });
        }

        private void BasicStatsCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new BasicStatisticsStudy { StudyName = "New Basic Statistics Study" });
        }

        private void CapabilityCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new CapabilityStudy { StudyName = "New Capability Study" });
        }

        private void RqsCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new RQSStudy { StudyName = "New RQS Study" });
        }

        private void TrendCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new TrendStudy { StudyName = "New Trend Study" });
        }

        private void RrCard_Click(object sender, RoutedEventArgs e)
        {
            InitializeNewStudy(new GageRrStudy { StudyName = "New RrStudy Study" });
        }

        #endregion

        #region MÉTODO AUXILIAR DE INICIALIZACIÓN

        private void InitializeNewStudy(IStudy newStudy)
        {
            if (_appState == null) return;

            // 1. Inicializamos propiedades base del nuevo espacio de trabajo
            newStudy.Id = 0;
            newStudy.CreatedAt = DateTime.Now;
            newStudy.Metadata = new StudyMetadata { StudyName = newStudy.StudyName };
            newStudy.IsDirty = false;

            // 2. Asignamos el estudio fresco al ServiceProvider global
            _appState.CurrentStudy = null;
            _appState.CurrentStudy = newStudy;

            // 3. Sellamos el snapshot inicial para el control de cambios (CheckIfDirty)
            _appState.CaptureSnapshot();

            // 4. Indicamos éxito y cerramos la ventana para retornar el control a MainWindow
            this.DialogResult = true;
            this.Close();
        }

        #endregion

        #region ACCIONES COMPLEMENTARIAS

        private void OpenConfigButton_Click(object sender, RoutedEventArgs e)
        {
            GeneralConfigurationWindow configWindow = new GeneralConfigurationWindow();

            var currentWindow = Window.GetWindow(this);
            if (currentWindow != null && currentWindow.IsLoaded)
            {
                configWindow.Owner = currentWindow;
            }

            configWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            configWindow.ShowDialog();
        }

        private void Video_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is MediaElement video)
            {
                video.Play();
            }
        }

        // 2. Esto controla de forma segura el rebobinado al pasar el cursor sin lanzar excepciones
        private void LogoVideo_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is MediaElement video)
            {
                video.Position = TimeSpan.Zero;
                video.Play();
            }
        }

        #endregion
    }
}