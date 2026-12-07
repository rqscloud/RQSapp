using System;
using System.Collections.Generic;
using System.Linq;
using ScottPlot;

namespace RQSapp.Helpers
{
    public class QuantileContributionOptions
    {
        public double[] QuantileContributions { get; set; }
        public string[] QuantileContributionLabels { get; set; }
    }

    public static class QuantileContributionPlotHelper
    {
        public static void Draw(
            ScottPlot.Plot plot,
            QuantileContributionOptions options)
        {
            // Data safety checks
            if (options.QuantileContributions == null ||
                options.QuantileContributionLabels == null ||
                options.QuantileContributions.Length == 0 ||
                options.QuantileContributionLabels.Length == 0 ||
                options.QuantileContributions.Length != options.QuantileContributionLabels.Length)
            {
                plot.Clear();
                return;
            }

            plot.Clear();

            // 1. Apply active theme frame (canvas background, grid lines, font styling)
            PlotStyleHelper.ApplyTheme(plot);

            // 2. Read Theme-aware Colors
            var textColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var contributionColor = PlotStyleHelper.GetScottPlotColor("PlotContributionColor", ScottPlot.Color.FromHex("#FF5555"));
            var barBorderColor = PlotStyleHelper.GetScottPlotColor("PlotContributionBorder", contributionColor);

            // Translucent bar fill (~55% opacity) for a sleek, layered look
            var barFillColor = contributionColor.WithAlpha(140);

            // 3. Compute total percentage and sort descending (highest contribution at top)
            double totalContribution = options.QuantileContributions.Sum();
            double scaleFactor = totalContribution > 0 ? totalContribution : 1.0;

            var sortedContributions = options.QuantileContributionLabels
                .Select((label, i) => new
                {
                    Label = label,
                    Percentage = (options.QuantileContributions[i] / scaleFactor) * 100
                })
                .OrderByDescending(x => x.Percentage)
                .ToList();

            double[] values = sortedContributions.Select(x => x.Percentage).ToArray();
            string[] labels = sortedContributions.Select(x => x.Label).ToArray();
            double[] positions = Enumerable.Range(0, values.Length).Select(x => (double)x).ToArray();

            // 4. Horizontal Bars Rendering
            var bars = plot.Add.Bars(positions, values);
            bars.Horizontal = true; // Invert axes: X = Values (%), Y = Positions

            foreach (var bar in bars.Bars)
            {
                bar.FillColor = barFillColor;
                bar.LineColor = barBorderColor;
                bar.LineWidth = 1.2f;
                bar.Size = 0.65;
                bar.Label = $"{bar.Value:F1}%";
            }

            // Category labels on the left Y-axis
            plot.Axes.Left.SetTicks(positions, labels);

            // Dynamic value label styling matching theme text colors
            bars.ValueLabelStyle.ForeColor = textColor;
            bars.ValueLabelStyle.Bold = true;
            bars.ValueLabelStyle.FontSize = 12;

            // 5. Titles & Axis Labels
            plot.Title("Quantile Contribution");
            plot.YLabel("Quantiles Elected");
            plot.XLabel("Contribution to RQS (%)");

            // 6. Viewport Boundaries
            plot.Axes.Margins(left: 0);

            double maxValue = values.Length > 0 ? values.Max() : 100.0;
            double xMaxWithPadding = maxValue > 0 ? maxValue * 1.18 : 100.0;

            plot.Axes.SetLimitsX(left: 0, right: xMaxWithPadding);
            plot.Axes.SetLimitsY(bottom: positions.Max() + 0.5, top: positions.Min() - 0.5);
        }
    }
}