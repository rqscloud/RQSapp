using ScottPlot;
using RQSapp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Helpers
{
    public static class RangeChartPlot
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

            ScottPlot.Color outOfControlColor = ScottPlot.Color.FromHex("#EF4444");

            var xTickPositions = new List<double>();
            var xTickLabels = new List<string>();

            double currentX = 0;
            double yMinData = 0.0;
            double yMaxData = limits.RangeUcl;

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
                    ys.Add(pt.Range);

                    yMinData = Math.Min(yMinData, pt.Range);
                    yMaxData = Math.Max(yMaxData, pt.Range);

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
                    if (pt.IsRangeOutOfControl)
                    {
                        marker.Color = outOfControlColor;
                        marker.Size = 10;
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
            var uclLine = plot.Add.HorizontalLine(limits.RangeUcl);
            uclLine.Color = outOfControlColor;
            uclLine.LinePattern = LinePattern.Dashed;
            uclLine.LineWidth = 1.5f;
            uclLine.LegendText = $"UCL = {limits.RangeUcl:F3}";

            var clColor = ScottPlot.Color.FromHex("#10B981");
            var clLine = plot.Add.HorizontalLine(limits.AverageRange);
            clLine.Color = clColor;
            clLine.LineWidth = 1.5f;
            clLine.LegendText = $"R̄ = {limits.AverageRange:F3}";

            if (limits.RangeLcl > 0)
            {
                var lclLine = plot.Add.HorizontalLine(limits.RangeLcl);
                lclLine.Color = outOfControlColor;
                lclLine.LinePattern = LinePattern.Dashed;
                lclLine.LineWidth = 1.5f;
                lclLine.LegendText = $"LCL = {limits.RangeLcl:F3}";
            }

            plot.Title("Sample Range (R) Chart");
            plot.Axes.Left.Label.Text = "Subgroup Range (R)";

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

            double yMin = yMinData < 0 ? yMinData - (yRange * 0.10) : 0;
            double yMax = yMaxData + (yRange * 0.15);

            plot.Axes.SetLimits(xMin, xMax, yMin, yMax);

            PlotStyleHelper.ApplyTheme(plot);
            plot.Legend.IsVisible = true;
            plot.Legend.Alignment = Alignment.UpperRight;
        }
    }
}