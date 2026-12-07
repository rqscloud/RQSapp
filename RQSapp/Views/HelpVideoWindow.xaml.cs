using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using RQSapp.Views;

namespace RQSapp.Views
{
    public partial class HelpVideoWindow : Window
    {
        private bool _isPlaying;
        private double _currentSpeed = 1.0;

        public HelpVideoWindow(string videoPath, string title = "Tutorial Video")
        {
            InitializeComponent();
            LoadVideo(videoPath, title);
        }

        public void LoadVideo(string videoPath, string title)
        {
            Title = title;
            VideoPlayer.Stop();
            VideoPlayer.Source = new Uri(videoPath, UriKind.RelativeOrAbsolute);
            VideoPlayer.SpeedRatio = _currentSpeed;
            VideoPlayer.Play();
            _isPlaying = true;
            BtnPlayPause.Content = "Pause";
        }

        protected override void OnClosed(EventArgs e)
        {
            VideoPlayer.Stop();
            VideoPlayer.Close();
            base.OnClosed(e);
        }

        private void VideoPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            VideoPlayer.SpeedRatio = _currentSpeed;
            VideoPlayer.Play();
            _isPlaying = true;
            BtnPlayPause.Content = "Pause";
        }

        private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            VideoPlayer.Pause();
            VideoPlayer.Position = TimeSpan.Zero;
            _isPlaying = false;
            BtnPlayPause.Content = "Play";
        }

        private void PlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_isPlaying)
            {
                VideoPlayer.Pause();
                _isPlaying = false;
                BtnPlayPause.Content = "Play";
            }
            else
            {
                VideoPlayer.Play();
                _isPlaying = true;
                BtnPlayPause.Content = "Pause";
            }
        }

        private void Rewind_Click(object sender, RoutedEventArgs e)
        {
            var target = VideoPlayer.Position - TimeSpan.FromSeconds(5);
            VideoPlayer.Position = target < TimeSpan.Zero ? TimeSpan.Zero : target;
        }

        private void Forward_Click(object sender, RoutedEventArgs e)
        {
            var target = VideoPlayer.Position + TimeSpan.FromSeconds(5);

            if (VideoPlayer.NaturalDuration.HasTimeSpan && target > VideoPlayer.NaturalDuration.TimeSpan)
                target = VideoPlayer.NaturalDuration.TimeSpan;

            VideoPlayer.Position = target;
        }

        private void Speed_Checked(object sender, RoutedEventArgs e)
        {
            if (VideoPlayer == null) return;

            if (sender is RadioButton rb && rb.Tag is string tag &&
                double.TryParse(tag, NumberStyles.Any, CultureInfo.InvariantCulture, out double speed))
            {
                _currentSpeed = speed;
                VideoPlayer.SpeedRatio = speed;
            }
        }
    }
}