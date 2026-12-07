using MathNet.Numerics.Distributions;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using static RQSapp.Core.Models.GageRrResult;

namespace RQSapp.Core.Engines
{
    public static class SpcConstants
    {
        private static readonly Dictionary<int, (double D3, double D4)> RangeFactors = new()
        {
            { 2, (0.000, 3.267) },
            { 3, (0.000, 2.574) },
            { 4, (0.000, 2.282) },
            { 5, (0.000, 2.114) },
            { 6, (0.000, 2.004) },
            { 7, (0.076, 1.924) },
            { 8, (0.136, 1.864) },
            { 9, (0.184, 1.816) },
            { 10, (0.223, 1.777) }
        };

        public static (double D3, double D4) GetRangeFactors(int n)
        {
            if (n < 2) return (0.0, 0.0);
            return RangeFactors.TryGetValue(n, out var f) ? f : (0.223, 1.777); // Fallback for n > 10
        }
    }

    public class GageRrEngine
    {
        public GageRrResult Analyze(
            IEnumerable<GageMeasurement> measurements,
            GageRrType type,
            PoolingPolicy poolingPolicy = PoolingPolicy.AutoByAlpha,
            double alphaPooling = 0.05,
            double multiplier = 6.0,
            double targetThreshold = 10.0,
            double minimumThreshold = 30.0,
            double? usl = null,
            double? lsl = null)
        {
            return type switch
            {
                GageRrType.Crossed => AnalyzeCrossed(measurements, poolingPolicy, alphaPooling, multiplier, targetThreshold, minimumThreshold, usl, lsl),
                GageRrType.Nested => AnalyzeNested(measurements, multiplier, targetThreshold, minimumThreshold, usl, lsl),
                _ => throw new NotImplementedException($"Gage R&R study type '{type}' is not supported.")
            };
        }

        #region Crossed ANOVA Logic

