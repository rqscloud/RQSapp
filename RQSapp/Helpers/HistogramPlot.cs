using ScottPlot;
using ScottPlot.Statistics;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public static class HistogramPlot
    {
        public static void Draw(
            ScottPlot.Plot plot,
            double[] values,
            HistogramOptions options)
        {
            if (values == null || values.Length == 0)
                return;

            plot.Clear();

            // Apply base theme frame styling
            PlotStyleHelper.ApplyTheme(plot);

            // Read Theme-based Colors with Fallbacks
            var barFillColor = PlotStyleHelper.GetScottPlotColor("PlotBarFill", ScottPlot.Color.FromHex("#1B4D4F"));
            var barBorderColor = PlotStyleHelper.GetScottPlotColor("PlotBarBorder", ScottPlot.Color.FromHex("#0B2021"));
            var kdeColor = PlotStyleHelper.GetScottPlotColor("PlotKdeLine", ScottPlot.Color.FromHex("#0284C7"));
            var normalColor = PlotStyleHelper.GetScottPlotColor("PlotNormalLine", ScottPlot.Color.FromHex("#15803D"));
            var meanColor = PlotStyleHelper.GetScottPlotColor("PlotMeanLine", ScottPlot.Color.FromHex("#B91C1C"));
            var medianColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#D97706"));
            var percentileColor = PlotStyleHelper.GetScottPlotColor("PlotPercentileLine", ScottPlot.Color.FromHex("#6B21A8"));
            var quartileColor = PlotStyleHelper.GetScottPlotColor("PlotQuartileLine", ScottPlot.Color.FromHex("#3730A3"));
            var specColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#991B1B"));

            double min = values.Min();
            double max = values.Max();

            if (min == max)
            {
                min -= 0.5;
                max += 0.5;
            }

            int binCount = PlotStyleHelper.CalculateHistogramBins(values);
            var histogram = Histogram.WithBinCount(binCount, min, max);
            histogram.AddRange(values);

            double binWidth = histogram.Bins.Length > 1
                ? histogram.Bins[1] - histogram.Bins[0]
                : (max - min) / 10;

            // 1. Draw Histogram Bars (Solid Green with Thick Distinct Separation Lines)
            var histPlot = plot.Add.Histogram(histogram);
            foreach (var bar in histPlot.Bars)
            {
                bar.FillColor = barFillColor;
                bar.LineColor = barBorderColor;
                bar.LineWidth = 2.5f; // Considerably thicker separation lines between bins
            }

            double maxPeakY = histogram.Counts.Any() ? histogram.Counts.Max() : 0.0;

            const int points = 200;
            double step = (max - min) / (points - 1);

            // 2. Draw Kernel Density Estimation (KDE)
            if (options.ShowKDE)
            {
                double[] kdeXs = new double[points];
                double[] kdeYs = new double[points];

                for (int i = 0; i < points; i++)
                {
                    double x = min + i * step;
                    kdeXs[i] = x;
                    kdeYs[i] = KernelDensity.Estimate(x, values) * values.Length * binWidth;
                }

                var kdeCurve = plot.Add.Scatter(kdeXs, kdeYs);
                kdeCurve.LegendText = "KDE";
                kdeCurve.LineWidth = 3f;
                kdeCurve.LineColor = kdeColor;
                kdeCurve.MarkerSize = 0;

                if (kdeYs.Length > 0) maxPeakY = Math.Max(maxPeakY, kdeYs.Max());
            }

            // 3. Draw Normal Distribution Curve
            if (options.ShowNormalDistribution && options.StandardDeviation > 0)
            {
                double[] normalXs = new double[points];
                double[] normalYs = new double[points];

                for (int i = 0; i < points; i++)
                {
                    double x = min + i * step;
                    normalXs[i] = x;

                    double z = (x - options.NormalDistributionMean) / options.StandardDeviation;
                    normalYs[i] = (Math.Exp(-0.5 * z * z) / (options.StandardDeviation * Math.Sqrt(2 * Math.PI)))
                                  * values.Length * binWidth;
                }

                var normalCurve = plot.Add.Scatter(normalXs, normalYs);
                normalCurve.LegendText = "Normal Dist.";
                normalCurve.LineWidth = 2.8f;
                normalCurve.LineColor = normalColor;
                normalCurve.MarkerSize = 0;
                normalCurve.LinePattern = LinePattern.DenselyDashed;

                if (normalYs.Length > 0) maxPeakY = Math.Max(maxPeakY, normalYs.Max());
            }

            // 4. Draw Central Tendency Lines (Solid Lines)
            DrawVerticalLine(plot, options.ShowMean, options.Mean, "Mean", 2.5f, meanColor, LinePattern.Solid);
            DrawVerticalLine(plot, options.ShowMedian, options.Median, "Median", 2.5f, medianColor, LinePattern.Solid);

            // 5. Draw Percentiles and Quartiles (Dashed Lines)
            DrawVerticalLine(plot, options.ShowQ1, options.Q1, "Q1", 1.8f, quartileColor, LinePattern.Dashed);
            DrawVerticalLine(plot, options.ShowQ3, options.Q3, "Q3", 1.8f, quartileColor, LinePattern.Dashed);
            DrawVerticalLine(plot, options.ShowP05, options.P05, "P05", 1.8f, percentileColor, LinePattern.Dotted);
            DrawVerticalLine(plot, options.ShowP95, options.P95, "P95", 1.8f, percentileColor, LinePattern.Dotted);

            // 6. Draw Specification Limits (LSL / USL)
            DrawSpecLimit(plot, options.ShowLSL, options.LSL, "LSL", specColor, maxPeakY);
            DrawSpecLimit(plot, options.ShowUSL, options.USL, "USL", specColor, maxPeakY);

            // 7. Calculate bounds and set padded axis limits
            var additionalX = new List<double>();
            if (options.ShowLSL) additionalX.Add(options.LSL);
            if (options.ShowUSL) additionalX.Add(options.USL);

            PlotStyleHelper.ApplyCustomPadding(plot, min, max, maxPeakY, additionalX);

            plot.ShowLegend(ScottPlot.Alignment.UpperRight);
        }

        private static void DrawVerticalLine(
            ScottPlot.Plot plot,
            bool condition,
            double value,
            string label,
            float width,
            ScottPlot.Color color,
            LinePattern pattern)
        {
            if (!condition) return;

            var line = plot.Add.VerticalLine(value);
            line.LegendText = label;
            line.LineWidth = width;
            line.LineColor = color;
            line.LinePattern = pattern;
        }

        private static void DrawSpecLimit(
            ScottPlot.Plot plot,
            bool condition,
            double value,
            string label,
            ScottPlot.Color color,
            double yMax)
        {
            if (!condition) return;

            var line = plot.Add.VerticalLine(value);
            line.LineWidth = 2.2f;
            line.LineColor = color;
            line.LinePattern = LinePattern.DenselyDashed;

            // Header text placement near top with matching canvas background
            var canvasBg = PlotStyleHelper.GetScottPlotColor("PlotDataBackground",
                           PlotStyleHelper.GetScottPlotColor("InnerCardBackground", ScottPlot.Colors.White));

            var text = plot.Add.Text(label, value, yMax * 1.05);
            text.LabelFontColor = color;
            text.LabelFontSize = 12;
            text.LabelBold = true;
            text.LabelAlignment = Alignment.LowerCenter;
            text.LabelBackgroundColor = canvasBg; // Matches Plot Inner Canvas
            text.LabelBorderColor = color;
            text.LabelBorderWidth = 1;
            text.LabelPadding = 3;
        }
    }

    public class HistogramOptions
    {
        public bool ShowMean { get; set; }
        public bool ShowMedian { get; set; }
        public bool ShowP05 { get; set; }
        public bool ShowP95 { get; set; }
        public bool ShowKDE { get; set; }
        public bool ShowLSL { get; set; }
        public bool ShowUSL { get; set; }
        public bool ShowNormalDistribution { get; set; }
        public bool ShowQ1 { get; set; }
        public bool ShowQ3 { get; set; }

        public double Mean { get; set; }
        public double Median { get; set; }
        public double P05 { get; set; }
        public double P95 { get; set; }
        public double LSL { get; set; }
        public double USL { get; set; }
        public double Q1 { get; set; }
        public double Q3 { get; set; }

        public double NormalDistributionMean { get; set; }
        public double StandardDeviation { get; set; }
    }
}