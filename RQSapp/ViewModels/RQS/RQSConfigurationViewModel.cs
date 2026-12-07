using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RQSapp.Core.Studies;
using RQSapp.Resources.Languages;
using RQSapp.Views;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;

namespace RQSapp.ViewModels.RQS;

public partial class RQSConfigurationViewModel : ObservableObject
{
    private static readonly double[] DefaultQuantiles =
    [
        0.10,
        0.20,
        0.35,
        0.45,
        0.55,
        0.65,
        0.80,
        0.90
    ];

    private readonly RQSStudy _study;

    [ObservableProperty]
    private double gammaValue;

    public ObservableCollection<QuantileWeightRow> Rows { get; }

    [ObservableProperty]
    private QuantileWeightRow? selectedRow;

    public RQSConfigurationViewModel(
        RQSStudy study)
    {
        _study = study;

        Rows = [];

        if (study != null)
        {
            GammaValue = study.GammaValue;

            int count = Math.Min(study.QuantileLevels.Count, study.QuantileWeights.Count);
            for (int i = 0; i < count; i++)
            {
                Rows.Add(new QuantileWeightRow
                {
                    Quantile = study.QuantileLevels[i],
                    Weight = study.QuantileWeights[i]
                });
            }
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

    public bool Save()
    {
        try
        {
            // 1. Null Study Guard
            if (_study == null)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_MissingStudy_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_MissingStudy_Msg1")
                );
                return false;
            }

            // 2. NaN / Infinity Checks
            if (double.IsNaN(GammaValue) || double.IsInfinity(GammaValue))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidGamma_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidGammaFinite_Msg1")
                );
                return false;
            }

