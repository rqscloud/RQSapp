using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RQSapp.Helpers
{
    public class LanguageInfo
    {
        public string Code { get; set; }          // e.g., "es", "en"
        public string DisplayName { get; set; }   // e.g., "Español", "English"
    }

    public class InverseBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b ? !b : true;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is bool b ? !b : false;
    }

    public static class LanguageManager
    {
        private static readonly string[] ResourcePrefixes = new[]
        {
            "StringResources",
            "RecommendationsResources",
            "NotificationResources"
        };

        public static List<LanguageInfo> SupportedLanguages { get; } = new()
        {
            new LanguageInfo { Code = "es", DisplayName = "Español" },
            new LanguageInfo { Code = "en", DisplayName = "English" }
        };

        public static LanguageInfo CurrentLanguage { get; private set; }

        public static void SetLanguage(LanguageInfo language)
        {
            if (language == null) return;
            SetLanguage(language.Code);
        }

        public static void SetLanguage(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode)) return;

            // 1. Synchronize application thread culture for numeric, date, and string formatting
            try
            {
                var culture = new CultureInfo(langCode);
                CultureInfo.DefaultThreadCurrentCulture = culture;
                CultureInfo.DefaultThreadCurrentUICulture = culture;
                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to set culture for '{langCode}': {ex.Message}");
            }

            // 2. Manage WPF MergedDictionaries stack for fallback handling
            var mergedDicts = Application.Current.Resources.MergedDictionaries;

            // Remove existing language dictionaries
            var existingLangDicts = mergedDicts.Where(d =>
                d.Source != null &&
                d.Source.OriginalString.Contains("Resources/Languages/")).ToList();

            foreach (var dict in existingLangDicts)
            {
                mergedDicts.Remove(dict);
            }

            // Base Layer: Load English dictionaries first (Fallback target if a key is missing in target language)
            foreach (var prefix in ResourcePrefixes)
            {
                string enUri = $"pack://application:,,,/RQSapp;component/Resources/Languages/{prefix}.en.xaml";
                mergedDicts.Add(new ResourceDictionary { Source = new Uri(enUri, UriKind.Absolute) });
            }

            // Priority Layer: Load target language dictionaries on top of English if non-English selected
            if (!langCode.Equals("en", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var prefix in ResourcePrefixes)
                {
                    string targetUri = $"pack://application:,,,/RQSapp;component/Resources/Languages/{prefix}.{langCode}.xaml";
                    try
                    {
                        mergedDicts.Add(new ResourceDictionary { Source = new Uri(targetUri, UriKind.Absolute) });
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Could not load target language dictionary '{targetUri}': {ex.Message}");
                    }
                }
            }

            // Update active language metadata
            CurrentLanguage = SupportedLanguages.FirstOrDefault(l => l.Code.Equals(langCode, StringComparison.OrdinalIgnoreCase))
                             ?? new LanguageInfo { Code = langCode, DisplayName = langCode };
        }
    }
}