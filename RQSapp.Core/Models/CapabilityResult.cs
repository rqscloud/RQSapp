namespace RQSapp.Core.Models
{
    public enum WithinStdDevMethod
    {
        Pooled,   // Pooled Standard Deviation 
        RBar,     // Average Range / d2
        SBar,      // Average Sample StDev / c4
        MovingRange
    }


    public class CapabilityMeasurement
    {
        public string Subgroup { get; set; } = string.Empty;
        public int SampleIndex { get; set; }
        public double Value { get; set; }
    }

    public class CapabilityResult
    {
        public WithinStdDevMethod WithinMethod { get; set; } = WithinStdDevMethod.Pooled;

        public double Mean { get; set; }
        public double StandardDeviationWithin { get; set; }
        public double StandardDeviationOverall { get; set; }

        // Within-Subgroup Capability Indices (Nullable for single-sided limits)
        public double? Cp { get; set; }
        public double? Cpk { get; set; }
        public double? Cpu { get; set; }
        public double? Cpl { get; set; }

        // Overall Performance Indices (Nullable for single-sided limits)
        public double? Pp { get; set; }
        public double? Ppk { get; set; }
        public double? Ppu { get; set; }
        public double? Ppl { get; set; }

        public double? LSL { get; set; }
        public double? USL { get; set; }
        public double Minimum { get; set; }
        public double Maximum { get; set; }

        public int NumberOfSubgroups { get; set; }
        public int TotalSampleSize { get; set; }
        public int ObservedDefects { get; set; }

        public double ExpectedPPMWithin { get; set; }
        public double ExpectedPPMOverall { get; set; }

        public double Q1 { get; set; }
        public double Median { get; set; }
        public double Q3 { get; set; }

        // --- Normality Check Additions ---
        public bool? IsNormalOverall { get; set; }
        public bool? IsNormalWithin { get; set; }
        public double? PValueOverall { get; set; }
        public double? PValueWithin { get; set; }
        public bool IsNonParametricFallback { get; set; }
    }
}