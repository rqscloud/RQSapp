using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RQSapp.Media.SoundEffects;

namespace RQSapp.Views
{
    public enum NotificationType
    {
        Informative,
        Warning,
        Destructive
    }

    public partial class NotificationWindow : Window
    {
        public NotificationWindow(
            string title,
            string message1,
            NotificationType type,
            string message2 = null,
            string message3 = null,
            bool showCancelButton = false,
            string actionButtonText = null)
        {
            InitializeComponent();

            Title = title;
            TitleText.Text = title;

            SetMessageBlock(MessageText1, message1);
            SetMessageBlock(MessageText2, message2);
            SetMessageBlock(MessageText3, message3);

            SetupType(type, actionButtonText);

            if (showCancelButton)
            {
                CancelButton.Visibility = Visibility.Visible;
            }

            SoundEffectsManager.PlayNotificationSound(type);
        }

        private void SetMessageBlock(TextBlock textBlock, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                textBlock.Text = string.Empty;
                textBlock.Visibility = Visibility.Collapsed;
            }
            else
            {
                textBlock.Text = text;
                textBlock.Visibility = Visibility.Visible;
            }
        }

        private static string GetLocalizedButtonText(string resourceKey, string fallback)
        {
            if (Application.Current?.TryFindResource(resourceKey) is string localized &&
                !string.IsNullOrWhiteSpace(localized))
            {
                return localized;
            }
            return fallback;
        }

        private void SetupType(NotificationType type, string actionButtonTextOverride)
        {
            switch (type)
            {
                case NotificationType.Informative:
                    IconText.Text = "ℹ";
                    IconText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#007ACC"));
                    ActionButton.Content = !string.IsNullOrWhiteSpace(actionButtonTextOverride)
                        ? actionButtonTextOverride
                        : GetLocalizedButtonText("Notif_Btn_OK", "OK");
                    ActionButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#007ACC"));
                    break;

                case NotificationType.Warning:
                    IconText.Text = "⚠";
                    IconText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5A623"));
                    ActionButton.Content = !string.IsNullOrWhiteSpace(actionButtonTextOverride)
                        ? actionButtonTextOverride
                        : GetLocalizedButtonText("Notif_Btn_Continue", "Continue");
                    ActionButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3E3E42"));
                    break;

                case NotificationType.Destructive:
                    IconText.Text = "❌";
                    IconText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D9534F"));
                    ActionButton.Content = !string.IsNullOrWhiteSpace(actionButtonTextOverride)
                        ? actionButtonTextOverride
                        : GetLocalizedButtonText("Notif_Btn_Delete", "Delete");
                    ActionButton.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D9534F"));
                    break;
            }
        }

        // Action Confirm Button Clicked
        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true;
        }

        // Action Cancel Button Clicked
        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
        }
    }
}