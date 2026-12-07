using System.Windows;
using RQSapp.Core.Studies;
using RQSapp.ViewModels.GageRR;

namespace RQSapp.Views.GageRR
{
    /// <summary>
    /// Interaction logic for GageRRConfiguration.xaml
    /// </summary>
    public partial class GageRRConfiguration : Window
    {
        private readonly GageRRConfigurationViewModel _viewModel;

        public GageRRConfiguration()
        {
            InitializeComponent();
        }

        public GageRRConfiguration(GageRrStudy study) : this()
        {
            _viewModel = new GageRRConfigurationViewModel(study);
            DataContext = _viewModel;
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel == null)
            {
                DialogResult = false;
                Close();
                return;
            }

            if (!_viewModel.Validate(out string errorMessage))
            {
                MessageBox.Show(this, errorMessage, "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _viewModel.Save();
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}