using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RQSapp.Core.Models
{
    public enum NormalityTest
    {
        AndersonDarling,
        None
    }

    public class NormalityResults
    {
        // --- Retained existing properties ---
        public NormalityTest NormalityTest { get; set; }
        public int SampleSize { get; set; }
        public double mean { get; set; }
        public double StandardDeviation { get; set; }
        public double Alpha { get; set; } = 0.05;

        // --- Generic properties added for future test compatibility ---
        public double Statistic { get; set; }           // Raw test statistic (A²)
        public double AdjustedStatistic { get; set; }   // Sample-size adjusted statistic (A*²)
        public double PValue { get; set; }              // Calculated p-value
        public bool IsNormal { get; set; }              // True if PValue > Alpha
        public double? CriticalValue { get; set; }      // Optional critical value
    }
}
