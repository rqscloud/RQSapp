using CommunityToolkit.Mvvm.ComponentModel;

namespace RQSapp.ViewModels.GageRR
{
    public partial class OperatorSelectionItem : ObservableObject
    {
        [ObservableProperty]
        private string name = string.Empty;

        [ObservableProperty]
        private bool isSelected = true;
    }
}
