using CommunityToolkit.Mvvm.ComponentModel;

namespace RQSapp.Core.Datasets
{
    public partial class DatasetPoint : ObservableObject
    {
        [ObservableProperty]
        private int index;

        [ObservableProperty]
        private double value;
    }
}
