using RQSapp.Core.Datasets;
using RQSapp.Reports;

namespace RQSapp.Core.Studies
{
    public class ReferenceData : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string StudyType => "Reference";
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }
        public Dataset ReferenceDataset { get; set; } = new();

    }
}
