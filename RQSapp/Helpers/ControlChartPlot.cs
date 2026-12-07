using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public class ControlChartOptions
    {
        public bool ShowControlLimits { get; set; } = true;  // Dynamic ±3 StdDev
        public bool ShowProcessMean { get; set; } = true;    // Dynamic Center Line
        public bool ShowSpecLimits { get; set; } = true;     // Fixed LSL / USL
        public bool ShowTarget { get; set; } = true;         // Target Value
    }

    public static class ControlChartPlotHelper
    {
        public static void Draw(
            ScottPlot.Plot plot,
            ProcessTrendResult result,
            ControlChartOptions options)
        {
            if (result == null) return;

            plot.Clear();

            // 1. Apply Theme
            PlotStyleHelper.ApplyTheme(plot);

            // 2. Resolve Palette Colors
            var textColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var borderColor = PlotStyleHelper.GetScottPlotColor("BorderBrush", ScottPlot.Color.FromHex("#3F3F46"));
            var meanColor = PlotStyleHelper.GetScottPlotColor("PlotMeanLine", ScottPlot.Color.FromHex("#38BDF8"));
            var controlLimitColor = PlotStyleHelper.GetScottPlotColor("PlotPercentileLine", ScottPlot.Color.FromHex("#A78BFA"));
            var specColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#EF4444"));
            var targetColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#F59E0B"));

            var fillBandColor = controlLimitColor.WithAlpha(0.18f);

            // 3. Extract Time-Series Collections
            var meanSeries = result.ProcessMeanSeries;
            var uclSeries = result.UpperProcessBehaviorSeries;
            var lclSeries = result.LowerProcessBehaviorSeries;

            if (meanSeries == null || !meanSeries.Any()) return;

            double[] meanX = meanSeries.Select(x => x.Date.ToOADate()).ToArray();
            double[] meanY = meanSeries.Select(x => x.Value).ToArray();

            double[] uclX = uclSeries.Select(x => x.Date.ToOADate()).ToArray();
            double[] uclY = uclSeries.Select(x => x.Value).ToArray();
            double[] lclY = lclSeries.Select(x => x.Value).ToArray();

            // 4. Conditional Rendering

            // A. Dynamic Control Limits Band (UCL / LCL: ±3 StdDev)
            if (options.ShowControlLimits && uclX.Length > 0 && uclY.Length == lclY.Length)
            {
                var fillBand = plot.Add.FillY(uclX, lclY, uclY);
                fillBand.FillColor = fillBandColor;
                fillBand.LineColor = ScottPlot.Colors.Transparent;
                fillBand.LegendText = "Control Region (±3σ)";

                var uclLine = plot.Add.ScatterLine(uclX, uclY);
                uclLine.LineWidth = 2.2f;
                uclLine.LineStyle.Pattern = LinePattern.Dashed;
                uclLine.LineColor = controlLimitColor;
                uclLine.LegendText = "+3σ (UCL)";

                var lclLine = plot.Add.ScatterLine(uclX, lclY);
                lclLine.LineWidth = 2.2f;
                lclLine.LineStyle.Pattern = LinePattern.Dashed;
                lclLine.LineColor = controlLimitColor;
                lclLine.LegendText = "-3σ (LCL)";
            }

            // B. Dynamic Process Mean Center Line & Points
            if (options.ShowProcessMean && meanX.Length > 0)
            {
                var meanScatter = plot.Add.Scatter(meanX, meanY);
                meanScatter.LineWidth = 3.0f;
                meanScatter.MarkerSize = 9;
                meanScatter.Color = meanColor;
                meanScatter.LegendText = "Process Mean";

                var lastRecord = meanSeries.Last();
                double ySpan = meanY.Length > 1 ? meanY.Max() - meanY.Min() : 1.0;
                double yOffset = ySpan > 0 ? ySpan * 0.03 : 0.01;

                string lastLabelText = $"Mean: {lastRecord.Value:F4}\n({lastRecord.Date:yyyy-MM-dd})";

                var lastLabel = plot.Add.Text(
                    lastLabelText,
                    lastRecord.Date.ToOADate(),
                    lastRecord.Value + yOffset
                );
                lastLabel.LabelFontColor = textColor;
                lastLabel.LabelFontSize = 12;
                lastLabel.LabelBold = true;
                lastLabel.LabelAlignment = Alignment.LowerCenter;
            }

            // C. Fixed Specification Limits (LSL / USL)
            if (options.ShowSpecLimits && meanX.Length > 0)
            {
                double startX = meanX.Min();
                double endX = meanX.Max();

                if (result.USL.HasValue)
                {
                    double uslVal = result.USL.Value;
                    var uslLine = plot.Add.ScatterLine(new[] { startX, endX }, new[] { uslVal, uslVal });
                    uslLine.LineWidth = 2.5f;
                    uslLine.LineStyle.Pattern = LinePattern.DenselyDashed;
                    uslLine.LineColor = specColor;
                    uslLine.LegendText = $"USL ({uslVal:F2})";
                }

                if (result.LSL.HasValue)
                {
                    double lslVal = result.LSL.Value;
                    var lslLine = plot.Add.ScatterLine(new[] { startX, endX }, new[] { lslVal, lslVal });
                    lslLine.LineWidth = 2.5f;
                    lslLine.LineStyle.Pattern = LinePattern.DenselyDashed;
                    lslLine.LineColor = specColor;
                    lslLine.LegendText = $"LSL ({lslVal:F2})";
                }
            }

            // D. Process Target Line
            if (options.ShowTarget && result.Target.HasValue && meanX.Length > 0)
            {
                double targetVal = result.Target.Value;
                double startX = meanX.Min();
                double endX = meanX.Max();

                var targetLine = plot.Add.ScatterLine(new[] { startX, endX }, new[] { targetVal, targetVal });
                targetLine.LineWidth = 1.8f;
                targetLine.LineStyle.Pattern = LinePattern.Dotted;
                targetLine.LineColor = targetColor;
                targetLine.LegendText = $"Target ({targetVal:F2})";
            }

            // 5. Titles & Explicit Axis Descriptions
            plot.Title("Process Behavior / Control Chart");
            plot.XLabel("Date");
            plot.YLabel("Measurement Value");

            // 6. Configure Time-Based Axis Ticks
            plot.Axes.DateTimeTicksBottom();

            plot.Axes.Bottom.TickLabelStyle.ForeColor = textColor;
            plot.Axes.Bottom.TickLabelStyle.FontSize = 12;
            plot.Axes.Bottom.TickLabelStyle.Bold = true;
            plot.Axes.Bottom.FrameLineStyle.Color = borderColor;
            plot.Axes.Bottom.MajorTickStyle.Color = borderColor;
            plot.Axes.Bottom.MinorTickStyle.Color = borderColor;
            plot.Axes.Bottom.Label.ForeColor = textColor;
            plot.Axes.Bottom.Label.FontSize = 13;
            plot.Axes.Bottom.Label.Bold = true;

            plot.ShowLegend(ScottPlot.Alignment.UpperLeft);
        }
    }
}