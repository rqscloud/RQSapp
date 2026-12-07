using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Resources.Languages;
using RQSapp.Views;

namespace RQSapp.ViewModels.Capability
{
    public partial class CapabilityConfigurationViewModel : ObservableObject
    {
        private readonly CapabilityStudy _study;

        [ObservableProperty]
        private double minimumCapabilityThreshold = 1.33;

        [ObservableProperty]
        private double targetCapabilityThreshold = 1.67;

        [ObservableProperty]
        private double maximumAllowedPpm = 63.4;

        [ObservableProperty]
        private bool automaticNormalityCheck = true;

        [ObservableProperty]
        private NormalityTest normalityTest;

        [ObservableProperty]
        private double? alpha = 0.05;

        // Exposes enum values excluding the "None" option
        public IEnumerable<NormalityTest> AvailableNormalityTests =>
            Enum.GetValues(typeof(NormalityTest))
                .Cast<NormalityTest>()
                .Where(t => !t.ToString().Equals("None", StringComparison.OrdinalIgnoreCase));

        public CapabilityConfigurationViewModel(CapabilityStudy study)
        {
            _study = study;

            if (_study != null)
            {
                MinimumCapabilityThreshold = _study.minimumThreshold;
                TargetCapabilityThreshold = _study.targetThreshold;
                MaximumAllowedPpm = _study.MaximumAllowedPpm;

                AutomaticNormalityCheck = _study.AutomaticNormalityCheck;
                NormalityTest = _study.NormalityTest;
                Alpha = _study.Alpha ?? 0.05;
            }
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

        private bool ShowWarningNotification(string title, string message)
        {
            var win = new NotificationWindow(
                title,
                message,
                NotificationType.Warning,
                showCancelButton: true
            );
            win.Owner = GetActiveOwnerWindow();
            return win.ShowDialog() == true;
        }

        public bool Validate(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (double.IsNaN(MinimumCapabilityThreshold) || double.IsInfinity(MinimumCapabilityThreshold) ||
                double.IsNaN(TargetCapabilityThreshold) || double.IsInfinity(TargetCapabilityThreshold) ||
                double.IsNaN(MaximumAllowedPpm) || double.IsInfinity(MaximumAllowedPpm))
            {
                errorMessage = "Numeric configuration values must be valid finite numbers.";
                return false;
            }

            if (MinimumCapabilityThreshold <= 0)
            {
                errorMessage = "Minimum Capability Threshold must be greater than zero.";
                return false;
            }

            if (TargetCapabilityThreshold <= MinimumCapabilityThreshold)
            {
                errorMessage = "Target Capability Threshold must be greater than the Minimum Capability Threshold.";
                return false;
            }

            if (MaximumAllowedPpm < 0 || MaximumAllowedPpm > 1000000)
            {
                errorMessage = "Maximum Allowed PPM must be between 0 and 1,000,000.";
                return false;
            }

            if (AutomaticNormalityCheck)
            {
                if (!Enum.IsDefined(typeof(NormalityTest), NormalityTest) ||
                    NormalityTest.ToString().Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "Please select a valid Normality Test when Automatic Normality Check is enabled.";
                    return false;
                }

                if (!Alpha.HasValue || double.IsNaN(Alpha.Value) || double.IsInfinity(Alpha.Value) ||
                    Alpha <= 0 || Alpha >= 1)
                {
                    errorMessage = "Alpha (significance level) must be between 0 and 1 (e.g., 0.05).";
                    return false;
                }
            }

            return true;
        }

        public bool Save()
        {
            try
            {
                // 1. Null Study Guard
                if (_study == null)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_MissingStudy_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_MissingStudy_Msg1")
                    );
                    return false;
                }

                // 2. NaN / Infinity Checks
                if (double.IsNaN(MinimumCapabilityThreshold) || double.IsInfinity(MinimumCapabilityThreshold) ||
                    double.IsNaN(TargetCapabilityThreshold) || double.IsInfinity(TargetCapabilityThreshold) ||
                    double.IsNaN(MaximumAllowedPpm) || double.IsInfinity(MaximumAllowedPpm))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidNumeric_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidNumeric_Msg1")
                    );
                    return false;
                }

