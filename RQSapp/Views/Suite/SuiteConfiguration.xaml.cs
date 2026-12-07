using System.Windows;
using RQSapp.ViewModels.Suite;

namespace RQSapp.Views
{
    public partial class SuiteConfiguration : Window
    {
        public SuiteConfiguration(dynamic currentStudy)
        {
            InitializeComponent();

            // This guarantees the window knows exactly where to look for data
            this.DataContext = new SuiteConfigurationViewModel(currentStudy);
        }
    }
}