using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;

namespace RQSapp.Core.Engines
{
    public class TrendEngine
    {
        private const double MinimumStDevFloor = 1e-9;

        public TrendResult AnalyzeRQS(
            IEnumerable<RQSRecord> records,
            DateTime predictionDate,
            TrendStudy study,
            double halfLife,
            double k)
        {
            return AnalyzeInternal(
                records.Select(r => (r.Date, r.RQS, PrecisionWeight: 1.0)),
                predictionDate,
                halfLife,
                k,
                clamp01: true);
        }

        public ProcessTrendResult AnalyzeProcessPerformance(
            IEnumerable<ProcessRecord> records,
            DateTime predictionDate,
            double? usl,
            double? lsl,
            double? target,
            double halfLife,
            double k)
        {
            var ordered = records.OrderBy(r => r.Date).ToList();
            var result = new ProcessTrendResult
            {
                USL = usl,
                LSL = lsl,
                Target = target
            };

            if (ordered.Count < 2)
            {
                return result;
            }

            // 1. Compute Process Behavior Chart Lines (Point-by-Point)
            foreach (var r in ordered)
            {
                result.ProcessMeanSeries.Add(new TrendPoint { Date = r.Date, Value = r.Mean });
                result.UpperProcessBehaviorSeries.Add(new TrendPoint { Date = r.Date, Value = r.Mean + 3.0 * r.StDev });
                result.LowerProcessBehaviorSeries.Add(new TrendPoint { Date = r.Date, Value = r.Mean - 3.0 * r.StDev });
            }

            // 2. Regress Process Mean (X̄) with Sample Size Precision Weighting (N_i)
            result.MeanTrend = AnalyzeInternal(
                ordered.Select(r => (r.Date, r.Mean, PrecisionWeight: (double)r.SampleSize)),
                predictionDate,
                halfLife,
                k);

            // 3. Regress Log Standard Deviation ln(s) with Degrees-of-Freedom Weighting (N_i - 1)
            result.StDevTrend = AnalyzeLogStDevInternal(
                ordered.Select(r => (r.Date, r.StDev, PrecisionWeight: (double)Math.Max(1, r.SampleSize - 1))),
                predictionDate,
                halfLife,
                k);

            DateTime baseDate = result.MeanTrend.BaseDate;

            // 4. Compute Historical Pp / Ppk Raw and Fitted Lines
            foreach (var record in ordered)
            {
                double? rawPp = CalculatePp(record.StDev, usl, lsl);
                double? rawPpk = CalculatePpk(record.Mean, record.StDev, usl, lsl);

                if (rawPp.HasValue)
                {
                    result.RawPpSeries.Add(new TrendPoint { Date = record.Date, Value = rawPp.Value });
                }

                if (rawPpk.HasValue)
                {
                    result.RawPpkSeries.Add(new TrendPoint { Date = record.Date, Value = rawPpk.Value });
                }

                double deltaDays = (record.Date - baseDate).TotalDays;
                double fitMean = result.MeanTrend.Alpha + result.MeanTrend.Beta * deltaDays;
                double fitLnStDev = result.StDevTrend.Alpha + result.StDevTrend.Beta * deltaDays;
                double fitStDev = Math.Exp(fitLnStDev);

                double? fitPp = CalculatePp(fitStDev, usl, lsl);
                double? fitPpk = CalculatePpk(fitMean, fitStDev, usl, lsl);

                if (fitPp.HasValue)
                {
                    result.FittedPpLine.Add(new TrendPoint { Date = record.Date, Value = fitPp.Value });
                }

                if (fitPpk.HasValue)
                {
                    result.FittedPpkLine.Add(new TrendPoint { Date = record.Date, Value = fitPpk.Value });
                }
            }

            // 5. Recompute Pp and Ppk at Prediction Date
            result.PredictedMean = result.MeanTrend.PredictedValue;

            double deltaT = (predictionDate - baseDate).TotalDays;
            double predLnStDev = result.StDevTrend.Alpha + result.StDevTrend.Beta * deltaT;
            result.PredictedStDev = Math.Exp(predLnStDev);

            result.PredictedPp = CalculatePp(result.PredictedStDev, usl, lsl);
            result.PredictedPpk = CalculatePpk(result.PredictedMean, result.PredictedStDev, usl, lsl);

            // Variance propagation for predicted StDev via Delta Method: Var(s_pred) ≈ (s_pred)^2 * Var(ln_s_pred)
            double varLnStDevPred = result.StDevTrend.VarAlpha +
                                    deltaT * deltaT * result.StDevTrend.VarBeta +
                                    2.0 * deltaT * result.StDevTrend.CovAlphaBeta;
            double varStDevPred = result.PredictedStDev * result.PredictedStDev * varLnStDevPred;

            double varMeanPred = result.MeanTrend.VarAlpha +
                                 deltaT * deltaT * result.MeanTrend.VarBeta +
                                 2.0 * deltaT * result.MeanTrend.CovAlphaBeta;

            // Uncertainty Propagation via Delta Method for Predicted Ppk Variance
            result.PredictedPpkVariance = CalculatePpkVariance(
                result.PredictedMean,
                result.PredictedStDev,
                varMeanPred,
                varStDevPred,
                usl,
                lsl);

            double sqrtPpkVar = Math.Sqrt(result.PredictedPpkVariance);

            if (result.PredictedPpk.HasValue)
            {
                result.PredictedPpkLower = result.PredictedPpk.Value - k * sqrtPpkVar;
                result.PredictedPpkUpper = result.PredictedPpk.Value + k * sqrtPpkVar;
            }

            // 6. Generate Ppk Prediction Bands across Horizon
            int totalDays = (predictionDate - baseDate).Days;
            for (int day = 0; day <= totalDays; day++)
            {
                DateTime futureDate = baseDate.AddDays(day);
                double delta = day;

                double pMean = result.MeanTrend.Alpha + result.MeanTrend.Beta * delta;
                double pLnStDev = result.StDevTrend.Alpha + result.StDevTrend.Beta * delta;
                double pStDev = Math.Exp(pLnStDev);

                double vMean = result.MeanTrend.VarAlpha +
                               delta * delta * result.MeanTrend.VarBeta +
                               2.0 * delta * result.MeanTrend.CovAlphaBeta;

                double vLnStDev = result.StDevTrend.VarAlpha +
                                  delta * delta * result.StDevTrend.VarBeta +
                                  2.0 * delta * result.StDevTrend.CovAlphaBeta;
                double vStDev = pStDev * pStDev * vLnStDev;

                double? dayPpk = CalculatePpk(pMean, pStDev, usl, lsl);

                if (dayPpk.HasValue)
                {
                    double dayPpkVar = CalculatePpkVariance(pMean, pStDev, vMean, vStDev, usl, lsl);
                    double dayPpkMargin = k * Math.Sqrt(dayPpkVar);

                    result.UpperPpkPredictionBand.Add(new TrendPoint
                    {
                        Date = futureDate,
                        Value = dayPpk.Value + dayPpkMargin
                    });

                    result.LowerPpkPredictionBand.Add(new TrendPoint
                    {
                        Date = futureDate,
                        Value = dayPpk.Value - dayPpkMargin
                    });
                }
            }

            return result;
        }

