using RQSapp.Core.Studies;
using RQSapp.ViewModels;
using System.Windows;

namespace RQSapp.Views.TrendAnalysis
{
    public partial class TrendConfigurationWindow : Window
    {
        public TrendConfigurationWindow(
            TrendStudy study)
        {
            InitializeComponent();

            DataContext =
                new TrendConfigurationViewModel(
                    study);
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not TrendConfigurationViewModel vm)
            {
                return;
            }

            // Run your validation check using the method we kept pure
            if (!vm.Validate(out string error))
            {
                // Replace the native MessageBox with our premium warning window
                var validationWin = new NotificationWindow(
                    "Invalid Configuration",
                    error,
                    NotificationType.Warning
                );

                // Sets this window (TrendConfigurationWindow) as the owner 
                // so it centers perfectly over it and blocks interaction
                validationWin.Owner = this;
                validationWin.ShowDialog();

                return;
            }

            // Validation passed, save and close
            vm.Save();

            DialogResult = true;
        }
    }
}