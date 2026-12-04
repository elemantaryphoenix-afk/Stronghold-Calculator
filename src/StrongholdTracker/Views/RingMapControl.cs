using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using StrongholdTracker.Models;
using StrongholdTracker.Services;
using StrongholdTracker.ViewModels;

namespace StrongholdTracker.Views;

/// <summary>
/// Zoomable, pannable map of all 8 stronghold rings. +X points right (east), +Z points down (south).
/// Mouse wheel zooms around the cursor, dragging pans, double-click resets the view.
/// </summary>
public sealed class RingMapControl : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(MapData), typeof(RingMapControl),
        new FrameworkPropertyMetadata(MapData.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public MapData Data
    {
        get => (MapData)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    private const double ViewRadius = 25_500; // blocks visible around the origin after reset
    private const double MinScale = 0.002;    // pixels per block
    private const double MaxScale = 2.0;

    private double _scale;            // pixels per block
    private Point _center;            // world (x, z) at the middle of the control
    private bool _viewInitialized;
    private Point? _dragStart;
    private Point _dragCenterStart;

    private static readonly Brush BackgroundBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x12, 0x14, 0x18)));
    private static readonly Pen GridPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x24, 0x28, 0x30)), 1));
    private static readonly Pen AxisPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x4A, 0x50, 0x5C)), 1.2));
    private static readonly Brush GridTextBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x7C, 0x83, 0x90)));
    private static readonly Brush TextBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xED)));
    private static readonly Brush LabelBackBrush = Frozen(new SolidColorBrush(Color.FromArgb(0xC0, 0x12, 0x14, 0x18)));
    private static readonly Pen MarkerOutline = Frozen(new Pen(Brushes.White, 1.6));
    private static readonly Typeface UiFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiFontBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface MonoFont = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public RingMapControl()
    {
        ClipToBounds = true;
        Focusable = true;
        Cursor = Cursors.SizeAll;
        SizeChanged += (_, _) => { if (!_viewInitialized) InvalidateVisual(); };
    }

    // ---- Coordinate transform ----

    private Point ToScreen(double x, double z) =>
        new(ActualWidth / 2 + (x - _center.X) * _scale, ActualHeight / 2 + (z - _center.Y) * _scale);

    private Point ToWorld(Point screen) =>
        new(_center.X + (screen.X - ActualWidth / 2) / _scale, _center.Y + (screen.Y - ActualHeight / 2) / _scale);

    private Point PolarToScreen(double radius, double angle) =>
        ToScreen(radius * Math.Cos(angle), radius * Math.Sin(angle));

    public void ResetView()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        _scale = Math.Min(ActualWidth, ActualHeight) / (2 * ViewRadius);
        _center = new Point(0, 0);
        _viewInitialized = true;
        InvalidateVisual();
    }

    // ---- Mouse handling ----

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        Point mouse = e.GetPosition(this);
        Point before = ToWorld(mouse);

        double factor = e.Delta > 0 ? 1.2 : 1 / 1.2;
        _scale = Math.Clamp(_scale * factor, MinScale, MaxScale);

        // Keep the world point under the cursor fixed.
        Point after = ToWorld(mouse);
        _center = new Point(_center.X + before.X - after.X, _center.Y + before.Y - after.Y);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        if (e.ClickCount == 2)
        {
            ResetView();
            e.Handled = true;
            return;
        }

        _dragStart = e.GetPosition(this);
        _dragCenterStart = _center;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart is not Point start || !IsMouseCaptured) return;

        Point p = e.GetPosition(this);
        _center = new Point(
            _dragCenterStart.X - (p.X - start.X) / _scale,
            _dragCenterStart.Y - (p.Y - start.Y) / _scale);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _dragStart = null;
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragStart = null;
    }

    // ---- Rendering ----

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        dc.DrawRectangle(BackgroundBrush, null, bounds); // also makes the whole area hit-testable
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        if (!_viewInitialized) ResetView();

        var data = Data ?? MapData.Empty;

        DrawGrid(dc);
        foreach (var ring in data.Rings)
            DrawRingBand(dc, ring.Ring);
        foreach (var ring in data.Rings)
            foreach (var est in ring.Estimated)
                DrawEstimate(dc, est);
        DrawOrigin(dc);
        foreach (var ring in data.Rings)
            foreach (var sh in ring.Found)
                DrawFound(dc, ring.Ring, sh);
        if (data.PlayerX is int px && data.PlayerZ is int pz)
            DrawPlayer(dc, px, pz);
        DrawHint(dc);
    }

    private void DrawGrid(DrawingContext dc)
    {
        double[] steps = [100, 200, 500, 1000, 2000, 5000, 10000, 20000];
        double step = steps.FirstOrDefault(s => s * _scale >= 70, steps[^1]);

        Point topLeft = ToWorld(new Point(0, 0));
        Point bottomRight = ToWorld(new Point(ActualWidth, ActualHeight));

        for (double x = Math.Ceiling(topLeft.X / step) * step; x <= bottomRight.X; x += step)
        {
            double sx = ToScreen(x, 0).X;
            dc.DrawLine(x == 0 ? AxisPen : GridPen, new Point(sx, 0), new Point(sx, ActualHeight));
            DrawText(dc, FormatCoord(x), new Point(sx + 3, 3), 11, GridTextBrush, UiFont);
        }

        for (double z = Math.Ceiling(topLeft.Y / step) * step; z <= bottomRight.Y; z += step)
        {
            double sy = ToScreen(0, z).Y;
            dc.DrawLine(z == 0 ? AxisPen : GridPen, new Point(0, sy), new Point(ActualWidth, sy));
            DrawText(dc, FormatCoord(z), new Point(3, sy + 2), 11, GridTextBrush, UiFont);
        }

        // Axis direction labels
        DrawText(dc, "N (−Z)", new Point(ActualWidth / 2 - 18, 18), 12, GridTextBrush, UiFontBold);
        DrawText(dc, "S (+Z)", new Point(ActualWidth / 2 - 18, ActualHeight - 40), 12, GridTextBrush, UiFontBold);
        DrawText(dc, "W (−X)", new Point(8, ActualHeight / 2 - 22), 12, GridTextBrush, UiFontBold);
        DrawText(dc, "O (+X)", new Point(ActualWidth - 52, ActualHeight / 2 - 22), 12, GridTextBrush, UiFontBold);
    }

    private void DrawRingBand(DrawingContext dc, Ring ring)
    {
        Color color = RingPalette.ColorOf(ring.Number);
        Point origin = ToScreen(0, 0);
        double outer = ring.MaxRadius * _scale;
        double inner = ring.MinRadius * _scale;

        var band = new GeometryGroup { FillRule = FillRule.EvenOdd };
        band.Children.Add(new EllipseGeometry(origin, outer, outer));
        band.Children.Add(new EllipseGeometry(origin, inner, inner));
        band.Freeze();

        var edge = new Pen(new SolidColorBrush(RingPalette.WithAlpha(color, 0x90)), 1);
        edge.Freeze();
        dc.DrawGeometry(new SolidColorBrush(RingPalette.WithAlpha(color, 0x22)), edge, band);

        // Label north-north-east on the band, clear of the compass labels.
        const double labelAngle = -65 * Math.PI / 180;
        var labelPos = PolarToScreen(ring.MeanRadius, labelAngle);
        var brush = new SolidColorBrush(color);
        DrawLabel(dc, $"Ring {ring.Number}", labelPos, 12, brush, UiFontBold, centered: true);
    }

    private void DrawEstimate(DrawingContext dc, EstimatedStronghold est)
    {
        Color color = RingPalette.ColorOf(est.Ring.Number);
        var zone = est.Zone;

        // Annular sector: outer arc forward, inner arc backward, as polylines.
        const int segments = 24;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(PolarToScreen(zone.MaxRadius, zone.StartAngle), isFilled: true, isClosed: true);
            for (int i = 1; i <= segments; i++)
            {
                double a = zone.StartAngle + (zone.EndAngle - zone.StartAngle) * i / segments;
                ctx.LineTo(PolarToScreen(zone.MaxRadius, a), true, false);
            }
            for (int i = segments; i >= 0; i--)
            {
                double a = zone.StartAngle + (zone.EndAngle - zone.StartAngle) * i / segments;
                ctx.LineTo(PolarToScreen(zone.MinRadius, a), true, false);
            }
        }
        geometry.Freeze();

        var outline = new Pen(new SolidColorBrush(RingPalette.WithAlpha(color, 0xB0)), 1) { DashStyle = DashStyles.Dash };
        outline.Freeze();
        dc.DrawGeometry(new SolidColorBrush(RingPalette.WithAlpha(color, 0x38)), outline, geometry);

        // Semi-transparent center marker.
        Point c = ToScreen(est.CenterX, est.CenterZ);
        var centerPen = new Pen(new SolidColorBrush(RingPalette.WithAlpha(color, 0xE0)), 1.5);
        centerPen.Freeze();
        dc.DrawEllipse(new SolidColorBrush(RingPalette.WithAlpha(color, 0x60)), centerPen, c, 5, 5);

        // Coordinates only if there is enough room between neighbouring estimates.
        double slotArcPixels = est.Ring.SlotAngle * est.Ring.MeanRadius * _scale;
        if (slotArcPixels > 110)
        {
            var brush = new SolidColorBrush(RingPalette.WithAlpha(color, 0xE0));
            DrawLabel(dc, $"{est.RoundedX} {est.RoundedZ}", new Point(c.X, c.Y + 16), 11, brush, MonoFont, centered: true);
        }
    }

    private void DrawFound(DrawingContext dc, Ring ring, Stronghold sh)
    {
        Point p = ToScreen(sh.X, sh.Z);
        var fill = new SolidColorBrush(RingPalette.ColorOf(ring.Number));
        const double r = 8;

        // Shape encodes the status, so it does not rely on color alone.
        switch (sh.Status)
        {
            case StrongholdStatus.PortalActivated:
                var diamond = new StreamGeometry();
                using (var ctx = diamond.Open())
                {
                    ctx.BeginFigure(new Point(p.X, p.Y - r - 2), true, true);
                    ctx.LineTo(new Point(p.X + r + 2, p.Y), true, false);
                    ctx.LineTo(new Point(p.X, p.Y + r + 2), true, false);
                    ctx.LineTo(new Point(p.X - r - 2, p.Y), true, false);
                }
                diamond.Freeze();
                dc.DrawGeometry(fill, MarkerOutline, diamond);
                break;

            case StrongholdStatus.Looted:
                dc.DrawRectangle(fill, MarkerOutline, new Rect(p.X - r, p.Y - r, 2 * r, 2 * r));
                var cross = new Pen(Brushes.Black, 2);
                cross.Freeze();
                dc.DrawLine(cross, new Point(p.X - r + 3, p.Y - r + 3), new Point(p.X + r - 3, p.Y + r - 3));
                dc.DrawLine(cross, new Point(p.X - r + 3, p.Y + r - 3), new Point(p.X + r - 3, p.Y - r + 3));
                break;

            default:
                dc.DrawEllipse(fill, MarkerOutline, p, r, r);
                break;
        }

        string label = string.IsNullOrWhiteSpace(sh.Name) ? $"{sh.X} {sh.Z}" : $"{sh.Name}  ({sh.X} {sh.Z})";
        DrawLabel(dc, label, new Point(p.X + r + 6, p.Y - 9), 12, TextBrush, UiFontBold, centered: false);
    }

    private void DrawOrigin(DrawingContext dc)
    {
        Point o = ToScreen(0, 0);
        dc.DrawEllipse(Brushes.White, null, o, 3, 3);
        DrawText(dc, "0, 0", new Point(o.X + 6, o.Y + 4), 11, GridTextBrush, UiFont);
    }

    private void DrawPlayer(DrawingContext dc, int x, int z)
    {
        Point p = ToScreen(x, z);
        var tri = new StreamGeometry();
        using (var ctx = tri.Open())
        {
            ctx.BeginFigure(new Point(p.X, p.Y - 10), true, true);
            ctx.LineTo(new Point(p.X + 8, p.Y + 6), true, false);
            ctx.LineTo(new Point(p.X - 8, p.Y + 6), true, false);
        }
        tri.Freeze();
        var pen = new Pen(Brushes.Black, 1.5);
        pen.Freeze();
        dc.DrawGeometry(Brushes.White, pen, tri);
        DrawLabel(dc, "Spieler", new Point(p.X, p.Y + 10), 11, TextBrush, UiFontBold, centered: true);
    }

    private void DrawHint(DrawingContext dc)
    {
        DrawLabel(dc, "Mausrad: Zoom  ·  Ziehen: Verschieben  ·  Doppelklick: Ansicht zurücksetzen",
            new Point(10, ActualHeight - 24), 11, GridTextBrush, UiFont, centered: false);
    }

    // ---- Text helpers ----

    private FormattedText Format(string text, double size, Brush brush, Typeface face) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private void DrawText(DrawingContext dc, string text, Point at, double size, Brush brush, Typeface face) =>
        dc.DrawText(Format(text, size, brush, face), at);

    /// <summary>Text with a dark background box for readability.</summary>
    private void DrawLabel(DrawingContext dc, string text, Point at, double size, Brush brush, Typeface face, bool centered)
    {
        var ft = Format(text, size, brush, face);
        var origin = centered ? new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2) : at;
        dc.DrawRoundedRectangle(LabelBackBrush, null,
            new Rect(origin.X - 3, origin.Y - 1, ft.Width + 6, ft.Height + 2), 3, 3);
        dc.DrawText(ft, origin);
    }

    private static string FormatCoord(double v) => v.ToString("0", CultureInfo.InvariantCulture);

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
