using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using RQSapp.Reports.Builders;

namespace RQSapp.Core.Reports
{
    public class TrendReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not TrendStudy ts)
                throw new ArgumentException("Invalid study type provided. Expected TrendStudy.", nameof(study));

            ArgumentNullException.ThrowIfNull(getString);

            int orderSequence = 1;
            string naText = getString("Rep_Val_NA");

            var model = new ReportModel
            {
                Type = ReportType.Trend,
                StudyName = string.IsNullOrWhiteSpace(ts.StudyName)
                    ? getString("Rep_Trend_DefaultStudyName")
                    : ts.StudyName,
                Metadata = ts.Metadata ?? new StudyMetadata()
            };

            // --------------------------------------------------
            // MAP RAW TIME SERIES RECS
            // --------------------------------------------------
            var allProcessRecords = ts.ProcessRecords?.ToList() ?? new List<ProcessRecord>();
            var allRqsRecords = ts.RQSRecords?.ToList() ?? new List<RQSRecord>();

            // --------------------------------------------------
            // 1. EXECUTIVE SUMMARY & RECOMMENDATIONS (TOP)
            // --------------------------------------------------
            var allRecommendations = new List<Recommendation>();

            // 1. Get Capability Trend Recommendations
            if (ts.ProcessTrendResult != null)
            {
                var capRecs = ts.CapabilityRecommendations;
                if (capRecs != null && capRecs.Any())
                {
                    allRecommendations.AddRange(capRecs);
                }
            }

            // 2. Get RQS Trend Recommendations
            if (ts.RQSTrendResult != null)
            {
                var rqsRecs = ts.RQSRecommendations;
                if (rqsRecs != null && rqsRecs.Any())
                {
                    allRecommendations.AddRange(rqsRecs);
                }
            }

            // 3. Format into summary paragraphs
            var summaryParagraphs = allRecommendations.Any()
                ? allRecommendations.SelectMany(x =>
                    new[] { $"[{x.Level.ToString().ToUpper()}] {x.MainLine}" }
                    .Concat(x.SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3))
                  ).ToList()
                : new List<string> { getString("Rep_Msg_TrendNoWarnings") };

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_ExecSummaryRecommendations"),
                Order = orderSequence++,
                Paragraphs = summaryParagraphs
            });

            // --------------------------------------------------
            // 2. INDEPENDENT RAW DATA RECS (BELOW RECOMMENDATIONS)
            // --------------------------------------------------

            // Process Records Table
            if (allProcessRecords.Any())
            {
                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_TrendProcRecordsRef"),
                    Order = orderSequence++,
                    Tables = new List<ObservationTable>
                    {
                        new ObservationTable
                        {
                            TableTitle = getString("Rep_Title_TrendProcObservations"),
                            IsHorizontal = true,
                            MatrixRows = BuildCapabilityTable(allProcessRecords)
                        }
                    }
                });
            }

            // RQS Records Table
            if (allRqsRecords.Any())
            {
                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_TrendRqsRecordsRef"),
                    Order = orderSequence++,
                    Tables = new List<ObservationTable>
                    {
                        new ObservationTable
                        {
                            TableTitle = getString("Rep_Title_TrendRqsObservations"),
                            IsHorizontal = true,
                            MatrixRows = BuildRqsTable(allRqsRecords)
                        }
                    }
                });
            }

            // --------------------------------------------------
            // 3. PROCESS MEAN TREND METRICS (X̄)
            // --------------------------------------------------
            if (ts.ProcessTrendResult?.MeanTrend != null)
            {
                var meanRes = ts.ProcessTrendResult.MeanTrend;
                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_TrendMeanMetrics"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Rqs_TrendPredictedMean"), ts.ProcessTrendResult.PredictedMean.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictedVariance"), meanRes.PredictedVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictionLower"), meanRes.PredictionLower.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictionUpper"), meanRes.PredictionUpper.ToString("0.0000") },
                        { getString("Rqs_TrendLabelSlope"), meanRes.SlopeSensitivity.ToString("0.0000") },
                        { getString("Rqs_TrendLabelSampleSize"), meanRes.EffectiveSampleSize.ToString() },
                        { getString("Rqs_TrendAlpha"), meanRes.Alpha.ToString("0.0000") },
                        { getString("Trend_Lbl_Beta"), meanRes.Beta.ToString("0.0000") },
                        { getString("Rqs_TrendLabelRSquared"), meanRes.RSquared.ToString("0.0000") },
                        { getString("Rqs_TrendLabelResidualVar"), meanRes.ResidualVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_VarAlpha"), meanRes.VarAlpha.ToString("0.0000") },
                        { getString("Trend_Lbl_VarBeta"), meanRes.VarBeta.ToString("0.0000") }
                    }
                });
            }

            // --------------------------------------------------
            // 4. PROCESS CAPABILITY & DISPERSION METRICS (Pp / Ppk)
            // --------------------------------------------------
            if (ts.ProcessTrendResult != null)
            {
                var ptr = ts.ProcessTrendResult;
                var stdevRes = ptr.StDevTrend;
                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_TrendCapDispersionMetrics"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Trend_Lbl_PredictedStDevSymbol"), ptr.PredictedStDev.ToString("0.0000") },
                        { getString("Rqs_TrendPredictedPp"), ptr.PredictedPp?.ToString("0.0000") ?? naText },
                        { getString("Rqs_TrendPredictedPpk"), ptr.PredictedPpk?.ToString("0.0000") ?? naText },
                        { getString("Trend_Lbl_PredictedPpkVariance"), ptr.PredictedPpkVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictedPpkLower"), ptr.PredictedPpkLower?.ToString("0.0000") ?? naText },
                        { getString("Trend_Lbl_PredictedPpkUpper"), ptr.PredictedPpkUpper?.ToString("0.0000") ?? naText },
                        { getString("Trend_Lbl_LogStDevAlpha"), stdevRes.Alpha.ToString("0.0000") },
                        { getString("Trend_Lbl_LogStDevBeta"), stdevRes.Beta.ToString("0.0000") },
                        { getString("Trend_Lbl_LogStDevRSquared"), stdevRes.RSquared.ToString("0.0000") },
                        { getString("Rqs_TrendLabelResidualVar"), stdevRes.ResidualVariance.ToString("0.0000") },
                        { getString("Rqs_TrendLabelSampleSize"), stdevRes.EffectiveSampleSize.ToString() }
                    }
                });
            }

            // --------------------------------------------------
            // 5. RQS TREND METRICS
            // --------------------------------------------------
            if (ts.RQSTrendResult != null)
            {
                var rqsRes = ts.RQSTrendResult;
                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_TrendRqsMetrics"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Trend_Lbl_PredictedVariance"), rqsRes.PredictedVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictionLower"), rqsRes.PredictionLower.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictionUpper"), rqsRes.PredictionUpper.ToString("0.0000") },
                        { getString("Rqs_TrendLabelSlope"), rqsRes.SlopeSensitivity.ToString("0.0000") },
                        { getString("Rqs_TrendLabelSampleSize"), rqsRes.EffectiveSampleSize.ToString() },
                        { getString("Rqs_TrendAlpha"), rqsRes.Alpha.ToString("0.0000") },
                        { getString("Trend_Lbl_Beta"), rqsRes.Beta.ToString("0.0000") },
                        { getString("Rqs_TrendLabelRSquared"), rqsRes.RSquared.ToString("0.0000") },
                        { getString("Rqs_TrendLabelResidualVar"), rqsRes.ResidualVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_VarAlpha"), rqsRes.VarAlpha.ToString("0.0000") },
                        { getString("Trend_Lbl_VarBeta"), rqsRes.VarBeta.ToString("0.0000") }
                    }
                });
            }

            // --------------------------------------------------
            // 6. VISUALIZATIONS
            // --------------------------------------------------
            if (ts.PlotImages != null && ts.PlotImages.Any())
            {
                string[] titles =
                {
                    getString("Rep_Plot_TrendCapBehavior"),
                    getString("Rep_Plot_TrendRqs")
                };

                string fallbackChartFmt = getString("Rep_Fmt_TrendChart");
                var plotsList = new List<ReportPlot>();

                for (int i = 0; i < ts.PlotImages.Count; i++)
                {
                    string plotTitle = i < titles.Length
                        ? titles[i]
                        : string.Format(CultureInfo.CurrentCulture, fallbackChartFmt, i + 1);

                    plotsList.Add(new ReportPlot
                    {
                        Title = plotTitle,
                        ImageBytes = ts.PlotImages[i]
                    });
                }

                model.Blocks.Add(new PlotGalleryBlock
                {
                    Title = getString("Rep_Title_TrendVisualizations"),
                    Order = orderSequence++,
                    Plots = plotsList
                });
            }

            return model;
        }

        public List<List<string>> BuildCapabilityTable(List<ProcessRecord> records)
        {
            var table = new List<List<string>>();
            var currentLine = new List<string>();

            foreach (var r in records)
            {
                string cellValue = $"{r.Date:MM-dd}\nμ:{r.Mean:F2}  s:{r.StDev:F2}";
                currentLine.Add(cellValue);

                if (currentLine.Count == 10)
                {
                    table.Add(currentLine);
                    currentLine = new List<string>();
                }
            }

            if (currentLine.Count > 0) table.Add(currentLine);
            return table;
        }

        public List<List<string>> BuildRqsTable(List<RQSRecord> records)
        {
            var table = new List<List<string>>();
            var currentLine = new List<string>();

            foreach (var r in records)
            {
                string cellValue = $"{r.Date:MM-dd}\n{r.RQS:F4}";
                currentLine.Add(cellValue);

                if (currentLine.Count == 10)
                {
                    table.Add(currentLine);
                    currentLine = new List<string>();
                }
            }

            if (currentLine.Count > 0) table.Add(currentLine);
            return table;
        }
    }
}