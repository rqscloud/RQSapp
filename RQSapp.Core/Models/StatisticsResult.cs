using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RQSapp.Core.Models
{
    public class BasicStatisticsResult
    {
        public double Mean { get; set; }

        public double StandardDeviation { get; set; }

        public double Variance { get; set; }

        public double Minimum { get; set; }

        public double Maximum { get; set; }

        public double Median { get; set; }

        public double MAD { get; set; }

        public double Q1 { get; set; }

        public double Q3 { get; set; }

        public double IQR { get; set; }

        public int SampleSize { get; set; }

        public double Rang { get; set; }

        public double Skewness { get; set; }

        public double Kurtosis { get; set; }

        public double P5 { get; set; }

        public double P95 { get; set; }

    }
}