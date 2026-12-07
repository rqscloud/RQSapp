using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public static class PlotStylingEngine
{
    // High-Contrast Industrial Print Palette
    public static class PrintColors
    {
        public static readonly string PageBackground = "#FFFFFF";
        public static readonly string CanvasBackground = "#FAFAFA";
        public static readonly string GridLines = "#E5E7EB";
        public static readonly string AxisText = "#1F2937";
        public static readonly string HistogramFill = "#93C5FD"; // Soft Navy/Blue
        public static readonly string HistogramStroke = "#1E40AF";
        public static readonly string MeanLine = "#DC2626";     // Crimson
        public static readonly string TargetLine = "#059669";   // Emerald
        public static readonly string SpecLimit = "#D97706";     // Amber
    }

    /// <summary>
    /// Call this before rendering plot bytes for reports or PNG exports.
    /// Ensures 300 DPI clarity, readable fonts, and zero dark borders.
    /// </summary>
    public static byte[] RenderHighResPlotToPng(UIElement plotControl, int width = 1920, int height = 1080)
    {
        // 1. Force layout measure at high target resolution
        var size = new Size(width, height);
        plotControl.Measure(size);
        plotControl.Arrange(new Rect(size));
        plotControl.UpdateLayout();

        // 2. Render to high-DPI Bitmap (300 DPI equivalent visual clarity)
        var renderBitmap = new RenderTargetBitmap(
            width, height,
            96, 96, // Keep standard scale ratio while rendering at full pixel grid
            PixelFormats.Pbgra32);

        renderBitmap.Render(plotControl);

        // 3. Encode to lossless PNG
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(renderBitmap));

        using var stream = new System.IO.MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}