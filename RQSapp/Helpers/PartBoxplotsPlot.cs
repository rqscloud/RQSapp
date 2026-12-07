using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public static class PartBoxplotsPlot
    {
        public static void Render(Plot plot, GageRrResult result, HashSet<string>? selectedOperators = null)
        {
            plot.Clear();

            if (result?.BoxPlotData == null || !result.BoxPlotData.Any())
                return;

            var boxData = result.BoxPlotData;
            var filteredBoxData = selectedOperators != null && selectedOperators.Any()
                ? boxData.Where(b => selectedOperators.Contains(b.Operator)).ToList()
                : boxData.ToList();

            if (!filteredBoxData.Any())
                return;

            var distinctParts = boxData.Select(b => b.Part).Distinct().ToList();
            var allOperators = boxData.Select(b => b.Operator).Distinct().ToList();
            var visibleOperators = filteredBoxData.Select(b => b.Operator).Distinct().ToList();

            ScottPlot.Color[] operatorColors = new[]
            {
                ScottPlot.Color.FromHex("#3B82F6"), // Blue
                ScottPlot.Color.FromHex("#10B981"), // Emerald Green
                ScottPlot.Color.FromHex("#F59E0B"), // Amber
                ScottPlot.Color.FromHex("#8B5CF6"), // Purple
                ScottPlot.Color.FromHex("#EC4899")  // Pink
            };

            int numOps = visibleOperators.Count;
            double opSpacing = 0.22;

            double yMinData = double.MaxValue;
            double yMaxData = double.MinValue;
            double xMinData = double.MaxValue;
            double xMaxData = double.MinValue;

            var xTickPositions = new List<double>();
            var xTickLabels = new List<string>();

            for (int pIdx = 0; pIdx < distinctParts.Count; pIdx++)
            {
                xTickPositions.Add(pIdx);
                xTickLabels.Add(distinctParts[pIdx]);
            }

            for (int opIdx = 0; opIdx < numOps; opIdx++)
            {
                var opName = visibleOperators[opIdx];
                var opBoxes = new List<Box>();

                int globalOpIdx = allOperators.IndexOf(opName);
                var opColor = operatorColors[(globalOpIdx >= 0 ? globalOpIdx : opIdx) % operatorColors.Length];

                double offset = (opIdx - (numOps - 1) / 2.0) * opSpacing;

                for (int pIdx = 0; pIdx < distinctParts.Count; pIdx++)
                {
                    string partName = distinctParts[pIdx];
                    var stats = filteredBoxData.FirstOrDefault(b => b.Operator == opName && b.Part == partName);

                    if (stats == null) continue;

                    double xPos = pIdx + offset;
                    xMinData = Math.Min(xMinData, xPos);
                    xMaxData = Math.Max(xMaxData, xPos);

                    yMinData = Math.Min(yMinData, stats.Min);
                    yMaxData = Math.Max(yMaxData, stats.Max);

                    var box = new Box
                    {
                        Position = xPos,
                        BoxMin = stats.Q1,
                        BoxMiddle = stats.Median,
                        BoxMax = stats.Q3,
                        WhiskerMin = stats.WhiskerMin,
                        WhiskerMax = stats.WhiskerMax
                    };

                    opBoxes.Add(box);

                    foreach (var outlier in stats.Outliers)
                    {
                        var outlierMarker = plot.Add.Marker(xPos, outlier);
                        outlierMarker.Color = ScottPlot.Color.FromHex("#EF4444");
                        outlierMarker.Size = 7;
                        outlierMarker.Shape = MarkerShape.OpenCircle;
                    }

                    foreach (var val in stats.RawValues)
                    {
                        var rawMarker = plot.Add.Marker(xPos, val);
                        rawMarker.Color = opColor.WithAlpha(0.5f);
                        rawMarker.Size = 4;
                        rawMarker.Shape = MarkerShape.FilledCircle;
                    }
                }

                if (!opBoxes.Any()) continue;

                var boxesPlot = plot.Add.Boxes(opBoxes);
                boxesPlot.LegendText = opName;
                boxesPlot.FillColor = opColor.WithAlpha(0.35f);
                boxesPlot.LineColor = opColor;
                boxesPlot.LineWidth = 1.5f;
            }

            plot.Title("Part Measurement Boxplots (by Operator)");
            plot.Axes.Left.Label.Text = "Measurement Value";
            plot.Axes.Bottom.Label.Text = "Part ID";

            plot.Axes.Bottom.SetTicks(xTickPositions.ToArray(), xTickLabels.ToArray());

            // Dynamic X and Y Padding
            double rawXMin = xMinData != double.MaxValue ? xMinData : 0;
            double rawXMax = xMaxData != double.MinValue ? xMaxData : Math.Max(0, distinctParts.Count - 1);
            double xRange = rawXMax - rawXMin;
            if (xRange <= 0) xRange = 1.0;

            double xMin = rawXMin - (xRange * 0.08) - 0.4;
            double xMax = rawXMax + (xRange * 0.08) + 0.4;

            double yRange = yMaxData - yMinData;
            if (yRange <= 0) yRange = 1.0;

            double yMin = yMinData - (yRange * 0.12);
            double yMax = yMaxData + (yRange * 0.15);

            plot.Axes.SetLimits(xMin, xMax, yMin, yMax);

            PlotStyleHelper.ApplyTheme(plot);
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperRight;
        }
    }
}