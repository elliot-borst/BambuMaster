using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BambuMaster.Core.Model;

namespace BambuMaster.Tray;

/// <summary>
/// The tray icon: BambuMaster's purple tile with a dark printer, its AMS on top, whose print grows on the bed with the job, a pause or
/// alert mark when needed, a grey tile while offline. In "show %" mode the percentage is drawn instead of the printer, as
/// Windows can't put text beside a tray icon, over a bar that fills with the print. The same 64-unit geometry
/// and colours as the app's icon (tools/make-icon.py): change both together.
/// </summary>
public static class TrayGlyph
{
    public sealed record Look(JobState? State, double Progress, bool Alert, bool Offline, string? Percent = null);

    /// <summary>The look for a printer: what the MenuBarLabel passes to MenuBarIcon.image.</summary>
    public static Look For(Core.App.PrinterSession? session, bool configured, bool showPercent)
    {
        var s = session?.Status;
        var online = session?.IsOnline ?? false;
        var state = online ? (s?.Canceled == true ? JobState.Idle : s?.State) : null;
        var active = online && (s?.State.IsActive() ?? false);
        return new Look(state, (s?.Progress ?? 0) / 100.0,
            online && (s?.MostSevereIssue?.Severity ?? IssueSeverity.Info) <= IssueSeverity.Serious,
            configured && !online,
            showPercent && active && s!.State != JobState.Paused ? $"{s.Progress}" : null);
    }

    private static readonly Dictionary<(Look, int), BitmapSource> Cache = [];

