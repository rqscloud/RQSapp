using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using RQSapp.Core.Studies;
using RQSapp.Licensing;
using RQSapp.Persistence;
using RQSapp.Resources.Languages;
using RQSapp.Services;
using RQSapp.Views;
using RQSapp.Views.GageRR;
using System.ComponentModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace RQSapp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            // 1. ESCUCHADOR DE CAMBIO DE PESTAÑA:
            // Sincroniza AppState.CurrentStudy con la pestaña que el usuario tiene enfrente
            StudiesTabControl.SelectionChanged += StudiesTabControl_SelectionChanged;

            var license = App.ServiceProvider.GetRequiredService<ILicenseService>();

            if (license.State != LicenseState.Valid)
            {
                string licenseMessageKey = license.State switch
                {
                    LicenseState.Expired => "Notif_Main_LicenseExpired_Msg1",
                    LicenseState.InvalidSignature => "Notif_Main_LicenseInvalidSig_Msg1",
                    LicenseState.MissingLicense => "Notif_Main_LicenseMissing_Msg1",
                    LicenseState.MissingSignature => "Notif_Main_LicenseMissingSig_Msg1",
                    LicenseState.InvalidMachine => "Notif_Main_LicenseInvalidMachine_Msg1",
                    _ => "Notif_Main_LicenseInvalid_Msg1"
                };

                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_LicenseError_Title"),
                    LocalizedResourceHelper.GetString(licenseMessageKey),
                    NotificationType.Destructive);

                Close();
                return;
            }

            var repo = new StudyRepository();

            // Carga inicial del Dashboard
            CargarDashboardInicial();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            var openStudyTabs = StudiesTabControl.Items
                .OfType<TabItem>()
                .Where(t => t.Tag is IStudy)
                .ToList();

            foreach (var tab in openStudyTabs)
            {
                // If the user cancels closing on any dirty tab, abort window closing
                if (!TryCloseTab(tab))
                {
                    e.Cancel = true;
                    return;
                }
            }

            base.OnClosing(e);
        }

        /// <summary>
        /// Se dispara cada vez que el usuario selecciona o cambia de pestaña.
        /// Actualiza AppState.CurrentStudy instantáneamente leyendo el Tag de la pestaña.
        /// </summary>
        private void StudiesTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source is TabControl && StudiesTabControl.SelectedItem is TabItem selectedTab)
            {
                var appState = App.ServiceProvider.GetService<ApplicationStateService>();
                if (appState == null) return;

                // Acceso instantáneo y síncrono al estudio desde la propiedad Tag
                if (selectedTab.Tag is IStudy activeStudy)
                {
                    appState.CurrentStudy = activeStudy;
                    return;
                }

                // Si es el Dashboard u otra pestaña que no contiene estudio
                appState.CurrentStudy = null;
            }
        }

        private void CargarDashboardInicial()
        {
            try
            {
                var dashboardView = new DashboardView();

                Frame tabFrame = new Frame
                {
                    NavigationUIVisibility = NavigationUIVisibility.Hidden,
                    Content = dashboardView
                };

                TabItem dashboardTab = new TabItem
                {
                    Header = "Dashboard",
                    Content = tabFrame,
                    Visibility = Visibility.Collapsed
                };

                StudiesTabControl.Items.Add(dashboardTab);
                StudiesTabControl.SelectedItem = dashboardTab;
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Ex_LoadDashboard_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        private void NewStudyButton_Click(object sender, RoutedEventArgs e)
        {
            var selectionWindow = new StudySelectionWindow
            {
                Owner = this
            };

            if (selectionWindow.ShowDialog() == true)
            {
                var appState = App.ServiceProvider.GetService<ApplicationStateService>();

                if (appState?.CurrentStudy != null)
                {
                    NavigateToStudy(appState.CurrentStudy);
                }
            }
        }

        private void OpenStudyButton_Click(object sender, RoutedEventArgs e)
        {
            var appState = App.ServiceProvider.GetRequiredService<ApplicationStateService>();

            if (appState.CheckIfDirty())
            {
                bool? userConfirmed = ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_UnsavedChanges_Title"),
                    LocalizedResourceHelper.GetString("Notif_Main_OpenOverwrite_Msg1"),
                    NotificationType.Warning,
                    showCancelButton: true);

                if (userConfirmed != true) return;
            }

            var window = new OpenStudyWindow
            {
                Owner = this
            };

            bool? dialogResult = window.ShowDialog();

            if (dialogResult == true && appState.CurrentStudy != null)
            {
                NavigateToStudy(appState.CurrentStudy);
            }
        }

        private void CopyStudyButton_Click(object sender, ExecutedRoutedEventArgs e)
        {
            var appState = App.ServiceProvider.GetService<ApplicationStateService>();

            if (appState?.CurrentStudy == null)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Notice_Title"),
                    LocalizedResourceHelper.GetString("Notif_Main_NoActiveStudyCopy_Msg1"),
                    NotificationType.Informative);
                return;
            }

            if (appState.CurrentStudy.Id == 0)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Notice_Title"),
                    LocalizedResourceHelper.GetString("Notif_Main_SaveBeforeCopy_Msg1"),
                    NotificationType.Informative);
                return;
            }

            bool? userConfirmed = ShowNotification(
                LocalizedResourceHelper.GetString("Notif_Main_ConfirmCopy_Title"),
                string.Format(
                    LocalizedResourceHelper.GetString("Notif_Main_ConfirmCopy_Msg1"),
                    appState.CurrentStudy.StudyName),
                NotificationType.Informative,
                showCancelButton: true);

            if (userConfirmed != true) return;

            try
            {
                // Flush pending UI edits to the source study before cloning
                FlushActiveTabToStudy();

                var json = JsonSerializer.Serialize(
                    appState.CurrentStudy,
                    appState.CurrentStudy.GetType());

                var copy = (IStudy)JsonSerializer.Deserialize(
                    json,
                    appState.CurrentStudy.GetType())!;

                string baseName = appState.CurrentStudy.Metadata?.StudyName
                    ?? appState.CurrentStudy.StudyName;
                string copyName = $"{baseName} - Copy";

                copy.Id = 0;
                copy.StudyName = copyName;
                if (copy.Metadata != null)
                {
                    copy.Metadata.StudyName = copyName;
                }
                copy.CreatedAt = DateTime.Now;
                copy.IsDirty = false;

                var repository = App.ServiceProvider.GetRequiredService<StudyRepository>();
                repository.Save(copy);

                appState.CurrentStudy = copy;
                appState.CaptureSnapshot();

                NavigateToStudy(copy);

                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Success_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Main_CopySuccess_Msg1"),
                        copyName),
                    NotificationType.Informative);
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Ex_CopyStudy_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        private void SaveStudyButton_Click(object sender, ExecutedRoutedEventArgs e)
        {
            var appState = App.ServiceProvider.GetService<ApplicationStateService>();

            if (appState?.CurrentStudy == null)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Warning_Title"),
                    LocalizedResourceHelper.GetString("Notif_Main_NoActiveStudySave_Msg1"),
                    NotificationType.Warning);
                return;
            }

            try
            {
                // 1. Traverse tab content to trigger PushToStudy on the active ViewModel
                FlushActiveTabToStudy();

                // 2. Perform the repository save
                var repository = App.ServiceProvider.GetRequiredService<StudyRepository>();
                repository.Save(appState.CurrentStudy);

                appState.CurrentStudy.IsDirty = false;
                appState.CaptureSnapshot();

                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Success_Title"),
                    LocalizedResourceHelper.GetString("Notif_Main_SaveSuccess_Msg1"),
                    NotificationType.Informative);
            }
            catch (Exception ex)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_Ex_SaveStudy_Title"),
                    ex.Message,
                    NotificationType.Destructive);
            }
        }

        private void FlushActiveTabToStudy()
        {
            if (StudiesTabControl.SelectedItem is TabItem selectedTab)
            {
                object? content = selectedTab.Content;
                if (content is Frame frame) content = frame.Content;
                if (content is FrameworkElement element && element.DataContext != null)
                {
                    var pushMethod = element.DataContext.GetType().GetMethod("PushToStudy");
                    pushMethod?.Invoke(element.DataContext, null);
                }
            }
        }

        public void NavigateToStudy(IStudy study)
        {
            if (study == null) return;

            string uniqueHeader = $"{study.StudyName} ({study.GetType().Name.Replace("Study", "")})";

            foreach (TabItem tab in StudiesTabControl.Items)
            {
                if (tab.Header?.ToString() == uniqueHeader)
                {
                    StudiesTabControl.SelectedItem = tab;
                    return;
                }
            }

            Page? studyPage = study switch
            {
                BasicStatisticsStudy => new BasicStatisticsView(),
                CapabilityStudy => new CapabilityView(),
                RQSStudy => new RQSView(),
                TrendStudy => new TrendMonitoringView(),
                GageRrStudy => new GageRRView(),
                SuiteStudy => new SuiteView(),
                _ => null
            };

            if (studyPage == null)
            {
                ShowNotification(
                    LocalizedResourceHelper.GetString("Notif_Main_NavError_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_Main_NoViewRegistered_Msg1"),
                        study.GetType().Name),
                    NotificationType.Destructive);
                return;
            }

            // Inject study into DataContext
            if (studyPage.DataContext != null)
            {
                var studyProperty = studyPage.DataContext.GetType().GetProperty("CurrentStudy");
                studyProperty?.SetValue(studyPage.DataContext, study);
            }

            studyPage.Title = uniqueHeader;

            // Page DEBE estar dentro de un Frame en WPF
            Frame tabFrame = new Frame
            {
                NavigationUIVisibility = NavigationUIVisibility.Hidden,
                Content = studyPage // Asignación síncrona
            };

            TabItem newTab = new TabItem
            {
                Header = uniqueHeader,
                Content = tabFrame,
                Tag = study // Guardamos la referencia al IStudy directamente en Tag
            };

            StudiesTabControl.Items.Add(newTab);
            StudiesTabControl.SelectedItem = newTab;
        }

        private void CloseTabButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button closeButton && FindParent<TabItem>(closeButton) is TabItem tabItem)
            {
                TryCloseTab(tabItem);
            }
        }

        /// <summary>
        /// Synchronizes the tab's ViewModel, checks for unsaved changes, prompts the user if needed,
        /// and safely closes the tab.
        /// </summary>
        /// <returns>True if the tab was closed; false if the action was canceled by the user.</returns>
        private bool TryCloseTab(TabItem tabItem)
        {
            if (tabItem.Tag is IStudy studyToClose)
            {
                // 1. Force the page ViewModel to push pending edits to the model
                if (tabItem.Content is Frame frame &&
                    frame.Content is Page page &&
                    page.DataContext != null)
                {
                    var pushMethod = page.DataContext.GetType().GetMethod("PushToStudy");
                    pushMethod?.Invoke(page.DataContext, null);
                }

                var appState = App.ServiceProvider.GetService<ApplicationStateService>();

                // 2. Evaluate dirty state
                bool isDirty = studyToClose.IsDirty;
                if (appState != null && appState.CurrentStudy == studyToClose)
                {
                    isDirty = isDirty || appState.CheckIfDirty();
                }

                // 3. Prompt user if there are unsaved changes
                if (isDirty)
                {
                    bool? userConfirmed = ShowNotification(
                        LocalizedResourceHelper.GetString("Notif_Main_UnsavedChanges_Title"),
                        string.Format(
                            LocalizedResourceHelper.GetString("Notif_Main_CloseTabDirty_Msg1"),
                            studyToClose.StudyName),
                        NotificationType.Warning,
                        showCancelButton: true);

                    if (userConfirmed != true)
                    {
                        return false; // User canceled closing
                    }
                }

                // 4. Remove study snapshot from application state
                appState?.RemoveSnapshot(studyToClose);
            }

            // 5. Remove tab item from UI
            StudiesTabControl.Items.Remove(tabItem);

            if (StudiesTabControl.Items.Count == 1)
            {
                StudiesTabControl.SelectedIndex = 0;
            }

            return true;
        }

        private T? FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject? parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null) return null;

            if (parentObject is T parent)
                return parent;

            return FindParent<T>(parentObject);
        }

        private void RQSLink_Click(object sender, RoutedEventArgs e)
        {
            var dashboardTab = StudiesTabControl.Items
                .OfType<TabItem>()
                .FirstOrDefault(t => t.Header?.ToString() == "Dashboard");

            if (dashboardTab != null)
            {
                var studyTabsToRemove = StudiesTabControl.Items
                    .OfType<TabItem>()
                    .Where(t => t != dashboardTab)
                    .ToList();

                foreach (var tab in studyTabsToRemove)
                {
                    if (!TryCloseTab(tab))
                    {
                        return; // Abort returning to dashboard if user cancels a dirty tab closure
                    }
                }

                if (dashboardTab.Content is Frame tabFrame)
                {
                    tabFrame.Content = new DashboardView();
                }

                StudiesTabControl.SelectedItem = dashboardTab;
            }
        }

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

        private void AuditorModeButton_Click(object sender, RoutedEventArgs e)
        {
            var existingWindow = Application.Current?.Windows
                .OfType<AuditorModeView>()
                .FirstOrDefault();

            if (existingWindow != null)
            {
                if (existingWindow.WindowState == WindowState.Minimized)
                {
                    existingWindow.WindowState = WindowState.Normal;
                }

                existingWindow.Activate();
                existingWindow.Focus();
                return;
            }

            var auditorWindow = new AuditorModeView
            {
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            var currentWindow = Window.GetWindow(this);
            if (currentWindow != null && currentWindow.IsLoaded)
            {
                auditorWindow.Owner = currentWindow;
            }

            auditorWindow.Show();
        }

        private void EquipmentMethodsButton_Click(object sender, RoutedEventArgs e)
        {
            var existingWindow = Application.Current?.Windows
                .OfType<EquipmentMethodsWindow>()
                .FirstOrDefault();

            if (existingWindow != null)
            {
                if (existingWindow.WindowState == WindowState.Minimized)
                {
                    existingWindow.WindowState = WindowState.Normal;
                }

                existingWindow.Activate();
                existingWindow.Focus();
                return;
            }

            EquipmentMethodsWindow window = new EquipmentMethodsWindow
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            window.Show();
        }

        private bool? ShowNotification(
            string title,
            string message1,
            NotificationType type,
            string? message2 = null,
            bool showCancelButton = false)
        {
            var ownerWindow = IsLoaded
                ? this
                : Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                  ?? Application.Current?.MainWindow;

            var notifyWin = new NotificationWindow(title, message1, type, message2, null, showCancelButton)
            {
                Owner = ownerWindow
            };

            return notifyWin.ShowDialog();
        }
    }
}