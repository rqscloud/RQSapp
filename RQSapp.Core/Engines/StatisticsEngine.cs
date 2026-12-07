using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RQSapp.Core.Models;

namespace RQSapp.Core.Engines
{
    public class StatisticsEngine
    {
        public BasicStatisticsResult Analyze(IEnumerable<double> values)
        {
            var ordered =
                values.OrderBy(x => x).ToList();

            if (ordered.Count == 0)
            {
                throw new InvalidOperationException(
                    "Dataset is empty");
            }

            double mean = ordered.Average();

            double variance =
                ordered
                .Select(x => Math.Pow(x - mean, 2))
                .Average();

            double stdDev =
                Math.Sqrt(variance);

            double median =
                CalculateMedian(ordered);

            double q1 =
                ordered[(int)(0.25 * (ordered.Count - 1))];

            double q3 =
                ordered[(int)(0.75 * (ordered.Count - 1))];

            double q5 =
                ordered[(int)(0.05 * (ordered.Count - 1))];

            double q95 =
                ordered[(int)(0.95 * (ordered.Count - 1))];

            double iqr = q3 - q1;

            double mad =
                ordered
                .Average(x => Math.Abs(x - median));

            double skewness = 0;

            if (stdDev != 0)
            {
                double m3 =
                    ordered.Average(x =>
                        Math.Pow(x - mean, 3));

                skewness = m3 / Math.Pow(stdDev, 3);
            }

            double kurtosis = 0;

            if (stdDev != 0)
            {
                skewness =
                    ordered.Average(x =>
                        Math.Pow(x - mean, 3))
                    / Math.Pow(stdDev, 3);

                kurtosis =
                    ordered.Average(x =>
                        Math.Pow(x - mean, 4))
                    / Math.Pow(stdDev, 4)
                    - 3;
            }


            return new BasicStatisticsResult
            {
                Mean = mean,
                StandardDeviation = stdDev,
                Variance = variance,

                Minimum = ordered.Min(),
                Maximum = ordered.Max(),

                Median = median,
                MAD = mad,
                Q1 = q1,
                Q3 = q3,
                IQR = iqr,
                Rang = ordered.Max() - ordered.Min(),
                P5 = q5,
                P95 = q95,
                Skewness = skewness,
                Kurtosis = kurtosis,


                SampleSize = ordered.Count
            };
        }

        private double CalculateMedian(List<double> values)
        {
            int n = values.Count;

            if (n % 2 == 0)
            {
                return
                    (values[n / 2 - 1] +
                     values[n / 2]) / 2.0;
            }

            return values[n / 2];
        }
    }
}