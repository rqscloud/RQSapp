using RQSapp.Core.Models;
using RQSapp.Reports;

namespace RQSapp.Core.Studies
{
    public class CapabilityStudy : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string StudyType => "Capability";

        // Subgroup Configuration & Flat Storage
        public int NumSubgroups { get; set; } = 5;
        public int SubgroupSize { get; set; } = 10;
        public WithinStdDevMethod WithinMethod { get; set; } = WithinStdDevMethod.Pooled;

        public List<CapabilityMeasurement> Measurements { get; set; } = new();

        public double? USL { get; set; }
        public double? LSL { get; set; }

        public bool AutomaticNormalityCheck { get; set; }
        public NormalityTest NormalityTest { get; set; }
        public double? Alpha { get; set; }

        public double minimumThreshold { get; set; } = 1.33;
        public double targetThreshold { get; set; } = 1.67;
        public double MaximumAllowedPpm { get; set; } = 63.4;

        public CapabilityResult? Result { get; set; }
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }
        public List<byte[]> PlotImages { get; set; } = new();

        public List<Recommendation> recommendations { get; set; } = new();
    }
}