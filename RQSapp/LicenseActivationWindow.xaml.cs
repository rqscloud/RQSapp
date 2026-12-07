using System;
using System.Text.Json;
using System.Windows;
using RQSapp.Licensing;

namespace RQSapp
{
    public partial class LicenseActivationWindow : Window
    {
        private readonly ILicenseService _licenseService;
        private readonly bool _isSpanish;

        public LicenseActivationWindow(ILicenseService licenseService)
        {
            InitializeComponent();
            _licenseService = licenseService;

            string lang = RQSapp.Properties.Settings.Default.DefaultLanguage;
            _isSpanish = string.IsNullOrWhiteSpace(lang) ||
                         lang.StartsWith("es", StringComparison.OrdinalIgnoreCase);

            ApplyLocalization();
            PopulateInitialState();
        }

        private void ApplyLocalization()
        {
            if (_isSpanish)
            {
                Title = "Activación de Licencia - Statistical Add-On";
                TitleText.Text = "Activación de Licencia";
                SubtitleText.Text = "Ingrese su clave de licencia para activar este equipo y habilitar su pase offline de 30 días.";
                LicenseKeyLabel.Text = "Clave de Licencia";
                MachineIdLabel.Text = "ID de Equipo (Hardware Fingerprint)";
                CopyMachineIdButton.Content = "Copiar";
                ExitButton.Content = "Salir de la aplicación";
                ActivateButton.Content = "Activar Licencia";
            }
            else
            {
                Title = "License Activation - Statistical Add-On";
                TitleText.Text = "License Activation";
                SubtitleText.Text = "Enter your license key to bind this workstation and enable your 30-day offline lease.";
                LicenseKeyLabel.Text = "License Key";
                MachineIdLabel.Text = "Workstation ID (Hardware Fingerprint)";
                CopyMachineIdButton.Content = "Copy";
                ExitButton.Content = "Exit Application";
                ActivateButton.Content = "Activate License";
            }
        }

        private void PopulateInitialState()
        {
            MachineIdTextBox.Text = _licenseService.CurrentMachineId;

            if (!string.IsNullOrWhiteSpace(_licenseService.CurrentLicenseNumber))
            {
                LicenseKeyTextBox.Text = _licenseService.CurrentLicenseNumber;
            }

            StateBannerText.Text = _licenseService.State switch
            {
                LicenseState.Expired => _isSpanish
                    ? "Su pase offline de 30 días ha expirado (o se detectó un cambio en el reloj del sistema). Conéctese a internet y renueve su licencia."
                    : "Your 30-day offline lease has expired (or a system clock rollback was detected). Connect to the internet to renew.",

                LicenseState.InvalidMachine => _isSpanish
                    ? "La licencia encontrada pertenece a otro equipo. Active una clave con asientos disponibles para este ID de equipo."
                    : "The local license is bound to a different workstation. Activate a key with an available seat for this Machine ID.",

                LicenseState.InvalidSignature or LicenseState.MissingSignature => _isSpanish
                    ? "Los archivos locales de licencia están dañados o no son válidos. Vuelva a activar su clave."
                    : "Local license files are corrupted or invalid. Please re-activate your license key.",

                _ => _isSpanish
                    ? "No se encontró una licencia activa en este equipo. Ingrese su clave para continuar."
                    : "No active license was found on this workstation. Enter your license key to continue."
            };

            LicenseKeyTextBox.Focus();
            LicenseKeyTextBox.SelectAll();
        }

        private async void ActivateButton_Click(object sender, RoutedEventArgs e)
        {
            string key = LicenseKeyTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                ShowError(_isSpanish
                    ? "Por favor, ingrese una clave de licencia válida."
                    : "Please enter a valid license key.");
                LicenseKeyTextBox.Focus();
                return;
            }

            SetBusyState(true);
            FeedbackBorder.Visibility = Visibility.Collapsed;

            try
            {
                var (success, message) = await _licenseService.ActivateOrRefreshAsync(key);

                if (success && _licenseService.IsValid)
                {
                    DialogResult = true;
                    Close();
                    return;
                }

                ShowError(FormatServerMessage(message));
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void CopyMachineIdButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(MachineIdTextBox.Text);
                CopyMachineIdButton.Content = _isSpanish ? "Copiado" : "Copied";
            }
            catch
            {
                // Ignore clipboard lock errors
            }
        }

        private void SetBusyState(bool isBusy)
        {
            LicenseKeyTextBox.IsEnabled = !isBusy;
            ActivateButton.IsEnabled = !isBusy;
            ExitButton.IsEnabled = !isBusy;
            ActivationProgressBar.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
            ActivateButton.Content = isBusy
                ? (_isSpanish ? "Verificando..." : "Verifying...")
                : (_isSpanish ? "Activar Licencia" : "Activate License");
        }

        private void ShowError(string message)
        {
            FeedbackText.Text = message;
            FeedbackBorder.Visibility = Visibility.Visible;
        }

        private string FormatServerMessage(string rawMessage)
        {
            int jsonStart = rawMessage.IndexOf('{');
            if (jsonStart >= 0)
            {
                try
                {
                    using var doc = JsonDocument.Parse(rawMessage[jsonStart..]);
                    if (doc.RootElement.TryGetProperty("detail", out var detailProp))
                    {
                        string detail = detailProp.GetString() ?? rawMessage;
                        if (detail.Contains("SEAT_LIMIT_REACHED", StringComparison.OrdinalIgnoreCase))
                        {
                            return _isSpanish
                                ? "Límite de equipos alcanzado: esta licencia ya tiene todos sus asientos asignados."
                                : "Seat limit reached: all seats for this license are already bound to other workstations.";
                        }
                        if (detail.Contains("INVALID_LICENSE", StringComparison.OrdinalIgnoreCase))
                        {
                            return _isSpanish
                                ? "La clave de licencia ingresada no existe."
                                : "The entered license key does not exist.";
                        }
                        if (detail.Contains("LICENSE_REVOKED", StringComparison.OrdinalIgnoreCase))
                        {
                            return _isSpanish
                                ? "Esta licencia ha sido desactivada por el administrador."
                                : "This license has been deactivated by the administrator.";
                        }
                        if (detail.Contains("SUBSCRIPTION_EXPIRED", StringComparison.OrdinalIgnoreCase))
                        {
                            return _isSpanish
                                ? "El período de suscripción de esta licencia ha finalizado."
                                : "The subscription period for this license has ended.";
                        }
                        return detail;
                    }
                }
                catch
                {
                    // Fall back to raw message if not JSON
                }
            }

            return rawMessage;
        }
    }
}