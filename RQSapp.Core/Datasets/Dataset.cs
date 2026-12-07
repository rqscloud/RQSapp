using System.Collections.ObjectModel;

namespace RQSapp.Core.Datasets
{
    public class Dataset
    {
        public ObservableCollection<DatasetPoint> Points { get; set; } = new();
    }
}