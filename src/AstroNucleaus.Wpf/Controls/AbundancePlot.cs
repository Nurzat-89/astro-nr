using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AstroNucleaus.Domain.SProcess;

namespace AstroNucleaus.Wpf.Controls;

/// <summary>A calculated abundance shown on the plot.</summary>
public sealed record AbundancePoint(Nuclide Nuclide, double Value, bool IsStable, string Details);

public enum ReferenceShape
{
    Diamond,
    Square,
    Triangle,
    Cross,
}

/// <summary>Values from another study, already on the plot's scale.</summary>
public sealed record ReferenceSeries(string Name, Color Color, ReferenceShape Shape, IReadOnlyList<(Nuclide Nuclide, double Value)> Points);

/// <summary>
/// Abundance distribution versus mass number (log scale). The calculation is drawn per element (connected
/// isotopes, element labels); reference data from other studies is overlaid with distinct markers and a legend.
/// Hovering shows values and, for reference points, the ratio calculation / reference.
/// </summary>
public sealed class AbundancePlot : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IReadOnlyList<AbundancePoint>), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ReferencesProperty = DependencyProperty.Register(
        nameof(References), typeof(IReadOnlyList<ReferenceSeries>), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowPointsProperty = DependencyProperty.Register(
        nameof(ShowPoints), typeof(bool), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty YAxisTitleProperty = DependencyProperty.Register(
        nameof(YAxisTitle), typeof(string), typeof(AbundancePlot),
        new FrameworkPropertyMetadata("Y / Y₀(⁵⁶Fe)", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DecadesProperty = DependencyProperty.Register(
        nameof(Decades), typeof(int), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LeftMargin = 70;
    private const double RightMargin = 18;
    private const double TopMargin = 14;
    private const double BottomMargin = 50;

    private static readonly Color[] Palette =
    [
        Color.FromRgb(0x1E, 0x6F, 0xE8), Color.FromRgb(0xE0, 0x6C, 0x1F), Color.FromRgb(0x2E, 0x9D, 0x5B),
        Color.FromRgb(0xC8, 0x37, 0x2D), Color.FromRgb(0x7B, 0x4F, 0xC9), Color.FromRgb(0x0F, 0x8B, 0x9C),
        Color.FromRgb(0xB5, 0x8A, 0x00), Color.FromRgb(0xC2, 0x3B, 0x8E),
    ];

    private static readonly Brush TextBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x3E, 0x48, 0x57)));
    private static readonly Brush TitleBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1B, 0x23, 0x30)));
    private static readonly Brush ReadoutBackground = Frozen(new SolidColorBrush(Color.FromArgb(0xF2, 0x1B, 0x23, 0x30)));
    private static readonly Brush LegendBackground = Frozen(new SolidColorBrush(Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF)));
    private static readonly Pen LegendBorder = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xE2, 0xE6, 0xEC)), 1));
    private static readonly Pen AxisPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xD8)), 1));
    private static readonly Pen GridPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEB, 0xF0)), 1));
    private static readonly Typeface LabelFont = new("Segoe UI");
    private static readonly Typeface BoldFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly List<(Point Position, string Readout)> _hitPoints = [];
    private Point? _hover;

    public AbundancePlot()
    {
        ClipToBounds = true;
    }

    public IReadOnlyList<AbundancePoint>? Points
    {
        get => (IReadOnlyList<AbundancePoint>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    /// <summary>
    /// Draw the calculation (<see cref="Points"/>). When false, only reference data is drawn, but the hover readout
    /// of reference points still compares with the calculation.
    /// </summary>
    public bool ShowPoints
    {
        get => (bool)GetValue(ShowPointsProperty);
        set => SetValue(ShowPointsProperty, value);
    }

    public IReadOnlyList<ReferenceSeries>? References
    {
        get => (IReadOnlyList<ReferenceSeries>?)GetValue(ReferencesProperty);
        set => SetValue(ReferencesProperty, value);
    }

    public string YAxisTitle
    {
        get => (string)GetValue(YAxisTitleProperty);
        set => SetValue(YAxisTitleProperty, value);
    }

    /// <summary>Number of decades shown below the largest value.</summary>
    public int Decades
    {
        get => (int)GetValue(DecadesProperty);
        set => SetValue(DecadesProperty, value);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _hover = e.GetPosition(this);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(RenderSize);
        dc.DrawRectangle(Brushes.White, null, bounds);
        _hitPoints.Clear();

        var plot = new Rect(LeftMargin, TopMargin,
            Math.Max(0, bounds.Width - LeftMargin - RightMargin), Math.Max(0, bounds.Height - TopMargin - BottomMargin));
        if (plot.Width < 60 || plot.Height < 60)
            return;

        var model = (Points ?? []).Where(p => p.Value > 0 && double.IsFinite(p.Value)).ToList();
        var main = ShowPoints ? model : [];
        var references = (References ?? []).Where(r => r.Points.Count > 0).ToList();
        var allValues = main.Select(p => p.Value)
            .Concat(references.SelectMany(r => r.Points.Select(p => p.Value)))
            .Where(v => v > 0 && double.IsFinite(v))
            .ToList();

        if (allValues.Count == 0)
        {
            var message = Text(
                Points is null ? "Run a calculation to see the abundances"
                : !ShowPoints && model.Count > 0 ? "This work is hidden and no reference data is shown"
                : "No abundances to show on this scale",
                14, TextBrush, LabelFont);
            dc.DrawText(message, new Point((bounds.Width - message.Width) / 2, (bounds.Height - message.Height) / 2));
            return;
        }

        var top = Math.Ceiling(Math.Log10(allValues.Max()));
        var bottom = top - Math.Max(2, Decades);
        bool Visible(double v) => v > 0 && Math.Log10(v) >= bottom;

        var allA = main.Where(p => Visible(p.Value)).Select(p => p.Nuclide.A)
            .Concat(references.SelectMany(r => r.Points.Where(p => Visible(p.Value)).Select(p => p.Nuclide.A)))
            .DefaultIfEmpty(56)
            .ToList();
        var minA = allA.Min() - 1;
        var maxA = allA.Max() + 1;

        double MapX(double a) => plot.Left + (a - minA) / (maxA - minA) * plot.Width;
        double MapY(double v) => plot.Bottom - (Math.Log10(v) - bottom) / (top - bottom) * plot.Height;

        DrawAxes(dc, plot, minA, maxA, bottom, top);

        dc.PushClip(new RectangleGeometry(plot));
        var modelByNuclide = model.GroupBy(p => p.Nuclide).ToDictionary(g => g.Key, g => g.First().Value);

        // The calculation, per element.
        foreach (var element in main.Where(p => Visible(p.Value)).GroupBy(p => p.Nuclide.Z).OrderBy(g => g.Key))
        {
            var brush = Frozen(new SolidColorBrush(Palette[element.Key % Palette.Length]));
            var pen = Frozen(new Pen(brush, 1.4));
            var isotopes = element.OrderBy(p => p.Nuclide.A).ToList();

            for (var i = 1; i < isotopes.Count; i++)
            {
                if (isotopes[i].Nuclide.A - isotopes[i - 1].Nuclide.A <= 2)
                {
                    dc.DrawLine(pen,
                        new Point(MapX(isotopes[i - 1].Nuclide.A), MapY(isotopes[i - 1].Value)),
                        new Point(MapX(isotopes[i].Nuclide.A), MapY(isotopes[i].Value)));
                }
            }

            foreach (var isotope in isotopes)
            {
                var position = new Point(MapX(isotope.Nuclide.A), MapY(isotope.Value));
                dc.DrawEllipse(isotope.IsStable ? brush : Brushes.White, pen, position, 3.2, 3.2);
                _hitPoints.Add((position, $"{isotope.Nuclide} — this work\n{YAxisTitle} = {isotope.Value:0.###E+00}\n{isotope.Details}"));
            }

            var peak = isotopes.MaxBy(p => p.Value)!;
            var symbol = Text(peak.Nuclide.Symbol, 12, brush, BoldFont);
            dc.DrawText(symbol, new Point(MapX(peak.Nuclide.A) - symbol.Width / 2, MapY(peak.Value) - symbol.Height - 4));
        }

        // Reference data on top.
        foreach (var series in references)
        {
            var pen = Frozen(new Pen(Frozen(new SolidColorBrush(series.Color)), 1.8));
            foreach (var (nuclide, value) in series.Points.Where(p => Visible(p.Value)))
            {
                var position = new Point(MapX(nuclide.A), MapY(value));
                DrawMarker(dc, series.Shape, position, 5.5, pen);
                var comparison = modelByNuclide.TryGetValue(nuclide, out var ours)
                    ? $"\nthis work = {ours:0.###E+00}\nthis work / reference = {ours / value:0.###} ({Math.Log10(ours / value):+0.00;-0.00} dex)"
                    : "\nnot in this calculation";
                _hitPoints.Add((position, $"{nuclide} — {series.Name}\nreference = {value:0.###E+00}{comparison}"));
            }
        }

        dc.Pop();

        if (references.Count > 0)
            DrawLegend(dc, plot, references);

        if (_hover is { } hover && plot.Contains(hover) && _hitPoints.Count > 0)
        {
            var nearest = _hitPoints.MinBy(p => (p.Position - hover).LengthSquared);
            if ((nearest.Position - hover).Length < 18)
            {
                dc.DrawEllipse(null, new Pen(TitleBrush, 1.5), nearest.Position, 7, 7);
                var text = Text(nearest.Readout, 12, Brushes.White, LabelFont);
                var box = new Rect(nearest.Position.X + 12, nearest.Position.Y + 12, text.Width + 16, text.Height + 10);
                if (box.Right > plot.Right) box.X = nearest.Position.X - box.Width - 12;
                if (box.Bottom > plot.Bottom) box.Y = nearest.Position.Y - box.Height - 12;
                dc.DrawRoundedRectangle(ReadoutBackground, null, box, 5, 5);
                dc.DrawText(text, new Point(box.X + 8, box.Y + 5));
            }
        }
    }

    private void DrawAxes(DrawingContext dc, Rect plot, double minA, double maxA, double bottom, double top)
    {
        for (var d = bottom; d <= top; d++)
        {
            var y = plot.Bottom - (d - bottom) / (top - bottom) * plot.Height;
            dc.DrawLine(GridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var label = Text(d == 0 ? "1" : "1E" + d.ToString("0", CultureInfo.InvariantCulture), 12, TextBrush, LabelFont);
            dc.DrawText(label, new Point(plot.Left - label.Width - 8, y - label.Height / 2));
        }

        var step = (maxA - minA) > 40 ? 5 : 2;
        for (var a = (int)Math.Ceiling(minA / step) * step; a <= maxA; a += step)
        {
            var x = plot.Left + (a - minA) / (maxA - minA) * plot.Width;
            dc.DrawLine(GridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var label = Text(a.ToString(CultureInfo.InvariantCulture), 12, TextBrush, LabelFont);
            dc.DrawText(label, new Point(x - label.Width / 2, plot.Bottom + 6));
        }

        dc.DrawRectangle(null, AxisPen, plot);
        var xTitle = Text("Mass number A", 14, TitleBrush, BoldFont);
        dc.DrawText(xTitle, new Point(plot.Left + (plot.Width - xTitle.Width) / 2, plot.Bottom + 26));
        var yTitle = Text(YAxisTitle, 14, TitleBrush, BoldFont);
        dc.PushTransform(new RotateTransform(-90, 16, plot.Top + plot.Height / 2));
        dc.DrawText(yTitle, new Point(16 - yTitle.Width / 2, plot.Top + plot.Height / 2 - yTitle.Height / 2));
        dc.Pop();
    }

    private void DrawLegend(DrawingContext dc, Rect plot, IReadOnlyList<ReferenceSeries> references)
    {
        var rows = new List<(FormattedText Text, ReferenceSeries? Series)>();
        if (ShowPoints)
            rows.Add((Text("This work (by element)", 12, TitleBrush, LabelFont), null));
        rows.AddRange(references.Select(r => (Text(r.Name, 12, TitleBrush, LabelFont), (ReferenceSeries?)r)));
        var width = rows.Max(r => r.Text.Width) + 34;
        var height = rows.Count * 20 + 8;
        var box = new Rect(plot.Right - width - 8, plot.Top + 8, width, height);
        dc.DrawRoundedRectangle(LegendBackground, LegendBorder, box, 4, 4);

        for (var i = 0; i < rows.Count; i++)
        {
            var y = box.Top + 4 + i * 20 + 10;
            var marker = new Point(box.Left + 14, y);
            if (rows[i].Series is { } series)
                DrawMarker(dc, series.Shape, marker, 5, Frozen(new Pen(Frozen(new SolidColorBrush(series.Color)), 1.8)));
            else
                dc.DrawEllipse(Frozen(new SolidColorBrush(Palette[0])), null, marker, 3.5, 3.5);
            dc.DrawText(rows[i].Text, new Point(box.Left + 26, y - rows[i].Text.Height / 2));
        }
    }

    private static void DrawMarker(DrawingContext dc, ReferenceShape shape, Point c, double r, Pen pen)
    {
        switch (shape)
        {
            case ReferenceShape.Square:
                dc.DrawRectangle(Brushes.White, pen, new Rect(c.X - r * 0.85, c.Y - r * 0.85, r * 1.7, r * 1.7));
                break;
            case ReferenceShape.Triangle:
                dc.DrawGeometry(Brushes.White, pen, Polygon(new Point(c.X, c.Y - r), new Point(c.X + r, c.Y + r * 0.8), new Point(c.X - r, c.Y + r * 0.8)));
                break;
            case ReferenceShape.Cross:
                dc.DrawLine(pen, new Point(c.X - r, c.Y - r), new Point(c.X + r, c.Y + r));
                dc.DrawLine(pen, new Point(c.X - r, c.Y + r), new Point(c.X + r, c.Y - r));
                break;
            default:
                dc.DrawGeometry(Brushes.White, pen, Polygon(new Point(c.X, c.Y - r), new Point(c.X + r, c.Y), new Point(c.X, c.Y + r), new Point(c.X - r, c.Y)));
                break;
        }
    }

    private static Geometry Polygon(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], isFilled: true, isClosed: true);
            ctx.PolyLineTo(points.Skip(1).ToList(), isStroked: true, isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    private FormattedText Text(string text, double size, Brush brush, Typeface font) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, font, size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        if (freezable.CanFreeze)
            freezable.Freeze();
        return freezable;
    }
}
