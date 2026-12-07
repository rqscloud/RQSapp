using System;
using System.IO;
using System.Windows;
using RQSapp.Views;

namespace RQSapp.Media.HelpVideos
{
    public static class HelpVideoManager
    {
        private static HelpVideoWindow _currentWindow;

        public static void Show(string videoFileName, string title)
        {
            // Automatically append .mp4 if omitted
            if (!Path.HasExtension(videoFileName))
                videoFileName += ".mp4";

            string fullPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Media", "HelpVideos", videoFileName);

            if (!File.Exists(fullPath))
            {
                MessageBox.Show($"Video not found:\n{fullPath}", "Help Video",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_currentWindow != null && _currentWindow.IsLoaded)
            {
                _currentWindow.LoadVideo(fullPath, title);
                if (_currentWindow.WindowState == WindowState.Minimized)
                    _currentWindow.WindowState = WindowState.Normal;
                _currentWindow.Activate();
                return;
            }

            _currentWindow = new HelpVideoWindow(fullPath, title)
            {
                Owner = Application.Current.MainWindow
            };
            _currentWindow.Closed += (_, _) => _currentWindow = null;
            _currentWindow.Show();
        }
    }
}