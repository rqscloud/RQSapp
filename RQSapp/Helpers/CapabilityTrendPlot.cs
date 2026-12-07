using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public class CapabilityTrendOptions
    {
        public bool IsPpNormal { get; set; } = true;
        public bool IsPpkNormal { get; set; } = true;
        public bool ShowLimits { get; set; } = true;
        public bool ShowRecords { get; set; } = true;
        public bool ShowRegression { get; set; } = true;
        public bool ShowPrediction { get; set; } = true;

        public double CapabilityThreshold { get; set; } = 1.33;
        public double? Target { get; set; }

        // Base Color Overrides
        public ScottPlot.Color BaseFitColor { get; set; } = ScottPlot.Colors.SteelBlue;
        public ScottPlot.Color BaseUpperColor { get; set; } = ScottPlot.Colors.Blue;
        public ScottPlot.Color BaseLowerColor { get; set; } = ScottPlot.Colors.Magenta;
    }

    public static class CapabilityTrendPlotHelper
    {
        public static void PlotTrend(
            ScottPlot.Plot plot,
            ProcessTrendResult result,
            CapabilityTrendOptions options)
        {
            if (result == null) return;

            // 1. Apply Theme Styling
            PlotStyleHelper.ApplyTheme(plot);

            // Calculate per-index alpha transparency based on focus states
            float ppAlpha = options.IsPpNormal ? 1.0f : 0.20f;
            float ppkAlpha = options.IsPpkNormal ? 1.0f : 0.20f;

            var themeText = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var themeAccent = PlotStyleHelper.GetScottPlotColor("AccentColor", ScottPlot.Color.FromHex("#38BDF8"));
            var predictionThemeColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#F59E0B"));
            var thresholdThemeColor = PlotStyleHelper.GetScottPlotColor("PlotSpecLimit", ScottPlot.Color.FromHex("#EF4444"));

            ScottPlot.Color ppColor = PlotStyleHelper.GetScottPlotColor("PlotCpColor", ScottPlot.Color.FromHex("#0EA5E9"));
            ScottPlot.Color ppkColor = PlotStyleHelper.GetScottPlotColor("PlotCpkColor", ScottPlot.Color.FromHex("#EC4899"));

            DateTime predictionDate = result.MeanTrend?.PredictionDate ?? DateTime.Today;

            // 2. Render Ppk Prediction Band (Shaded Horizon) with Focus Alpha
            if (options.ShowLimits && result.UpperPpkPredictionBand.Any() && result.LowerPpkPredictionBand.Any())
            {
                double[] upperDates = result.UpperPpkPredictionBand.Select(x => x.Date.ToOADate()).ToArray();
                double[] upperValues = result.UpperPpkPredictionBand.Select(x => x.Value).ToArray();
                double[] lowerValues = result.LowerPpkPredictionBand.Select(x => x.Value).ToArray();

                float fillAlpha = options.IsPpkNormal ? 0.25f : 0.05f;
                float lineAlpha = options.IsPpkNormal ? 0.60f : 0.15f;

                var intervalFill = plot.Add.FillY(upperDates, lowerValues, upperValues);
                intervalFill.FillColor = themeAccent.WithAlpha(fillAlpha);
                intervalFill.LineColor = ScottPlot.Colors.Transparent;
                intervalFill.LegendText = "Ppk Prediction Band";

                var upperLine = plot.Add.ScatterLine(upperDates, upperValues);
                upperLine.LineWidth = 2.0f;
                upperLine.LineStyle.Pattern = LinePattern.Dashed;
                upperLine.LineColor = ppkColor.WithAlpha(lineAlpha);

                var lowerLine = plot.Add.ScatterLine(upperDates, lowerValues);
                lowerLine.LineWidth = 2.0f;
                lowerLine.LineStyle.Pattern = LinePattern.Dashed;
                lowerLine.LineColor = ppkColor.WithAlpha(lineAlpha);
            }

            // 3. Render Pp Series
            if (result.RawPpSeries.Any())
            {
                PlotIndexSeries(
                    plot,
                    indexName: "Pp",
                    rawSeries: result.RawPpSeries,
                    fittedLine: result.FittedPpLine,
                    predictedVal: result.PredictedPp,
                    predictionDate: predictionDate,
                    baseSeriesColor: ppColor,
                    predictionColor: predictionThemeColor,
                    textColor: themeText,
                    alignment: Alignment.LowerCenter,
                    alpha: ppAlpha,
                    options: options);
            }

            // 4. Render Ppk Series
            if (result.RawPpkSeries.Any())
            {
                PlotIndexSeries(
                    plot,
                    indexName: "Ppk",
                    rawSeries: result.RawPpkSeries,
                    fittedLine: result.FittedPpkLine,
                    predictedVal: result.PredictedPpk,
                    predictionDate: predictionDate,
                    baseSeriesColor: ppkColor,
                    predictionColor: predictionThemeColor,
                    textColor: themeText,
                    alignment: Alignment.UpperCenter,
                    alpha: ppkAlpha,
                    options: options);
            }

            // 5. Render Threshold Line & Target Line
            var allRawDates = new List<DateTime>();
            if (result.RawPpSeries != null) allRawDates.AddRange(result.RawPpSeries.Select(x => x.Date));
            if (result.RawPpkSeries != null) allRawDates.AddRange(result.RawPpkSeries.Select(x => x.Date));

            if (allRawDates.Any())
            {
                double minDate = allRawDates.Min().ToOADate();
                double maxDate = predictionDate.ToOADate();
                double[] dateSpan = new[] { minDate, maxDate };

                // Capability Threshold Line
                var thresholdLine = plot.Add.ScatterLine(dateSpan, new[] { options.CapabilityThreshold, options.CapabilityThreshold });
                thresholdLine.LineWidth = 2.0f;
                thresholdLine.LineStyle.Pattern = LinePattern.DenselyDashed;
                thresholdLine.LineColor = thresholdThemeColor.WithAlpha(0.85f);
                thresholdLine.LegendText = $"Threshold ({options.CapabilityThreshold:F2})";

                // Target Reference Line (If Specified)
                if (options.Target.HasValue)
                {
                    double targetVal = options.Target.Value;
                    var targetThemeColor = PlotStyleHelper.GetScottPlotColor("PlotMedianLine", ScottPlot.Color.FromHex("#F59E0B"));
                    var targetLine = plot.Add.ScatterLine(dateSpan, new[] { targetVal, targetVal });
                    targetLine.LineWidth = 1.8f;
                    targetLine.LineStyle.Pattern = LinePattern.Dotted;
                    targetLine.LineColor = targetThemeColor.WithAlpha(0.85f);
                    targetLine.LegendText = $"Target ({targetVal:F2})";
                }
            }

            plot.Title("Process Capability Trend (Pp / Ppk)");
            plot.XLabel("Date");
            plot.YLabel("Capability Index");
            plot.Axes.DateTimeTicksBottom();
            plot.ShowLegend(ScottPlot.Alignment.UpperLeft);
        }

        private static void PlotIndexSeries(
            ScottPlot.Plot plot,
            string indexName,
            List<TrendPoint> rawSeries,
            List<TrendPoint> fittedLine,
            double? predictedVal,
            DateTime predictionDate,
            ScottPlot.Color baseSeriesColor,
            ScottPlot.Color predictionColor,
            ScottPlot.Color textColor,
            Alignment alignment,
            float alpha,
            CapabilityTrendOptions options)
        {
            var seriesColor = baseSeriesColor.WithAlpha(alpha);
            var predColor = predictionColor.WithAlpha(alpha);
            var labelColor = textColor.WithAlpha(alpha);

            double[] rawX = rawSeries.Select(x => x.Date.ToOADate()).ToArray();
            double[] rawY = rawSeries.Select(x => x.Value).ToArray();

            double ySpan = rawY.Max() - rawY.Min();
            double baseOffset = ySpan > 0 ? ySpan * 0.04 : 0.03;
            double yOffset = (alignment == Alignment.UpperCenter) ? -baseOffset : baseOffset;

            // Historical Records
            if (options.ShowRecords && rawX.Length > 0)
            {
                var rawScatter = plot.Add.Scatter(rawX, rawY);
                rawScatter.MarkerSize = 11;
                rawScatter.Color = seriesColor;
                rawScatter.LegendText = $"{indexName} Records";

                var lastRecord = rawSeries.Last();
                string lastText = $"{indexName}: {lastRecord.Value:F3}\n({lastRecord.Date:yyyy-MM-dd})";

                var lastLabel = plot.Add.Text(lastText, lastRecord.Date.ToOADate(), lastRecord.Value + yOffset);
                lastLabel.LabelFontColor = labelColor;
                lastLabel.LabelFontSize = 12;
                lastLabel.LabelBold = true;
                lastLabel.LabelAlignment = alignment;
            }

            // Fitted Line
            if (options.ShowRegression && fittedLine.Any())
            {
                double[] fitX = fittedLine.Select(x => x.Date.ToOADate()).ToArray();
                double[] fitY = fittedLine.Select(x => x.Value).ToArray();

                var fitLinePlot = plot.Add.ScatterLine(fitX, fitY);
                fitLinePlot.LineWidth = 3.0f;
                fitLinePlot.LineColor = seriesColor;
                fitLinePlot.LegendText = $"{indexName} Regression";
            }

            // Prediction Point & Line
            if (options.ShowPrediction && predictedVal.HasValue && rawSeries.Any())
            {
                var lastPoint = rawSeries.Last();
                double lastX = lastPoint.Date.ToOADate();
                double predX = predictionDate.ToOADate();

                var projectionLine = plot.Add.ScatterLine(new[] { lastX, predX }, new[] { lastPoint.Value, predictedVal.Value });
                projectionLine.LineWidth = 3.0f;
                projectionLine.LineColor = predColor;
                projectionLine.LegendText = $"{indexName} Prediction";

                var predPoint = plot.Add.Scatter(new[] { predX }, new[] { predictedVal.Value });
                predPoint.MarkerSize = 13;
                predPoint.Color = predColor;

                string predText = $"{indexName}: {predictedVal.Value:F3}\n({predictionDate:yyyy-MM-dd})";

                var predLabel = plot.Add.Text(predText, predX, predictedVal.Value + yOffset);
                predLabel.LabelFontColor = labelColor;
                predLabel.LabelFontSize = 12;
                predLabel.LabelBold = true;
                predLabel.LabelAlignment = alignment;
            }
        }
    }
}