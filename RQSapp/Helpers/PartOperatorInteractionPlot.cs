using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using static RQSapp.Core.Models.GageRrResult;

namespace RQSapp.Helpers
{
    public static class PartOperatorInteractionPlot
    {
        public static void Render(Plot plot, GageRrResult result, HashSet<string>? selectedOperators = null)
        {
            plot.Clear();

            if (result == null) return;

            if (!result.SupportsInteractionPlot)
            {
                var txt = plot.Add.Text("Interaction Plot N/A\n(Nested Study Type)", 0, 0);
                txt.LabelFontSize = 16;
                txt.LabelBold = true;
                txt.LabelAlignment = Alignment.MiddleCenter;
                txt.LabelFontColor = PlotStyleHelper.GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);

                plot.HideGrid();
                plot.Axes.Bottom.IsVisible = false;
                plot.Axes.Left.IsVisible = false;

                PlotStyleHelper.ApplyTheme(plot);
                return;
            }

            var means = result.InteractionMeans?.Any() == true
                ? result.InteractionMeans
                : result.SubgroupPoints?.Select(sp => new OperatorPartMean
                {
                    Operator = sp.Operator,
                    Part = sp.Part,
                    Mean = sp.Average
                }).ToList();

            if (means == null || !means.Any()) return;

            var filteredMeans = selectedOperators != null && selectedOperators.Any()
                ? means.Where(m => selectedOperators.Contains(m.Operator)).ToList()
                : means.ToList();

            if (!filteredMeans.Any()) return;

            var distinctParts = means.Select(m => m.Part).Distinct().ToList();
            var allOperators = means.Select(m => m.Operator).Distinct().ToList();
            var visibleOperators = filteredMeans.Select(m => m.Operator).Distinct().ToList();

            var partIndexMap = distinctParts.Select((part, idx) => (part, idx))
                                            .ToDictionary(x => x.part, x => x.idx);

            ScottPlot.Color[] operatorColors = new[]
            {
                ScottPlot.Color.FromHex("#3B82F6"), // Blue
                ScottPlot.Color.FromHex("#10B981"), // Emerald Green
                ScottPlot.Color.FromHex("#F59E0B"), // Amber
                ScottPlot.Color.FromHex("#8B5CF6"), // Purple
                ScottPlot.Color.FromHex("#EC4899")  // Pink
            };

            double yMinData = double.MaxValue;
            double yMaxData = double.MinValue;

            for (int i = 0; i < visibleOperators.Count; i++)
            {
                var opName = visibleOperators[i];
                var opMeans = filteredMeans.Where(m => m.Operator == opName && partIndexMap.ContainsKey(m.Part))
                                           .OrderBy(m => partIndexMap[m.Part])
                                           .ToList();

                if (!opMeans.Any()) continue;

                var xs = opMeans.Select(m => (double)partIndexMap[m.Part]).ToArray();
                var ys = opMeans.Select(m => m.Mean).ToArray();

                yMinData = Math.Min(yMinData, ys.Min());
                yMaxData = Math.Max(yMaxData, ys.Max());

                int globalOpIdx = allOperators.IndexOf(opName);
                var seriesColor = operatorColors[(globalOpIdx >= 0 ? globalOpIdx : i) % operatorColors.Length];

                var scatter = plot.Add.Scatter(xs, ys);
                scatter.Color = seriesColor;
                scatter.LineWidth = 2.0f;
                scatter.MarkerSize = 7;
                scatter.MarkerShape = MarkerShape.FilledCircle;
                scatter.LegendText = opName;
            }

            double[] xTicks = distinctParts.Select((p, idx) => (double)idx).ToArray();
            string[] xLabels = distinctParts.ToArray();

            plot.Title("Part × Operator Interaction Plot");
            plot.Axes.Left.Label.Text = "Average Measurement Value";
            plot.Axes.Bottom.Label.Text = "Part ID";

            plot.Axes.Bottom.SetTicks(xTicks, xLabels);

            // Dynamic X and Y Padding
            double rawXMin = 0;
            double rawXMax = Math.Max(0, distinctParts.Count - 1);
            double xRange = rawXMax - rawXMin;
            if (xRange <= 0) xRange = 1.0;

            double xMin = rawXMin - (xRange * 0.08) - 0.5;
            double xMax = rawXMax + (xRange * 0.08) + 0.5;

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