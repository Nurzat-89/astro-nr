using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AstroNucleaus.Wpf.Controls;

/// <summary>A curve; X is log₁₀ of the quantity on the horizontal axis, Y its plain value.</summary>
public sealed record PlotSeries(string Name, IReadOnlyList<(double LogX, double Y)> Points);

/// <summary>Curves over a logarithmic x axis, with a linear or logarithmic y axis, a legend and a readout.</summary>
public sealed class LogXPlot : FrameworkElement
{
    public static readonly DependencyProperty SeriesProperty = Register(nameof(Series), typeof(IReadOnlyList<PlotSeries>), null);
    public static readonly DependencyProperty XTitleProperty = Register(nameof(XTitle), typeof(string), string.Empty);
    public static readonly DependencyProperty YTitleProperty = Register(nameof(YTitle), typeof(string), string.Empty);
    public static readonly DependencyProperty LogYProperty = Register(nameof(LogY), typeof(bool), false);
    public static readonly DependencyProperty MarkerLogXProperty = Register(nameof(MarkerLogX), typeof(double), double.NaN);

    private const double LeftMargin = 76;
    private const double RightMargin = 110;
    private const double TopMargin = 14;
    private const double BottomMargin = 50;
    private const int Decades = 8;

    private static readonly Color[] Palette =
    [
        Color.FromRgb(0x1E, 0x6F, 0xE8), Color.FromRgb(0xC4, 0x4E, 0x0A), Color.FromRgb(0x12, 0x80, 0x62),
        Color.FromRgb(0x8A, 0x3F, 0xC4), Color.FromRgb(0xC2, 0x18, 0x5B), Color.FromRgb(0x6B, 0x72, 0x80),
        Color.FromRgb(0x9A, 0x73, 0x00), Color.FromRgb(0x0E, 0x7C, 0x9B),
    ];