        private GageRrResult AnalyzeCrossed(
            IEnumerable<GageMeasurement> data,
            PoolingPolicy poolingPolicy,
            double alphaPooling,
            double kMultiplier,
            double targetThreshold,
            double minimumThreshold,
            double? usl,
            double? lsl)
        {
            var raw = data.ToList();
            var operators = raw.Select(m => m.Operator).Distinct().ToList();
            var parts = raw.Select(m => m.Part).Distinct().ToList();

            int a = operators.Count;
            int b = parts.Count;
            int n = raw.Count / (a * b);
            int N = raw.Count;

            double grandMean = raw.Average(m => m.Value);
            double ssTotal = raw.Sum(m => Math.Pow(m.Value - grandMean, 2));

            // Means calculations
            var opMeans = raw.GroupBy(m => m.Operator)
                             .ToDictionary(g => g.Key, g => g.Average(m => m.Value));
            var partMeans = raw.GroupBy(m => m.Part)
                               .ToDictionary(g => g.Key, g => g.Average(m => m.Value));
            var cellMeans = raw.GroupBy(m => (m.Operator, m.Part))
                               .ToDictionary(g => g.Key, g => g.Average(m => m.Value));

            // Sum of Squares
            double ssOperator = b * n * opMeans.Values.Sum(mean => Math.Pow(mean - grandMean, 2));
            double ssPart = a * n * partMeans.Values.Sum(mean => Math.Pow(mean - grandMean, 2));

            double ssInteraction = 0.0;
            foreach (var op in operators)
            {
                foreach (var part in parts)
                {
                    double meanIJ = cellMeans[(op, part)];
                    double meanI = opMeans[op];
                    double meanJ = partMeans[part];
                    ssInteraction += Math.Pow(meanIJ - meanI - meanJ + grandMean, 2);
                }
            }
            ssInteraction *= n;

            double ssEquipment = 0.0;
            foreach (var m in raw)
            {
                double cellMean = cellMeans[(m.Operator, m.Part)];
                ssEquipment += Math.Pow(m.Value - cellMean, 2);
            }

            // Degrees of Freedom
            int dfOperator = a - 1;
            int dfPart = b - 1;
            int dfInteraction = (a - 1) * (b - 1);
            int dfEquipment = a * b * (n - 1);
            int dfTotal = N - 1;

            // Mean Squares
            double msOperator = ssOperator / dfOperator;
            double msPart = ssPart / dfPart;
            double msInteraction = ssInteraction / dfInteraction;
            double msEquipment = ssEquipment / dfEquipment;

            // F-test for Interaction term
            double fInteraction = msInteraction / msEquipment;
            double pInteraction = 1.0 - FisherSnedecor.CDF(dfInteraction, dfEquipment, fInteraction);

            // Updated Interaction Policy Switch
            bool poolInteraction = poolingPolicy switch
            {
                PoolingPolicy.NeverShow => true,
                PoolingPolicy.AlwaysShow => false,
                PoolingPolicy.AutoByAlpha => pInteraction >= alphaPooling,
                _ => throw new ArgumentOutOfRangeException(nameof(poolingPolicy))
            };

            var anovaTable = new List<AnovaRow>();
            double vcEquipment, vcInteraction = 0.0, vcOperator, vcPart;

            if (poolInteraction)
            {
                // Pooled Interaction Model
                int dfPooledEq = dfInteraction + dfEquipment;
                double ssPooledEq = ssInteraction + ssEquipment;
                double msPooledEq = ssPooledEq / dfPooledEq;

                double fOp = msOperator / msPooledEq;
                double pOp = 1.0 - FisherSnedecor.CDF(dfOperator, dfPooledEq, fOp);

                double fPart = msPart / msPooledEq;
                double pPart = 1.0 - FisherSnedecor.CDF(dfPart, dfPooledEq, fPart);

                anovaTable.Add(new AnovaRow { Source = "Operator", DegreesOfFreedom = dfOperator, SumOfSquares = ssOperator, MeanSquare = msOperator, FValue = fOp, PValue = pOp });
                anovaTable.Add(new AnovaRow { Source = "Part", DegreesOfFreedom = dfPart, SumOfSquares = ssPart, MeanSquare = msPart, FValue = fPart, PValue = pPart });
                anovaTable.Add(new AnovaRow { Source = "Repeatability (Equipment)", DegreesOfFreedom = dfPooledEq, SumOfSquares = ssPooledEq, MeanSquare = msPooledEq, FValue = null, PValue = null });
                anovaTable.Add(new AnovaRow { Source = "Total", DegreesOfFreedom = dfTotal, SumOfSquares = ssTotal, MeanSquare = ssTotal / dfTotal });

                vcEquipment = msPooledEq;
                vcOperator = Math.Max(0, (msOperator - msPooledEq) / (b * n));
                vcPart = Math.Max(0, (msPart - msPooledEq) / (a * n));
            }
            else
            {
                // Unpooled Model (Interaction Retained)
                double fOp = msOperator / msInteraction;
                double pOp = 1.0 - FisherSnedecor.CDF(dfOperator, dfInteraction, fOp);

                double fPart = msPart / msInteraction;
                double pPart = 1.0 - FisherSnedecor.CDF(dfPart, dfInteraction, fPart);

                anovaTable.Add(new AnovaRow { Source = "Operator", DegreesOfFreedom = dfOperator, SumOfSquares = ssOperator, MeanSquare = msOperator, FValue = fOp, PValue = pOp });
                anovaTable.Add(new AnovaRow { Source = "Part", DegreesOfFreedom = dfPart, SumOfSquares = ssPart, MeanSquare = msPart, FValue = fPart, PValue = pPart });
                anovaTable.Add(new AnovaRow { Source = "Operator * Part", DegreesOfFreedom = dfInteraction, SumOfSquares = ssInteraction, MeanSquare = msInteraction, FValue = fInteraction, PValue = pInteraction });
                anovaTable.Add(new AnovaRow { Source = "Repeatability (Equipment)", DegreesOfFreedom = dfEquipment, SumOfSquares = ssEquipment, MeanSquare = msEquipment, FValue = null, PValue = null });
                anovaTable.Add(new AnovaRow { Source = "Total", DegreesOfFreedom = dfTotal, SumOfSquares = ssTotal, MeanSquare = ssTotal / dfTotal });

                vcEquipment = msEquipment;
                vcInteraction = Math.Max(0, (msInteraction - msEquipment) / n);
                vcOperator = Math.Max(0, (msOperator - msInteraction) / (b * n));
                vcPart = Math.Max(0, (msPart - msInteraction) / (a * n));
            }

            double vcReproducibility = vcOperator + vcInteraction;
            double vcGageRr = vcEquipment + vcReproducibility;
            double vcTotal = vcGageRr + vcPart;

            return BuildResult(raw, n, GageRrType.Crossed, poolInteraction, alphaPooling, kMultiplier, targetThreshold, minimumThreshold, usl, lsl, anovaTable, vcEquipment, vcOperator, vcInteraction, vcReproducibility, vcGageRr, vcPart, vcTotal);
        }

