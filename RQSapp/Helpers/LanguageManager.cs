using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace RQSapp.Helpers
{
    public class LanguageInfo
    {
        public string Code { get; set; }          // e.g., "en-US"
        public string DisplayName { get; set; }   // e.g., "English (US)"
        public Uri ResourceUri { get; set; }
    }

    public static class LanguageManager
    {
        private static ResourceDictionary _currentDictionary;

        public static List<LanguageInfo> SupportedLanguages { get; } = new()
        {
            new LanguageInfo
            {
                Code = "en-US",
                DisplayName = "English (US)",
                ResourceUri = new Uri("pack://application:,,,/RQSapp;component/Resources/Languages/StringResources.en.xaml")
            },
            new LanguageInfo
            {
                Code = "es-ES",
                DisplayName = "Español (ES)",
                ResourceUri = new Uri("pack://application:,,,/RQSapp;component/Resources/Languages/StringResources.es.xaml")
            }
            // Add new languages here only!
        };

        public static LanguageInfo CurrentLanguage { get; private set; }

        public static void SetLanguage(LanguageInfo language)
        {
            if (language == null || language == CurrentLanguage) return;

            try
            {
                var newDict = new ResourceDictionary { Source = language.ResourceUri };
                var mergedDicts = Application.Current.Resources.MergedDictionaries;

                // 1. Remove previous language dictionary cleanly by reference
                if (_currentDictionary != null)
                {
                    mergedDicts.Remove(_currentDictionary);
                }
                else
                {
                    // Fallback for app startup: find and remove any pre-existing language dictionary by URI convention
                    var existing = mergedDicts.FirstOrDefault(d => d.Source?.OriginalString.Contains("StringResources.") == true);
                    if (existing != null) mergedDicts.Remove(existing);
                }

                // 2. Add the new language dictionary safely
                mergedDicts.Add(newDict);
                _currentDictionary = newDict;
                CurrentLanguage = language;
            }
            catch (Exception ex)
            {
                // Handle or log error
                MessageBox.Show($"Failed to load language: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