    private static readonly Brush TextBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x3E, 0x48, 0x57)));
    private static readonly Brush TitleBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x1B, 0x23, 0x30)));
    private static readonly Brush ReadoutBackground = Frozen(new SolidColorBrush(Color.FromArgb(0xF2, 0x1B, 0x23, 0x30)));
    private static readonly Pen AxisPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xD8)), 1));
    private static readonly Pen GridPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEB, 0xF0)), 1));
    private static readonly Pen MarkerPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x87, 0x92, 0xA2)), 1.2) { DashStyle = DashStyles.Dash });
    private static readonly Typeface Font = new("Segoe UI");
    private static readonly Typeface Bold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private Point? _hover;

    public LogXPlot()
    {
        ClipToBounds = true;
    }

    public IReadOnlyList<PlotSeries>? Series
    {
        get => (IReadOnlyList<PlotSeries>?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public string XTitle
    {
        get => (string)GetValue(XTitleProperty);
        set => SetValue(XTitleProperty, value);
    }

    public string YTitle
    {
        get => (string)GetValue(YTitleProperty);
        set => SetValue(YTitleProperty, value);
    }

    public bool LogY
    {
        get => (bool)GetValue(LogYProperty);
        set => SetValue(LogYProperty, value);
    }

    /// <summary>Position of a dashed vertical line (log₁₀ of x); NaN for none.</summary>
    public double MarkerLogX
    {
        get => (double)GetValue(MarkerLogXProperty);
        set => SetValue(MarkerLogXProperty, value);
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
        var plot = new Rect(LeftMargin, TopMargin, Math.Max(0, bounds.Width - LeftMargin - RightMargin), Math.Max(0, bounds.Height - TopMargin - BottomMargin));
        var series = Series?.Where(s => s.Points.Count > 1).ToList();
        if (series is null || series.Count == 0 || plot.Width < 60 || plot.Height < 60)
        {
            var message = Text("Run a calculation to see the curves", 14, TextBrush, Font);
            dc.DrawText(message, new Point((bounds.Width - message.Width) / 2, (bounds.Height - message.Height) / 2));
            return;
        }

        var minX = series.Min(s => s.Points[0].LogX);
        var maxX = series.Max(s => s.Points[^1].LogX);
        var maxY = series.Max(s => s.Points.Max(p => p.Y));
        double low, high, step;
        if (LogY)
        {
            high = Math.Ceiling(Math.Log10(Math.Max(maxY, 1e-300)));
            low = high - Decades;
            step = 1;
        }
        else
        {
            var raw = Math.Max(maxY, 1e-300) / 5;
            var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            step = new[] { 1.0, 2, 2.5, 5, 10 }.First(m => m * magnitude >= raw * 0.999) * magnitude;
            low = 0;
            high = Math.Ceiling(maxY / step - 1e-9) * step;
        }

        double X(double logX) => plot.Left + (logX - minX) / Math.Max(maxX - minX, 1e-9) * plot.Width;
        double Y(double value) =>
            plot.Bottom - ((LogY ? Math.Log10(Math.Max(value, 1e-300)) : value) - low) / (high - low) * plot.Height;

        for (var k = 0; k <= (int)Math.Round((high - low) / step); k++)
        {
            var value = low + k * step;
            var y = plot.Bottom - (value - low) / (high - low) * plot.Height;
            dc.DrawLine(GridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            var label = Text(LogY ? $"1E{value:0}" : $"{value:0.###}", 12, TextBrush, Font);
            dc.DrawText(label, new Point(plot.Left - label.Width - 8, y - label.Height / 2));
        }

        var every = Math.Max(1, (int)Math.Ceiling((maxX - minX) * 48 / plot.Width));
        for (var d = (int)Math.Ceiling(minX - 1e-9); d <= maxX + 1e-9; d++)
        {
            if (d % every != 0)
                continue;
            dc.DrawLine(GridPen, new Point(X(d), plot.Top), new Point(X(d), plot.Bottom));
            var label = Text($"1E{d}", 12, TextBrush, Font);
            dc.DrawText(label, new Point(X(d) - label.Width / 2, plot.Bottom + 6));
        }

        dc.DrawRectangle(null, AxisPen, plot);
        var xTitle = Text(XTitle, 14, TitleBrush, Bold);
        dc.DrawText(xTitle, new Point(plot.Left + (plot.Width - xTitle.Width) / 2, plot.Bottom + 26));
        var yTitle = Text(YTitle, 14, TitleBrush, Bold);
        var middle = plot.Top + plot.Height / 2;
        dc.PushTransform(new RotateTransform(-90, 16, middle));
        dc.DrawText(yTitle, new Point(16 - yTitle.Width / 2, middle - yTitle.Height / 2));
        dc.Pop();

        dc.PushClip(new RectangleGeometry(plot));
        if (!double.IsNaN(MarkerLogX))
            dc.DrawLine(MarkerPen, new Point(X(MarkerLogX), plot.Top), new Point(X(MarkerLogX), plot.Bottom));
        for (var i = 0; i < series.Count; i++)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                // Keep points far below the axis finite.
                var points = series[i].Points.Select(p => new Point(X(p.LogX), Math.Min(Y(p.Y), plot.Bottom + 1000))).ToList();
                ctx.BeginFigure(points[0], false, false);
                ctx.PolyLineTo(points.Skip(1).ToList(), true, true);
            }

            geometry.Freeze();
            dc.DrawGeometry(null, PenOf(i), geometry);
        }

        dc.Pop();

        for (var i = 0; i < series.Count; i++)
        {
            var y = plot.Top + 10 + 20 * i;
            dc.DrawLine(PenOf(i), new Point(plot.Right + 10, y), new Point(plot.Right + 30, y));
            var name = Text(series[i].Name, 12, TextBrush, Font);
            dc.DrawText(name, new Point(plot.Right + 36, y - name.Height / 2));
        }

        if (_hover is { } hover && plot.Contains(hover))
        {
            var logX = minX + (hover.X - plot.Left) / plot.Width * (maxX - minX);
            var lines = series.Select(s => $"{s.Name}: {s.Points.MinBy(p => Math.Abs(p.LogX - logX)).Y:0.###E+00}");
            var text = Text($"x = {Math.Pow(10, logX):0.##E+00}\n{string.Join('\n', lines)}", 12, Brushes.White, Font);
            var box = new Rect(hover.X + 12, hover.Y + 12, text.Width + 16, text.Height + 10);
            if (box.Right > plot.Right) box.X = hover.X - box.Width - 12;
            if (box.Bottom > plot.Bottom) box.Y = Math.Max(plot.Top, hover.Y - box.Height - 12);
            dc.DrawRoundedRectangle(ReadoutBackground, null, box, 5, 5);
            dc.DrawText(text, new Point(box.X + 8, box.Y + 5));
        }
    }

    private static Pen PenOf(int i) => Frozen(new Pen(new SolidColorBrush(Palette[i % Palette.Length]), 1.8));

    private FormattedText Text(string text, double size, Brush brush, Typeface font) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, font, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static DependencyProperty Register(string name, Type type, object? defaultValue) => DependencyProperty.Register(
        name, type, typeof(LogXPlot), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
