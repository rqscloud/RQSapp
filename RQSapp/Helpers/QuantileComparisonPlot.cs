using System;
using System.Collections.Generic;
using System.Linq;
using ScottPlot;

namespace RQSapp.Helpers
{
    public class QuantileComparisonOptions
    {
        public bool ShowReferenceDistribution { get; set; }
        public bool ShowComparisonDistribution { get; set; }
        public bool ShowDistributionsDiscrepancy { get; set; }

        public double[] QuantileLevelsPlot { get; set; }
        public double[] ReferenceQuantiles { get; set; }
        public double[] ComparisonQuantiles { get; set; }
    }

    public static class QuantileComparisonPlotHelper
    {
        public static void Draw(
            ScottPlot.Plot plot,
            QuantileComparisonOptions options)
        {
            // Data safety checks
            if (options.QuantileLevelsPlot == null || options.QuantileLevelsPlot.Length == 0 ||
                options.ReferenceQuantiles == null || options.ReferenceQuantiles.Length == 0 ||
                options.ComparisonQuantiles == null || options.ComparisonQuantiles.Length == 0)
            {
                plot.Clear();
                return;
            }

            plot.Clear();

            // 1. Apply active theme frame (canvas, text, grid)
            PlotStyleHelper.ApplyTheme(plot);

            // 2. Fetch theme-aware colors (preserves vibrant Orange/Cyan in Dark Mode)
            var refColor = PlotStyleHelper.GetScottPlotColor("PlotReferenceColor", ScottPlot.Color.FromHex("#FFA500"));
            var compColor = PlotStyleHelper.GetScottPlotColor("PlotComparisonColor", ScottPlot.Color.FromHex("#00FFFF"));
            var discrepancyColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#FF4444"));

            // Maintain faint, almost transparent background bars (~12% opacity)
            var refBarColor = refColor.WithAlpha(30);
            var compBarColor = compColor.WithAlpha(30);

            // 3. Dynamic X-Axis Ticks (e.g., P5, P10, P50, P95)
            string[] labels = options.QuantileLevelsPlot
                .Select(q => $"P{q * 100:0}")
                .ToArray();

            plot.Axes.Bottom.SetTicks(options.QuantileLevelsPlot, labels);

            const double barWidth = 0.055;
            const double offset = 0.025;

            // 4. Reference Distribution (Transparent Bars + Scatter Line)
            if (options.ShowReferenceDistribution)
            {
                double[] refBarPositions = options.QuantileLevelsPlot.Select(x => x - offset).ToArray();
                var refBars = plot.Add.Bars(refBarPositions, options.ReferenceQuantiles);
                foreach (var bar in refBars.Bars)
                {
                    bar.FillColor = refBarColor;
                    bar.LineColor = refBarColor;
                    bar.Size = barWidth;
                }

                var referenceCurve = plot.Add.Scatter(options.QuantileLevelsPlot, options.ReferenceQuantiles);
                referenceCurve.LegendText = "Reference";
                referenceCurve.LineWidth = 3;
                referenceCurve.LineColor = refColor;
                referenceCurve.MarkerColor = refColor;
                referenceCurve.MarkerSize = 8;
            }

            // 5. Comparison Distribution (Transparent Bars + Scatter Line)
            if (options.ShowComparisonDistribution)
            {
                double[] compBarPositions = options.QuantileLevelsPlot.Select(x => x + offset).ToArray();
                var compBars = plot.Add.Bars(compBarPositions, options.ComparisonQuantiles);
                foreach (var bar in compBars.Bars)
                {
                    bar.FillColor = compBarColor;
                    bar.LineColor = compBarColor;
                    bar.Size = barWidth;
                }

                var comparisonCurve = plot.Add.Scatter(options.QuantileLevelsPlot, options.ComparisonQuantiles);
                comparisonCurve.LegendText = "Comparison";
                comparisonCurve.LineWidth = 3;
                comparisonCurve.LineColor = compColor;
                comparisonCurve.MarkerColor = compColor;
                comparisonCurve.MarkerSize = 8;
            }

            // 6. Discrepancy Connectors (Vertical dashed lines between points)
            if (options.ShowDistributionsDiscrepancy)
            {
                for (int i = 0; i < options.QuantileLevelsPlot.Length; i++)
                {
                    var connector = plot.Add.Line(
                        options.QuantileLevelsPlot[i], options.ReferenceQuantiles[i],
                        options.QuantileLevelsPlot[i], options.ComparisonQuantiles[i]
                    );
                    connector.LineColor = discrepancyColor;
                    connector.LineWidth = 2;
                    connector.LinePattern = LinePattern.DenselyDashed;
                }
            }

            // 7. Labels, Viewport Padding & Legend
            plot.Title("Quantile Differences");
            plot.XLabel("Quantiles Selected");
            plot.YLabel("Difference");

            double minX = options.QuantileLevelsPlot.Min();
            double maxX = options.QuantileLevelsPlot.Max();
            double xPadding = (maxX - minX) * 0.1;

            double minY = Math.Min(options.ReferenceQuantiles.Min(), options.ComparisonQuantiles.Min());
            double maxY = Math.Max(options.ReferenceQuantiles.Max(), options.ComparisonQuantiles.Max());
            double yPadding = (maxY - minY) * 0.15;

            plot.Axes.SetLimitsX(minX - xPadding, maxX + xPadding);
            plot.Axes.SetLimitsY(minY - yPadding, maxY + yPadding);

            plot.ShowLegend(ScottPlot.Alignment.UpperRight);
        }
    }
}