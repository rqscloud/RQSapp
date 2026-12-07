using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using System.Collections.ObjectModel;

namespace RQSapp.Core.Studies
{
    public class TrendStudy : IStudy
    {
        public int Id { get; set; }

        public string StudyName { get; set; } = "";

        public StudyMetadata Metadata { get; set; } = new();

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string StudyType => "Trend";

        public bool IsDirty { get; set; }

        public string? FilePath { get; set; }

        // Specification Limits required for Pp/Ppk
        public double? USL { get; set; }

        public double? LSL { get; set; }

        public double? Target { get; set; }

        // Data Collections
        public ObservableCollection<ProcessRecord> ProcessRecords { get; set; } = new();

        public ObservableCollection<RQSRecord> RQSRecords { get; set; } = new();

        // Target Date and Configuration
        public DateTime PredictionDate { get; set; } = DateTime.Today.AddDays(30);

        public int PredictionHorizon { get; set; } = 30;

        public double ConfidenceMultiplier { get; set; } = 2.0;

        public double HalfLife { get; set; } = 15;

        // Results
        public ProcessTrendResult? ProcessTrendResult { get; set; }

        public TrendResult? RQSTrendResult { get; set; }

        // Thresholds
        public double CapabilityHighVarianceThreshold { get; set; } = 0.015;

        public double CapabilityHighSlopeThreshold { get; set; } = 0.002;

        public int CapabilityMinimumEffectiveSampleSize { get; set; } = 10;

        public double CapabilityMinimumThreshold { get; set; } = 1.33;

        public double CapabilityTargetThreshold { get; set; } = 1.67;

        public double RQSHighVarianceThreshold { get; set; } = 0.015;

        public double RQSHighSlopeThreshold { get; set; } = 0.002;

        public int RQSMinimumEffectiveSampleSize { get; set; } = 10;

        public double RQSMinimumThreshold { get; set; } = 0.70;

        public double RQSTargetThreshold { get; set; } = 0.90;

        public List<byte[]> PlotImages { get; set; } = new();

        public List<Recommendation> CapabilityRecommendations { get; set; } = new();

        public List<Recommendation> RQSRecommendations { get; set; } = new();
    }
}