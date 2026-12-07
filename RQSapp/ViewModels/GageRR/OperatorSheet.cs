using CommunityToolkit.Mvvm.ComponentModel;
using System.Data;

namespace RQSapp.Core.Models
{
    public partial class OperatorSheet : ObservableObject
    {
        [ObservableProperty]
        private string operatorName = string.Empty;

        [ObservableProperty]
        private DataTable dataSheet = new();
    }
}