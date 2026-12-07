using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public static class XBarChartPlot
    {
        public static void Render(Plot plot, GageRrResult result, HashSet<string>? selectedOperators = null)
        {
            plot.Clear();

            if (result?.SubgroupPoints == null || !result.SubgroupPoints.Any() || result.ControlLimits == null)
                return;

            var limits = result.ControlLimits;
            var points = result.SubgroupPoints;

            var filteredPoints = selectedOperators != null && selectedOperators.Any()
                ? points.Where(p => selectedOperators.Contains(p.Operator)).ToList()
                : points.ToList();

            if (!filteredPoints.Any())
                return;

            var opGroups = filteredPoints.GroupBy(p => p.Operator).ToList();
            var allOps = points.Select(p => p.Operator).Distinct().ToList();

            ScottPlot.Color[] operatorColors = new[]
            {
                ScottPlot.Color.FromHex("#3B82F6"), // Blue
                ScottPlot.Color.FromHex("#10B981"), // Emerald Green
                ScottPlot.Color.FromHex("#F59E0B"), // Amber
                ScottPlot.Color.FromHex("#8B5CF6"), // Purple
                ScottPlot.Color.FromHex("#EC4899")  // Pink
            };

            ScottPlot.Color limitLineColor = ScottPlot.Color.FromHex("#EF4444");

            var xTickPositions = new List<double>();
            var xTickLabels = new List<string>();

            double currentX = 0;
            double yMinData = limits.XBarLcl;
            double yMaxData = limits.XBarUcl;

            for (int opIdx = 0; opIdx < opGroups.Count; opIdx++)
            {
                var group = opGroups[opIdx];
                var groupList = group.ToList();

                var xs = new List<double>();
                var ys = new List<double>();

                int globalOpIdx = allOps.IndexOf(group.Key);
                var seriesColor = operatorColors[(globalOpIdx >= 0 ? globalOpIdx : opIdx) % operatorColors.Length];

                for (int i = 0; i < groupList.Count; i++)
                {
                    var pt = groupList[i];
                    xs.Add(currentX);
                    ys.Add(pt.Average);

                    yMinData = Math.Min(yMinData, pt.Average);
                    yMaxData = Math.Max(yMaxData, pt.Average);

                    // Part name ONLY
                    xTickPositions.Add(currentX);
                    xTickLabels.Add(pt.Part);

                    currentX += 1.0;
                }

                var linePlot = plot.Add.ScatterLine(xs.ToArray(), ys.ToArray());
                linePlot.Color = seriesColor;
                linePlot.LineWidth = 2.0f;
                linePlot.LegendText = group.Key;

                for (int i = 0; i < groupList.Count; i++)
                {
                    var pt = groupList[i];
                    double xVal = xs[i];
                    double yVal = ys[i];

                    var marker = plot.Add.Marker(xVal, yVal);
                    if (pt.IsAverageOutOfControl)
                    {
                        marker.Color = seriesColor;
                        marker.Size = 9;
                        marker.Shape = MarkerShape.FilledDiamond;
                    }
                    else
                    {
                        marker.Color = seriesColor;
                        marker.Size = 6;
                        marker.Shape = MarkerShape.FilledCircle;
                    }
                }

                currentX += 0.5; // Gap between operators
            }

            // Control Limits
            var uclLine = plot.Add.HorizontalLine(limits.XBarUcl);
            uclLine.Color = limitLineColor;
            uclLine.LinePattern = LinePattern.Dashed;
            uclLine.LineWidth = 1.5f;
            uclLine.LegendText = $"UCL = {limits.XBarUcl:F3}";

            var clColor = ScottPlot.Color.FromHex("#10B981");
            var clLine = plot.Add.HorizontalLine(limits.GrandMean);
            clLine.Color = clColor;
            clLine.LineWidth = 1.5f;
            clLine.LegendText = $"X̄̄ = {limits.GrandMean:F3}";

            var lclLine = plot.Add.HorizontalLine(limits.XBarLcl);
            lclLine.Color = limitLineColor;
            lclLine.LinePattern = LinePattern.Dashed;
            lclLine.LineWidth = 1.5f;
            lclLine.LegendText = $"LCL = {limits.XBarLcl:F3}";

            double percentOutside = limits.PercentXBarOutOfControl;
            string discriminationStatus = percentOutside >= 50.0
                ? $"[{percentOutside:F1}% Outside Limits — High Discrimination]"
                : $"[{percentOutside:F1}% Outside Limits — Poor Discrimination]";

            plot.Title($"X̄ Chart by Operator\n{discriminationStatus}");
            plot.Axes.Left.Label.Text = "Subgroup Mean (X̄)";

            // Vertical X-Axis Ticks
            plot.Axes.Bottom.SetTicks(xTickPositions.ToArray(), xTickLabels.ToArray());
            plot.Axes.Bottom.TickLabelStyle.Rotation = 90;
            plot.Axes.Bottom.TickLabelStyle.Alignment = Alignment.MiddleLeft;
            plot.Axes.Bottom.TickLabelStyle.FontSize = 10;

            // Dynamic X and Y Padding
            double rawXMin = xTickPositions.Min();
            double rawXMax = xTickPositions.Max();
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