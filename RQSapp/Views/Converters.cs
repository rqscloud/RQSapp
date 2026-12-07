using RQSapp.Core.Studies;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace RQSapp.Views;

public class InstrumentTypeToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string instrumentType = value?.ToString()?.ToLowerInvariant() ?? "";

        if (instrumentType.Contains("caliper") || instrumentType.Contains("calibrador") || instrumentType.Contains("micrometer") || instrumentType.Contains("micrómetro") || instrumentType.Contains("vernier"))
            return "/Resources/Icons/Caliper.png";

        if (instrumentType.Contains("manometer") || instrumentType.Contains("manometro") || instrumentType.Contains("presión") || instrumentType.Contains("pressure"))
            return "/Resources/Icons/Presion.png";

        if (instrumentType.Contains("balance") || instrumentType.Contains("balanza") || instrumentType.Contains("pesaje") || instrumentType.Contains("weighing"))
            return "/Resources/Icons/Balance.png";

        if (instrumentType.Contains("termometer") || instrumentType.Contains("termómetro") || instrumentType.Contains("temperatura") || instrumentType.Contains("temperature"))
            return "/Resources/Icons/Termometer.png";

        if (instrumentType.Contains("multimeter") || instrumentType.Contains("multímetro") || instrumentType.Contains("electrical") || instrumentType.Contains("electrico"))
            return "/Resources/Icons/Multimeter.png";

        return "/Resources/Icons/default_instrument.png";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class CalibrationStatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string status = value?.ToString()?.ToUpperInvariant() ?? "";

        return status switch
        {
            "VIGENTE" => new SolidColorBrush(Color.FromRgb(46, 125, 50)),            // Green
            "PRÓXIMO A VENCER" => new SolidColorBrush(Color.FromRgb(245, 124, 0)),  // Amber
            "VENCIDO" => new SolidColorBrush(Color.FromRgb(198, 40, 40)),           // Red
            "EN MANTENIMIENTO" => new SolidColorBrush(Color.FromRgb(21, 101, 192)), // Blue
            _ => new SolidColorBrush(Color.FromRgb(117, 117, 117))                 // Gray
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class CapaActionTypeToDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is CapaActionType actionType)
        {
            string key = $"Catalog_ActionType_{actionType}";
            return Application.Current?.TryFindResource(key) as string ?? actionType.ToString();
        }

        return value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class CapaActionTypeToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is CapaActionType actionType)
        {
            return actionType switch
            {
                CapaActionType.Corrective => new SolidColorBrush(Color.FromRgb(198, 40, 40)),  // Red
                CapaActionType.Preventive => new SolidColorBrush(Color.FromRgb(21, 101, 192)), // Blue
                _ => new SolidColorBrush(Color.FromRgb(117, 117, 117))                         // Gray
            };
        }

        return new SolidColorBrush(Color.FromRgb(117, 117, 117));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}