        private TrendResult AnalyzeLogStDevInternal(
            IEnumerable<(DateTime Date, double StDev, double PrecisionWeight)> records,
            DateTime predictionDate,
            double halfLife,
            double k)
        {
            var logRecords = records.Select(r => (
                r.Date,
                Value: Math.Log(Math.Max(MinimumStDevFloor, r.StDev)),
                r.PrecisionWeight
            ));

            TrendResult logResult = AnalyzeInternal(logRecords, predictionDate, halfLife, k, clamp01: false);

            TrendResult naturalResult = new()
            {
                Alpha = logResult.Alpha,
                Beta = logResult.Beta,
                RSquared = logResult.RSquared,
                ResidualVariance = logResult.ResidualVariance,
                Sigma2 = logResult.Sigma2,
                VarAlpha = logResult.VarAlpha,
                VarBeta = logResult.VarBeta,
                CovAlphaBeta = logResult.CovAlphaBeta,
                EffectiveSampleSize = logResult.EffectiveSampleSize,
                BaseDate = logResult.BaseDate,
                PredictionDate = logResult.PredictionDate,
                SlopeSensitivity = logResult.SlopeSensitivity
            };

            var orderedList = records.OrderBy(r => r.Date).ToList();
            naturalResult.RawSeries = orderedList.Select(r => new TrendPoint { Date = r.Date, Value = r.StDev }).ToList();

            naturalResult.FittedLine = orderedList.Select(r =>
            {
                double x = (r.Date - logResult.BaseDate).TotalDays;
                return new TrendPoint { Date = r.Date, Value = Math.Exp(logResult.Alpha + logResult.Beta * x) };
            }).ToList();

            double deltaT = (predictionDate - logResult.BaseDate).TotalDays;
            double predLogVal = logResult.Alpha + logResult.Beta * deltaT;
            double predNaturalVal = Math.Exp(predLogVal);

            naturalResult.PredictedValue = predNaturalVal;
            naturalResult.PredictionPoint = new TrendPoint { Date = predictionDate, Value = predNaturalVal };

            naturalResult.PredictedVariance = predNaturalVal * predNaturalVal * logResult.PredictedVariance;

            double sqrtVarLog = Math.Sqrt(logResult.PredictedVariance);
            naturalResult.PredictionLower = Math.Exp(predLogVal - k * sqrtVarLog);
            naturalResult.PredictionUpper = Math.Exp(predLogVal + k * sqrtVarLog);

            int totalDays = (predictionDate - logResult.BaseDate).Days;
            for (int day = 0; day <= totalDays; day++)
            {
                DateTime futureDate = logResult.BaseDate.AddDays(day);
                double delta = day;

                double pLog = logResult.Alpha + logResult.Beta * delta;
                double varPredLog = logResult.VarAlpha + delta * delta * logResult.VarBeta + 2.0 * delta * logResult.CovAlphaBeta;
                double totalVarLog = varPredLog + logResult.Sigma2;
                double intervalLog = k * Math.Sqrt(totalVarLog);

                naturalResult.LowerPredictionBand.Add(new TrendPoint { Date = futureDate, Value = Math.Exp(pLog - intervalLog) });
                naturalResult.UpperPredictionBand.Add(new TrendPoint { Date = futureDate, Value = Math.Exp(pLog + intervalLog) });
            }

            return naturalResult;
        }

