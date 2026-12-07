using CommunityToolkit.Mvvm.ComponentModel;
using System.Data;

namespace RQSapp.Core.Models
{
    public partial class SubgroupSheet : ObservableObject
    {
        [ObservableProperty]
        private string subgroupName = string.Empty;

        [ObservableProperty]
        private DataTable dataSheet = new();
    }
}