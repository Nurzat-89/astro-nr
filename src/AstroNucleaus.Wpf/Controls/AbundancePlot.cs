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
    Circle,
    Plus,
    TriangleDown,
    Star,
}

/// <summary>Values from another study, already on the plot's scale.</summary>
public sealed record ReferenceSeries(string Name, Color Color, ReferenceShape Shape, IReadOnlyList<(Nuclide Nuclide, double Value)> Points);

/// <summary>
/// Abundance distribution versus mass number (log scale). The calculation is drawn per element (connected
/// isotopes, element labels); reference data from other studies is overlaid with distinct markers and a legend.
/// Hovering shows values and, for reference points, the ratio calculation / reference. The mouse wheel zooms around
/// the cursor, dragging pans, and a double-click returns to the automatic range (also after a change of scale).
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

    public static readonly DependencyProperty ShowLinesProperty = DependencyProperty.Register(
        nameof(ShowLines), typeof(bool), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ByElementProperty = DependencyProperty.Register(
        nameof(ByElement), typeof(bool), typeof(AbundancePlot),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnScaleChanged));

    public static readonly DependencyProperty YAxisTitleProperty = DependencyProperty.Register(
        nameof(YAxisTitle), typeof(string), typeof(AbundancePlot),
        new FrameworkPropertyMetadata("Y / Y₀(⁵⁶Fe)", FrameworkPropertyMetadataOptions.AffectsRender, OnScaleChanged));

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
    private static readonly Pen LegendMarkerPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x1B, 0x23, 0x30)), 1.8));
    private static readonly Pen ElementChainPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x8A, 0x94, 0xA3)), 1.3));
    private static readonly Pen ElementChainDashedPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x8A, 0x94, 0xA3)), 1.1) { DashStyle = new DashStyle([4, 3], 0) });
    private static readonly Pen AxisPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xD8)), 1));
    private static readonly Pen GridPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEB, 0xF0)), 1));
    private static readonly Typeface LabelFont = new("Segoe UI");
    private static readonly Typeface BoldFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private readonly List<(Point Position, string Readout)> _hitPoints = [];
    private Point? _hover;

    // View: mass-number range and log10 abundance range. _view is null for the automatic range.
    private (double MinA, double MaxA, double Bottom, double Top)? _view;
    private (double MinA, double MaxA, double Bottom, double Top)? _shownView;
    private Rect _plotArea;
    private Point? _dragStart;
    private (double MinA, double MaxA, double Bottom, double Top)? _dragView;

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

    /// <summary>
    /// Connect isotopes of the same element (A apart by at most 2) with lines: solid for the calculation,
    /// dashed for reference data.
    /// </summary>
    public bool ShowLines
    {
        get => (bool)GetValue(ShowLinesProperty);
        set => SetValue(ShowLinesProperty, value);
    }

    /// <summary>
    /// Elements instead of isotopes: the x axis is the proton number Z, each point is one element (its nuclide's
    /// A is ignored), and lines join neighbouring elements.
    /// </summary>
    public bool ByElement
    {
        get => (bool)GetValue(ByElementProperty);
        set => SetValue(ByElementProperty, value);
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
        if (_dragStart is { } start && _dragView is { } view && _plotArea.Width > 0)
        {
            // Pan: the data under the cursor follows the mouse.
            var dA = -(_hover.Value.X - start.X) / _plotArea.Width * (view.MaxA - view.MinA);
            var dLog = (_hover.Value.Y - start.Y) / _plotArea.Height * (view.Top - view.Bottom);
            _view = (view.MinA + dA, view.MaxA + dA, view.Bottom + dLog, view.Top + dLog);
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var position = e.GetPosition(this);
        if (!_plotArea.Contains(position))
            return;

        if (e.ClickCount == 2)
        {
            ResetView();
        }
        else if (CaptureMouse())
        {
            _dragStart = position;
            _dragView = _shownView;
            Cursor = Cursors.SizeAll;
        }

        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_dragStart is null)
            return;

        _dragStart = null;
        _dragView = null;
        Cursor = null;
        ReleaseMouseCapture();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _dragStart = null;
        _dragView = null;
        Cursor = null;
    }

    /// <summary>Wheel zooms around the cursor; Shift: mass number only, Ctrl: abundance only.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        var position = e.GetPosition(this);
        if (_shownView is not { } view || !_plotArea.Contains(position))
            return;

        var factor = Math.Pow(1.2, -e.Delta / 120.0); // < 1 zooms in
        var zoomA = !Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var zoomY = !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        var a = view.MinA + (position.X - _plotArea.Left) / _plotArea.Width * (view.MaxA - view.MinA);
        var log = view.Bottom + (_plotArea.Bottom - position.Y) / _plotArea.Height * (view.Top - view.Bottom);

        var (minA, maxA) = zoomA ? Zoom(view.MinA, view.MaxA, a, factor, 3, 400) : (view.MinA, view.MaxA);
        var (bottom, top) = zoomY ? Zoom(view.Bottom, view.Top, log, factor, 0.3, 40) : (view.Bottom, view.Top);
        _view = (minA, maxA, bottom, top);
        InvalidateVisual();
        e.Handled = true;

        static (double, double) Zoom(double low, double high, double anchor, double factor, double minSpan, double maxSpan)
        {
            var span = Math.Clamp((high - low) * factor, minSpan, maxSpan);
            var f = (anchor - low) / (high - low);
            return (anchor - f * span, anchor - f * span + span);
        }
    }

    /// <summary>Back to the automatic range.</summary>
    public void ResetView()
    {
        _view = null;
        InvalidateVisual();
    }

    private static void OnScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((AbundancePlot)d)._view = null;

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

        // Automatic range: the largest value and Decades below it, all mass numbers in that range.
        var autoTop = Math.Ceiling(Math.Log10(allValues.Max()));
        var autoBottom = autoTop - Math.Max(2, Decades);
        bool InAutoRange(double v) => v > 0 && Math.Log10(v) >= autoBottom;

        var allA = main.Where(p => InAutoRange(p.Value)).Select(p => X(p.Nuclide))
            .Concat(references.SelectMany(r => r.Points.Where(p => InAutoRange(p.Value)).Select(p => X(p.Nuclide))))
            .DefaultIfEmpty(ByElement ? 26 : 56)
            .ToList();

        // A zoomed or panned view replaces it; points outside are clipped.
        var (minA, maxA, bottom, top) = _view ?? (allA.Min() - 1.0, allA.Max() + 1.0, autoBottom, autoTop);
        _shownView = (minA, maxA, bottom, top);
        _plotArea = plot;
        bool Visible(double v) => v > 0 && (_view is not null || Math.Log10(v) >= autoBottom);

        int X(Nuclide n) => ByElement ? n.Z : n.A;
        string Label(Nuclide n) => ByElement ? $"{n.Symbol} (Z = {n.Z})" : n.ToString();
        double MapX(double a) => plot.Left + (a - minA) / (maxA - minA) * plot.Width;
        double MapY(double v) => plot.Bottom - (Math.Log10(v) - bottom) / (top - bottom) * plot.Height;

        DrawAxes(dc, plot, minA, maxA, bottom, top);

        dc.PushClip(new RectangleGeometry(plot));
        var modelByNuclide = model.GroupBy(p => p.Nuclide).ToDictionary(g => g.Key, g => g.First().Value);

        // By element: grey lines join neighbouring elements (gaps of one element, e.g. Tc or Pm, are bridged).
        if (ByElement && ShowLines)
        {
            void Chain(IEnumerable<(Nuclide Nuclide, double Value)> points, Pen pen)
            {
                var ordered = points.Where(p => Visible(p.Value)).OrderBy(p => p.Nuclide.Z).ToList();
                for (var i = 1; i < ordered.Count; i++)
                {
                    if (ordered[i].Nuclide.Z - ordered[i - 1].Nuclide.Z <= 2)
                    {
                        dc.DrawLine(pen,
                            new Point(MapX(ordered[i - 1].Nuclide.Z), MapY(ordered[i - 1].Value)),
                            new Point(MapX(ordered[i].Nuclide.Z), MapY(ordered[i].Value)));
                    }
                }
            }

            Chain(main.Select(p => (p.Nuclide, p.Value)), ElementChainPen);
            foreach (var series in references)
                Chain(series.Points, ElementChainDashedPen);
        }

        // The calculation, per element.
        foreach (var element in main.Where(p => Visible(p.Value)).GroupBy(p => p.Nuclide.Z).OrderBy(g => g.Key))
        {
            var brush = ElementBrush(element.Key);
            var pen = Frozen(new Pen(brush, 1.4));
            var isotopes = element.OrderBy(p => p.Nuclide.A).ToList();

            for (var i = 1; ShowLines && i < isotopes.Count; i++)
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
                var position = new Point(MapX(X(isotope.Nuclide)), MapY(isotope.Value));
                dc.DrawEllipse(isotope.IsStable ? brush : Brushes.White, pen, position, 3.2, 3.2);
                if (plot.Contains(position))
                    _hitPoints.Add((position, $"{Label(isotope.Nuclide)} — this work\n{YAxisTitle} = {isotope.Value:0.###E+00}\n{isotope.Details}"));
            }

            var peak = isotopes.MaxBy(p => p.Value)!;
            var symbol = Text(peak.Nuclide.Symbol, 12, brush, BoldFont);
            dc.DrawText(symbol, new Point(MapX(X(peak.Nuclide)) - symbol.Width / 2, MapY(peak.Value) - symbol.Height - 4));
        }

        // Reference data on top: coloured by element like the calculation, told apart by marker shape.
        foreach (var series in references)
        {
            foreach (var element in series.Points.Where(p => Visible(p.Value)).GroupBy(p => p.Nuclide.Z))
            {
                var brush = ElementBrush(element.Key);
                var pen = Frozen(new Pen(brush, 1.8));
                var isotopes = element.OrderBy(p => p.Nuclide.A).ToList();

                if (ShowLines)
                {
                    // Dashed, so reference lines are told apart from the calculation.
                    var linePen = Frozen(new Pen(brush, 1.2) { DashStyle = new DashStyle([4, 3], 0) });
                    for (var i = 1; i < isotopes.Count; i++)
                    {
                        if (isotopes[i].Nuclide.A - isotopes[i - 1].Nuclide.A <= 2)
                        {
                            dc.DrawLine(linePen,
                                new Point(MapX(isotopes[i - 1].Nuclide.A), MapY(isotopes[i - 1].Value)),
                                new Point(MapX(isotopes[i].Nuclide.A), MapY(isotopes[i].Value)));
                        }
                    }
                }

                foreach (var (nuclide, value) in isotopes)
                {
                    var position = new Point(MapX(X(nuclide)), MapY(value));
                    DrawMarker(dc, series.Shape, position, 5.5, pen);
                    var comparison = modelByNuclide.TryGetValue(nuclide, out var ours)
                        ? $"\nthis work = {ours:0.###E+00}\nthis work / reference = {ours / value:0.###} ({Math.Log10(ours / value):+0.00;-0.00} dex)"
                        : "\nnot in this calculation";
                    if (plot.Contains(position))
                        _hitPoints.Add((position, $"{Label(nuclide)} — {series.Name}\nreference = {value:0.###E+00}{comparison}"));
                }
            }
        }

        // Element labels for reference data when the calculation does not label them.
        var labelled = main.Where(p => Visible(p.Value)).Select(p => p.Nuclide.Z).ToHashSet();
        foreach (var element in references.SelectMany(r => r.Points).Where(p => Visible(p.Value) && !labelled.Contains(p.Nuclide.Z))
                     .GroupBy(p => p.Nuclide.Z))
        {
            var peak = element.MaxBy(p => p.Value);
            var symbol = Text(peak.Nuclide.Symbol, 12, ElementBrush(element.Key), BoldFont);
            dc.DrawText(symbol, new Point(MapX(X(peak.Nuclide)) - symbol.Width / 2, MapY(peak.Value) - symbol.Height - 6));
        }

        dc.Pop();

        if (references.Count > 0)
            DrawLegend(dc, plot, references);

        var hint = Text(_view is null ? "Wheel: zoom · drag: pan" : "Double-click: reset view", 11, TextBrush, LabelFont);
        dc.DrawText(hint, new Point(plot.Right - hint.Width - 4, plot.Bottom + 26));

        if (_dragStart is null && _hover is { } hover && plot.Contains(hover) && _hitPoints.Count > 0)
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
        // Decades; when zoomed in to a few decades, also 2× and 5×.
        int[] mantissas = top - bottom < 3 ? [1, 2, 5] : [1];
        for (var d = (int)Math.Floor(bottom); d <= (int)Math.Ceiling(top); d++)
        {
            foreach (var m in mantissas)
            {
                var log = d + Math.Log10(m);
                if (log < bottom - 1e-9 || log > top + 1e-9)
                    continue;

                var y = plot.Bottom - (log - bottom) / (top - bottom) * plot.Height;
                dc.DrawLine(GridPen, new Point(plot.Left, y), new Point(plot.Right, y));
                var exponent = d.ToString("0", CultureInfo.InvariantCulture);
                var text = m == 1 ? (d == 0 ? "1" : "1E" + exponent) : (d == 0 ? $"{m}" : $"{m}E{exponent}");
                var label = Text(text, 12, TextBrush, LabelFont);
                dc.DrawText(label, new Point(plot.Left - label.Width - 8, y - label.Height / 2));
            }
        }

        var range = maxA - minA;
        var step = range <= 12 ? 1 : range <= 30 ? 2 : range <= 80 ? 5 : 10;
        for (var a = (int)Math.Ceiling(minA / step) * step; a <= maxA; a += step)
        {
            var x = plot.Left + (a - minA) / (maxA - minA) * plot.Width;
            dc.DrawLine(GridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            var label = Text(a.ToString(CultureInfo.InvariantCulture), 12, TextBrush, LabelFont);
            dc.DrawText(label, new Point(x - label.Width / 2, plot.Bottom + 6));
        }

        dc.DrawRectangle(null, AxisPen, plot);
        var xTitle = Text(ByElement ? "Proton number Z (element)" : "Mass number A", 14, TitleBrush, BoldFont);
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
            // Colours stand for elements, so the legend shows only the marker shape of each dataset.
            if (rows[i].Series is { } series)
                DrawMarker(dc, series.Shape, marker, 5, LegendMarkerPen);
            else
                dc.DrawEllipse(TitleBrush, null, marker, 3.5, 3.5);
            dc.DrawText(rows[i].Text, new Point(box.Left + 26, y - rows[i].Text.Height / 2));
        }
    }

    /// <summary>Colour of an element, shared by the calculation and all reference data.</summary>
    private static Brush ElementBrush(int z) => ElementBrushes[z % ElementBrushes.Length];

    private static readonly Brush[] ElementBrushes = [.. Palette.Select(c => Frozen(new SolidColorBrush(c)))];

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
            case ReferenceShape.Circle:
                dc.DrawEllipse(Brushes.White, pen, c, r * 0.9, r * 0.9);
                break;
            case ReferenceShape.Plus:
                dc.DrawLine(pen, new Point(c.X - r * 1.1, c.Y), new Point(c.X + r * 1.1, c.Y));
                dc.DrawLine(pen, new Point(c.X, c.Y - r * 1.1), new Point(c.X, c.Y + r * 1.1));
                break;
            case ReferenceShape.TriangleDown:
                dc.DrawGeometry(Brushes.White, pen, Polygon(new Point(c.X, c.Y + r), new Point(c.X + r, c.Y - r * 0.8), new Point(c.X - r, c.Y - r * 0.8)));
                break;
            case ReferenceShape.Star:
                for (var k = 0; k < 3; k++)
                {
                    var angle = Math.PI / 2 + k * Math.PI / 3;
                    var (dx, dy) = (r * 1.1 * Math.Cos(angle), r * 1.1 * Math.Sin(angle));
                    dc.DrawLine(pen, new Point(c.X - dx, c.Y - dy), new Point(c.X + dx, c.Y + dy));
                }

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
