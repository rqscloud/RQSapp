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
    public class SuiteReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not SuiteStudy suite)
                throw new ArgumentException("Invalid study type provided. Expected SuiteStudy.", nameof(study));

            ArgumentNullException.ThrowIfNull(getString);

            int orderSequence = 1;
            string naText = getString("Rep_Val_NA");
            string fallbackPlotFmt = getString("Rep_Fmt_PlotFallback");

            var model = new ReportModel
            {
                Type = ReportType.Suite,
                StudyName = string.IsNullOrWhiteSpace(suite.StudyName)
                    ? getString("Rep_Suite_DefaultStudyName")
                    : suite.StudyName,  
                Metadata = suite.Metadata ?? new StudyMetadata()
            };

            // -------------------------------------------------------------------
            // 1. CONSOLIDATED EXECUTIVE RECOMMENDATIONS (TOP)
            // -------------------------------------------------------------------
            var allRecommendations = new List<Recommendation>();

            if (suite.Recommendations != null && suite.Recommendations.Any())
            {
                allRecommendations.AddRange(suite.Recommendations);
            }

            // 1. Capability Recommendations
            if (suite.IsCapabilityEnabled && suite.Capability?.Result != null)
            {
                if (suite.Capability is not CapabilityStudy cs)
                    throw new ArgumentException("Invalid Capability Study.", nameof(study));

                var capRecs = cs.recommendations;
                if (capRecs != null && capRecs.Any())
                {
                    allRecommendations.AddRange(capRecs);
                }
            }

            // 2. RQS Recommendations
            if (suite.IsRqsEnabled && suite.Rqs?.Result != null)
            {
                if (suite.Rqs is not RQSStudy rs)
                    throw new ArgumentException("Invalid RQS Study.", nameof(study));

                var rqsRecs = rs.RQSRecommendations;
                if (rqsRecs != null && rqsRecs.Any())
                {
                    allRecommendations.AddRange(rqsRecs);
                }
            }

            // 3. Trend Recommendations
            if (suite.IsTrendEnabled && suite.Trend != null)
            {
                var ts = suite.Trend;

                if (ts.ProcessTrendResult != null)
                {
                    var trendCapRecs = ts.CapabilityRecommendations;
                    if (trendCapRecs != null && trendCapRecs.Any())
                    {
                        allRecommendations.AddRange(trendCapRecs);
                    }
                }

                if (ts.RQSTrendResult != null)
                {
                    var trendRqsRecs = ts.RQSRecommendations;
                    if (trendRqsRecs != null && trendRqsRecs.Any())
                    {
                        allRecommendations.AddRange(trendRqsRecs);
                    }
                }
            }

            // 4. Format into summary paragraphs (MainLine + SupportingLines)
            var summaryParagraphs = allRecommendations.Any()
                ? allRecommendations.SelectMany(x =>
                    new[] { $"[{x.Level.ToString().ToUpper()}] {x.MainLine}" }
                    .Concat(x.SupportingLines != null
                        ? x.SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3)
                        : Enumerable.Empty<string>())
                  ).ToList()
                : new List<string> { getString("Rep_Msg_SuiteNoWarnings") };

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_ExecSummaryRecommendations"),
                Order = orderSequence++,
                Paragraphs = summaryParagraphs
            });

            // -------------------------------------------------------------------
            // 2. BASIC STATISTICS SUB-SECTION
            // -------------------------------------------------------------------
            if (suite.IsBasicStatsEnabled && suite.BasicStatistics?.Result != null)
            {
                var bs = suite.BasicStatistics;
                var r = bs.Result;

                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_SuiteBasicCoreMetrics"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Lbl_MeanSymbol"), r.Mean.ToString("0.0000") },
                        { getString("Suite_Lbl_StdDeviationSymbol"), r.StandardDeviation.ToString("0.0000") },
                        { getString("Suite_Lbl_VarianceSymbol"), r.Variance.ToString("0.0000") },
                        { getString("Check_Median"), r.Median.ToString("0.0000") },
                        { getString("Lbl_MAD"), r.MAD.ToString("0.0000") },
                        { getString("Lbl_IQR"), r.IQR.ToString("0.0000") },
                        { getString("Lbl_Skewness"), r.Skewness.ToString("0.0000") },
                        { getString("Lbl_Kurtosis"), r.Kurtosis.ToString("0.0000") },
                        { getString("Suite_Lbl_Percentile5"), r.P5.ToString("0.0000") },
                        { getString("Suite_Lbl_Percentile95"), r.P95.ToString("0.0000") }
                    }
                });

                if (bs.Dataset?.Points != null && bs.Dataset.Points.Any())
                {
                    model.Blocks.Add(new TableBlock
                    {
                        Title = getString("Rep_Title_SuiteBasicInputRecords"),
                        Order = orderSequence++,
                        Tables = new List<ObservationTable>
                        {
                            new ObservationTable
                            {
                                TableTitle = getString("Rep_Title_SuiteBasicObservations"),
                                IsHorizontal = true,
                                MatrixRows = bs.Dataset.Points
                                    .Select(p => new List<string> { p.Value.ToString("0.####") })
                                    .ToList()
                            }
                        }
                    });
                }

                if (bs.PlotImages != null && bs.PlotImages.Any())
                {
                    model.Blocks.Add(new PlotGalleryBlock
                    {
                        Title = getString("Rep_Title_SuiteBasicVisualizations"),
                        Order = orderSequence++,
                        Plots = BuildPlotList(
                            bs.PlotImages,
                            new[]
                            {
                                getString("Rep_Plot_Histogram"),
                                getString("Rep_Plot_BoxPlot")
                            },
                            fallbackPlotFmt)
                    });
                }
            }

            // -------------------------------------------------------------------
            // 3. CAPABILITY SUB-SECTION
            // -------------------------------------------------------------------
            if (suite.IsCapabilityEnabled && suite.Capability?.Result != null)
            {
                var cs = suite.Capability;
                var r = cs.Result;

                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_CapIndices"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Cap_Lbl_CpWithin"), FormatNullable(r.Cp, naText) },
                        { getString("Cap_Lbl_PpOverall"), FormatNullable(r.Pp, naText) },
                        { getString("Cap_Lbl_CpkWithin"), FormatNullable(r.Cpk, naText) },
                        { getString("Cap_Lbl_PpkOverall"), FormatNullable(r.Ppk, naText) },
                        { getString("Cap_Lbl_CpuUpper"), FormatNullable(r.Cpu, naText) },
                        { getString("Cap_Lbl_PpuUpper"), FormatNullable(r.Ppu, naText) },
                        { getString("Cap_Lbl_CplLower"), FormatNullable(r.Cpl, naText) },
                        { getString("Cap_Lbl_PplLower"), FormatNullable(r.Ppl, naText) },
                        { getString("Cap_Lbl_LowerSpecLimit"), FormatNullable(r.LSL, naText, "0.####") },
                        { getString("Cap_Lbl_UpperSpecLimit"), FormatNullable(r.USL, naText, "0.####") }
                    }
                });

                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_CapDistribution"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Cap_Lbl_TotalSampleSizeN"), r.TotalSampleSize.ToString("N0") },
                        { getString("Cap_Lbl_NumberOfSubgroupsK"), r.NumberOfSubgroups.ToString() },
                        { getString("Cap_SubgroupSizeN"), cs.SubgroupSize.ToString() },
                        { getString("Cap_Lbl_WithinEstimationMethod"), r.WithinMethod.ToString() },
                        { getString("Cap_Lbl_ProcessMeanSymbol"), r.Mean.ToString("0.0000") },
                        { getString("Cap_Lbl_StdDevWithinSymbol"), r.StandardDeviationWithin.ToString("0.0000") },
                        { getString("Cap_Lbl_StdDevOverallSymbol"), r.StandardDeviationOverall.ToString("0.0000") },
                        { getString("Cap_ExpectedPPMWithin"), r.ExpectedPPMWithin.ToString("N0") },
                        { getString("Cap_ExpectedPPMOverall"), r.ExpectedPPMOverall.ToString("N0") },
                        { getString("Cap_ObservedDefects"), r.ObservedDefects.ToString("N0") },
                        { getString("Lbl_Minimum"), r.Minimum.ToString("0.0000") },
                        { getString("Lbl_Maximum"), r.Maximum.ToString("0.0000") },
                        { getString("Cap_Lbl_Q1Pct"), r.Q1.ToString("0.0000") },
                        { getString("Cap_Lbl_MedianPct"), r.Median.ToString("0.0000") },
                        { getString("Cap_Lbl_Q3Pct"), r.Q3.ToString("0.0000") }
                    }
                });

                if (cs.Measurements != null && cs.Measurements.Any())
                {
                    string subgroupFallbackFmt = getString("Rep_Fmt_SubgroupFallback");
                    string subgroupTitleFmt = getString("Rep_Fmt_SubgroupTitle");

                    var subgroupTables = cs.Measurements
                        .GroupBy(m => string.IsNullOrWhiteSpace(m.Subgroup)
                            ? string.Format(CultureInfo.CurrentCulture, subgroupFallbackFmt, (m.SampleIndex / Math.Max(1, cs.SubgroupSize)) + 1)
                            : m.Subgroup)
                        .Select(g => new ObservationTable
                        {
                            TableTitle = string.Format(CultureInfo.CurrentCulture, subgroupTitleFmt, g.Key),
                            IsHorizontal = true,
                            MatrixRows = g.OrderBy(m => m.SampleIndex)
                                          .Select(m => new List<string> { m.Value.ToString("0.####") })
                                          .ToList()
                        })
                        .ToList();

                    model.Blocks.Add(new TableBlock
                    {
                        Title = getString("Rep_Title_SuiteCapRawData"),
                        Order = orderSequence++,
                        Tables = subgroupTables
                    });
                }

                if (cs.PlotImages != null && cs.PlotImages.Any())
                {
                    model.Blocks.Add(new PlotGalleryBlock
                    {
                        Title = getString("Rep_Title_CapVisualizations"),
                        Order = orderSequence++,
                        Plots = BuildPlotList(
                            cs.PlotImages,
                            new[]
                            {
                                getString("Rep_Plot_CapHistogramFit"),
                                getString("Rep_Plot_SubgroupControlCharts"),
                                getString("Rep_Plot_CapVsPerfScale")
                            },
                            fallbackPlotFmt)
                    });
                }
            }

            // -------------------------------------------------------------------
            // 4. RQS SUB-SECTION
            // -------------------------------------------------------------------
            if (suite.IsRqsEnabled && suite.Rqs?.Result != null)
            {
                var rs = suite.Rqs;
                var r = rs.Result;

                model.Blocks.Add(new KeyValueBlock
                {
                    Title = getString("Rep_Title_SuiteRqsCoreMetrics"),
                    Order = orderSequence++,
                    Items = new Dictionary<string, string>
                    {
                        { getString("Rqs_Lbl_RqsValue"), r.RQSValue.ToString("0.000") },
                        { getString("Rqs_Lbl_CbiValue"), r.CBIValue.ToString("0.000") },
                        { getString("Rqs_Lbl_ScaleReference"), r.ScaleReference.ToString("0.000") },
                        { getString("Rqs_Lbl_GammaSymbol"), rs.GammaValue.ToString("0.000") },
                        { getString("Rqs_Lbl_MaxContribution"), r.LargestContribution.ToString("0.000") },
                        { getString("Rqs_Lbl_AtLevel"), r.LargestContributionLevel.ToString("0.000") },
                        { getString("Rqs_Lbl_ContributionPct"), r.LargestContributionPercentage.ToString("0.000") }
                    }
                });

                if (rs.ReferenceDataset?.Points != null && rs.ReferenceDataset.Points.Any())
                {
                    model.Blocks.Add(new TableBlock
                    {
                        Title = getString("Rep_Title_SuiteRqsRefRawData"),
                        Order = orderSequence++,
                        Tables = new List<ObservationTable>
                        {
                            new ObservationTable
                            {
                                TableTitle = getString("Rep_Title_RqsRefObservations"),
                                IsHorizontal = true,
                                MatrixRows = rs.ReferenceDataset.Points
                                    .Select(p => new List<string> { p.Value.ToString("0.####") })
                                    .ToList()
                            }
                        }
                    });
                }

                if (rs.ComparisonDataset?.Points != null && rs.ComparisonDataset.Points.Any())
                {
                    model.Blocks.Add(new TableBlock
                    {
                        Title = getString("Rep_Title_SuiteRqsCompRawData"),
                        Order = orderSequence++,
                        Tables = new List<ObservationTable>
                        {
                            new ObservationTable
                            {
                                TableTitle = getString("Rep_Title_RqsCompObservations"),
                                IsHorizontal = true,
                                MatrixRows = rs.ComparisonDataset.Points
                                    .Select(p => new List<string> { p.Value.ToString("0.####") })
                                    .ToList()
                            }
                        }
                    });
                }

                if (rs.PlotImages != null && rs.PlotImages.Any())
                {
                    model.Blocks.Add(new PlotGalleryBlock
                    {
                        Title = getString("Rep_Title_RqsVisualizations"),
                        Order = orderSequence++,
                        Plots = BuildPlotList(
                            rs.PlotImages,
                            new[]
                            {
                                getString("Rep_Plot_RqsQuantileComparison"),
                                getString("Rep_Plot_RqsQuantileContribution")
                            },
                            fallbackPlotFmt)
                    });
                }
            }

            // -------------------------------------------------------------------
            // 5. TREND SUB-SECTION
            // -------------------------------------------------------------------
            if (suite.IsTrendEnabled && suite.Trend != null)
            {
                var ts = suite.Trend;

                // A. Raw Process Records Reference Table
                if (ts.ProcessRecords != null && ts.ProcessRecords.Any())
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
                                MatrixRows = BuildProcessRecordTable(ts.ProcessRecords)
                            }
                        }
                    });
                }

                // B. Raw RQS Records Reference Table
                if (ts.RQSRecords != null && ts.RQSRecords.Any())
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
                                MatrixRows = BuildRqsTrendTable(ts.RQSRecords)
                            }
                        }
                    });
                }

                // C. Process Behavior & Capability Trend Models
                if (ts.ProcessTrendResult != null)
                {
                    var pt = ts.ProcessTrendResult;

                    // Specification limits & prediction horizon configuration
                    var processParams = new Dictionary<string, string>
                    {
                        {
                            getString("Suite_Lbl_PredictionHorizon"),
                            string.Format(CultureInfo.CurrentCulture, getString("Rep_Fmt_Days"), ts.PredictionHorizon)
                        }
                    };

                    if (pt.MeanTrend?.BaseDate != default) processParams.Add(getString("Suite_Lbl_BaseDate"), pt.MeanTrend.BaseDate.ToString("yyyy-MM-dd"));
                    if (pt.MeanTrend?.PredictionDate != default) processParams.Add(getString("Suite_Lbl_PredictionDate"), pt.MeanTrend.PredictionDate.ToString("yyyy-MM-dd"));
                    if (pt.LSL.HasValue || ts.LSL.HasValue) processParams.Add(getString("Cap_Lbl_LowerSpecLimit"), (pt.LSL ?? ts.LSL)!.Value.ToString("0.####"));
                    if (pt.Target.HasValue || ts.Target.HasValue) processParams.Add(getString("Suite_Lbl_TargetValue"), (pt.Target ?? ts.Target)!.Value.ToString("0.####"));
                    if (pt.USL.HasValue || ts.USL.HasValue) processParams.Add(getString("Cap_Lbl_UpperSpecLimit"), (pt.USL ?? ts.USL)!.Value.ToString("0.####"));

                    model.Blocks.Add(new KeyValueBlock
                    {
                        Title = getString("Rep_Title_SuiteTrendProcConfig"),
                        Order = orderSequence++,
                        Items = processParams
                    });

                    // 1. Process Mean Trend Metrics (X̄)
                    if (pt.MeanTrend != null)
                    {
                        var meanRes = pt.MeanTrend;
                        model.Blocks.Add(new KeyValueBlock
                        {
                            Title = getString("Rep_Title_TrendMeanMetrics"),
                            Order = orderSequence++,
                            Items = new Dictionary<string, string>
                            {
                                { getString("Rqs_TrendPredictedMean"), pt.PredictedMean.ToString("0.0000") },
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

                    // 2. Process Capability & Dispersion Metrics (Pp / Ppk)
                    var capItems = new Dictionary<string, string>
                    {
                        { getString("Trend_Lbl_PredictedStDevSymbol"), pt.PredictedStDev.ToString("0.0000") },
                        { getString("Rqs_TrendPredictedPp"), FormatNullable(pt.PredictedPp, naText, "0.0000") },
                        { getString("Rqs_TrendPredictedPpk"), FormatNullable(pt.PredictedPpk, naText, "0.0000") },
                        { getString("Trend_Lbl_PredictedPpkVariance"), pt.PredictedPpkVariance.ToString("0.0000") },
                        { getString("Trend_Lbl_PredictedPpkLower"), FormatNullable(pt.PredictedPpkLower, naText, "0.0000") },
                        { getString("Trend_Lbl_PredictedPpkUpper"), FormatNullable(pt.PredictedPpkUpper, naText, "0.0000") }
                    };

                    if (pt.StDevTrend != null)
                    {
                        var stdevRes = pt.StDevTrend;
                        capItems.Add(getString("Trend_Lbl_LogStDevAlpha"), stdevRes.Alpha.ToString("0.0000"));
                        capItems.Add(getString("Trend_Lbl_LogStDevBeta"), stdevRes.Beta.ToString("0.0000"));
                        capItems.Add(getString("Trend_Lbl_LogStDevRSquared"), stdevRes.RSquared.ToString("0.0000"));
                        capItems.Add(getString("Rqs_TrendLabelResidualVar"), stdevRes.ResidualVariance.ToString("0.0000"));
                        capItems.Add(getString("Rqs_TrendLabelSampleSize"), stdevRes.EffectiveSampleSize.ToString());
                    }

                    model.Blocks.Add(new KeyValueBlock
                    {
                        Title = getString("Rep_Title_TrendCapDispersionMetrics"),
                        Order = orderSequence++,
                        Items = capItems
                    });
                }

                // D. RQS Trend Metrics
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

                // E. Visualizations
                if (ts.PlotImages != null && ts.PlotImages.Any())
                {
                    model.Blocks.Add(new PlotGalleryBlock
                    {
                        Title = getString("Rep_Title_TrendVisualizations"),
                        Order = orderSequence++,
                        Plots = BuildPlotList(
                            ts.PlotImages,
                            new[]
                            {
                                getString("Rep_Plot_TrendCapBehavior"),
                                getString("Rep_Plot_TrendRqs")
                            },
                            fallbackPlotFmt)
                    });
                }
            }

            return model;
        }

        // -------------------------------------------------------------------
        // HELPER METHODS
        // -------------------------------------------------------------------
        private static string FormatNullable(double? value, string naText, string format = "0.000")
        {
            return value.HasValue ? value.Value.ToString(format) : naText;
        }

        private static List<ReportPlot> BuildPlotList(List<byte[]> plotImages, string[] titles, string fallbackPlotFmt)
        {
            var plotsList = new List<ReportPlot>();
            if (plotImages == null) return plotsList;

            for (int i = 0; i < plotImages.Count; i++)
            {
                string title = i < titles.Length
                    ? titles[i]
                    : string.Format(CultureInfo.CurrentCulture, fallbackPlotFmt, i + 1);

                plotsList.Add(new ReportPlot
                {
                    Title = title,
                    ImageBytes = plotImages[i]
                });
            }
            return plotsList;
        }

        private static List<List<string>> BuildProcessRecordTable(IEnumerable<ProcessRecord> records)
        {
            var table = new List<List<string>>();
            var currentLine = new List<string>();

            foreach (var r in records)
            {
                string cellValue = $"{r.Date:MM-dd}\nμ:{r.Mean:F2} σ:{r.StDev:F2} N:{r.SampleSize}";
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

        private static List<List<string>> BuildRqsTrendTable(IEnumerable<RQSRecord> records)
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