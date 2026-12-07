using RQSapp.Helpers;
using RQSapp.Media.HelpVideos;
using RQSapp.Media.SoundEffects;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Policy;
using System.Windows;
using System.Windows.Controls;

namespace RQSapp.Views
{
    public partial class GeneralConfigurationWindow : Window
    {
        private readonly LanguageInfo _initialLanguage;
        private readonly string _initialTheme;
        private readonly bool _initialSoundEffects;
        private bool _isInitializing = true;

        public GeneralConfigurationWindow()
        {
            InitializeComponent();

            _initialLanguage = LanguageManager.CurrentLanguage ?? LanguageManager.SupportedLanguages.FirstOrDefault();
            _initialTheme = GetCurrentActiveTheme();
            _initialSoundEffects = SoundEffectsManager.IsEnabled;

            LanguageComboBox.ItemsSource = LanguageManager.SupportedLanguages;
            LanguageComboBox.SelectedItem = _initialLanguage;

            SelectSoundEffectsInComboBox(_initialSoundEffects);
            SelectThemeInComboBox(_initialTheme);

            SystemSummaryText.Text = $"RQS v1.0.0 • .NET {Environment.Version} • {(Environment.Is64BitOperatingSystem ? "x64" : "x86")}";

            _isInitializing = false;
        }

        private static string GetString(string key, string fallback) =>
            Application.Current.TryFindResource(key) as string ?? fallback;

        #region Navigation & Information Tab

        private void NavListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing || DisplaySettingsPanel == null || InformationPanel == null) return;

            bool showDisplay = NavListBox.SelectedIndex == 0;
            DisplaySettingsPanel.Visibility = showDisplay ? Visibility.Visible : Visibility.Collapsed;
            InformationPanel.Visibility = showDisplay ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Click_BasicStatsbutton(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("BasicHelpVideo", GetString("HelpVid_Title_BasicStats", "Basic Statistics"));
        }

        private void Click_CapabilityButton(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("CapabilityHelpVideo", GetString("HelpVid_Title_Capability", "Capability"));
        }

        private void Click_RqsButton(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("RQSHelpVideo", GetString("HelpVid_Title_RQS", "RQS"));
        }

        private void Click_GageRrButton(object sender, RoutedEventArgs e)
        {
            HelpVideoManager.Show("RRHelpVideo", GetString("HelpVid_Title_GageRR", "Gage R&R"));
        }

        private void CopyEmail_Click(object sender, RoutedEventArgs e)
        {
            Clipboard.SetText("rqs.cloud@gmail.com");
            if (SoundEffectsManager.IsEnabled)
                SoundEffectsManager.PlayNotificationSound(NotificationType.Informative);

            BtnCopyEmail.SetResourceReference(ContentProperty, "Config_Info_BtnCopied");
        }

        private void CopySystemInfo_Click(object sender, RoutedEventArgs e)
        {
            string sysInfo =
                $"Application: RQS (Reference Quality Score) v1.0.0\n" +
                $"OS: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})\n" +
                $".NET Runtime: {RuntimeInformation.FrameworkDescription}\n" +
                $"Theme: {GetCurrentActiveTheme()} | Language: {LanguageManager.CurrentLanguage?.Code ?? "Default"}";

            Clipboard.SetText(sysInfo);

            if (SoundEffectsManager.IsEnabled)
                SoundEffectsManager.PlayNotificationSound(NotificationType.Informative);

            BtnCopySysInfo.SetResourceReference(ContentProperty, "Config_Info_BtnCopied");
        }

        #endregion

        #region Language Management