            if (Rows.Any(r =>
                double.IsNaN(r.Quantile) || double.IsInfinity(r.Quantile) ||
                double.IsNaN(r.Weight) || double.IsInfinity(r.Weight)))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidTableValues_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidTableValues_Msg1")
                );
                return false;
            }

            // 3. Invalid GammaValue Guard
            if (GammaValue <= 0)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidGamma_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidGammaPositive_Msg1")
                );
                return false;
            }

            // 4. Enforced Existing Rules
            if (Rows.Count < 2)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InsufficientQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InsufficientQuantiles_Msg1")
                );
                return false;
            }

            if (Rows.Any(r => r.Quantile <= 0 || r.Quantile >= 1))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_QuantileOutOfRange_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_QuantileOutOfRange_Msg1")
                );
                return false;
            }

            if (Rows.Any(r => r.Weight <= 0))
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidWeight_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_InvalidWeight_Msg1")
                );
                return false;
            }

            var duplicateQuantiles =
                Rows.GroupBy(r => r.Quantile)
                    .Any(g => g.Count() > 1);

            if (duplicateQuantiles)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_DuplicateQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_DuplicateQuantiles_Msg1")
                );
                return false;
            }

            // 5. Near-Duplicate Quantiles Check (4-decimal normalization precision)
            var nearDuplicateQuantiles =
                Rows.GroupBy(r => Math.Round(r.Quantile, 4))
                    .Any(g => g.Count() > 1);

            if (nearDuplicateQuantiles)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_NearDuplicateQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_NearDuplicateQuantiles_Msg1")
                );
                return false;
            }

            // 6. Asymmetric Quantile Distribution Warning
            bool allLowerTail = Rows.All(r => r.Quantile < 0.50);
            bool allUpperTail = Rows.All(r => r.Quantile > 0.50);

            if (allLowerTail || allUpperTail)
            {
                bool confirmedAsymmetric = ShowWarningNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_AsymmetricQuantiles_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_AsymmetricQuantiles_Msg1")
                );
                if (!confirmedAsymmetric)
                {
                    return false;
                }
            }

            _study.QuantileLevels =
                Rows.Select(r => r.Quantile)
                    .ToList();

            //MessageBox.Show(
            //    string.Join(", ", _study.QuantileLevels));

            _study.QuantileWeights =
                Rows.Select(r => r.Weight)
                    .ToList();

            _study.GammaValue = GammaValue;

            return true;
        }
        catch (Exception ex)
        {
            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_Ex_Save_Title"),
                ex.Message
            );
            return false;
        }
    }

    [RelayCommand]
    private void AddQuantile()
    {
        double q = 0.50;

        Rows.Add(new QuantileWeightRow
        {
            Quantile = q,
            Weight = Math.Round(
                q * (1.0 - q),
                4)
        });
    }

    [RelayCommand]
    private void RemoveQuantile()
    {
        try
        {
            if (SelectedRow is null)
            {
                ShowDestructiveNotification(
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_NoRowSelected_Title"),
                    LocalizedResourceHelper.GetString("Notif_RqsConfig_NoRowSelected_Msg1")
                );
                return;
            }

            Rows.Remove(SelectedRow);
        }
        catch (Exception ex)
        {
            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_Ex_RemoveQuantile_Title"),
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

            bool confirmed = ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_ClearAll_Title"),
                LocalizedResourceHelper.GetString("Notif_RqsConfig_ClearAll_Msg1")
            );
            if (!confirmed)
            {
                return;
            }

            Rows.Clear();
        }
        catch (Exception ex)
        {
            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_Ex_Clear_Title"),
                ex.Message
            );
        }
    }

    [RelayCommand]
    private void RestoreDefaults()
    {
        try
        {
            bool confirmed = ShowWarningNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_RestoreDefaults_Title"),
                LocalizedResourceHelper.GetString("Notif_RqsConfig_RestoreDefaults_Msg1")
            );
            if (!confirmed)
            {
                return;
            }

            Rows.Clear();

            GammaValue = 1.0;

            foreach (double quantile in DefaultQuantiles)
            {
                Rows.Add(new QuantileWeightRow
                {
                    Quantile = quantile,
                    Weight = Math.Round(
                        quantile * (1.0 - quantile),
                        4)
                });
            }
        }
        catch (Exception ex)
        {
            ShowDestructiveNotification(
                LocalizedResourceHelper.GetString("Notif_RqsConfig_Ex_RestoreDefaults_Title"),
                ex.Message
            );
        }
    }

    public bool Validate(out string errorMessage)
    {
        errorMessage = string.Empty;

        if (double.IsNaN(GammaValue) || double.IsInfinity(GammaValue) || GammaValue <= 0)
        {
            errorMessage =
                "Gamma value must be a valid finite number greater than zero.";

            return false;
        }

        if (Rows.Any(r =>
            double.IsNaN(r.Quantile) || double.IsInfinity(r.Quantile) ||
            double.IsNaN(r.Weight) || double.IsInfinity(r.Weight)))
        {
            errorMessage =
                "All quantiles and weights must be valid finite numbers.";

            return false;
        }

        if (Rows.Count < 2)
        {
            errorMessage =
                "At least two quantiles are required.";

            return false;
        }

        if (Rows.Any(r =>
            r.Quantile <= 0 ||
            r.Quantile >= 1))
        {
            errorMessage =
                "All quantiles must satisfy 0 < q < 1.";

            return false;
        }

        if (Rows.Any(r =>
            r.Weight <= 0))
        {
            errorMessage =
                "All weights must be greater than zero.";

            return false;
        }

        var duplicateQuantiles =
            Rows.GroupBy(r => r.Quantile)
                .Any(g => g.Count() > 1);

        if (duplicateQuantiles)
        {
            errorMessage =
                "Duplicate quantiles are not allowed.";

            return false;
        }

        var nearDuplicateQuantiles =
            Rows.GroupBy(r => Math.Round(r.Quantile, 4))
                .Any(g => g.Count() > 1);

        if (nearDuplicateQuantiles)
        {
            errorMessage =
                "Near-duplicate quantiles are not allowed.";

            return false;
        }

        return true;
    }

    public void Normalize()
    {
        var normalizedRows =
            Rows
            .Select(r => new QuantileWeightRow
            {
                Quantile = Math.Round(r.Quantile, 4),
                Weight = Math.Round(r.Weight, 4)
            })
            .OrderBy(r => r.Quantile)
            .ToList();

        Rows.Clear();

        foreach (var row in normalizedRows)
        {
            Rows.Add(row);
        }
    }
}

public partial class QuantileWeightRow : ObservableObject
{
    [ObservableProperty]
    private double quantile;

    [ObservableProperty]
    private double weight;
}