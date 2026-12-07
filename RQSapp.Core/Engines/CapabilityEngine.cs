using RQSapp.Core.Models;
using RQSapp.Core.Engines;
using MathNet.Numerics.Distributions;

namespace RQSapp.Core
{
    public class CapabilityEngine
    {
        public CapabilityResult Analyze(
            IEnumerable<CapabilityMeasurement> measurements,
            double? usl,
            double? lsl,
            WithinStdDevMethod withinMethod = WithinStdDevMethod.Pooled,
            bool performNormalityCheck = true,
            NormalityTest normalityTest = NormalityTest.AndersonDarling,
            double alpha = 0.05)
        {
            var validData = measurements?.Where(m => !double.IsNaN(m.Value) 
                                                 && !double.IsInfinity(m.Value)).ToList() ?? new();

            if (validData.Count <= 2)
            {
                return new CapabilityResult { USL = usl, LSL = lsl };
            }

            // Group observations by subgroup key (treat null/empty as single group)
            var subgroups = validData.GroupBy(m => m.Subgroup ?? string.Empty).ToList();
            int numSubgroups = subgroups.Count;
            int totalSampleSize = validData.Count;

            double grandMean = validData.Average(m => m.Value);

            // 1. Calculate Overall Standard Deviation (Sample StDev s_overall)
            double sumSqOverall = validData.Sum(m => Math.Pow(m.Value - grandMean, 2));
            double stdDevOverall = Math.Sqrt(sumSqOverall / (totalSampleSize - 1));

            // 2. Calculate Within-Subgroup Standard Deviation & Resolve Effective Method
            double stdDevWithin = ComputeWithinStdDev(
                validData, 
                subgroups, 
                withinMethod, 
                out WithinStdDevMethod effectiveMethod);

            // 3. Normality Testing Engine Integration
            NormalityResults? normalityOverall = null;
            NormalityResults? normalityWithin = null;
            bool useNonParametricOverall = false;
            bool useNonParametricWithin = false;

            if (performNormalityCheck && normalityTest != NormalityTest.None && totalSampleSize >= 4)
            {
                var normalityEngine = new NormalityEngine();

                // Overall Normality (Raw Data)
                normalityOverall = normalityEngine.Analyze(normalityTest, validData.Select(m => m.Value), alpha);

                // Within-Subgroup Normality (Pooled Residuals e_ij = X_ij - Xbar_i)
                var residuals = new List<double>();
                foreach (var g in subgroups)
                {
                    double subgroupMean = g.Average(m => m.Value);
                    residuals.AddRange(g.Select(m => m.Value - subgroupMean));
                }
                normalityWithin = normalityEngine.Analyze(normalityTest, residuals, alpha);

                useNonParametricOverall = !normalityOverall.IsNormal;
                useNonParametricWithin = !normalityWithin.IsNormal;
            }

            bool isNonParametricFallback = useNonParametricOverall || useNonParametricWithin;

            // 4. Quantiles (R-7 / Statistical Suite Interpolation)
            var orderedOverall = validData.Select(m => m.Value).OrderBy(x => x).ToArray();
            double q1 = ComputePercentile(orderedOverall, 0.25);
            double median = ComputePercentile(orderedOverall, 0.50);
            double q3 = ComputePercentile(orderedOverall, 0.75);

            // 5. Compute Capability & Performance Indices
            double? cp = null, cpu = null, cpl = null, cpk = null;
            double? pp = null, ppu = null, ppl = null, ppk = null;
            double expectedPPMWithin = 0.0;
            double expectedPPMOverall = 0.0;

            int observedDefects = validData.Count(m =>
                (usl.HasValue && m.Value > usl.Value) ||
                (lsl.HasValue && m.Value < lsl.Value));

            // 5a. Within-Subgroup Capability (Cp, Cpk, Cpu, Cpl) -> Remains null if within-subgroup normality fails
            if (useNonParametricWithin)
            {
                expectedPPMWithin = ((double)observedDefects / totalSampleSize) * 1_000_000.0;
            }
            else
            {
                if (stdDevWithin > 0)
                {
                    if (usl.HasValue) cpu = (usl.Value - grandMean) / (3 * stdDevWithin);
                    if (lsl.HasValue) cpl = (grandMean - lsl.Value) / (3 * stdDevWithin);

                    if (usl.HasValue && lsl.HasValue)
                    {
                        cp = (usl.Value - lsl.Value) / (6 * stdDevWithin);
                        cpk = Math.Min(cpu!.Value, cpl!.Value);
                    }
                    else if (usl.HasValue) cpk = cpu;
                    else if (lsl.HasValue) cpk = cpl;
                }

                double pLowerWithin = lsl.HasValue ? Normal.CDF(grandMean, stdDevWithin, lsl.Value) : 0.0;
                double pUpperWithin = usl.HasValue ? 1.0 - Normal.CDF(grandMean, stdDevWithin, usl.Value) : 0.0;
                expectedPPMWithin = (pLowerWithin + pUpperWithin) * 1_000_000.0;
            }

            // 5b. Overall Performance (Pp, Ppk, Ppu, Ppl) -> Uses percentiles only if overall normality fails
            if (useNonParametricOverall)
            {
                double p0135_overall = ComputePercentile(orderedOverall, 0.00135);
                double p99865_overall = ComputePercentile(orderedOverall, 0.99865);

                if (usl.HasValue && (p99865_overall - median > 0))
                    ppu = (usl.Value - median) / (p99865_overall - median);
                if (lsl.HasValue && (median - p0135_overall > 0))
                    ppl = (median - lsl.Value) / (median - p0135_overall);

                if (usl.HasValue && lsl.HasValue && (p99865_overall - p0135_overall > 0))
                {
                    pp = (usl.Value - lsl.Value) / (p99865_overall - p0135_overall);
                    ppk = Math.Min(ppu ?? double.MaxValue, ppl ?? double.MaxValue);
                }
                else if (usl.HasValue) ppk = ppu;
                else if (lsl.HasValue) ppk = ppl;

                expectedPPMOverall = ((double)observedDefects / totalSampleSize) * 1_000_000.0;
            }
            else
            {
                if (stdDevOverall > 0)
                {
                    if (usl.HasValue) ppu = (usl.Value - grandMean) / (3 * stdDevOverall);
                    if (lsl.HasValue) ppl = (grandMean - lsl.Value) / (3 * stdDevOverall);

                    if (usl.HasValue && lsl.HasValue)
                    {
                        pp = (usl.Value - lsl.Value) / (6 * stdDevOverall);
                        ppk = Math.Min(ppu!.Value, ppl!.Value);
                    }
                    else if (usl.HasValue) ppk = ppu;
                    else if (lsl.HasValue) ppk = ppl;
                }

                double pLowerOverall = lsl.HasValue ? Normal.CDF(grandMean, stdDevOverall, lsl.Value) : 0.0;
                double pUpperOverall = usl.HasValue ? 1.0 - Normal.CDF(grandMean, stdDevOverall, usl.Value) : 0.0;
                expectedPPMOverall = (pLowerOverall + pUpperOverall) * 1_000_000.0;
            }

            return new CapabilityResult
            {
                WithinMethod = effectiveMethod,
                Mean = grandMean,
                StandardDeviationWithin = stdDevWithin,
                StandardDeviationOverall = stdDevOverall,

                Cp = cp,
                Cpk = cpk,
                Cpu = cpu,
                Cpl = cpl,

                Pp = pp,
                Ppk = ppk,
                Ppu = ppu,
                Ppl = ppl,

                LSL = lsl,
                USL = usl,
                Minimum = orderedOverall.First(),
                Maximum = orderedOverall.Last(),

                NumberOfSubgroups = numSubgroups,
                TotalSampleSize = totalSampleSize,
                ObservedDefects = observedDefects,

                ExpectedPPMWithin = expectedPPMWithin,
                ExpectedPPMOverall = expectedPPMOverall,

                Q1 = q1,
                Median = median,
                Q3 = q3,

                // Pure Diagnostic Outputs
                IsNormalOverall = normalityOverall?.IsNormal,
                IsNormalWithin = normalityWithin?.IsNormal,
                PValueOverall = normalityOverall?.PValue,
                PValueWithin = normalityWithin?.PValue,
                IsNonParametricFallback = isNonParametricFallback
            };
        }

