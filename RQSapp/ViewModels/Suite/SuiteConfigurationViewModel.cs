using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Models;
using RQSapp.Resources.Languages;
using RQSapp.Views;

namespace RQSapp.ViewModels.Suite
{
    internal static class SuiteNotificationHelper
    {
        public static Window? GetActiveOwnerWindow()
        {
            return Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                   ?? Application.Current.MainWindow;
        }

        public static void ShowDestructive(string title, string message)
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

        public static bool ShowWarning(string title, string message)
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
    }

    public partial class SuiteConfigurationViewModel : ObservableObject
    {
        public object CurrentStudy { get; }
        public CapabilityChildConfigViewModel CapabilityConfig { get; }
        public RQSChildConfigViewModel RqsConfig { get; }
        public TrendChildConfigViewModel TrendConfig { get; }

        public SuiteConfigurationViewModel(dynamic currentStudy)
        {
            CurrentStudy = currentStudy;
            CapabilityConfig = new CapabilityChildConfigViewModel(currentStudy?.Capability);
            RqsConfig = new RQSChildConfigViewModel(currentStudy?.Rqs);
            TrendConfig = new TrendChildConfigViewModel(currentStudy?.Trend);
        }

        [RelayCommand]
        public void Save(Window currentWindow)
        {
            try
            {
                // 1. Null Study Guard
                if (CurrentStudy == null)
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_MissingStudy_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_MissingStudySave_Msg1")
                    );
                    return;
                }

                dynamic study = CurrentStudy;
                bool isCapabilityEnabled = (bool)study.IsCapabilityEnabled;
                bool isRqsEnabled = (bool)study.IsRqsEnabled;
                bool isTrendEnabled = (bool)study.IsTrendEnabled;

                // 2. No Configurable Modules Enabled Check
                if (!isCapabilityEnabled && !isRqsEnabled && !isTrendEnabled)
                {
                    bool confirmedEmptySuite = SuiteNotificationHelper.ShowWarning(
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_NoModulesEnabled_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_NoModulesEnabledSave_Msg1")
                    );
                    if (!confirmedEmptySuite)
                    {
                        return;
                    }

                    if (currentWindow != null)
                    {
                        currentWindow.DialogResult = true;
                        currentWindow.Close();
                    }
                    return;
                }

                // 3. Atomic Validation & Warnings Across All Enabled Modules Before Saving
                if (isCapabilityEnabled && !CapabilityConfig.ValidateAndConfirm())
                {
                    return;
                }

                if (isRqsEnabled && !RqsConfig.ValidateAndConfirm())
                {
                    return;
                }

                if (isTrendEnabled && !TrendConfig.ValidateAndConfirm())
                {
                    return;
                }

                // 4. Commit All Validated Changes Atomically
                if (isCapabilityEnabled)
                {
                    CapabilityConfig.Save();
                }

                if (isRqsEnabled)
                {
                    RqsConfig.Normalize();
                    RqsConfig.Save();
                }

                if (isTrendEnabled)
                {
                    TrendConfig.Save();
                }

                if (currentWindow != null)
                {
                    currentWindow.DialogResult = true;
                    currentWindow.Close();
                }
            }
            catch (Exception ex)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteConfig_Ex_Save_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void RestoreDefaults()
        {
            try
            {
                if (CurrentStudy == null)
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_MissingStudy_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_MissingStudyRestore_Msg1")
                    );
                    return;
                }

                dynamic study = CurrentStudy;
                bool isCapabilityEnabled = (bool)study.IsCapabilityEnabled;
                bool isRqsEnabled = (bool)study.IsRqsEnabled;
                bool isTrendEnabled = (bool)study.IsTrendEnabled;

