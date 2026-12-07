using System;
using System.Collections.Generic;
using System.Linq;
using ScottPlot;

namespace RQSapp.Helpers
{
    public class PositionIndicatorOptions
    {
        public double LSL { get; set; }
        public double USL { get; set; }

        public bool ShowQ1 { get; set; }
        public double Q1 { get; set; }

        public bool ShowMean { get; set; }
        public double Mean { get; set; }

        public bool ShowLine { get; set; }
        public bool ShowMedian { get; set; }
        public double Median { get; set; }

        public bool ShowQ3 { get; set; }
        public double Q3 { get; set; }
    }

    public static class PositionIndicatorPlot
    {
        public static void Draw(ScottPlot.Plot plot, PositionIndicatorOptions options)
        {
            if (options.LSL == 0 && options.USL == 0)
            {
                plot.Clear();
                return;
            }

            plot.Clear();

            // 1. Apply Base Theme & Pull Colors Dynamic from WPF ResourceDictionaries
            PlotStyleHelper.ApplyTheme(plot);

            var barFillColor = PlotStyleHelper.GetScottPlotColor("PlotBarFill", ScottPlot.Color.FromHex("#1B4D4F"));
            var barBorderColor = PlotStyleHelper.GetScottPlotColor("PlotBarBorder", ScottPlot.Color.FromHex("#0B2021"));
            var meanColor = PlotStyleHelper.GetScottPlotColor("PlotMeanLine", ScottPlot.Color.FromHex("#B91C1C"));
            var medianColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#D97706"));
            var quartileColor = PlotStyleHelper.GetScottPlotColor("PlotQuartileLine", ScottPlot.Color.FromHex("#3730A3"));
            var specColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#991B1B"));
            var canvasBg = PlotStyleHelper.GetScottPlotColor("PlotDataBackground",
                           PlotStyleHelper.GetScottPlotColor("InnerCardBackground", ScottPlot.Colors.White));

            // 2. Geometry Setup (Tight Y-Limits for Stretched Vertical Boxplot Height)
            double yCenter = 0;
            double boxHalfHeight = 0.45;
            double whiskerCapHeight = 0.25;

            double qMin = (options.ShowQ1 && options.ShowQ3) ? Math.Min(options.Q1, options.Q3) : options.LSL;
            double qMax = (options.ShowQ1 && options.ShowQ3) ? Math.Max(options.Q1, options.Q3) : options.USL;

            // 3. Specification Limits (LSL / USL Boundaries)
            DrawSpecLimit(plot, options.LSL, "LSL", specColor, canvasBg);
            DrawSpecLimit(plot, options.USL, "USL", specColor, canvasBg);

            // 4. Whisker Lines & End-Caps (Thickened Stroke)
            var leftWhisker = plot.Add.Line(options.LSL, yCenter, qMin, yCenter);
            leftWhisker.LineStyle.Color = quartileColor;
            leftWhisker.LineStyle.Width = 3f;
            leftWhisker.LineStyle.Pattern = LinePattern.Dashed;

            var rightWhisker = plot.Add.Line(qMax, yCenter, options.USL, yCenter);
            rightWhisker.LineStyle.Color = quartileColor;
            rightWhisker.LineStyle.Width = 3f;
            rightWhisker.LineStyle.Pattern = LinePattern.Dashed;

            var capLeft = plot.Add.Line(options.LSL, -whiskerCapHeight, options.LSL, whiskerCapHeight);
            capLeft.LineStyle.Color = quartileColor;
            capLeft.LineStyle.Width = 3.5f;

            var capRight = plot.Add.Line(options.USL, -whiskerCapHeight, options.USL, whiskerCapHeight);
            capRight.LineStyle.Color = quartileColor;
            capRight.LineStyle.Width = 3.5f;

            // 5. Interquartile Range (IQR Box: Q1 to Q3)
            if (options.ShowQ1 && options.ShowQ3)
            {
                var box = plot.Add.Rectangle(qMin, qMax, yCenter - boxHalfHeight, yCenter + boxHalfHeight);
                box.FillStyle.Color = barFillColor;
                box.LineStyle.Color = barBorderColor;
                box.LineStyle.Width = 3.5f; // Thicker boxplot perimeter

                AddLabel(plot, "Q1", options.Q1, yCenter + boxHalfHeight + 0.15, quartileColor, Alignment.LowerCenter, canvasBg);
                AddLabel(plot, "Q3", options.Q3, yCenter + boxHalfHeight + 0.15, quartileColor, Alignment.LowerCenter, canvasBg);
            }

            // 6. Median Line inside Box (Extra Bold)
            if (options.ShowMedian)
            {
                var medLine = plot.Add.Line(options.Median, yCenter - boxHalfHeight, options.Median, yCenter + boxHalfHeight);
                medLine.LineStyle.Width = 5f;
                medLine.LineStyle.Color = medianColor;

                AddLabel(plot, "Median", options.Median, yCenter - boxHalfHeight - 0.15, medianColor, Alignment.UpperCenter, canvasBg);
            }

            // 7. Mean Indicator (Large Diamond Marker)
            if (options.ShowMean)
            {
                var meanMarker = plot.Add.Marker(options.Mean, yCenter);
                meanMarker.MarkerStyle.Shape = MarkerShape.OpenDiamond;
                meanMarker.MarkerStyle.Size = 16;
                meanMarker.MarkerStyle.FillColor = meanColor;
                meanMarker.MarkerStyle.LineColor = meanColor;
                meanMarker.MarkerStyle.LineWidth = 3f;

                AddLabel(plot, "Mean", options.Mean, yCenter - boxHalfHeight - 0.40, meanColor, Alignment.UpperCenter, canvasBg);
            }

            // 8. Auto-Scaling Horizontal Bounds & Stretched Vertical Bounds
            var xValues = new List<double> { options.LSL, options.USL };
            if (options.ShowQ1) xValues.Add(options.Q1);
            if (options.ShowQ3) xValues.Add(options.Q3);
            if (options.ShowMean) xValues.Add(options.Mean);
            if (options.ShowMedian) xValues.Add(options.Median);

            double xMin = xValues.Min();
            double xMax = xValues.Max();
            double xRange = (xMax - xMin == 0) ? 1.0 : xMax - xMin;

            plot.Axes.SetLimits(xMin - (xRange * 0.12), xMax + (xRange * 0.12), -1.2, 1.2);
        }

        private static void DrawSpecLimit(
            ScottPlot.Plot plot,
            double xVal,
            string label,
            ScottPlot.Color specColor,
            ScottPlot.Color canvasBg)
        {
            var line = plot.Add.Line(xVal, -0.9, xVal, 0.9);
            line.LineStyle.Width = 3.5f; // Thicker spec limit lines
            line.LineStyle.Color = specColor;
            line.LineStyle.Pattern = LinePattern.DenselyDashed;

            AddLabel(plot, label, xVal, 0.95, specColor, Alignment.LowerCenter, canvasBg, fontSize: 13, isBold: true);
        }

        private static void AddLabel(
            ScottPlot.Plot plot,
            string text,
            double x,
            double y,
            ScottPlot.Color color,
            Alignment alignment,
            ScottPlot.Color canvasBg,
            float fontSize = 11,
            bool isBold = false)
        {
            var label = plot.Add.Text(text, x, y);
            label.LabelStyle.ForeColor = color;
            label.LabelStyle.FontSize = fontSize;
            label.LabelStyle.Alignment = alignment;
            label.LabelStyle.Bold = isBold;
            label.LabelStyle.BackgroundColor = canvasBg;
            label.LabelStyle.Padding = 2;
        }
    }
}