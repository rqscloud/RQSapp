using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using RQSapp.Views;

namespace RQSapp.Media.SoundEffects
{
    public static class SoundEffectsManager
    {
        public const string ResourceKey = "SoundEffectsEnabled";
        private const double DefaultVolume = 0.25; // Half of MediaPlayer's 0.5 default

        private static MediaPlayer? _activePlayer;

        public static bool IsEnabled
        {
            get
            {
                if (Application.Current?.Resources[ResourceKey] is bool enabled)
                    return enabled;

                return RQSapp.Properties.Settings.Default.EnableSoundEffects;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            if (Application.Current != null)
            {
                Application.Current.Resources[ResourceKey] = enabled;
            }
        }

        public static void PlayNotificationSound(NotificationType type)
        {
            if (!IsEnabled)
                return;

            string fileName = type switch
            {
                NotificationType.Informative => "Notification.mp3",
                NotificationType.Warning => "Warning.mp3",
                NotificationType.Destructive => "Error.wav",
                _ => "Notification.mp3"
            };

            try
            {
                string fullPath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Media",
                    "SoundEffects",
                    fileName);

                if (!File.Exists(fullPath))
                {
                    System.Diagnostics.Debug.WriteLine($"Sound file not found: {fullPath}");
                    return;
                }

                if (_activePlayer != null)
                {
                    _activePlayer.Stop();
                    _activePlayer.Close();
                }

                _activePlayer = new MediaPlayer
                {
                    Volume = DefaultVolume
                };
                _activePlayer.Open(new Uri(fullPath, UriKind.Absolute));
                _activePlayer.Play();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to play notification sound '{fileName}': {ex.Message}");
            }
        }
    }
}