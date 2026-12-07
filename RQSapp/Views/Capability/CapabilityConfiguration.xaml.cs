using System.Windows;
using RQSapp.Core.Studies;
using RQSapp.ViewModels.Capability;

namespace RQSapp.Views.Capability
{
    /// <summary>
    /// Interaction logic for CapabilityConfiguration.xaml
    /// </summary>
    public partial class CapabilityConfiguration : Window
    {
        public CapabilityConfiguration(CapabilityStudy study)
        {
            InitializeComponent();

            DataContext = new CapabilityConfigurationViewModel(study);
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not CapabilityConfigurationViewModel vm)
            {
                return;
            }

            // Run validation check using ViewModel logic
            if (!vm.Validate(out string error))
            {
                // Show premium notification window centered over this configuration dialog
                var validationWin = new NotificationWindow(
                    "Invalid Configuration",
                    error,
                    NotificationType.Warning
                )
                {
                    Owner = this
                };

                validationWin.ShowDialog();
                return;
            }

            // Validation passed, save settings back to study and close with OK result
            vm.Save();
            DialogResult = true;
        }
    }
}