    private static readonly Brush Ink = Frozen(new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x15)));
    private static readonly Brush Track = Frozen(new SolidColorBrush(Color.FromArgb(0x48, 0x0F, 0x11, 0x15)));
    private static readonly Brush Alarm = Frozen(new SolidColorBrush(Color.FromRgb(0xE5, 0x24, 0x3B)));
    private static readonly Brush Purple = Tile(Color.FromRgb(0xE8, 0x7B, 0xF0), Color.FromRgb(0xA8, 0x5C, 0xF7), Color.FromRgb(0x6D, 0x4A, 0xF2));
    private static readonly Brush Grey = Tile(Color.FromRgb(0xB4, 0xB1, 0xBA), Color.FromRgb(0x95, 0x92, 0x9C), Color.FromRgb(0x78, 0x75, 0x80));

    /// <summary>The icon at <paramref name="pixels"/> × <paramref name="pixels"/>, transparent around the tile: the same on
    /// a dark and a light taskbar. Progress is drawn in 5 % steps.</summary>
    public static BitmapSource Render(Look look, int pixels)
    {
        var step = (int)Math.Round(look.Progress * 20);
        var key = (look with { Progress = step / 20.0 }, pixels);
        if (Cache.TryGetValue(key, out var hit)) return hit;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(pixels / 64.0, pixels / 64.0));
            // Small sizes keep one clear pixel around the tile, as in the app's icon.
            var inset = pixels <= 24 ? 64.0 / pixels : 2;
            dc.DrawRoundedRectangle(look.Offline ? Grey : Purple, null, new Rect(inset, inset, 64 - 2 * inset, 64 - 2 * inset), 14, 14);
            if (look.Percent is { } percent) DrawPercent(dc, percent, step / 20.0);
            else DrawPrinter(dc, look.State, step / 20.0, spools: pixels >= 32);
            if (look.Alert && !look.Offline && look.State != JobState.Failed) DrawAlert(dc);
            dc.Pop();
        }
        var bitmap = Rasterize(visual, pixels);
        // A blank one is never kept: the next try may work.
        if (!IsBlank(bitmap)) Cache[key] = bitmap;
        return bitmap;
    }

    /// <summary>Turns the drawing into pixels; a test puts its own in.</summary>
    internal static Func<DrawingVisual, int, BitmapSource> Rasterize { get; set; } = Draw;

    internal static BitmapSource Draw(DrawingVisual visual, int pixels)
    {
        var bitmap = new RenderTargetBitmap(pixels, pixels, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Nothing was drawn. WPF does that without an error while Windows' graphics aren't ready, as right after
    /// sign-in. The tile covers the middle in every look, so one clear pixel there tells.</summary>
    internal static bool IsBlank(BitmapSource bitmap)
    {
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(bitmap.PixelWidth / 2, bitmap.PixelHeight / 2, 1, 1), pixel, 4, 0);
        return pixel[3] == 0;
    }

    private static void DrawPrinter(DrawingContext dc, JobState? state, double fill, bool spools)
    {
        // The AMS on top, its spools as holes where there are pixels for them.
        Geometry ams = new RectangleGeometry(new Rect(15, 7, 34, 13), 5, 5);
        if (spools)
        {
            foreach (var x in new[] { 23.5, 32, 40.5 })
                ams = new CombinedGeometry(GeometryCombineMode.Exclude, ams, new EllipseGeometry(new Point(x, 13.6), 2.6, 2.6));
        }
        dc.DrawGeometry(Ink, null, ams);
        dc.DrawGeometry(Ink, null, new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(10, 22, 44, 35), 5, 5), new RectangleGeometry(new Rect(16, 27, 32, 24), 2, 2)));
        switch (state)
        {
            case JobState.Paused:
                foreach (var x in new[] { 24.0, 34 }) dc.DrawRoundedRectangle(Ink, null, new Rect(x, 30.5, 6, 17), 1.5, 1.5);
                return;
            case JobState.Failed:
                DrawMark(dc, Ink, new Point(32, 39), 19);
                return;
        }
        dc.DrawRectangle(Ink, null, new Rect(28, 25, 8, 7));
        dc.DrawGeometry(Ink, null, Polygon(new(28, 31.5), new(36, 31.5), new(32, 37)));
        // The print: as tall as the job is far; the app icon's when nothing is printing.
        var height = state switch
        {
            JobState.Printing or JobState.Preparing => 2 + 10 * fill,
            JobState.Finished => 12,
            _ => 8,
        };
        dc.DrawRectangle(Ink, null, new Rect(22, 51 - height, 20, height + 1));
    }

    /// <summary>A red badge in the top right corner, ringed in the dark ink so it stands off the purple.</summary>
    private static void DrawAlert(DrawingContext dc)
    {
        var c = new Point(47, 17);
        dc.DrawEllipse(Ink, null, c, 17, 17);
        dc.DrawEllipse(Alarm, null, c, 14, 14);
        DrawMark(dc, Brushes.White, c, 18);
    }

    /// <summary>An exclamation mark <paramref name="height"/> tall around <paramref name="center"/>.</summary>
    private static void DrawMark(DrawingContext dc, Brush brush, Point center, double height)
    {
        var width = height * 0.27;
        var top = center.Y - height / 2;
        dc.DrawRoundedRectangle(brush, null, new Rect(center.X - width / 2, top, width, height * 0.62), width / 3, width / 3);
        dc.DrawEllipse(brush, null, new Point(center.X, top + height - width / 2), width / 2, width / 2);
    }

    /// <summary>The percentage over a progress bar; two digits as large as fit, "100" a little smaller.</summary>
    private static void DrawPercent(DrawingContext dc, string percent, double fraction)
    {
        dc.DrawRoundedRectangle(Track, null, new Rect(10, 47, 44, 8), 4, 4);
        if (fraction > 0) dc.DrawRoundedRectangle(Ink, null, new Rect(10, 47, Math.Max(8, 44 * Math.Min(1, fraction)), 8), 4, 4);
        var face = new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed);
        var text = new FormattedText(percent, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, percent.Length >= 3 ? 30 : 42, Ink, 1.0)
        {
            TextAlignment = TextAlignment.Center,
        };
        // Centred on the digits' ink (the line box has room for descenders below them): the ink ends OverhangAfter
        // from the line's bottom and is Extent tall.
        dc.DrawText(text, new Point(32, 26 - text.Height - text.OverhangAfter + text.Extent / 2));
    }

    private static StreamGeometry Polygon(params Point[] points)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(points[0], true, true);
            ctx.PolyLineTo(points[1..], true, false);
        }
        g.Freeze();
        return g;
    }

    private static Brush Tile(Color topLeft, Color middle, Color bottomRight) =>
        Frozen(new LinearGradientBrush([new(topLeft, 0), new(middle, 0.5), new(bottomRight, 1)], new Point(0, 0), new Point(1, 1)));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