        private void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing || !IsInitialized) return;

            if (LanguageComboBox.SelectedItem is LanguageInfo selectedLanguage)
            {
                LanguageManager.SetLanguage(selectedLanguage);
            }
        }

        #endregion

        #region Sound Effects Management

        private void SoundEffectsComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing || !IsInitialized) return;

            if (SoundEffectsComboBox.SelectedItem is ComboBoxItem selectedItem &&
                selectedItem.Tag != null &&
                bool.TryParse(selectedItem.Tag.ToString(), out bool isEnabled))
            {
                SoundEffectsManager.SetEnabled(isEnabled);

                if (isEnabled)
                {
                    SoundEffectsManager.PlayNotificationSound(NotificationType.Informative);
                }
            }
        }

        private void SelectSoundEffectsInComboBox(bool enabled)
        {
            string targetTag = enabled ? "True" : "False";

            foreach (var item in SoundEffectsComboBox.Items)
            {
                if (item is ComboBoxItem comboItem &&
                    string.Equals(comboItem.Tag?.ToString(), targetTag, StringComparison.OrdinalIgnoreCase))
                {
                    SoundEffectsComboBox.SelectedItem = comboItem;
                    return;
                }
            }

            if (SoundEffectsComboBox.Items.Count > 0)
            {
                SoundEffectsComboBox.SelectedIndex = 0;
            }
        }

        #endregion

        #region Theme Management

        private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing || !IsInitialized) return;

            if (ThemeComboBox.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag != null)
            {
                ApplyTheme(selectedItem.Tag.ToString());
            }
        }

        private void ApplyTheme(string theme)
        {
            string themePath = theme == "Dark"
                ? "/RQSapp;component/Resources/Themes/DarkTheme.xaml"
                : "/RQSapp;component/Resources/Themes/LightTheme.xaml";

            try
            {
                var newThemeDict = new ResourceDictionary
                {
                    Source = new Uri(themePath, UriKind.Relative)
                };

                var mergedDicts = Application.Current.Resources.MergedDictionaries;

                ResourceDictionary currentThemeDict = mergedDicts.FirstOrDefault(dict =>
                    dict.Source != null &&
                    (dict.Source.OriginalString.IndexOf("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     dict.Source.OriginalString.IndexOf("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0));

                if (currentThemeDict != null)
                {
                    int index = mergedDicts.IndexOf(currentThemeDict);
                    mergedDicts[index] = newThemeDict;
                }
                else
                {
                    mergedDicts.Add(newThemeDict);
                }

                App.ThemeManager.RaiseThemeChanged();
            }
            catch (Exception ex)
            {
                var errorWin = new NotificationWindow(
                    "Theme Diagnostics",
                    "Theme loading failed.",
                    NotificationType.Destructive,
                    ex.Message)
                {
                    Owner = IsLoaded ? this : Application.Current?.MainWindow
                };
                errorWin.ShowDialog();
            }
        }

        private string GetCurrentActiveTheme()
        {
            foreach (var dict in Application.Current.Resources.MergedDictionaries)
            {
                if (dict.Source != null)
                {
                    string currentSource = dict.Source.OriginalString;
                    if (currentSource.IndexOf("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0)
                        return "Dark";
                    if (currentSource.IndexOf("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) >= 0)
                        return "Light";
                }
            }
            return "Light";
        }

        private void SelectThemeInComboBox(string themeTag)
        {
            foreach (var item in ThemeComboBox.Items)
            {
                if (item is ComboBoxItem comboItem && comboItem.Tag?.ToString() == themeTag)
                {
                    ThemeComboBox.SelectedItem = comboItem;
                    return;
                }
            }

            if (ThemeComboBox.Items.Count > 0)
            {
                ThemeComboBox.SelectedIndex = 0;
            }
        }

        #endregion

        #region Window Actions

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (LanguageComboBox.SelectedItem is LanguageInfo selectedLanguage)
            {
                RQSapp.Properties.Settings.Default.DefaultLanguage = selectedLanguage.Code;
            }

            if (SoundEffectsComboBox.SelectedItem is ComboBoxItem selectedSoundItem &&
                selectedSoundItem.Tag != null &&
                bool.TryParse(selectedSoundItem.Tag.ToString(), out bool enableSounds))
            {
                SoundEffectsManager.SetEnabled(enableSounds);
                RQSapp.Properties.Settings.Default.EnableSoundEffects = enableSounds;
            }

            if (ThemeComboBox.SelectedItem is ComboBoxItem selectedThemeItem && selectedThemeItem.Tag != null)
            {
                RQSapp.Properties.Settings.Default.SelectedTheme = selectedThemeItem.Tag.ToString();
            }

            RQSapp.Properties.Settings.Default.Save();

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_initialLanguage != null)
            {
                LanguageManager.SetLanguage(_initialLanguage);
            }

            SoundEffectsManager.SetEnabled(_initialSoundEffects);

            if (!string.IsNullOrEmpty(_initialTheme))
            {
                ApplyTheme(_initialTheme);
            }

            DialogResult = false;
            Close();
        }

        #endregion
    }
}