        #endregion

        #region Nested ANOVA Logic

        private GageRrResult AnalyzeNested(
            IEnumerable<GageMeasurement> data,
            double kMultiplier,
            double targetThreshold,
            double minimumThreshold,
            double? usl,
            double? lsl)
        {
            var raw = data.ToList();
            var operators = raw.Select(m => m.Operator).Distinct().ToList();

            int a = operators.Count;
            var partsPerOp = raw.GroupBy(m => m.Operator)
                                .ToDictionary(g => g.Key, g => g.Select(m => m.Part).Distinct().Count());
            int b = partsPerOp.Values.First();
            int n = raw.Count / (a * b);
            int N = raw.Count;

            double grandMean = raw.Average(m => m.Value);
            double ssTotal = raw.Sum(m => Math.Pow(m.Value - grandMean, 2));

            var opMeans = raw.GroupBy(m => m.Operator)
                             .ToDictionary(g => g.Key, g => g.Average(m => m.Value));

            var cellMeans = raw.GroupBy(m => (m.Operator, m.Part))
                               .ToDictionary(g => g.Key, g => g.Average(m => m.Value));

            // Sum of Squares
            double ssOperator = b * n * opMeans.Values.Sum(mean => Math.Pow(mean - grandMean, 2));

            double ssPartNested = 0.0;
            foreach (var op in operators)
            {
                double meanI = opMeans[op];
                var partsForOp = raw.Where(m => m.Operator == op).Select(m => m.Part).Distinct();
                foreach (var part in partsForOp)
                {
                    double meanIJ = cellMeans[(op, part)];
                    ssPartNested += Math.Pow(meanIJ - meanI, 2);
                }
            }
            ssPartNested *= n;

            double ssRepeatability = 0.0;
            foreach (var m in raw)
            {
                double cellMean = cellMeans[(m.Operator, m.Part)];
                ssRepeatability += Math.Pow(m.Value - cellMean, 2);
            }

            // Degrees of Freedom
            int dfOperator = a - 1;
            int dfPartNested = a * (b - 1);
            int dfRepeatability = a * b * (n - 1);
            int dfTotal = N - 1;

            // Mean Squares
            double msOperator = ssOperator / dfOperator;
            double msPartNested = ssPartNested / dfPartNested;
            double msRepeatability = ssRepeatability / dfRepeatability;

            // F-tests
            double fOp = msOperator / msPartNested;
            double pOp = 1.0 - FisherSnedecor.CDF(dfOperator, dfPartNested, fOp);

            double fPart = msPartNested / msRepeatability;
            double pPart = 1.0 - FisherSnedecor.CDF(dfPartNested, dfRepeatability, fPart);

            var anovaTable = new List<AnovaRow>
            {
                new AnovaRow { Source = "Operator", DegreesOfFreedom = dfOperator, SumOfSquares = ssOperator, MeanSquare = msOperator, FValue = fOp, PValue = pOp },
                new AnovaRow { Source = "Part (Operator)", DegreesOfFreedom = dfPartNested, SumOfSquares = ssPartNested, MeanSquare = msPartNested, FValue = fPart, PValue = pPart },
                new AnovaRow { Source = "Repeatability", DegreesOfFreedom = dfRepeatability, SumOfSquares = ssRepeatability, MeanSquare = msRepeatability, FValue = null, PValue = null },
                new AnovaRow { Source = "Total", DegreesOfFreedom = dfTotal, SumOfSquares = ssTotal, MeanSquare = ssTotal / dfTotal }
            };

            // Variance Components
            double vcRepeatability = msRepeatability;
            double vcPart = Math.Max(0, (msPartNested - msRepeatability) / n);
            double vcOperator = Math.Max(0, (msOperator - msPartNested) / (b * n));
            double vcReproducibility = vcOperator;
            double vcGageRr = vcRepeatability + vcReproducibility;
            double vcTotal = vcGageRr + vcPart;

            return BuildResult(raw, n, GageRrType.Nested, false, 0, kMultiplier, targetThreshold, minimumThreshold, usl, lsl, anovaTable, vcRepeatability, vcOperator, 0.0, vcReproducibility, vcGageRr, vcPart, vcTotal);
        }

