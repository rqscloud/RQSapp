using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using RQSapp.Core.Cloud;
using RQSapp.Helpers;
using RQSapp.Licensing;
using RQSapp.Media.SoundEffects;
using RQSapp.Persistence;
using RQSapp.Reports;
using RQSapp.Services;
using RQSapp.ViewModels;
using RQSapp.ViewModels.GageRR;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RQSapp
{
    public partial class App : Application
    {
        // Replace with your deployed Cloud Run URL (or load from Settings/appsettings)
        private const string CloudApiBaseUrl = "https://iso-auditor-api-759673497333.us-central1.run.app";

        public static ServiceProvider ServiceProvider { get; private set; }

        public App()
        {
            ServiceCollection services = new ServiceCollection();
            ConfigureServices(services);
            ServiceProvider = services.BuildServiceProvider();
            Ioc.Default.ConfigureServices(ServiceProvider);
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Load once and reuse across all windows
            string iconPath = Path.Combine(
    AppDomain.CurrentDomain.BaseDirectory, "Media", "RQS_Logo1.png");

            if (File.Exists(iconPath))
            {
                var appIcon = BitmapFrame.Create(new Uri(iconPath, UriKind.Absolute));

                EventManager.RegisterClassHandler(
                    typeof(Window),
                    FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((sender, _) =>
                    {
                        if (sender is Window win && win.Icon == null)
                        {
                            win.Icon = appIcon;
                        }
                    }));
            }

            // Prevent premature exit when modal LicenseActivationWindow closes before MainWindow opens
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // 1. Cargar tema
            string savedTheme = RQSapp.Properties.Settings.Default.SelectedTheme;
            if (string.IsNullOrWhiteSpace(savedTheme))
            {
                savedTheme = "Light";
            }
            ApplyAppTheme(savedTheme);

            // 2. Cargar idioma con fallback a "es" si está vacío en Settings
            string savedLanguage = RQSapp.Properties.Settings.Default.DefaultLanguage;
            if (string.IsNullOrWhiteSpace(savedLanguage))
            {
                savedLanguage = "es";
            }

            var langInfo = LanguageManager.SupportedLanguages?.FirstOrDefault(l => l.Code == savedLanguage)
                        ?? LanguageManager.SupportedLanguages?.FirstOrDefault();

            if (langInfo != null)
            {
                LanguageManager.SetLanguage(langInfo);
            }

            // 2.5 Cargar preferencia de efectos de sonido
            SoundEffectsManager.SetEnabled(RQSapp.Properties.Settings.Default.EnableSoundEffects);

            // 3. Validación de licencia en arranque + renovación silenciosa de 30 días
            var licenseService = ServiceProvider.GetRequiredService<ILicenseService>();

            if (licenseService.IsValid)
            {
                // Lease local válido: entra directo y renueva los 30 días en segundo plano
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await licenseService.ValidateOnStartupAsync();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Background license refresh failed: {ex.Message}");
                    }
                });
            }
            else
            {
                // Sin licencia o expirada (>30 días offline): intenta auto-renovar si ya hay clave guardada
                await licenseService.ValidateOnStartupAsync();

                if (!licenseService.IsValid)
                {
                    var activationWindow = new LicenseActivationWindow(licenseService);
                    bool? activated = activationWindow.ShowDialog();

                    if (activated != true || !licenseService.IsValid)
                    {
                        // El usuario cerró o canceló sin activar -> cerrar la aplicación por completo
                        ServiceProvider?.Dispose();
                        Shutdown(0);
                        return;
                    }
                }
            }

            // 4. Licencia válida: abrir ventana principal y restaurar cierre normal al cerrarla
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Detiene el PeriodicTimer de LicenseService y libera HttpClients
            ServiceProvider?.Dispose();
            base.OnExit(e);
        }

        public static void ApplyAppTheme(string theme)
        {
            string themePath = theme == "Dark"
                ? "/RQSapp;component/Resources/Themes/DarkTheme.xaml"
                : "/RQSapp;component/Resources/Themes/LightTheme.xaml";

            try
            {
                var newThemeDict = new ResourceDictionary { Source = new Uri(themePath, UriKind.Relative) };
                var mergedDicts = Current.Resources.MergedDictionaries;

                var currentTheme = mergedDicts.FirstOrDefault(d =>
                    d.Source != null &&
                    (d.Source.OriginalString.IndexOf("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     d.Source.OriginalString.IndexOf("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0));

                if (currentTheme != null)
                {
                    int index = mergedDicts.IndexOf(currentTheme);
                    mergedDicts[index] = newThemeDict;
                }
                else
                {
                    mergedDicts.Add(newThemeDict);
                }

                ThemeManager.RaiseThemeChanged();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Theme loading failed on startup: {ex.Message}");
            }
        }

        public static class ThemeManager
        {
            public static event Action ThemeChanged;

            public static void RaiseThemeChanged()
            {
                ThemeChanged?.Invoke();
            }
        }

        private void ConfigureServices(ServiceCollection services)
        {
            var baseUri = new Uri(CloudApiBaseUrl);

            services.AddSingleton<ApplicationStateService>();
            services.AddSingleton<LicenseStorageService>();
            services.AddSingleton<LicenseSignatureService>();
            services.AddSingleton<MachineFingerprintService>();

            // Dedicated plain HttpClient for LicenseService (/v1/auth/activate) -> avoids circular DI
            services.AddSingleton<ILicenseService>(sp =>
            {
                var authHttpClient = new HttpClient
                {
                    BaseAddress = baseUri,
                    Timeout = TimeSpan.FromSeconds(20)
                };

                return new LicenseService(
                    sp.GetRequiredService<LicenseStorageService>(),
                    sp.GetRequiredService<LicenseSignatureService>(),
                    sp.GetRequiredService<MachineFingerprintService>(),
                    authHttpClient);
            });

            // Authenticated HttpClient for Cloud Auditor endpoints (/parse, /vault, /auditor/run)
            services.AddSingleton<LicenseAuthHandler>();
            services.AddKeyedSingleton<HttpClient>("CloudAuditorClient", (sp, _) =>
            {
                var handler = sp.GetRequiredService<LicenseAuthHandler>();
                handler.InnerHandler = new HttpClientHandler();

                return new HttpClient(handler)
                {
                    BaseAddress = baseUri,
                    Timeout = TimeSpan.FromMinutes(5)
                };
            });

            services.AddTransient<BasicStatisticsViewModel>();
            services.AddTransient<CapabilityViewModel>();
            services.AddTransient<RQSViewModel>();
            services.AddTransient<StudyRepository>();
            services.AddSingleton<ReportService>();
            services.AddTransient<TrendMonitoringViewModel>();
            services.AddTransient<GageRRViewModel>();
            services.AddSingleton<MetadataTemplateService>();
            services.AddTransient<SuiteViewModel>();

            services.AddSingleton<ICloudApiManager, CloudApiManager>();
        }
    }
}
