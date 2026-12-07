using ScottPlot;
using ScottPlot.WPF;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace RQSapp.Helpers
{
    public static class PlotStyleHelper
    {
        #region Attached Property (XAML Dynamic Theme Binding)

        public static readonly DependencyProperty AutoThemeProperty =
            DependencyProperty.RegisterAttached(
                "AutoTheme",
                typeof(bool),
                typeof(PlotStyleHelper),
                new PropertyMetadata(false, OnAutoThemeChanged));

        public static bool GetAutoTheme(DependencyObject obj) => (bool)obj.GetValue(AutoThemeProperty);
        public static void SetAutoTheme(DependencyObject obj, bool value) => obj.SetValue(AutoThemeProperty, value);

        private static void OnAutoThemeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is WpfPlot plotControl && (bool)e.NewValue)
            {
                void RefreshPlotTheme()
                {
                    ApplyTheme(plotControl.Plot);
                    plotControl.Refresh();
                }

                plotControl.Loaded += (s, args) => RefreshPlotTheme();
                ThemeManager.ThemeChanged += RefreshPlotTheme;
                plotControl.Unloaded += (s, args) => ThemeManager.ThemeChanged -= RefreshPlotTheme;

                if (plotControl.IsLoaded)
                {
                    RefreshPlotTheme();
                }
            }
        }

        #endregion

        #region Theme Application Methods

        /// <summary>
        /// Reads active XAML dynamic resources and applies high-contrast, clean styling to ScottPlot.
        /// Works for both Light and Dark modes automatically.
        /// </summary>
        public static void ApplyTheme(ScottPlot.Plot plot)
        {
            // 1. Transparent Figure Background so it sits cleanly inside WPF cards
            plot.FigureBackground.Color = ScottPlot.Colors.Transparent;

            // 2. Plot Data Area -> Dynamically matches theme's plot data background
            var canvasColor = GetScottPlotColor("PlotDataBackground",
                              GetScottPlotColor("InnerCardBackground", ScottPlot.Color.FromHex("#18181B")));
            plot.DataBackground.Color = canvasColor;

            // 3. High-Contrast Text & Border Colors
            var textColor = GetScottPlotColor("TextPrimary", ScottPlot.Colors.White);
            var borderColor = GetScottPlotColor("BorderBrush", ScottPlot.Color.FromHex("#3F3F46"));

            // 4. Configure Axes
            foreach (var axis in plot.Axes.GetAxes())
            {
                axis.FrameLineStyle.Color = borderColor;
                axis.FrameLineStyle.Width = 1.5f;

                axis.TickLabelStyle.ForeColor = textColor;
                axis.TickLabelStyle.FontSize = 12;
                axis.TickLabelStyle.Bold = true;

                axis.MajorTickStyle.Color = borderColor;
                axis.MajorTickStyle.Length = 5;

                axis.MinorTickStyle.Color = borderColor;
                axis.MinorTickStyle.Length = 2.5f;

                axis.Label.ForeColor = textColor;
                axis.Label.FontSize = 13;
                axis.Label.Bold = true;
            }

            // 5. Grid Lines
            plot.Grid.MajorLineColor = borderColor.WithAlpha(0.35f);
            plot.Grid.MajorLineWidth = 1.0f;

            // 6. Legend Styling -> Matches Plot Inner Canvas Color Exactly
            plot.Legend.FontColor = textColor;
            plot.Legend.FontSize = 12;
            plot.Legend.BackgroundColor = canvasColor; // Same background as Plot Data Area
            plot.Legend.OutlineColor = borderColor;
            plot.Legend.OutlineWidth = 1;
            plot.Legend.Padding = new PixelPadding(8);
            plot.Legend.Margin = new PixelPadding(10);
        }

        public static void ApplyDarkTheme(ScottPlot.Plot plot) => ApplyTheme(plot);

        public static ScottPlot.Color GetScottPlotColor(string resourceKey, ScottPlot.Color fallback)
        {
            if (Application.Current?.TryFindResource(resourceKey) is SolidColorBrush brush)
            {
                return new ScottPlot.Color(brush.Color.R, brush.Color.G, brush.Color.B, brush.Color.A);
            }

            return fallback;
        }

        #endregion

        #region Math & Calculation Helpers

        public static int CalculateHistogramBins(IReadOnlyList<double> values)
        {
            int n = values.Count;

            if (n < 2)
                return 5;

            int bins = (int)Math.Round(1.25 * Math.Log2(n));

            return Math.Clamp(bins, 5, 75);
        }

        public static void ApplyCustomPadding(
            ScottPlot.Plot plot,
            double dataMin,
            double dataMax,
            double yMaxBase,
            IEnumerable<double>? additionalXBounds = null)
        {
            var xValues = new List<double> { dataMin, dataMax };
            if (additionalXBounds != null)
            {
                xValues.AddRange(additionalXBounds);
            }

            double xMinBase = xValues.Min();
            double xMaxBase = xValues.Max();
            double xRange = xMaxBase - xMinBase;
            if (xRange == 0) xRange = 1.0;

            double xMin = xMinBase - (xRange * 0.10);
            double xMax = xMaxBase + (xRange * 0.10);

            double yMinBase = 0;
            double yRange = yMaxBase - yMinBase;
            if (yRange == 0) yRange = 1.0;

            double yMin = yMinBase;
            double yMax = yMaxBase + (yRange * 0.20); // Extra room for legend & spec badges

            plot.Axes.SetLimits(xMin, xMax, yMin, yMax);
        }

        #endregion
    }

    public static class ThemeManager
    {
        public static event Action ThemeChanged;

        public static void RaiseThemeChanged()
        {
            ThemeChanged?.Invoke();
        }
    }
}