using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Reports;
using System.Collections.Generic;

namespace RQSapp.Core.Studies
{
    public class BasicStatisticsStudy : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new StudyMetadata();


        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string StudyType => "BasicStatistics";
        

        public Dataset Dataset { get; set; } = new();

        public BasicStatisticsResult? Result { get; set; }

        public string? FilePath { get; set; }

        public bool IsDirty { get; set; }

        public List<byte[]> PlotImages { get; set; } = new();
    }
}