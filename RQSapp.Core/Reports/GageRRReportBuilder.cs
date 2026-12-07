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
    public class GageRRReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not GageRrStudy cs)
                throw new ArgumentException("Invalid study type provided. Expected GageRrStudy.", nameof(study));

            if (cs.Result == null)
                throw new InvalidOperationException("Study has no computed result.");

            ArgumentNullException.ThrowIfNull(getString);

            var r = cs.Result;
            int orderSequence = 1;
            string naText = getString("Rep_Val_NA");

            var model = new ReportModel
            {
                Type = ReportType.GageRR,
                StudyName = string.IsNullOrWhiteSpace(cs.StudyName)
                    ? getString("Rep_RR_DefaultStudyName")
                    : cs.StudyName,
                Metadata = cs.Metadata ?? new StudyMetadata()
            };

            // -------------------------------------------------------------------
            // 1. EXECUTIVE SUMMARY & RECOMMENDATIONS (TOP)
            // -------------------------------------------------------------------
            List<Recommendation> recommendations = cs.RRrecommendations;
            var summaryParagraphs = (recommendations != null && recommendations.Any())
                ? recommendations.SelectMany(x =>
                    new[] { $"[{x.Level.ToString().ToUpper()}] {x.MainLine}" }
                    .Concat(x.SupportingLines != null
                        ? x.SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3)
                        : Enumerable.Empty<string>())
                  ).ToList()
                : new List<string> { getString("Rep_Msg_RRNoWarnings") };

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_ExecSummaryRecommendations"),
                Order = orderSequence++,
                Paragraphs = summaryParagraphs
            });

            // -------------------------------------------------------------------
            // 2. PER-OPERATOR RAW MEASUREMENT TABLES (TRIALS MATRIX)
            // -------------------------------------------------------------------
            if (cs.Measurements != null && cs.Measurements.Any())
            {
                var operatorTables = new List<ObservationTable>();
                var operatorGroups = cs.Measurements.GroupBy(m => m.Operator).ToList();

                int numRepetitions = cs.NumRepetitions > 0
                    ? cs.NumRepetitions
                    : cs.Measurements.Max(m => m.Trial);

                string trialHeaderFmt = getString("Rep_Fmt_RRTrial");
                string operatorTitleFmt = getString("Rep_Fmt_RROperatorTitle");

                // Build header list: ["Part", "Trial 1", "Trial 2", "Trial 3", ...]
                var tableHeaders = new List<string> { getString("RR_ColPart") };
                for (int t = 1; t <= numRepetitions; t++)
                {
                    tableHeaders.Add(string.Format(CultureInfo.CurrentCulture, trialHeaderFmt, t));
                }

                foreach (var opGroup in operatorGroups)
                {
                    var matrixRows = new List<List<string>>();
                    var partGroups = opGroup.GroupBy(m => m.Part).ToList();

                    foreach (var partGroup in partGroups)
                    {
                        var rowCells = new List<string> { partGroup.Key };

                        for (int t = 1; t <= numRepetitions; t++)
                        {
                            var measurement = partGroup.FirstOrDefault(m => m.Trial == t);
                            rowCells.Add(measurement != null ? measurement.Value.ToString("0.####") : "-");
                        }

                        matrixRows.Add(rowCells);
                    }

                    operatorTables.Add(new ObservationTable
                    {
                        TableTitle = string.Format(CultureInfo.CurrentCulture, operatorTitleFmt, opGroup.Key),
                        IsHorizontal = false, // Enables structured table headers (Part, Trial 1, Trial 2...)
                        Headers = tableHeaders,
                        MatrixRows = matrixRows
                    });
                }

                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_RRMeasurementRecords"),
                    Order = orderSequence++,
                    Tables = operatorTables
                });
            }

            // -------------------------------------------------------------------
            // 3. CORE GAGE R&R & DISCRIMINATION METRICS
            // -------------------------------------------------------------------
            var coreItems = new Dictionary<string, string>
            {
                { getString("RR_Lbl_StudyModelType"), r.StudyType.ToString() },
                { getString("RR_Lbl_AcceptanceStatus"), r.AcceptanceStatus },
                { getString("RR_Lbl_PercentGrrStudyVar"), $"{r.PercentGageRrStudyVar:0.00}%" },
                { getString("RR_Lbl_PercentGrr95Ci"), r.PercentGageRrLowerCi.HasValue && r.PercentGageRrUpperCi.HasValue
                    ? $"[{r.PercentGageRrLowerCi.Value:0.00}% - {r.PercentGageRrUpperCi.Value:0.00}%]"
                    : naText },
                { getString("RR_Lbl_TotalGageRrStdDev"), r.TotalGageRrStdDev.ToString("0.0000") },
                { getString("RR_Lbl_PartToPartStdDev"), r.PartToPartStdDev.ToString("0.0000") },
                { getString("RR_Lbl_TotalStdDev"), r.TotalStdDev.ToString("0.0000") },
                { getString("RR_Lbl_NdcTotalVar"), r.NumberOfDistinctCategories.ToString() },
                { getString("RR_Lbl_NdcTolerance"), r.NdcTolerance.HasValue ? r.NdcTolerance.Value.ToString() : naText },
                { getString("RR_Lbl_TargetThresholdGrr"), $"{cs.TargetThreshold:0.0}%" },
                { getString("RR_Lbl_MinimumThresholdGrr"), $"{cs.MinimumThreshold:0.0}%" },
                { getString("RR_Lbl_SigmaMultiplier"), cs.Multiplier.ToString("0.0") },
                { getString("Cap_Lbl_LowerSpecLimit"), FormatNullable(cs.LSL, naText, "0.####") },
                { getString("Cap_Lbl_UpperSpecLimit"), FormatNullable(cs.USL, naText, "0.####") }
            };

            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_RRSummaryDiscrimination"),
                Order = orderSequence++,
                Items = coreItems
            });

            // -------------------------------------------------------------------
            // 4. VARIANCE COMPONENTS & STUDY VARIATION BREAKDOWN
            // -------------------------------------------------------------------
            if (r.VarianceComponents != null && r.VarianceComponents.Any())
            {
                var vcRows = r.VarianceComponents.Select(vc => new List<string>
                {
                    vc.Source,
                    vc.VarComp.ToString("0.0000"),
                    $"{vc.PercentContribution:0.00}%",
                    vc.StdDev.ToString("0.0000"),
                    vc.StudyVar.ToString("0.0000"),
                    $"{vc.PercentStudyVar:0.00}%",
                    vc.PercentTolerance.HasValue ? $"{vc.PercentTolerance.Value:0.00}%" : naText
                }).ToList();

                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_RRVarianceComponents"),
                    Order = orderSequence++,
                    Tables = new List<ObservationTable>
                    {
                        new ObservationTable
                        {
                            TableTitle = getString("Rep_Title_RRAiagMsaVarComp"),
                            IsHorizontal = false,
                            Headers = new List<string>
                            {
                                getString("RR_ColSource"),
                                getString("RR_ColVarComp"),
                                getString("RR_ColPercentContribShort"),
                                getString("RR_ColStdDev"),
                                getString("RR_ColStudyVar"),
                                getString("RR_ColPercentStudyVar"),
                                getString("RR_ColPercentTolerance")
                            },
                            MatrixRows = vcRows
                        }
                    }
                });
            }

            // -------------------------------------------------------------------
            // 5. TWO-WAY ANOVA TABLE
            // -------------------------------------------------------------------
            if (r.AnovaTable != null && r.AnovaTable.Any())
            {
                var anovaRows = r.AnovaTable.Select(a => new List<string>
                {
                    a.Source,
                    a.DegreesOfFreedom.ToString(),
                    a.SumOfSquares.ToString("0.0000"),
                    a.MeanSquare.ToString("0.0000"),
                    FormatNullable(a.FValue, naText, "0.00"),
                    FormatNullable(a.PValue, naText, "0.0000")
                }).ToList();

                model.Blocks.Add(new TableBlock
                {
                    Title = r.IsInteractionPooled
                        ? getString("Rep_Title_RRAnovaPooled")
                        : getString("Rep_Title_RRAnovaUnpooled"),
                    Order = orderSequence++,
                    Tables = new List<ObservationTable>
                    {
                        new ObservationTable
                        {
                            TableTitle = getString("Rep_Title_RRAnovaResults"),
                            IsHorizontal = false,
                            Headers = new List<string>
                            {
                                getString("RR_ColSource"),
                                getString("RR_ColDF"),
                                getString("RR_ColSS"),
                                getString("RR_ColMS"),
                                getString("RR_ColFValue"),
                                getString("RR_ColPValue")
                            },
                            MatrixRows = anovaRows
                        }
                    }
                });
            }

            // -------------------------------------------------------------------
            // 6. GAGE R&R VISUALIZATIONS (MAPPED TO YOUR 5 PLOTS)
            // -------------------------------------------------------------------
            if (cs.PlotImages != null && cs.PlotImages.Any())
            {
                string[] titles =
                {
                    getString("RR_ChartComponentsVariation"),
                    getString("Rep_Plot_RRRangeChart"),
                    getString("Rep_Plot_RRInteractionPlot"),
                    getString("Rep_Plot_RRMeanChart"),
                    getString("Rep_Plot_RRPartBoxplots")
                };

                string fallbackChartFmt = getString("Rep_Fmt_RRChart");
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
                    Title = getString("Rep_Title_RRGraphicalAnalysis"),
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