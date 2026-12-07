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

namespace RQSapp.ViewModels.GageRR
{
    public partial class GageRRConfigurationViewModel : ObservableObject
    {
        private readonly GageRrStudy _study;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsAlphaPoolingEnabled))]
        private PoolingPolicy interactionPolicy = PoolingPolicy.AutoByAlpha;

        [ObservableProperty]
        private double alphaPooling = 0.05;

        [ObservableProperty]
        private double multiplier = 6.0;

        [ObservableProperty]
        private double targetThreshold = 10.0;

        [ObservableProperty]
        private double minimumThreshold = 30.0;

        /// <summary>
        /// Enables the Alpha Pooling input field only when the policy is set to AutoByAlpha.
        /// </summary>
        public bool IsAlphaPoolingEnabled => InteractionPolicy == PoolingPolicy.AutoByAlpha;

        public IEnumerable<PoolingPolicy> AvailablePoolingPolicies =>
            Enum.GetValues(typeof(PoolingPolicy)).Cast<PoolingPolicy>();

        public GageRRConfigurationViewModel(GageRrStudy study)
        {
            _study = study;

            if (_study != null)
            {
                InteractionPolicy = _study.InteractionPolicy;
                AlphaPooling = _study.AlphaPooling;
                Multiplier = _study.Multiplier;
                TargetThreshold = _study.TargetThreshold;
                MinimumThreshold = _study.MinimumThreshold;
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

            if (double.IsNaN(AlphaPooling) || double.IsInfinity(AlphaPooling) ||
                double.IsNaN(Multiplier) || double.IsInfinity(Multiplier) ||
                double.IsNaN(TargetThreshold) || double.IsInfinity(TargetThreshold) ||
                double.IsNaN(MinimumThreshold) || double.IsInfinity(MinimumThreshold))
            {
                errorMessage = "All numeric configuration values must be valid finite numbers.";
                return false;
            }

            // Only validate AlphaPooling if AutoByAlpha is selected
            if (IsAlphaPoolingEnabled && (AlphaPooling <= 0 || AlphaPooling >= 1))
            {
                errorMessage = "Alpha pooling threshold must be between 0.0 and 1.0 (e.g., 0.05).";
                return false;
            }

            if (Multiplier <= 0)
            {
                errorMessage = "Multiplier (k) must be greater than zero (standard is 6.0 for 6-sigma).";
                return false;
            }

            if (TargetThreshold <= 0 || TargetThreshold > 100)
            {
                errorMessage = "Target %GRR threshold must be strictly greater than 0% and at most 100%.";
                return false;
            }

            if (MinimumThreshold <= 0 || MinimumThreshold > 100)
            {
                errorMessage = "Minimum/Acceptable %GRR threshold must be strictly greater than 0% and at most 100%.";
                return false;
            }

            if (MinimumThreshold <= TargetThreshold)
            {
                errorMessage = "Minimum/Acceptable %GRR threshold must be greater than the Target threshold.";
                return false;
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
                        LocalizedResourceHelper.GetString("Notif_GageConfig_MissingStudy_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_MissingStudy_Msg1")
                    );
                    return false;
                }

                // 2. NaN / Infinity Checks
                if (double.IsNaN(AlphaPooling) || double.IsInfinity(AlphaPooling) ||
                    double.IsNaN(Multiplier) || double.IsInfinity(Multiplier) ||
                    double.IsNaN(TargetThreshold) || double.IsInfinity(TargetThreshold) ||
                    double.IsNaN(MinimumThreshold) || double.IsInfinity(MinimumThreshold))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidNumeric_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidNumeric_Msg1")
                    );
                    return false;
                }

                // 3. Enforced Existing Validate Rules & %GRR Bounds (0 < %GRR <= 100)
                if (IsAlphaPoolingEnabled && (AlphaPooling <= 0 || AlphaPooling >= 1))
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidAlphaPooling_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidAlphaPooling_Msg1")
                    );
                    return false;
                }

                if (Multiplier <= 0)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidMultiplier_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidMultiplier_Msg1")
                    );
                    return false;
                }

                if (TargetThreshold <= 0 || TargetThreshold > 100)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidTargetThreshold_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidTargetThreshold_Msg1")
                    );
                    return false;
                }

                if (MinimumThreshold <= 0 || MinimumThreshold > 100)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidMinThreshold_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_InvalidMinThreshold_Msg1")
                    );
                    return false;
                }

                if (MinimumThreshold <= TargetThreshold)
                {
                    ShowDestructiveNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_ConflictingThresholds_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_ConflictingThresholds_Msg1")
                    );
                    return false;
                }

                // 4. Nested Study + Interaction Policy Conflict Warning
                if (_study.GageType == GageRrType.Nested)
                {
                    bool confirmedNested = ShowWarningNotification(
                        LocalizedResourceHelper.GetString("Notif_GageConfig_NestedStudy_Title"),
                        LocalizedResourceHelper.GetString("Notif_GageConfig_NestedStudy_Msg1")
                    );
                    if (!confirmedNested)
                    {
                        return false;
                    }
                }

                _study.InteractionPolicy = InteractionPolicy;
                _study.AlphaPooling = AlphaPooling;
                _study.Multiplier = Multiplier;
                _study.TargetThreshold = TargetThreshold;
                _study.MinimumThreshold = MinimumThreshold;

                return true;
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_GageConfig_Ex_Save_Title"),
                    ex.Message
                );
                return false;
            }
        }

        [RelayCommand]
        private void RestoreDefaults()
        {
            try
            {
                bool confirmed = ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_GageConfig_RestoreDefaults_Title"),
                    LocalizedResourceHelper.GetString("Notif_GageConfig_RestoreDefaults_Msg1")
                );
                if (!confirmed)
                {
                    return;
                }

                InteractionPolicy = PoolingPolicy.AutoByAlpha;
                AlphaPooling = 0.05;
                Multiplier = 6.0;
                TargetThreshold = 10.0;
                MinimumThreshold = 30.0;
            }
            catch (Exception ex)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_GageConfig_Ex_RestoreDefaults_Title"),
                    ex.Message
                );
            }
        }
    }
}