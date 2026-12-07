using ScottPlot;
using RQSapp.Core.Models;
using RQSapp.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public static class ComponentsOfVariationPlot
    {
        public static void Render(Plot plot, GageRrResult result)
        {
            plot.Clear();

            if (result?.VarianceComponents == null || !result.VarianceComponents.Any())
                return;

            // 1. Extract Target Rows
            var grrRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Contains("Gage R&R") || r.Source.Contains("Gage RR"));
            var repRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Contains("Repeatability"));
            var repdRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Contains("Reproducibility"));
            var ptpRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Contains("Part"));

            var components = new[]
            {
                ("Total Gage R&R", grrRow),
                ("Repeatability", repRow),
                ("Reproducibility", repdRow),
                ("Part-to-Part", ptpRow)
            };

            var contribBars = new List<Bar>();
            var studyVarBars = new List<Bar>();
            var tickLabels = new List<string>();
            var tickPositions = new List<double>();

            const double groupSpacing = 1.0;
            const double barWidth = 0.30;
            const double barOffset = 0.17;

            // Theme-compatible bar palette
            ScottPlot.Color contribColor = ScottPlot.Color.FromHex("#3B82F6"); // Blue
            ScottPlot.Color studyVarColor = ScottPlot.Color.FromHex("#F59E0B"); // Amber/Orange

            double maxYValue = 100.0;

            for (int i = 0; i < components.Length; i++)
            {
                double centerPos = i * groupSpacing;
                var (label, row) = components[i];

                double contribVal = row?.PercentContribution ?? 0.0;
                double studyVarVal = row?.PercentStudyVar ?? 0.0;

                maxYValue = Math.Max(maxYValue, Math.Max(contribVal, studyVarVal));

                // % Contribution Bar (σ²)
                contribBars.Add(new Bar
                {
                    Position = centerPos - barOffset,
                    Value = contribVal,
                    Size = barWidth,
                    FillColor = contribColor,
                    ValueLabel = $"{contribVal:F1}%"
                });

                // % Study Var Bar (σ)
                studyVarBars.Add(new Bar
                {
                    Position = centerPos + barOffset,
                    Value = studyVarVal,
                    Size = barWidth,
                    FillColor = studyVarColor,
                    ValueLabel = $"{studyVarVal:F1}%"
                });

                tickPositions.Add(centerPos);
                tickLabels.Add(label);
            }

            // 2. Add Bar Series to ScottPlot 5
            var contribPlot = plot.Add.Bars(contribBars);
            contribPlot.LegendText = "% Contribution (Variance σ²)";
            contribPlot.Color = contribColor;

            var studyVarPlot = plot.Add.Bars(studyVarBars);
            studyVarPlot.LegendText = "% Study Var (Std Dev σ)";
            studyVarPlot.Color = studyVarColor;

            // 3. Configure Value Labels
            var textColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);

            contribPlot.ValueLabelStyle.FontSize = 11;
            contribPlot.ValueLabelStyle.Bold = true;
            contribPlot.ValueLabelStyle.ForeColor = textColor;

            studyVarPlot.ValueLabelStyle.FontSize = 11;
            studyVarPlot.ValueLabelStyle.Bold = true;
            studyVarPlot.ValueLabelStyle.ForeColor = textColor;

            // 4. Configure Axes
            plot.Title("Components of Variation");
            plot.Axes.Left.Label.Text = "Percent (%)";

            // Set Custom X Category Ticks
            plot.Axes.Bottom.SetTicks(tickPositions.ToArray(), tickLabels.ToArray());

            // Set Axis Boundaries with Padding
            double xMin = -0.6;
            double xMax = (components.Length - 1) * groupSpacing + 0.6;
            double yMax = maxYValue * 1.18; // Leave 18% head space above highest bar for percentage text
            plot.Axes.SetLimits(xMin, xMax, 0, yMax);

            // 5. Apply Theme Styling & Legend
            PlotStyleHelper.ApplyTheme(plot);

            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperRight;
        }
    }
}