        public TrendResult AnalyzeInternal(
            IEnumerable<(DateTime Date, double Value, double PrecisionWeight)> records,
            DateTime predictionDate,
            double halfLife,
            double k,
            bool clamp01 = false)
        {
            var ordered = records.OrderBy(r => r.Date).ToList();

            if (ordered.Count < 2)
            {
                return new TrendResult();
            }

            DateTime baseDate = ordered.Max(r => r.Date);

            double sumW = 0.0, sumWX = 0.0, sumWY = 0.0, sumWX2 = 0.0, sumWXY = 0.0, sumW2 = 0.0;

            foreach (var record in ordered)
            {
                double x = (record.Date - baseDate).TotalDays;
                double y = record.Value;
                double timeDecay = Math.Pow(2.0, x / halfLife); // x <= 0
                double w = record.PrecisionWeight * timeDecay;

                sumW += w;
                sumWX += w * x;
                sumWY += w * y;
                sumWX2 += w * x * x;
                sumWXY += w * x * y;
                sumW2 += w * w;
            }

            double denominator = sumW * sumWX2 - sumWX * sumWX;
            double alpha, beta;

            if (Math.Abs(denominator) < 1e-12)
            {
                alpha = sumWY / sumW;
                beta = 0.0;
            }
            else
            {
                beta = (sumW * sumWXY - sumWX * sumWY) / denominator;
                alpha = (sumWY - beta * sumWX) / sumW;
            }

            TrendResult result = new()
            {
                BaseDate = baseDate,
                EffectiveSampleSize = (int)(sumW * sumW / sumW2)
            };

            double weightedMeanY = sumWY / sumW;
            double ssRes = 0.0;
            double ssTot = 0.0;

            foreach (var record in ordered)
            {
                double x = (record.Date - baseDate).TotalDays;
                double y = record.Value;
                double timeDecay = Math.Pow(2.0, x / halfLife);
                double w = record.PrecisionWeight * timeDecay;

                double yHat = alpha + beta * x;
                double residual = y - yHat;

                ssRes += w * residual * residual;
                double diffY = y - weightedMeanY;
                ssTot += w * diffY * diffY;
            }

            double dofDenominator = sumW - 2.0 * (sumW2 / sumW);
            if (dofDenominator <= 1e-6)
            {
                dofDenominator = Math.Max(1.0, sumW - 2.0);
            }

            result.RSquared = ssTot > 1e-12 ? Math.Max(0.0, 1.0 - (ssRes / ssTot)) : 1.0;
            result.ResidualVariance = ssRes / dofDenominator;
            result.Sigma2 = result.ResidualVariance;

            if (Math.Abs(denominator) < 1e-12)
            {
                result.VarAlpha = 0;
                result.VarBeta = 0;
                result.CovAlphaBeta = 0;
            }
            else
            {
                result.VarBeta = result.Sigma2 * sumW / denominator;
                result.VarAlpha = result.Sigma2 * sumWX2 / denominator;
                result.CovAlphaBeta = -result.Sigma2 * sumWX / denominator;
            }

            result.Alpha = alpha;
            result.Beta = beta;
            result.SlopeSensitivity = Math.Abs(beta);

            result.RawSeries = ordered.Select(r => new TrendPoint { Date = r.Date, Value = r.Value }).ToList();
            result.FittedLine = ordered.Select(r => new TrendPoint
            {
                Date = r.Date,
                Value = alpha + beta * (r.Date - baseDate).TotalDays
            }).ToList();

            result.PredictionDate = predictionDate;
            double deltaT = (predictionDate - baseDate).TotalDays;
            result.PredictedValue = alpha + beta * deltaT;

            if (clamp01)
            {
                result.PredictedValue = Math.Clamp(result.PredictedValue, 0.0, 1.0);
            }

            result.PredictionPoint = new TrendPoint { Date = predictionDate, Value = result.PredictedValue };

            double varZPred = result.VarAlpha + deltaT * deltaT * result.VarBeta + 2.0 * deltaT * result.CovAlphaBeta;
            result.PredictedVariance = varZPred + result.Sigma2;

            double sqrtVar = Math.Sqrt(result.PredictedVariance);
            result.PredictionLower = result.PredictedValue - k * sqrtVar;
            result.PredictionUpper = result.PredictedValue + k * sqrtVar;

            // Update inside AnalyzeInternal in TrendEngine.cs
            int totalDays = (int)Math.Max(0, Math.Round((predictionDate - baseDate).TotalDays));

            for (int day = 0; day <= totalDays; day++)
            {
                DateTime futureDate = baseDate.AddDays(day);
                double delta = day;
                double predicted = alpha + beta * delta;
                double varPred = result.VarAlpha + delta * delta * result.VarBeta + 2.0 * delta * result.CovAlphaBeta;
                double totalVariance = varPred + result.Sigma2;
                double interval = k * Math.Sqrt(totalVariance);

                double lower = predicted - interval;
                double upper = predicted + interval;

                if (clamp01)
                {
                    predicted = Math.Clamp(predicted, 0.0, 1.0);
                    lower = Math.Clamp(lower, 0.0, 1.0);
                    upper = Math.Clamp(upper, 0.0, 1.0);
                }

                result.UpperPredictionBand.Add(new TrendPoint { Date = futureDate, Value = upper });
                result.LowerPredictionBand.Add(new TrendPoint { Date = futureDate, Value = lower });
            }

            if (clamp01)
            {
                result.PredictionLower = Math.Max(0.0, result.PredictionLower);
                result.PredictionUpper = Math.Min(1.0, result.PredictionUpper);
            }

            return result;
        }

