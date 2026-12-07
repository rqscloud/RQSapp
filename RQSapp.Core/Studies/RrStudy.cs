using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Reports;

namespace RQSapp.Core.Studies
{
    public class GageRrStudy : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string StudyType => "Gage R&R";

        public Dataset Dataset { get; set; } = new();

        // Matrix Structure Storage
        public int NumOperators { get; set; } = 3;
        public int NumParts { get; set; } = 10;
        public int NumRepetitions { get; set; } = 3;
        public List<GageMeasurement> Measurements { get; set; } = new();

        // Interaction Pooling Controls
        public GageRrType GageType { get; set; } = GageRrType.Crossed;
        public PoolingPolicy InteractionPolicy { get; set; } = PoolingPolicy.AutoByAlpha;
        public double AlphaPooling { get; set; } = 0.05;

        // K Multiplier
        public double Multiplier { get; set; } = 6.0;

        // Thresholds
        public double TargetThreshold { get; set; } = 10.0;
        public double MinimumThreshold { get; set; } = 30.0;

        // Spec Limits
        public double? USL { get; set; }
        public double? LSL { get; set; }

        public GageRrResult? Result { get; set; }
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }
        public List<byte[]> PlotImages { get; set; } = new();

        public List<Recommendation> RRrecommendations { get; set; } = new();
    }
}