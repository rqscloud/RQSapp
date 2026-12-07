using System.Windows.Controls;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input; 

namespace RQSapp.Views
{
    /// <summary>
    /// Lógica de interacción para Page1.xaml
    /// </summary>
    public partial class DashboardView : Page
    {
        public DashboardView()
        {
            InitializeComponent();
            DataContext = new MainPageViewModel();
        }

        private void RecentStudy_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBoxItem item && item.DataContext is MainPageViewModel.RecentStudy clickedStudy)
            {
                if (DataContext is MainPageViewModel viewModel)
                {
                    // Executes the command on your ViewModel passing the clicked item
                    viewModel.OpenStudyCommand.Execute(clickedStudy);
                }
            }
        }
    }
}
