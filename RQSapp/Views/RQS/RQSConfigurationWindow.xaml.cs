using RQSapp.Core.Studies;
using RQSapp.ViewModels.RQS;
using System.Windows;

namespace RQSapp.Views.RQS
{

    public partial class RQSConfigurationWindow : Window
    {
        public RQSConfigurationWindow(
            RQSStudy study)
        {
            InitializeComponent();

            DataContext =
                new RQSConfigurationViewModel(study);
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not RQSConfigurationViewModel vm)
            {
                return;
            }

            // Ejecuta la validación pura del ViewModel
            if (!vm.Validate(out string error))
            {
                // Reemplazamos el MessageBox por tu NotificationWindow destructiva
                var validationWin = new NotificationWindow(
                    "Invalid Configuration",
                    error,
                    NotificationType.Destructive
                );

                // Cambiamos el texto del botón de acción a "Close" para este flujo de negocio
                validationWin.ActionButton.Content = "Close";

                // Al estar dentro de una View (Window), asignamos directamente 'this' como dueño
                validationWin.Owner = this;
                validationWin.ShowDialog();

                return;
            }

            // Si pasa la validación, procesa los datos y cierra el diálogo con éxito
            vm.Normalize();
            vm.Save();

            DialogResult = true;
        }


    }

}