        private static double? CalculatePp(double stdev, double? usl, double? lsl)
        {
            if (stdev <= 0 || !usl.HasValue || !lsl.HasValue) return null;
            return (usl.Value - lsl.Value) / (6.0 * stdev);
        }

        private static double? CalculatePpk(double mean, double stdev, double? usl, double? lsl)
        {
            if (stdev <= 0) return null;

            double? ppu = usl.HasValue ? (usl.Value - mean) / (3.0 * stdev) : null;
            double? ppl = lsl.HasValue ? (mean - lsl.Value) / (3.0 * stdev) : null;

            if (ppu.HasValue && ppl.HasValue) return Math.Min(ppu.Value, ppl.Value);
            return ppu ?? ppl;
        }

        private static double CalculatePpkVariance(
            double mean,
            double stdev,
            double varMean,
            double varStDev,
            double? usl,
            double? lsl)
        {
            if (stdev <= 0) return 0.0;

            double derivMean = 0.0;
            double derivStDev = 0.0;

            if (usl.HasValue && lsl.HasValue)
            {
                double ppu = (usl.Value - mean) / (3.0 * stdev);
                double ppl = (mean - lsl.Value) / (3.0 * stdev);

                if (ppu < ppl)
                {
                    derivMean = -1.0 / (3.0 * stdev);
                    derivStDev = -ppu / stdev;
                }
                else
                {
                    derivMean = 1.0 / (3.0 * stdev);
                    derivStDev = -ppl / stdev;
                }
            }
            else if (usl.HasValue)
            {
                double ppu = (usl.Value - mean) / (3.0 * stdev);
                derivMean = -1.0 / (3.0 * stdev);
                derivStDev = -ppu / stdev;
            }
            else if (lsl.HasValue)
            {
                double ppl = (mean - lsl.Value) / (3.0 * stdev);
                derivMean = 1.0 / (3.0 * stdev);
                derivStDev = -ppl / stdev;
            }

            return (derivMean * derivMean * varMean) + (derivStDev * derivStDev * varStDev);
        }
    }
}