                if (!isCapabilityEnabled && !isRqsEnabled && !isTrendEnabled)
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_NoModulesEnabled_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteConfig_NoModulesEnabledRestore_Msg1")
                    );
                    return;
                }

                bool confirmed = SuiteNotificationHelper.ShowWarning(
                    LocalizedResourceHelper.GetString("Notif_SuiteConfig_RestoreDefaults_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteConfig_RestoreDefaults_Msg1")
                );
                if (!confirmed)
                {
                    return;
                }

                if (isCapabilityEnabled) CapabilityConfig.RestoreDefaults();
                if (isRqsEnabled) RqsConfig.RestoreDefaults();
                if (isTrendEnabled) TrendConfig.RestoreDefaults();
            }
            catch (Exception ex)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteConfig_Ex_RestoreDefaults_Title"),
                    ex.Message
                );
            }
        }
    }

    public partial class CapabilityChildConfigViewModel : ObservableObject
    {
        private readonly dynamic _study;

        [ObservableProperty] private double minimumCapabilityThreshold;
        [ObservableProperty] private double targetCapabilityThreshold;
        [ObservableProperty] private double maximumAllowedPpm;
        [ObservableProperty] private bool automaticNormalityCheck;
        [ObservableProperty] private NormalityTest normalityTest;
        [ObservableProperty] private double? alpha;

        public IEnumerable<NormalityTest> AvailableNormalityTests =>
            Enum.GetValues(typeof(NormalityTest))
                .Cast<NormalityTest>()
                .Where(t => !t.ToString().Equals("None", StringComparison.OrdinalIgnoreCase));

        public CapabilityChildConfigViewModel(dynamic study)
        {
            _study = study;

            MinimumCapabilityThreshold = GetDynamicValue(() => (double)_study.minimumThreshold, () => (double)_study.CapabilityMinimumThreshold, 1.33);
            TargetCapabilityThreshold = GetDynamicValue(() => (double)_study.targetThreshold, () => (double)_study.CapabilityTargetThreshold, 1.67);
            MaximumAllowedPpm = GetDynamicValue(() => (double)_study.MaximumAllowedPpm, null, 63.4);
            AutomaticNormalityCheck = GetDynamicValue(() => (bool)_study.AutomaticNormalityCheck, null, true);
            NormalityTest = GetDynamicValue(() => (NormalityTest)_study.NormalityTest, null, default(NormalityTest));
            Alpha = GetDynamicValue(() => (double?)_study.Alpha, null, 0.05);
        }

        private T GetDynamicValue<T>(Func<T> primary, Func<T>? secondary, T fallback)
        {
            try { return primary(); }
            catch
            {
                if (secondary != null)
                {
                    try { return secondary(); } catch { }
                }
                return fallback;
            }
        }

        public bool Validate(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (double.IsNaN(MinimumCapabilityThreshold) || double.IsInfinity(MinimumCapabilityThreshold) ||
                double.IsNaN(TargetCapabilityThreshold) || double.IsInfinity(TargetCapabilityThreshold) ||
                double.IsNaN(MaximumAllowedPpm) || double.IsInfinity(MaximumAllowedPpm))
            {
                errorMessage = "Capability numeric configuration values must be valid finite numbers.";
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

        public bool ValidateAndConfirm()
        {
            if (_study == null)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_MissingStudy_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_MissingStudy_Msg1")
                );
                return false;
            }

            if (double.IsNaN(MinimumCapabilityThreshold) || double.IsInfinity(MinimumCapabilityThreshold) ||
                double.IsNaN(TargetCapabilityThreshold) || double.IsInfinity(TargetCapabilityThreshold) ||
                double.IsNaN(MaximumAllowedPpm) || double.IsInfinity(MaximumAllowedPpm))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidNumeric_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidNumeric_Msg1")
                );
                return false;
            }

            if (MinimumCapabilityThreshold <= 0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidMinThreshold_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidMinThreshold_Msg1")
                );
                return false;
            }

            if (TargetCapabilityThreshold <= MinimumCapabilityThreshold)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidTargetThreshold_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidTargetThreshold_Msg1")
                );
                return false;
            }

            if (MaximumAllowedPpm < 0 || MaximumAllowedPpm > 1000000)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidMaxPpm_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidMaxPpm_Msg1")
                );
                return false;
            }

            if (AutomaticNormalityCheck)
            {
                if (!Enum.IsDefined(typeof(NormalityTest), NormalityTest) ||
                    NormalityTest.ToString().Equals("None", StringComparison.OrdinalIgnoreCase))
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidNormalityTest_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidNormalityTest_Msg1")
                    );
                    return false;
                }

                if (!Alpha.HasValue || double.IsNaN(Alpha.Value) || double.IsInfinity(Alpha.Value) ||
                    Alpha.Value <= 0 || Alpha.Value >= 1)
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidAlpha_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_InvalidAlpha_Msg1")
                    );
                    return false;
                }

                if (Alpha.Value < 0.001 || Alpha.Value > 0.10)
                {
                    bool confirmedAlpha = SuiteNotificationHelper.ShowWarning(
                        LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_NonStandardAlpha_Title"),
                        string.Format(
                            LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_NonStandardAlpha_Msg1"),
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
                bool confirmedDisableNormality = SuiteNotificationHelper.ShowWarning(
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_DisableNormality_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteCapConfig_DisableNormality_Msg1")
                );
                if (!confirmedDisableNormality)
                {
                    return false;
                }
            }

            return true;
        }

        public void Save()
        {
            try { _study.minimumThreshold = MinimumCapabilityThreshold; } catch { }
            try { _study.targetThreshold = TargetCapabilityThreshold; } catch { }
            try { _study.CapabilityMinimumThreshold = MinimumCapabilityThreshold; } catch { }
            try { _study.CapabilityTargetThreshold = TargetCapabilityThreshold; } catch { }
            try { _study.MaximumAllowedPpm = MaximumAllowedPpm; } catch { }
            try { _study.AutomaticNormalityCheck = AutomaticNormalityCheck; } catch { }
            try { _study.NormalityTest = NormalityTest; } catch { }
            try { _study.Alpha = Alpha; } catch { }
        }

        [RelayCommand]
        public void RestoreDefaults()
        {
            MinimumCapabilityThreshold = 1.33;
            TargetCapabilityThreshold = 1.67;
            MaximumAllowedPpm = 63.4;
            AutomaticNormalityCheck = true;
            NormalityTest = AvailableNormalityTests.FirstOrDefault();
            Alpha = 0.05;
        }
    }

    public partial class RQSChildConfigViewModel : ObservableObject
    {
        private static readonly double[] DefaultQuantiles = [0.10, 0.20, 0.35, 0.45, 0.55, 0.65, 0.80, 0.90];
        private readonly dynamic _study;

        [ObservableProperty] private double gammaValue;
        [ObservableProperty] private QuantileWeightRow? selectedRow;
        public ObservableCollection<QuantileWeightRow> Rows { get; } = [];

        public string QuantileCountText => $"Total Quantiles: {Rows.Count}";
        public string TotalWeightText => $"Total Weight Sum: {Rows.Sum(r => r.Weight):F4}";

        public RQSChildConfigViewModel(dynamic study)
        {
            _study = study;

            if (study != null)
            {
                GammaValue = study.GammaValue;

                int count = Math.Min((int)study.QuantileLevels.Count, (int)study.QuantileWeights.Count);
                for (int i = 0; i < count; i++)
                {
                    Rows.Add(new QuantileWeightRow
                    {
                        Quantile = study.QuantileLevels[i],
                        Weight = study.QuantileWeights[i]
                    });
                }
            }

            Rows.CollectionChanged += (s, e) => { OnPropertyChanged(nameof(QuantileCountText)); OnPropertyChanged(nameof(TotalWeightText)); };
        }

        public bool ValidateAndConfirm()
        {
            if (_study == null)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_MissingStudy_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_MissingStudy_Msg1")
                );
                return false;
            }

            if (double.IsNaN(GammaValue) || double.IsInfinity(GammaValue))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidGamma_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidGammaFinite_Msg1")
                );
                return false;
            }

            if (Rows.Any(r =>
                double.IsNaN(r.Quantile) || double.IsInfinity(r.Quantile) ||
                double.IsNaN(r.Weight) || double.IsInfinity(r.Weight)))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidTableValues_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidTableValues_Msg1")
                );
                return false;
            }

            if (GammaValue <= 0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidGamma_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidGammaPositive_Msg1")
                );
                return false;
            }

            if (Rows.Count < 2)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InsufficientQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InsufficientQuantiles_Msg1")
                );
                return false;
            }

            if (Rows.Any(r => r.Quantile <= 0 || r.Quantile >= 1))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_QuantileOutOfRange_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_QuantileOutOfRange_Msg1")
                );
                return false;
            }

            if (Rows.Any(r => r.Weight <= 0))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidWeight_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_InvalidWeight_Msg1")
                );
                return false;
            }

            if (Rows.GroupBy(r => r.Quantile).Any(g => g.Count() > 1))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_DuplicateQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_DuplicateQuantiles_Msg1")
                );
                return false;
            }

            if (Rows.GroupBy(r => Math.Round(r.Quantile, 4)).Any(g => g.Count() > 1))
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_NearDuplicateQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_NearDuplicateQuantiles_Msg1")
                );
                return false;
            }

            bool allLowerTail = Rows.All(r => r.Quantile < 0.50);
            bool allUpperTail = Rows.All(r => r.Quantile > 0.50);

            if (allLowerTail || allUpperTail)
            {
                bool confirmedAsymmetric = SuiteNotificationHelper.ShowWarning(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_AsymmetricQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_AsymmetricQuantiles_Msg1")
                );
                if (!confirmedAsymmetric)
                {
                    return false;
                }
            }

            return true;
        }

        public void Save()
        {
            _study.QuantileLevels = Rows.Select(r => r.Quantile).ToList();
            _study.QuantileWeights = Rows.Select(r => r.Weight).ToList();
            _study.GammaValue = GammaValue;
        }

        [RelayCommand] private void AddQuantile() => Rows.Add(new QuantileWeightRow { Quantile = 0.50, Weight = 0.25 });

        [RelayCommand]
        private void RemoveQuantile()
        {
            try
            {
                if (SelectedRow is null)
                {
                    SuiteNotificationHelper.ShowDestructive(
                        LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_NoRowSelected_Title"),
                        LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_NoRowSelected_Msg1")
                    );
                    return;
                }

                Rows.Remove(SelectedRow);
            }
            catch (Exception ex)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_Ex_RemoveQuantile_Title"),
                    ex.Message
                );
            }
        }

        [RelayCommand]
        private void Clear()
        {
            try
            {
                if (Rows.Count == 0)
                {
                    return;
                }

                bool confirmed = SuiteNotificationHelper.ShowWarning(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_ClearAll_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_ClearAll_Msg1")
                );
                if (!confirmed)
                {
                    return;
                }

                Rows.Clear();
            }
            catch (Exception ex)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteRqsConfig_Ex_Clear_Title"),
                    ex.Message
                );
            }
        }

        public void RestoreDefaults()
        {
            Rows.Clear();
            foreach (double quantile in DefaultQuantiles)
            {
                Rows.Add(new QuantileWeightRow { Quantile = quantile, Weight = Math.Round(quantile * (1.0 - quantile), 4) });
            }
            GammaValue = 1.0;
        }

        public void Normalize()
        {
            var sorted = Rows.Select(r => new QuantileWeightRow { Quantile = Math.Round(r.Quantile, 4), Weight = Math.Round(r.Weight, 4) })
                             .OrderBy(r => r.Quantile).ToList();
            Rows.Clear();
            foreach (var row in sorted) Rows.Add(row);
        }
    }

    public partial class QuantileWeightRow : ObservableObject
    {
        [ObservableProperty] private double quantile;
        [ObservableProperty] private double weight;
    }

    public partial class TrendChildConfigViewModel : ObservableObject
    {
        private readonly dynamic _study;

        [ObservableProperty] private double halfLife;
        [ObservableProperty] private double confidenceMultiplier;
        [ObservableProperty] private double capabilityHighVarianceThreshold;
        [ObservableProperty] private double capabilityHighSlopeThreshold;
        [ObservableProperty] private int capabilityMinimumEffectiveSampleSize;
        [ObservableProperty] private double capabilityMinimumThreshold;
        [ObservableProperty] private double capabilityTargetThreshold;
        [ObservableProperty] private double rqsHighVarianceThreshold;
        [ObservableProperty] private double rqsHighSlopeThreshold;
        [ObservableProperty] private int rqsMinimumEffectiveSampleSize;
        [ObservableProperty] private double rqsMinimumThreshold;
        [ObservableProperty] private double rqsTargetThreshold;

        public TrendChildConfigViewModel(dynamic study)
        {
            _study = study;

            if (study != null)
            {
                HalfLife = study.HalfLife;
                ConfidenceMultiplier = study.ConfidenceMultiplier;
                CapabilityHighVarianceThreshold = study.CapabilityHighVarianceThreshold;
                CapabilityHighSlopeThreshold = study.CapabilityHighSlopeThreshold;
                CapabilityMinimumEffectiveSampleSize = study.CapabilityMinimumEffectiveSampleSize;
                CapabilityMinimumThreshold = study.CapabilityMinimumThreshold;
                CapabilityTargetThreshold = study.CapabilityTargetThreshold;
                RqsHighVarianceThreshold = study.RQSHighVarianceThreshold;
                RqsHighSlopeThreshold = study.RQSHighSlopeThreshold;
                RqsMinimumEffectiveSampleSize = study.RQSMinimumEffectiveSampleSize;
                RqsMinimumThreshold = study.RQSMinimumThreshold;
                RqsTargetThreshold = study.RQSTargetThreshold;
            }
        }

        private bool HasInvalidFloatingPointValues()
        {
            return double.IsNaN(HalfLife) || double.IsInfinity(HalfLife) ||
                   double.IsNaN(ConfidenceMultiplier) || double.IsInfinity(ConfidenceMultiplier) ||
                   double.IsNaN(CapabilityMinimumThreshold) || double.IsInfinity(CapabilityMinimumThreshold) ||
                   double.IsNaN(CapabilityTargetThreshold) || double.IsInfinity(CapabilityTargetThreshold) ||
                   double.IsNaN(CapabilityHighVarianceThreshold) || double.IsInfinity(CapabilityHighVarianceThreshold) ||
                   double.IsNaN(CapabilityHighSlopeThreshold) || double.IsInfinity(CapabilityHighSlopeThreshold) ||
                   double.IsNaN(RqsMinimumThreshold) || double.IsInfinity(RqsMinimumThreshold) ||
                   double.IsNaN(RqsTargetThreshold) || double.IsInfinity(RqsTargetThreshold) ||
                   double.IsNaN(RqsHighVarianceThreshold) || double.IsInfinity(RqsHighVarianceThreshold) ||
                   double.IsNaN(RqsHighSlopeThreshold) || double.IsInfinity(RqsHighSlopeThreshold);
        }

        public bool ValidateAndConfirm()
        {
            if (_study == null)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_MissingStudy_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_MissingStudy_Msg1")
                );
                return false;
            }

            if (HasInvalidFloatingPointValues())
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidNumeric_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidNumeric_Msg1")
                );
                return false;
            }

            if (HalfLife <= 0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidHalfLife_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidHalfLife_Msg1")
                );
                return false;
            }

            if (ConfidenceMultiplier < 1.0 || ConfidenceMultiplier > 4.0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidConfidenceMult_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidConfidenceMult_Msg1")
                );
                return false;
            }

            if (CapabilityMinimumEffectiveSampleSize <= 3 || RqsMinimumEffectiveSampleSize <= 3)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidSampleSize_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidSampleSize_Msg1")
                );
                return false;
            }

            if (CapabilityMinimumThreshold <= 0 || CapabilityMinimumThreshold >= CapabilityTargetThreshold)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidCapThresholds_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidCapThresholds_Msg1")
                );
                return false;
            }

            if (RqsMinimumThreshold <= 0 || RqsMinimumThreshold >= RqsTargetThreshold || RqsTargetThreshold > 1.0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidRqsThresholds_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidRqsThresholds_Msg1")
                );
                return false;
            }

            if (CapabilityHighVarianceThreshold <= 0 || RqsHighVarianceThreshold <= 0 ||
                CapabilityHighSlopeThreshold <= 0 || RqsHighSlopeThreshold <= 0)
            {
                SuiteNotificationHelper.ShowDestructive(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidVarSlope_Title"),
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_InvalidVarSlope_Msg1")
                );
                return false;
            }

            if (HalfLife < 2.0)
            {
                bool confirmedHalfLife = SuiteNotificationHelper.ShowWarning(
                    LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_ShortHalfLife_Title"),
                    string.Format(
                        LocalizedResourceHelper.GetString("Notif_SuiteTrendConfig_ShortHalfLife_Msg1"),
                        HalfLife
                    )
                );
                if (!confirmedHalfLife)
                {
                    return false;
                }
            }

            return true;
        }

        public void Save()
        {
            _study.HalfLife = HalfLife;
            _study.ConfidenceMultiplier = ConfidenceMultiplier;
            _study.CapabilityHighVarianceThreshold = CapabilityHighVarianceThreshold;
            _study.CapabilityHighSlopeThreshold = CapabilityHighSlopeThreshold;
            _study.CapabilityMinimumEffectiveSampleSize = CapabilityMinimumEffectiveSampleSize;
            _study.CapabilityMinimumThreshold = CapabilityMinimumThreshold;
            _study.CapabilityTargetThreshold = CapabilityTargetThreshold;
            _study.RQSHighVarianceThreshold = RqsHighVarianceThreshold;
            _study.RQSHighSlopeThreshold = RqsHighSlopeThreshold;
            _study.RQSMinimumEffectiveSampleSize = RqsMinimumEffectiveSampleSize;
            _study.RQSMinimumThreshold = RqsMinimumThreshold;
            _study.RQSTargetThreshold = RqsTargetThreshold;
        }

        public void RestoreDefaults()
        {
            HalfLife = 15;
            ConfidenceMultiplier = 2.0;
            CapabilityHighVarianceThreshold = 0.015;
            CapabilityHighSlopeThreshold = 0.002;
            CapabilityMinimumEffectiveSampleSize = 10;
            CapabilityMinimumThreshold = 1.33;
            CapabilityTargetThreshold = 1.67;
            RqsHighVarianceThreshold = 0.015;
            RqsHighSlopeThreshold = 0.002;
            RqsMinimumEffectiveSampleSize = 10;
            RqsMinimumThreshold = 0.70;
            RqsTargetThreshold = 0.90;
        }
    }
}