        #endregion

        #region Variance Components & Metric Summaries

        private GageRrResult BuildResult(
            List<GageMeasurement> data,
            int n,
            GageRrType type,
            bool isPooled,
            double alpha,
            double kMultiplier,
            double targetThreshold,
            double minimumThreshold,
            double? usl,
            double? lsl,
            List<AnovaRow> anovaTable,
            double vcRepeatability,
            double vcOperator,
            double vcInteraction,
            double vcReproducibility,
            double vcGageRr,
            double vcPart,
            double vcTotal)
        {
            double? tolerance = (usl.HasValue && lsl.HasValue) ? (usl.Value - lsl.Value) : null;

            double sdRepeatability = Math.Sqrt(vcRepeatability);
            double sdOperator = Math.Sqrt(vcOperator);
            double sdInteraction = Math.Sqrt(vcInteraction);
            double sdReproducibility = Math.Sqrt(vcReproducibility);
            double sdGageRr = Math.Sqrt(vcGageRr);
            double sdPart = Math.Sqrt(vcPart);
            double sdTotal = Math.Sqrt(vcTotal);

            var vcRows = new List<VarianceComponentRow>();

            void AddRow(string source, double vc)
            {
                double sd = Math.Sqrt(vc);
                double sv = kMultiplier * sd;
                vcRows.Add(new VarianceComponentRow
                {
                    Source = source,
                    VarComp = vc,
                    PercentContribution = vcTotal > 0 ? (vc / vcTotal) * 100.0 : 0,
                    StdDev = sd,
                    StudyVar = sv,
                    PercentStudyVar = sdTotal > 0 ? (sd / sdTotal) * 100.0 : 0,
                    PercentTolerance = tolerance.HasValue && tolerance.Value > 0 ? (sv / tolerance.Value) * 100.0 : null
                });
            }

            AddRow("Total Gage R&R", vcGageRr);
            AddRow("  Repeatability", vcRepeatability);
            AddRow("  Reproducibility", vcReproducibility);
            if (type == GageRrType.Crossed && !isPooled)
            {
                AddRow("    Operator", vcOperator);
                AddRow("    Operator*Part", vcInteraction);
            }
            else if (type == GageRrType.Crossed)
            {
                AddRow("    Operator", vcOperator);
            }
            AddRow("Part-To-Part", vcPart);
            AddRow("Total Variation", vcTotal);

            double percentGageRrStudyVar = sdTotal > 0 ? (sdGageRr / sdTotal) * 100.0 : 0.0;

            // 1. Total Variation NDC
            int ndcTotalVar = sdGageRr > 0
                ? (int)Math.Floor(1.4142135623730951 * (sdPart / sdGageRr))
                : 0;

            // 2. Tolerance NDC (Calculated if USL & LSL are provided)
            int? ndcTolerance = null;
            if (tolerance.HasValue && tolerance.Value > 0 && sdGageRr > 0)
            {
                double toleranceSd = tolerance.Value / kMultiplier; // Process Tolerance SD
                ndcTolerance = (int)Math.Floor(1.4142135623730951 * (toleranceSd / sdGageRr));
            }

            // 3. Compute Plot-Ready Metrics
            var (points, limits, boxPlots, interactions) = ComputePlotMetrics(data, vcRepeatability, type, n);

            // --- Satterthwaite Standard Error & 95% CI Calculation for %GRR ---
            double? sePercentGrr = null;
            double? lowerCi = null;
            double? upperCi = null;

            var eqRow = anovaTable.FirstOrDefault(r => r.Source.Contains("Repeatability") || r.Source.Contains("Equipment"));
            var totalRow = anovaTable.FirstOrDefault(r => r.Source == "Total");

            if (eqRow != null && totalRow != null && vcTotal > 0)
            {
                // Satterthwaite effective degrees of freedom for total Gage R&R variance component
                double msEq = eqRow.MeanSquare;
                double dfEq = eqRow.DegreesOfFreedom;
                
                // Variance component standard error approximation
                double varCompSe = vcGageRr * Math.Sqrt(2.0 / Math.Max(1.0, dfEq));
                
                // Delta method approximation for standard error of %GRR (% Study Var)
                sePercentGrr = (sdTotal > 0) ? (varCompSe / (2.0 * sdGageRr * sdTotal)) * 100.0 : 0.0;
                
                // 95% Two-sided Confidence Interval (Z = 1.96)
                double marginOfError = 1.96 * sePercentGrr.Value;
                lowerCi = Math.Max(0.0, percentGageRrStudyVar - marginOfError);
                upperCi = Math.Min(100.0, percentGageRrStudyVar + marginOfError);
            }

            return new GageRrResult
            {
                StudyType = type,
                IsInteractionPooled = isPooled,
                AlphaPoolingThreshold = alpha,
                AnovaTable = anovaTable,
                VarianceComponents = vcRows,
                NumberOfDistinctCategories = ndcTotalVar,
                NdcTolerance = ndcTolerance,
                TotalGageRrStdDev = sdGageRr,
                PartToPartStdDev = sdPart,
                TotalStdDev = sdTotal,
                PercentGageRrStudyVar = percentGageRrStudyVar,
                TargetThreshold = targetThreshold,
                MinimumThreshold = minimumThreshold,
                PercentGageRrStandardError = sePercentGrr,
                PercentGageRrLowerCi = lowerCi,
                PercentGageRrUpperCi = upperCi,
                SubgroupPoints = points,
                ControlLimits = limits,
                BoxPlotData = boxPlots,
                InteractionMeans = interactions
            };
        }