                // 3. Threshold & PPM Range Checks
                if (MinimumCapabilityThreshold <= 0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidMinThreshold_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidMinThreshold_Msg1")
                    );
                    return false;
                }

                if (TargetCapabilityThreshold <= MinimumCapabilityThreshold)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidTargetThreshold_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidTargetThreshold_Msg1")
                    );
                    return false;
                }

                if (MaximumAllowedPpm < 0 || MaximumAllowedPpm > 1000000)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidMaxPpm_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidMaxPpm_Msg1")
                    );
                    return false;
                }

                // 4. Normality Settings Validation & Warnings
                if (AutomaticNormalityCheck)
                {
                    if (!Enum.IsDefined(typeof(NormalityTest), NormalityTest) ||
                        NormalityTest.ToString().Equals("None", StringComparison.OrdinalIgnoreCase))
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidNormalityTest_Title"),
                            LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidNormalityTest_Msg1")
                        );
                        return false;
                    }

                    if (!Alpha.HasValue || double.IsNaN(Alpha.Value) || double.IsInfinity(Alpha.Value) ||
                        Alpha.Value <= 0 || Alpha.Value >= 1)
                    {
                        ShowDestructiveNotification(
                            LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidAlpha_Title"),
                            LocalizedResourceHelper.GetString("Notif_CapConfig_InvalidAlpha_Msg1")
                        );
                        return false;
                    }

                    // Non-Standard Alpha Warning
                    if (Alpha.Value < 0.001 || Alpha.Value > 0.10)
                    {
                        bool confirmedAlpha = ShowWarningNotification(
                            LocalizedResourceHelper.GetString("Notif_CapConfig_NonStandardAlpha_Title"),
                            string.Format(
                                LocalizedResourceHelper.GetString("Notif_CapConfig_NonStandardAlpha_Msg1"),
                                Alpha.Value
                            )
                        );
                        if (!confirmedAlpha)
                        {
                            return false;
                        }
                    }
                }
                else
                {
                    // Disabling AutomaticNormalityCheck Warning
                    bool confirmedDisableNormality = ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_CapConfig_DisableNormality_Title"),
                        LocalizedResourceHelper.GetString("Notif_CapConfig_DisableNormality_Msg1")
                    );
                    if (!confirmedDisableNormality)
                    {
                        return false;
                    }
                }

                _study.minimumThreshold = MinimumCapabilityThreshold;
                _study.targetThreshold = TargetCapabilityThreshold;
                _study.MaximumAllowedPpm = MaximumAllowedPpm;

                _study.AutomaticNormalityCheck = AutomaticNormalityCheck;
                _study.NormalityTest = NormalityTest;
                _study.Alpha = Alpha;

                return true;
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_CapConfig_Ex_Save_Title"),
                    ex.Message
                );
                return false;
            }
        }

        [RelayCommand]
        public void RestoreDefaults()
        {
            try
            {
                bool confirmed = ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_CapConfig_RestoreDefaults_Title"),
                    LocalizedResourceHelper.GetString("Notif_CapConfig_RestoreDefaults_Msg1")
                );
                if (!confirmed)
                {
                    return;
                }

                MinimumCapabilityThreshold = 1.33;
                TargetCapabilityThreshold = 1.67;
                MaximumAllowedPpm = 63.4;

                AutomaticNormalityCheck = true;
                NormalityTest = AvailableNormalityTests.FirstOrDefault();   
                Alpha = 0.05;
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_CapConfig_Ex_RestoreDefaults_Title"),
                    ex.Message
                );
            }
        }
    }
}