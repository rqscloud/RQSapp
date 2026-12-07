namespace RQSapp.Core.Models
{
    public enum GageRrType
    {
        Crossed,
        Nested
    }

    public class GageMeasurement
    {
        public string Operator { get; set; } = string.Empty;
        public string Part { get; set; } = string.Empty;
        public int Trial { get; set; }
        public double Value { get; set; }
    }

    public enum PoolingPolicy
    {
        AutoByAlpha,     // Test interaction p-value against AlphaThreshold
        AlwaysShow,
        NeverShow
    }

    public class AnovaRow
    {
        public string Source { get; set; } = string.Empty;
        public int DegreesOfFreedom { get; set; }
        public double SumOfSquares { get; set; }
        public double MeanSquare { get; set; }
        public double? FValue { get; set; }
        public double? PValue { get; set; }
    }

    public class VarianceComponentRow
    {
        public string Source { get; set; } = string.Empty;
        public double VarComp { get; set; }
        public double PercentContribution { get; set; }
        public double StdDev { get; set; }
        public double StudyVar { get; set; }          // 6 * StdDev
        public double PercentStudyVar { get; set; }     // (StdDev / TotalStdDev) * 100
        public double? PercentTolerance { get; set; }  // (StudyVar / Tolerance) * 100
    }

    public class GageRrResult
    {
        public GageRrType StudyType { get; set; }
        public bool IsInteractionPooled { get; set; }
        public double AlphaPoolingThreshold { get; set; }

        public List<AnovaRow> AnovaTable { get; set; } = new();
        public List<VarianceComponentRow> VarianceComponents { get; set; } = new();

        // NEW Plot Data Collections
        public List<SubgroupPoint> SubgroupPoints { get; set; } = new();
        public GageControlChartLimits ControlLimits { get; set; } = new();
        public List<CellBoxPlotStats> BoxPlotData { get; set; } = new();
        public List<OperatorPartMean> InteractionMeans { get; set; } = new();

        // Guardrail Flag
        public bool SupportsInteractionPlot => StudyType == GageRrType.Crossed;

        public int NumberOfDistinctCategories { get; set; } // ndc
        public int? NdcTolerance { get; set; }
        public double TotalGageRrStdDev { get; set; }
        public double PartToPartStdDev { get; set; }
        public double TotalStdDev { get; set; }

        public double PercentGageRrStudyVar { get; set; } // %GRR of Study Variation
        public double TargetThreshold { get; set; }
        public double MinimumThreshold { get; set; }

        public double? PercentGageRrStandardError { get; set; }
        public double? PercentGageRrLowerCi { get; set; }
        public double? PercentGageRrUpperCi { get; set; }
        public double ConfidenceLevel { get; set; } = 0.95; // Default 95%

        public string AcceptanceStatus => PercentGageRrStudyVar switch
        {
            var p when p <= TargetThreshold => "Acceptable (Ideal)",
            var p when p <= MinimumThreshold => "Marginal / Conditionally Acceptable",
            _ => "Unacceptable (Gage Needs Improvement)"
        };

        // Individual subgroup metrics for Range and X-Bar charts
        public class SubgroupPoint
        {
            public string Operator { get; set; } = string.Empty;
            public string Part { get; set; } = string.Empty;
            public double Average { get; set; }
            public double Range { get; set; }
            public bool IsRangeOutOfControl { get; set; }
            public bool IsAverageOutOfControl { get; set; }
        }

        // Calculated limits for R Chart and X-Bar Chart
        public class GageControlChartLimits
        {
            public double GrandMean { get; set; }
            public double AverageRange { get; set; }
            public double XBarUcl { get; set; }
            public double XBarLcl { get; set; }
            public double RangeUcl { get; set; }
            public double RangeLcl { get; set; }
            public double PercentXBarOutOfControl { get; set; }
        }

        // 5-number summary per cell for Boxplots
        public class CellBoxPlotStats
        {
            public string Operator { get; set; } = string.Empty;
            public string Part { get; set; } = string.Empty;
            public double Min { get; set; }
            public double Q1 { get; set; }
            public double Median { get; set; }
            public double Q3 { get; set; }
            public double Max { get; set; }
            public double WhiskerMin { get; set; }
            public double WhiskerMax { get; set; }
            public List<double> Outliers { get; set; } = new();
            public List<double> RawValues { get; set; } = new();
        }

        // Interaction plot data point
        public class OperatorPartMean
        {
            public string Operator { get; set; } = string.Empty;
            public string Part { get; set; } = string.Empty;
            public double Mean { get; set; }
        }
    }
}