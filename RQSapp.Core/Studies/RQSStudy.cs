using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Reports;

namespace RQSapp.Core.Studies
{
    public class RQSStudy : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new();


        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string StudyType => "RQS";

        public bool IsDirty { get; set; }


        public Dataset ReferenceDataset { get; set; } = new();

        public Dataset ComparisonDataset { get; set; } = new();

        public string? FilePath { get; set; }

        public RQSResult? Result { get; set; }

        // NEW: editable configuration
        public List<double> QuantileLevels { get; set; } =
        [
            0.10,
            0.20,
            0.35,
            0.45,
            0.55,
            0.65,
            0.80,
            0.90
        ];

        public List<double> QuantileWeights { get; set; } =
        [
            0.10 * (1.0 - 0.10),
            0.20 * (1.0 - 0.20),
            0.35 * (1.0 - 0.35),
            0.45 * (1.0 - 0.45),
            0.55 * (1.0 - 0.55),
            0.65 * (1.0 - 0.65),
            0.80 * (1.0 - 0.80),
            0.90 * (1.0 - 0.90)
        ];

        public double GammaValue { get; set; } = 1.0;

        public List<byte[]> PlotImages { get; set; } = new();

        public List<Recommendation> RQSRecommendations { get; set; } = new();
    }
}