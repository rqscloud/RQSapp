using ScottPlot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public class CapabilityScaleOptions
    {
        // Short-Term Process Capability
        public bool ShowCp { get; set; } = true;
        public double Cp { get; set; }

        public bool ShowCpk { get; set; } = true;
        public double Cpk { get; set; }

        // Long-Term Process Performance
        public bool ShowPp { get; set; } = false;
        public double Pp { get; set; }

        public bool ShowPpk { get; set; } = false;
        public double Ppk { get; set; }

        // Styling Toggle (Maintained for backwards compatibility; PlotStyleHelper handles auto-theme)
        public bool IsDarkTheme { get; set; } = true;
    }

    public static class CapabilityScalePlot
    {
        public static void Draw(ScottPlot.Plot plot, CapabilityScaleOptions options)
        {
            plot.Clear();

            bool hasShortTerm = (options.ShowCp && options.Cp > 0) || (options.ShowCpk && options.Cpk > 0);
            bool hasLongTerm = (options.ShowPp && options.Pp > 0) || (options.ShowPpk && options.Ppk > 0);

            if (!hasShortTerm && !hasLongTerm)
                return;

            // 1. Apply active WPF XAML dynamic theme frame
            PlotStyleHelper.ApplyTheme(plot);

            // 2. Read Theme-Aware Palette Colors
            var textColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var axisColor = PlotStyleHelper.GetScottPlotColor("TextSecondary", ScottPlot.Color.FromHex("#77756F"));
            var thresholdColor = PlotStyleHelper.GetScottPlotColor("BorderBrush", ScottPlot.Color.FromHex("#3F3F46"));
            var canvasBg = PlotStyleHelper.GetScottPlotColor("PlotDataBackground",
                           PlotStyleHelper.GetScottPlotColor("InnerCardBackground", ScottPlot.Color.FromHex("#18181B")));

            // Distinct Track Colors for Short-Term vs Long-Term Metrics
            var shortTermColor = PlotStyleHelper.GetScottPlotColor("PlotCpColor", ScottPlot.Color.FromHex("#38BDF8"));
            var longTermColor = PlotStyleHelper.GetScottPlotColor("PlotPercentileLine", ScottPlot.Color.FromHex("#C084FC"));

            plot.Axes.Left.IsVisible = false;
            plot.HideGrid();

            // Bottom Axis Tick Label Styling (Scaled 1.5x: 11 -> 16.5)
            plot.Axes.Bottom.FrameLineStyle.Color = thresholdColor;
            plot.Axes.Bottom.TickLabelStyle.FontSize = 16.5f;
            plot.Axes.Bottom.TickLabelStyle.ForeColor = axisColor;
            plot.Axes.Bottom.TickLabelStyle.Bold = true;

            // 3. Render Benchmark Thresholds (0.77, 1.00, 1.33, 1.67, 2.00)
            double[] thresholds = { 0.77, 1.00, 1.33, 1.67, 2.00 };

            foreach (var t in thresholds)
            {
                var vline = plot.Add.VerticalLine(t);
                vline.LineColor = thresholdColor.WithAlpha(0.6f);
                vline.LinePattern = LinePattern.Dotted;
                vline.LineWidth = 2.0f;

                // Threshold label scaled 1.5x (11 -> 16.5)
                var thresholdText = plot.Add.Text(t.ToString("0.00"), t, 2.80);
                thresholdText.LabelFontSize = 16.5f;
                thresholdText.LabelBold = true;
                thresholdText.LabelFontColor = axisColor;
                thresholdText.LabelAlignment = Alignment.UpperCenter;
            }

            // 4. Determine Y-Axis Lane Positions
            double shortTermY = hasLongTerm ? 2.0 : 1.5;
            double longTermY = 1.0;

            // 5. Draw Short-Term Capability Track (Cp & Cpk)
            if (hasShortTerm)
            {
                DrawTrack(
                    plot,
                    yPos: shortTermY,
                    val1: options.Cpk, show1: options.ShowCpk, label1: "Cpk",
                    val2: options.Cp, show2: options.ShowCp, label2: "Cp",
                    trackColor: shortTermColor,
                    canvasBg: canvasBg
                );
            }

            // 6. Draw Long-Term Performance Track (Pp & Ppk)
            if (hasLongTerm)
            {
                DrawTrack(
                    plot,
                    yPos: longTermY,
                    val1: options.Ppk, show1: options.ShowPpk, label1: "Ppk",
                    val2: options.Pp, show2: options.ShowPp, label2: "Pp",
                    trackColor: longTermColor,
                    canvasBg: canvasBg
                );
            }

            // 7. Dynamic Viewport Calculations
            var allBounds = new List<double>(thresholds);
            if (options.ShowCp && options.Cp > 0) allBounds.Add(options.Cp);
            if (options.ShowCpk && options.Cpk > 0) allBounds.Add(options.Cpk);
            if (options.ShowPp && options.Pp > 0) allBounds.Add(options.Pp);
            if (options.ShowPpk && options.Ppk > 0) allBounds.Add(options.Ppk);

            double xMinBase = allBounds.Min();
            double xMaxBase = allBounds.Max();
            double xRange = xMaxBase - xMinBase;
            if (xRange == 0) xRange = 1.0;

            plot.Axes.SetLimitsX(xMinBase - (xRange * 0.12), xMaxBase + (xRange * 0.12));
            plot.Axes.SetLimitsY(0.2, 3.3); // Expanded vertical limits to fit larger fonts
        }

        private static void DrawTrack(
            ScottPlot.Plot plot,
            double yPos,
            double val1, bool show1, string label1,
            double val2, bool show2, string label2,
            ScottPlot.Color trackColor,
            ScottPlot.Color canvasBg)
        {
            bool valid1 = show1 && val1 > 0;
            bool valid2 = show2 && val2 > 0;

            // Connecting off-centering bar between metric 1 and metric 2
            if (valid1 && valid2)
            {
                double minVal = Math.Min(val1, val2);
                double maxVal = Math.Max(val1, val2);

                var gapBar = plot.Add.Line(minVal, yPos, maxVal, yPos);
                gapBar.LineWidth = 7; // Scaled up bar thickness
                gapBar.Color = trackColor.WithAlpha(0.35f);
            }

            // Label collision prevention check: if markers are within 0.12 of each other, stagger text vertical offsets
            bool closeOverlap = valid1 && valid2 && Math.Abs(val1 - val2) < 0.12;

            if (valid1)
            {
                bool placeAbove = !closeOverlap || val1 >= val2;
                double yOffset = placeAbove ? 0.32 : -0.36; // Adjusted offsets for larger markers & text
                Alignment align = placeAbove ? Alignment.LowerCenter : Alignment.UpperCenter;

                AddMarkerAndLabel(plot, val1, yPos, $"{label1}: {val1:F2}", trackColor, canvasBg, yOffset, align);
            }

            if (valid2)
            {
                bool placeAbove = !closeOverlap || val2 > val1;
                double yOffset = placeAbove ? 0.32 : -0.36; // Adjusted offsets for larger markers & text
                Alignment align = placeAbove ? Alignment.LowerCenter : Alignment.UpperCenter;

                AddMarkerAndLabel(plot, val2, yPos, $"{label2}: {val2:F2}", trackColor, canvasBg, yOffset, align);
            }
        }

        private static void AddMarkerAndLabel(
            ScottPlot.Plot plot,
            double x,
            double y,
            string text,
            ScottPlot.Color color,
            ScottPlot.Color canvasBg,
            double yOffset,
            Alignment alignment)
        {
            var marker = plot.Add.Marker(x, y);
            marker.MarkerStyle.Shape = MarkerShape.FilledCircle;
            marker.MarkerStyle.Size = 16; // Scaled 1.6x (10 -> 16)
            marker.MarkerStyle.FillColor = color;
            marker.MarkerStyle.LineColor = canvasBg;
            marker.MarkerStyle.LineWidth = 2.0f;

            var label = plot.Add.Text(text, x, y + yOffset);
            label.LabelFontSize = 18; // Scaled 1.5x (12 -> 18)
            label.LabelBold = true;
            label.LabelFontColor = color;
            label.LabelAlignment = alignment;
        }
    }
}