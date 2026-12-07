namespace RQSapp.Reports.Core
{
    public class PlotDescriptor
    {
        public string PlotType { get; set; } = "";   

        public string Title { get; set; } = "";

        public object? Payload { get; set; }
    }
}