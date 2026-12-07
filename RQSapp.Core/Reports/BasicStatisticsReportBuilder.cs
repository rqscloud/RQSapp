using System;
using System.Collections.Generic;
using System.Linq;
using RQSapp.Core.Studies;

namespace RQSapp.Reports.Builders
{
    public class BasicStatisticsReportBuilder : IReportBuilder
    {
        public ReportModel Build(IStudy study, Func<string, string> getString)
        {
            if (study is not BasicStatisticsStudy bs)
                throw new ArgumentException("Invalid study type for Basic Statistics builder.", nameof(study));

            if (bs.Result == null)
                throw new InvalidOperationException("Study has no computed result.");

            ArgumentNullException.ThrowIfNull(getString);

            var r = bs.Result;

            var model = new ReportModel
            {
                Type = ReportType.BasicStatistics,
                StudyName = bs.StudyName,
                Metadata = bs.Metadata
            };

            int orderSequence = 1;

            if (bs.Dataset?.Points != null && bs.Dataset.Points.Any())
            {
                model.Blocks.Add(new TableBlock
                {
                    Title = getString("Rep_Title_RawDataRecords"),
                    Order = orderSequence++,
                    Tables = new List<ObservationTable>
                    {
                        new ObservationTable
                        {
                            TableTitle = getString("Rep_Title_DatasetObservations"),
                            Headers = new List<string>
                            {
                                getString("Col_Index"),
                                getString("Col_SampleValue")
                            },
                            MatrixRows = bs.Dataset.Points
                                .Select(p => new List<string>
                                {
                                    p.Index.ToString(),
                                    p.Value.ToString("0.####")
                                })
                                .ToList()
                        }
                    }
                });
            }

            // --------------------------------------------------
            // EXECUTIVE SUMMARY BLOCK
            // --------------------------------------------------
            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_ExecutiveSummary"),
                Order = orderSequence++,
                Items = new Dictionary<string, string>
                {
                    { getString("Lbl_SampleSizeN"), r.SampleSize.ToString() },
                    { getString("Check_Mean"), r.Mean.ToString("0.###") },
                    { getString("Lbl_StdDev"), r.StandardDeviation.ToString("0.###") },
                    { getString("Lbl_Min"), r.Minimum.ToString("0.###") },
                    { getString("Lbl_Max"), r.Maximum.ToString("0.###") },
                    { getString("Check_Median"), r.Median.ToString("0.###") },
                    { getString("Lbl_P5"), r.P5.ToString("0.###") },
                    { getString("Lbl_P95"), r.P95.ToString("0.###") }
                }
            });

            model.Blocks.Add(new TextBlock
            {
                Title = getString("Rep_Title_OverallAssessment"),
                Order = orderSequence++,
                Paragraphs = new List<string>
                {
                    getString("Rep_Msg_BasicStatsCompleted")
                }
            });

            // --------------------------------------------------
            // DESCRIPTIVE STATISTICS BLOCK
            // --------------------------------------------------
            model.Blocks.Add(new KeyValueBlock
            {
                Title = getString("Rep_Title_DescriptiveStatistics"),
                Order = orderSequence++,
                Items = new Dictionary<string, string>
                {
                    { getString("Lbl_MeanSymbol"), r.Mean.ToString("0.###") },
                    { getString("Lbl_StdDevSymbol"), r.StandardDeviation.ToString("0.###") },
                    { getString("Lbl_Variance"), r.Variance.ToString("0.###") },
                    { getString("Check_Median"), r.Median.ToString("0.###") },
                    { getString("Lbl_Minimum"), r.Minimum.ToString("0.###") },
                    { getString("Lbl_Maximum"), r.Maximum.ToString("0.###") },
                    { getString("Lbl_Q1"), r.Q1.ToString("0.###") },
                    { getString("Lbl_Q3"), r.Q3.ToString("0.###") },
                    { getString("Lbl_IQR"), r.IQR.ToString("0.###") },
                    { getString("Lbl_Skewness"), r.Skewness.ToString("0.###") },
                    { getString("Lbl_Kurtosis"), r.Kurtosis.ToString("0.###") },
                    { getString("Lbl_MAD"), r.MAD.ToString("0.###") }
                }
            });

            // --------------------------------------------------
            // PLOTS GALLERY BLOCK
            // --------------------------------------------------
            if (bs.PlotImages != null && bs.PlotImages.Any())
            {
                model.Blocks.Add(new PlotGalleryBlock
                {
                    Title = getString("Rep_Title_DistributionPlots"),
                    Order = orderSequence++,
                    Plots = bs.PlotImages.Select(x => new ReportPlot
                    {
                        Title = getString("Rep_Plot_Histogram"),
                        ImageBytes = x
                    }).ToList()
                });
            }

            return model;
        }
    }
}