        private double ComputeWithinStdDev(
            List<CapabilityMeasurement> validData,
            List<IGrouping<string, CapabilityMeasurement>> subgroups,
            WithinStdDevMethod requestedMethod,
            out WithinStdDevMethod effectiveMethod)
        {
            if (subgroups.Count <= 1)
            {
                effectiveMethod = WithinStdDevMethod.MovingRange;
                return ComputeMovingRangeStdDev(validData);
            }

            bool isUnbalanced = subgroups.Select(g => g.Count()).Distinct().Count() > 1;

            if (isUnbalanced)
            {
                effectiveMethod = WithinStdDevMethod.Pooled;
                return ComputePooledStdDev(subgroups);
            }

            switch (requestedMethod)
            {
                case WithinStdDevMethod.RBar:
                    return ComputeRBarStdDev(subgroups, out effectiveMethod);

                case WithinStdDevMethod.SBar:
                    return ComputeSBarStdDev(subgroups, out effectiveMethod);

                case WithinStdDevMethod.Pooled:
                default:
                    effectiveMethod = WithinStdDevMethod.Pooled;
                    return ComputePooledStdDev(subgroups);
            }
        }

        private double ComputeMovingRangeStdDev(List<CapabilityMeasurement> data)
        {
            if (data.Count < 2) return 0.0;

            double sumMR = 0.0;
            for (int i = 1; i < data.Count; i++)
            {
                sumMR += Math.Abs(data[i].Value - data[i - 1].Value);
            }

            double meanMR = sumMR / (data.Count - 1);
            const double d2_for_n2 = 1.12837916709551;

            return meanMR / d2_for_n2;
        }