        #endregion

        #region Plot Metrics Computation

        private (List<SubgroupPoint> Points, GageControlChartLimits Limits, List<CellBoxPlotStats> BoxPlots, List<OperatorPartMean> Interactions)
            ComputePlotMetrics(List<GageMeasurement> rawData, double vcRepeatability, GageRrType studyType, int n)
        {
            var subgroupGroups = rawData.GroupBy(m => (m.Operator, m.Part)).ToList();

            var points = new List<SubgroupPoint>();
            var boxPlots = new List<CellBoxPlotStats>();
            var interactions = new List<OperatorPartMean>();

            foreach (var sg in subgroupGroups)
            {
                var vals = sg.Select(m => m.Value).OrderBy(v => v).ToList();
                double avg = vals.Average();
                double range = vals.Max() - vals.Min();

                // Subgroup average & range
                points.Add(new SubgroupPoint
                {
                    Operator = sg.Key.Operator,
                    Part = sg.Key.Part,
                    Average = avg,
                    Range = range
                });

                // Interaction Means
                if (studyType == GageRrType.Crossed)
                {
                    interactions.Add(new OperatorPartMean
                    {
                        Operator = sg.Key.Operator,
                        Part = sg.Key.Part,
                        Mean = avg
                    });
                }

                // Boxplot Stats
                double q1 = CalculatePercentile(vals, 0.25);
                double median = CalculatePercentile(vals, 0.50);
                double q3 = CalculatePercentile(vals, 0.75);
                double iqr = q3 - q1;
                double lowerFence = q1 - 1.5 * iqr;
                double upperFence = q3 + 1.5 * iqr;

                var nonOutliers = vals.Where(v => v >= lowerFence && v <= upperFence).ToList();
                var outliers = vals.Where(v => v < lowerFence || v > upperFence).ToList();

                boxPlots.Add(new CellBoxPlotStats
                {
                    Operator = sg.Key.Operator,
                    Part = sg.Key.Part,
                    Min = vals.Min(),
                    Q1 = q1,
                    Median = median,
                    Q3 = q3,
                    Max = vals.Max(),
                    WhiskerMin = nonOutliers.Count > 0 ? nonOutliers.Min() : q1,
                    WhiskerMax = nonOutliers.Count > 0 ? nonOutliers.Max() : q3,
                    Outliers = outliers,
                    RawValues = vals
                });
            }

            double grandMean = rawData.Count > 0 ? rawData.Average(m => m.Value) : 0.0;
            double avgRange = points.Count > 0 ? points.Average(p => p.Range) : 0.0;

            // Range limits using SPC Constants
            var (d3, d4) = SpcConstants.GetRangeFactors(n);
            double rangeUcl = d4 * avgRange;
            double rangeLcl = d3 * avgRange;

            // Approach 1: Leverage ANOVA Engine for X-Bar Limits
            // Repeatability SD = sqrt(vcRepeatability)
            double sdRepeatability = Math.Sqrt(vcRepeatability);
            double xBarHalfWidth = n > 0 ? 3.0 * (sdRepeatability / Math.Sqrt(n)) : 0.0;

            double xBarUcl = grandMean + xBarHalfWidth;
            double xBarLcl = grandMean - xBarHalfWidth;

            // Out of Control Subgroup Detection
            int outOfControlXBarCount = 0;
            foreach (var p in points)
            {
                p.IsRangeOutOfControl = p.Range > rangeUcl || p.Range < rangeLcl;
                p.IsAverageOutOfControl = p.Average > xBarUcl || p.Average < xBarLcl;
                if (p.IsAverageOutOfControl) outOfControlXBarCount++;
            }

            var limits = new GageControlChartLimits
            {
                GrandMean = grandMean,
                AverageRange = avgRange,
                RangeUcl = rangeUcl,
                RangeLcl = rangeLcl,
                XBarUcl = xBarUcl,
                XBarLcl = xBarLcl,
                PercentXBarOutOfControl = points.Count > 0 ? ((double)outOfControlXBarCount / points.Count) * 100.0 : 0.0
            };

            return (points, limits, boxPlots, interactions);
        }

        private double CalculatePercentile(List<double> sortedData, double percentile)
        {
            if (sortedData.Count == 0) return 0;
            if (sortedData.Count == 1) return sortedData[0];

            double idx = percentile * (sortedData.Count - 1);
            int lower = (int)Math.Floor(idx);
            int upper = (int)Math.Ceiling(idx);

            if (lower == upper) return sortedData[lower];
            return sortedData[lower] + (idx - lower) * (sortedData[upper] - sortedData[lower]);
        }

        #endregion
    }
}