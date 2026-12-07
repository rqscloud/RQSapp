using System.Collections.Generic;

namespace RQSapp.Core.Models
{
    public class RQSResult
    {
        public double Delta { get; set; }

        public double RQSValue { get; set; }

        public double CBIValue { get; set; }
        public double ScaleReference { get; set; }

        public double DataSizeReference { get; set; }
        public double DataSizeComparison { get; set; }
        public double MaximumQuantileError { get; set; }

        public double MaximumQuantileLevel { get; set; }

        public double LargestContribution { get; set; }

        public double LargestContributionLevel { get; set; }

        public double LargestContributionPercentage { get; set; }

        public double MedianShift { get; set; }

        public List<double> QuantileLevels { get; set; } = new();

        public List<double> QuantilesReference { get; set; } = new();

        public List<double> QuantilesData { get; set; } = new();

        public List<double> QuantileWeights { get; set; } = new();

        public List<double> QuantileContributions { get; set; } = new();

        public string Interpretation { get; set; } = "";
    }
}