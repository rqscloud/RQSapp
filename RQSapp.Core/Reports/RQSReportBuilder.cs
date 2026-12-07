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
    public class RQSReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not RQSStudy rs)
                throw new ArgumentException("Invalid study type provided. Expected RQSStudy.", nameof(study));

            if (rs.Result == null)
                throw new InvalidOperationException("Study has no computed result.");

            ArgumentNullException.ThrowIfNull(getString);

            var r = rs.Result;
            int orderSequence = 1;
            string naText = getString("Rep_Val_NA");

            var model = new ReportModel
            {
                Type = ReportType.RQS,
                StudyName = string.IsNullOrWhiteSpace(rs.StudyName)
                    ? getString("Rep_Rqs_DefaultStudyName")
                    : rs.StudyName,
                Metadata = rs.Metadata ?? new StudyMetadata()
            };

            // --------------------------------------------------
            // 1. EXECUTIVE SUMMARY & RECOMMENDATIONS
            // --------------------------------------------------
            var recommendations = rs.RQSRecommendations;

            var summaryParagraphs = (recommendations != null && recommendations.Any())
                ? recommendations.SelectMany(x =>
                    new[] { $"[{x.Level.ToString().ToUpper()}] {x.MainLine}" }
                    .Concat(x.SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3))
                  ).ToList()
                : new List<string> { getString("Rep_Msg_RqsNoWarnings") };

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_ExecSummaryRecommendations"),
                Order = orderSequence++,
                Paragraphs = summaryParagraphs
            });

            // --------------------------------------------------
            // 2. INDEPENDENT RAW DATA SECTIONS (BELOW RECOMMENDATIONS)
            // --------------------------------------------------

            // Reference Dataset Raw Data
            if (rs.ReferenceDataset?.Points != null && rs.ReferenceDataset.Points.Any())
            {
                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_RqsRefRawData"),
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

            // Comparison / Sample Dataset Raw Data
            if (rs.ComparisonDataset?.Points != null && rs.ComparisonDataset.Points.Any())
            {
                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_RqsCompRawData"),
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

            // --------------------------------------------------
            // 3. RQS CORE METRICS
            // --------------------------------------------------
            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_RqsCoreMetrics"),
                Order = orderSequence++,
                Items = new Dictionary<string, string>
                {
                    { getString("Rqs_Lbl_RqsValue"), r.RQSValue.ToString("0.000") },
                    { getString("Rqs_Lbl_CbiValue"), r.CBIValue.ToString("0.000") },
                    { getString("Rqs_Lbl_ScaleReference"), r.ScaleReference.ToString("0.000") },
                    { getString("Rqs_Lbl_GammaSymbol"), rs.GammaValue.ToString("0.000") }
                }
            });

            // --------------------------------------------------
            // 4. QUANTILE SYSTEM DEFINITION
            // --------------------------------------------------
            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_RqsQuantileDef"),
                Order = orderSequence++,
                Items = new Dictionary<string, string>
                {
                    {
                        getString("Rqs_Lbl_QuantileLevels"),
                        rs.QuantileLevels != null && rs.QuantileLevels.Any()
                            ? string.Join(", ", rs.QuantileLevels.Select(x => x.ToString("0.##")))
                            : naText
                    },
                    {
                        getString("Rqs_Lbl_QuantileWeights"),
                        rs.QuantileWeights != null && rs.QuantileWeights.Any()
                            ? string.Join(", ", rs.QuantileWeights.Select(x => x.ToString("0.##")))
                            : naText
                    }
                }
            });

            // --------------------------------------------------
            // 5. QUANTILE CONTRIBUTIONS
            // --------------------------------------------------
            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_RqsQuantileContrib"),
                Order = orderSequence++,
                Items = new Dictionary<string, string>
                {
                    { getString("Rqs_Lbl_MaxContribution"), r.LargestContribution.ToString("0.000") },
                    { getString("Rqs_Lbl_AtLevel"), r.LargestContributionLevel.ToString("0.000") },
                    { getString("Rqs_Lbl_ContributionPct"), r.LargestContributionPercentage.ToString("0.000") }
                }
            });

            // --------------------------------------------------
            // 6. VISUALIZATIONS
            // --------------------------------------------------
            if (rs.PlotImages != null && rs.PlotImages.Any())
            {
                string[] titles =
                {
                    getString("Rep_Plot_RqsQuantileComparison"),
                    getString("Rep_Plot_RqsQuantileContribution")
                };

                string fallbackChartFmt = getString("Rep_Fmt_RqsChart");
                var plotsList = new List<ReportPlot>();

                for (int i = 0; i < rs.PlotImages.Count; i++)
                {
                    string plotTitle = i < titles.Length
                        ? titles[i]
                        : string.Format(CultureInfo.CurrentCulture, fallbackChartFmt, i + 1);

                    plotsList.Add(new ReportPlot
                    {
                        Title = plotTitle,
                        ImageBytes = rs.PlotImages[i]
                    });
                }

                model.Blocks.Add(new PlotGalleryBlock
                {
                    Title = getString("Rep_Title_RqsVisualizations"),
                    Order = orderSequence++,
                    Plots = plotsList
                });
            }

            return model;
        }
    }
}