        private double ComputeRBarStdDev(
            List<IGrouping<string, CapabilityMeasurement>> subgroups, 
            out WithinStdDevMethod effectiveMethod)
        {
            double sumRNormalized = 0.0;
            int count = 0;

            foreach (var g in subgroups)
            {
                var vals = g.Select(m => m.Value).ToList();
                int n_i = vals.Count;

                // Subgroup size out of bounds for R-bar -> Fall back to Pooled
                if (n_i < 2 || n_i > 5) 
                {
                    effectiveMethod = WithinStdDevMethod.Pooled;
                    return ComputePooledStdDev(subgroups);
                }

                double range = vals.Max() - vals.Min();
                double d2 = GetD2(n_i);
                sumRNormalized += (range / d2);
                count++;
            }

            effectiveMethod = WithinStdDevMethod.RBar;
            return count > 0 ? (sumRNormalized / count) : ComputePooledStdDev(subgroups);
        }

        private double ComputeSBarStdDev(
            List<IGrouping<string, CapabilityMeasurement>> subgroups, 
            out WithinStdDevMethod effectiveMethod)
        {
            double sumSNormalized = 0.0;
            int count = 0;

            foreach (var g in subgroups)
            {
                var vals = g.Select(m => m.Value).ToList();
                int n_i = vals.Count;

                // Subgroup size out of bounds for S-bar -> Fall back to Pooled
                if (n_i < 2 || n_i > 10)
                {
                    effectiveMethod = WithinStdDevMethod.Pooled;
                    return ComputePooledStdDev(subgroups);
                }

                double mean_i = vals.Average();
                double var_i = vals.Sum(v => Math.Pow(v - mean_i, 2)) / (n_i - 1);
                double s_i = Math.Sqrt(var_i);
                double c4 = GetC4(n_i);

                sumSNormalized += (s_i / c4);
                count++;
            }

            effectiveMethod = WithinStdDevMethod.SBar;
            return count > 0 ? (sumSNormalized / count) : ComputePooledStdDev(subgroups);
        }

        private double ComputePooledStdDev(List<IGrouping<string, CapabilityMeasurement>> subgroups)
        {
            double sumSS = 0.0;
            int dfTotal = 0;

            foreach (var g in subgroups)
            {
                var vals = g.Select(m => m.Value).ToList();
                int n_i = vals.Count;
                if (n_i <= 1) continue;

                double mean_i = vals.Average();
                double ss_i = vals.Sum(v => Math.Pow(v - mean_i, 2));

                sumSS += ss_i;
                dfTotal += (n_i - 1);
            }

            return dfTotal > 0 ? Math.Sqrt(sumSS / dfTotal) : 0.0;
        }

        private double ComputePercentile(double[] sortedData, double percentile)
        {
            if (sortedData.Length == 0) return 0.0;
            if (sortedData.Length == 1) return sortedData[0];

            double rank = percentile * (sortedData.Length - 1);
            int index = (int)Math.Floor(rank);
            double fraction = rank - index;

            if (index >= sortedData.Length - 1)
                return sortedData[^1];

            return sortedData[index] + fraction * (sortedData[index + 1] - sortedData[index]);
        }

        private double GetD2(int n) => n switch
        {
            2 => 1.1284,
            3 => 1.6926,
            4 => 2.0588,
            5 => 2.3259,
            _ => throw new ArgumentOutOfRangeException(nameof(n), "R-bar method (d2 constant) requires 2 <= n <= 5.")
        };

        private double GetC4(int n)
        {
            if (n < 2 || n > 10)
                throw new ArgumentOutOfRangeException(nameof(n), "S-bar method (c4 constant) requires 2 <= n <= 10.");

            return Math.Sqrt(2.0 / (n - 1)) *
                   (MathNet.Numerics.SpecialFunctions.Gamma((double)n / 2.0) /
                    MathNet.Numerics.SpecialFunctions.Gamma(((double)n - 1.0) / 2.0));
        }
    }
}