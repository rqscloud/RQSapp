using System.Windows;
using RQSapp.ViewModels; 

namespace RQSapp.Views;

public partial class EquipmentMethodsWindow : Window
{
    public EquipmentMethodsWindow()
    {
        InitializeComponent();
        DataContext = new EquipmentMethodsViewModel();
    }
}