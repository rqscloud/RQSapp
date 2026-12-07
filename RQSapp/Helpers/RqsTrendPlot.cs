using System;
using System.Collections.Generic;
using System.Linq;
using ScottPlot;

namespace RQSapp.Helpers
{
    public class RqsTrendOptions
    {
        public bool ShowLimits { get; set; }
        public bool ShowRecords { get; set; }
        public bool ShowRegression { get; set; }
        public bool ShowPrediction { get; set; }
        public double RqsThreshold { get; set; }

        public ScottPlot.Color BaseFitColor { get; set; } = ScottPlot.Colors.SteelBlue;
        public ScottPlot.Color BaseUpperColor { get; set; } = ScottPlot.Colors.Blue;
        public ScottPlot.Color BaseLowerColor { get; set; } = ScottPlot.Colors.Magenta;
    }

    public static class RqsTrendPlotHelper
    {
        public static void PlotTrend(
            ScottPlot.Plot plot,
            dynamic trend,
            RqsTrendOptions options)
        {
            if (trend == null || trend.RawSeries == null || trend.RawSeries.Count == 0)
                return;

            plot.Clear();

            // 1. Apply active theme frame (canvas background, grid lines)
            PlotStyleHelper.ApplyTheme(plot);

            // 2. Fetch Theme-aware Colors
            var textColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var borderColor = PlotStyleHelper.GetScottPlotColor("BorderBrush", ScottPlot.Color.FromHex("#3F3F46"));
            var themeAccent = PlotStyleHelper.GetScottPlotColor("AccentColor", ScottPlot.Color.FromHex("#38BDF8"));
            var predictionThemeColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#F59E0B"));
            var thresholdThemeColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#EF4444"));

            ScottPlot.Color seriesFitColor = options.BaseFitColor;
            if (options.BaseFitColor == ScottPlot.Colors.SteelBlue)
            {
                seriesFitColor = PlotStyleHelper.GetScottPlotColor("PlotRqsColor", ScottPlot.Color.FromHex("#38BDF8"));
            }

            ScottPlot.Color unifiedSeriesColor = seriesFitColor;
            ScottPlot.Color predictionColor = predictionThemeColor;
            ScottPlot.Color upperColor = options.BaseUpperColor;
            ScottPlot.Color lowerColor = options.BaseLowerColor;
            ScottPlot.Color fillColor = themeAccent.WithAlpha(0.25f);

            // 3. Map Time Coordinates (OADate)
            var rawSeries = (IEnumerable<dynamic>)trend.RawSeries;
            var fittedLine = (IEnumerable<dynamic>)trend.FittedLine;
            var upperBand = (IEnumerable<dynamic>)trend.UpperPredictionBand;
            var lowerBand = (IEnumerable<dynamic>)trend.LowerPredictionBand;

            double[] rawX = rawSeries.Select(x => ((DateTime)x.Date).ToOADate()).ToArray();
            double[] rawY = rawSeries.Select(x => (double)x.Value).ToArray();
            double[] fitX = fittedLine.Select(x => ((DateTime)x.Date).ToOADate()).ToArray();
            double[] fitY = fittedLine.Select(x => (double)x.Value).ToArray();

            double[] upperValues = upperBand.Select(x => (double)x.Value).ToArray();
            double[] lowerValues = lowerBand.Select(x => (double)x.Value).ToArray();
            double[] upperDates = upperBand.Select(x => ((DateTime)x.Date).ToOADate()).ToArray();

            // Vertical offset to keep labels clear of data points
            double ySpan = rawY.Max() - rawY.Min();
            double yOffset = ySpan > 0 ? ySpan * 0.035 : 0.02;

            // 4. CONDITIONAL RENDERING

            // A. Shaded Prediction Bands & Limits
            if (options.ShowLimits && upperDates.Length > 0)
            {
                var intervalFill = plot.Add.FillY(upperDates, lowerValues, upperValues);
                intervalFill.FillColor = fillColor;
                intervalFill.LineColor = ScottPlot.Colors.Transparent;
                intervalFill.LegendText = "Prediction Band";

                var upperLine = plot.Add.ScatterLine(upperDates, upperValues);
                upperLine.LineWidth = 2.5f;
                upperLine.LineStyle.Pattern = LinePattern.Dashed;
                upperLine.LineColor = upperColor;

                var lowerLine = plot.Add.ScatterLine(upperDates, lowerValues);
                lowerLine.LineWidth = 2.5f;
                lowerLine.LineStyle.Pattern = LinePattern.Dashed;
                lowerLine.LineColor = lowerColor;
            }

            // B. Historical Raw Data Points & Last Value Label
            if (options.ShowRecords && rawX.Length > 0)
            {
                var rawScatter = plot.Add.Scatter(rawX, rawY);
                rawScatter.MarkerSize = 12;
                rawScatter.Color = unifiedSeriesColor;
                rawScatter.LegendText = "Historical Records";

                var lastRecord = rawSeries.Last();
                string lastRecordText = $"{lastRecord.Value:F4}\n({lastRecord.Date:yyyy-MM-dd})";

                var lastRecordLabel = plot.Add.Text(
                    lastRecordText,
                    ((DateTime)lastRecord.Date).ToOADate(),
                    (double)lastRecord.Value + yOffset
                );
                lastRecordLabel.LabelFontColor = textColor;
                lastRecordLabel.LabelFontSize = 13;
                lastRecordLabel.LabelBold = true;
                lastRecordLabel.LabelAlignment = Alignment.LowerCenter;
            }

            // C. Central Regression Line
            if (options.ShowRegression && fitX.Length > 0)
            {
                var fitLine = plot.Add.ScatterLine(fitX, fitY);
                fitLine.LineWidth = 3.5f;
                fitLine.LineColor = unifiedSeriesColor;
                fitLine.LegendText = "RQS Regression";
            }

            // D. Future Projections & Expected Prediction Point
            if (options.ShowPrediction && trend.PredictionPoint != null)
            {
                var lastPoint = rawSeries.Last();
                double lastPointX = ((DateTime)lastPoint.Date).ToOADate();
                double predPointX = ((DateTime)trend.PredictionPoint.Date).ToOADate();

                double[] projectionX = { lastPointX, predPointX };
                double[] projectionY = { (double)lastPoint.Value, (double)trend.PredictionPoint.Value };

                var projectionLine = plot.Add.ScatterLine(projectionX, projectionY);
                projectionLine.LineWidth = 3.5f;
                projectionLine.LineColor = predictionColor;
                projectionLine.LegendText = "Future Projection";

                var predPoint = plot.Add.Scatter(new[] { predPointX }, new[] { (double)trend.PredictionPoint.Value });
                predPoint.MarkerSize = 14;
                predPoint.Color = predictionColor;

                string predictionText = $"{trend.PredictionPoint.Value:F4}\n({trend.PredictionPoint.Date:yyyy-MM-dd})";

                var predLabel = plot.Add.Text(
                    predictionText,
                    predPointX,
                    (double)trend.PredictionPoint.Value + yOffset
                );
                predLabel.LabelFontColor = textColor;
                predLabel.LabelFontSize = 13;
                predLabel.LabelBold = true;
                predLabel.LabelAlignment = Alignment.LowerCenter;
            }

            // 5. RQS Critical Threshold Line
            if (rawX.Length > 0)
            {
                double startX = rawX.Min();
                double endX = trend.PredictionPoint != null
                    ? ((DateTime)trend.PredictionPoint.Date).ToOADate()
                    : rawX.Max();

                double[] thresholdX = { startX, endX };
                double[] thresholdY = { options.RqsThreshold, options.RqsThreshold };

                var thresholdLine = plot.Add.ScatterLine(thresholdX, thresholdY);
                thresholdLine.LineWidth = 2.0f;
                thresholdLine.LineStyle.Pattern = LinePattern.DenselyDashed;
                thresholdLine.LineColor = thresholdThemeColor;
                thresholdLine.LegendText = $"Threshold ({options.RqsThreshold:F2})";
            }

            // 6. Titles & Explicit Axis Labels
            plot.Title("RQS Trend");
            plot.XLabel("Date");
            plot.YLabel("RQS Value");

            // 7. Configure DateTime Bottom Axis FIRST, then apply theme color styles
            plot.Axes.DateTimeTicksBottom();

            // Re-apply theme text and border colors to Bottom Axis Ticks & Label
            plot.Axes.Bottom.TickLabelStyle.ForeColor = textColor;
            plot.Axes.Bottom.TickLabelStyle.FontSize = 12;
            plot.Axes.Bottom.TickLabelStyle.Bold = true;
            plot.Axes.Bottom.FrameLineStyle.Color = borderColor;
            plot.Axes.Bottom.MajorTickStyle.Color = borderColor;
            plot.Axes.Bottom.MinorTickStyle.Color = borderColor;
            plot.Axes.Bottom.Label.ForeColor = textColor;
            plot.Axes.Bottom.Label.FontSize = 13;
            plot.Axes.Bottom.Label.Bold = true;

            // Display Legend
            plot.ShowLegend(ScottPlot.Alignment.UpperLeft);
        }
    }
}