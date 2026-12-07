using MathNet.Numerics.Distributions;
using RQSapp.Core.Models;

namespace RQSapp.Core.Engines
{
    public class NormalityEngine
    {
        public NormalityResults Analyze(
            NormalityTest testSelected,
            IEnumerable<double>data,
            double alpha)
        {
            return testSelected switch
            {
                NormalityTest.AndersonDarling => AnalyzeAnderson(data, alpha),
                _ => throw new NotImplementedException($"Normality method '{testSelected}' is not supported.")

            };
        }

        private NormalityResults AnalyzeAnderson(IEnumerable<double> data, double alpha)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            double[] values = data.OrderBy(x => x).ToArray();
            int n = values.Length;

            if (n < 4)
                throw new ArgumentException("Anderson-Darling test requires at least 4 data points.", nameof(data));

            double meanVal = values.Average();
            double sumSqDiff = values.Sum(x => Math.Pow(x - meanVal, 2));
            double stdDev = Math.Sqrt(sumSqDiff / (n - 1));

            if (stdDev == 0)
                throw new ArgumentException("Standard deviation is zero; data contains identical values.", nameof(data));

            // Compute raw Anderson-Darling statistic A² (matches R's logp1 / logp2 symmetry)
            double sum = 0.0;
            for (int i = 1; i <= n; i++)
            {
                double zLower = (values[i - 1] - meanVal) / stdDev;
                double zUpper = -(values[n - i] - meanVal) / stdDev;

                double logP1 = Math.Log(Math.Max(Normal.CDF(0.0, 1.0, zLower), double.Epsilon));
                double logP2 = Math.Log(Math.Max(Normal.CDF(0.0, 1.0, zUpper), double.Epsilon));

                sum += (2 * i - 1) * (logP1 + logP2);
            }

            double aSquared = -n - (sum / n);

            // Stephens (1986) small-sample correction factor for estimated parameters
            double aSquaredMod = aSquared * (1.0 + (0.75 / n) + (2.25 / (n * n)));

            // Compute p-value using Stephens empirical approximations
            double pValue = CalculateAndersonPValue(aSquaredMod);

            return new NormalityResults
            {
                NormalityTest = NormalityTest.AndersonDarling,
                SampleSize = n,
                mean = meanVal,
                StandardDeviation = stdDev,
                Alpha = alpha,
                Statistic = aSquared,
                AdjustedStatistic = aSquaredMod,
                PValue = pValue,
                IsNormal = pValue > alpha
            };
        }

        // P-value estimation using Stephens (1986) piecewise empirical formulas for unknown mean & variance.
        private static double CalculateAndersonPValue(double a2Mod)
        {
            if (a2Mod < 0.2)
            {
                return 1.0 - Math.Exp(-13.436 + 101.14 * a2Mod - 223.73 * a2Mod * a2Mod);
            }
            if (a2Mod < 0.34)
            {
                return 1.0 - Math.Exp(-8.318 + 42.796 * a2Mod - 59.938 * a2Mod * a2Mod);
            }
            if (a2Mod < 0.6)
            {
                return Math.Exp(0.9177 - 4.279 * a2Mod - 1.38 * a2Mod * a2Mod);
            }
            if (a2Mod < 10.0)
            {
                return Math.Exp(1.2937 - 5.709 * a2Mod + 0.0186 * a2Mod * a2Mod);
            }

            return 3.7e-24;
        }
    }
}
