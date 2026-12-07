using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using RQSapp.Reports.Builders;

namespace RQSapp.Core.Reports
{
    public class CapabilityReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not CapabilityStudy cs)
                throw new ArgumentException("Invalid study type provided. Expected CapabilityStudy.", nameof(study));

            if (cs.Result == null)
                throw new InvalidOperationException("Study has no computed result.");

            ArgumentNullException.ThrowIfNull(getString);

            var r = cs.Result;
            int orderSequence = 1;
            string naText = getString("Rep_Val_NA");

            var model = new ReportModel
            {
                Type = ReportType.Capability,
                StudyName = string.IsNullOrWhiteSpace(cs.StudyName)
                    ? getString("Rep_Cap_DefaultStudyName")
                    : cs.StudyName,
                Metadata = cs.Metadata ?? new StudyMetadata()
            };

            // --------------------------------------------------
            // 1. EXECUTIVE SUMMARY & RECOMMENDATIONS (TOP)
            // --------------------------------------------------
            List<Recommendation> recommendations = cs.recommendations;

            var summaryParagraphs = (recommendations != null && recommendations.Any())
                ? recommendations.SelectMany(x =>
                    new[] { $"[{x.Level.ToString().ToUpper()}] {x.MainLine}" }
                    .Concat(x.SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3))
                  ).ToList()
                : new List<string> { getString("Rep_Msg_CapNoWarnings") };

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_ExecSummaryRecommendations"),
                Order = orderSequence++,
                Paragraphs = summaryParagraphs
            });

            // --------------------------------------------------
            // 2. INDIVIDUAL SUBGROUP RAW DATA TABLES
            // --------------------------------------------------
            if (cs.Measurements != null && cs.Measurements.Any())
            {
                string subgroupFallbackFmt = getString("Rep_Fmt_SubgroupFallback");
                string subgroupTitleFmt = getString("Rep_Fmt_SubgroupTitle");

                var subgroupTables = cs.Measurements
                    .GroupBy(m => string.IsNullOrWhiteSpace(m.Subgroup)
                        ? string.Format(CultureInfo.CurrentCulture, subgroupFallbackFmt, (m.SampleIndex / cs.SubgroupSize) + 1)
                        : m.Subgroup)
                    .Select(g => new ObservationTable
                    {
                        TableTitle = string.Format(CultureInfo.CurrentCulture, subgroupTitleFmt, g.Key),
                        IsHorizontal = true, // Retains 10-column horizontal grid
                        MatrixRows = g.OrderBy(m => m.SampleIndex)
                                      .Select(m => new List<string> { m.Value.ToString("0.####") })
                                      .ToList()
                    })
                    .ToList();

                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_SubgroupRawData"),
                    Order = orderSequence++,
                    Tables = subgroupTables
                });
            }

            // --------------------------------------------------
            // 3. CAPABILITY INDICES (WITHIN VS. OVERALL)
            // --------------------------------------------------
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

            // --------------------------------------------------
            // 4. PROCESS DISTRIBUTION & DISPERSION METRICS
            // --------------------------------------------------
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

            // --------------------------------------------------
            // 5. VISUALIZATIONS & CONTROL CHARTS
            // --------------------------------------------------
            if (cs.PlotImages != null && cs.PlotImages.Any())
            {
                string[] titles =
                {
                    getString("Rep_Plot_CapHistogramFit"),
                    getString("Rep_Plot_SubgroupControlCharts"),
                    getString("Rep_Plot_CapVsPerfScale")
                };

                string fallbackChartFmt = getString("Rep_Fmt_CapabilityChart");
                var plotsList = new List<ReportPlot>();

                for (int i = 0; i < cs.PlotImages.Count; i++)
                {
                    string plotTitle = i < titles.Length
                        ? titles[i]
                        : string.Format(CultureInfo.CurrentCulture, fallbackChartFmt, i + 1);

                    plotsList.Add(new ReportPlot
                    {
                        Title = plotTitle,
                        ImageBytes = cs.PlotImages[i]
                    });
                }

                model.Blocks.Add(new PlotGalleryBlock
                {
                    Title = getString("Rep_Title_CapVisualizations"),
                    Order = orderSequence++,
                    Plots = plotsList
                });
            }

            return model;
        }

        private static string FormatNullable(double? value, string naText, string format = "0.000")
        {
            return value.HasValue ? value.Value.ToString(format) : naText;
        }
    }
}