using System;
using System.Windows;
using System.Windows.Media;

namespace PadPeek.UI.Controls;

/// <summary>Stick position plot with crosshair and centre ring.</summary>
public sealed class StickView : FrameworkElement
{
    public static readonly DependencyProperty XProperty = DependencyProperty.Register(
        nameof(X), typeof(byte), typeof(StickView),
        new FrameworkPropertyMetadata((byte)128, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty YProperty = DependencyProperty.Register(
        nameof(Y), typeof(byte), typeof(StickView),
        new FrameworkPropertyMetadata((byte)128, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PressedProperty = DependencyProperty.Register(
        nameof(Pressed), typeof(bool), typeof(StickView),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Optional measured edge: max radius per equal angular sector (0 = not reached), 1 = ideal circle.</summary>
    public static readonly DependencyProperty ProfileProperty = DependencyProperty.Register(
        nameof(Profile), typeof(double[]), typeof(StickView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double[]? Profile { get => (double[]?)GetValue(ProfileProperty); set => SetValue(ProfileProperty, value); }

    private static readonly Pen ProfilePen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x40))), 1.6)
        { LineJoin = PenLineJoin.Round });
    private static readonly Brush ProfileFill = Freeze(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xB3, 0x40)));

    public byte X { get => (byte)GetValue(XProperty); set => SetValue(XProperty, value); }
    public byte Y { get => (byte)GetValue(YProperty); set => SetValue(YProperty, value); }
    public bool Pressed { get => (bool)GetValue(PressedProperty); set => SetValue(PressedProperty, value); }

    private static readonly Brush Accent = Freeze(new SolidColorBrush(Color.FromRgb(0x4C, 0x8D, 0xFF)));
    private static readonly Pen Faint = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0x22, 255, 255, 255))), 1));
    private static readonly Pen Ring = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255))), 1.2));
    private static readonly Brush Fill = Freeze(new SolidColorBrush(Color.FromArgb(0x10, 255, 255, 255)));

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = size / 2 - 2;

        dc.DrawEllipse(Pressed ? Freeze(new SolidColorBrush(Color.FromArgb(0x30, 0x4C, 0x8D, 0xFF))) : Fill, Ring, c, r, r);
        dc.DrawLine(Faint, new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        dc.DrawLine(Faint, new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));
        dc.DrawEllipse(null, Faint, c, r * 0.1, r * 0.1);

        if (Profile is { Length: > 2 } prof)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                bool started = false;
                for (int i = 0; i < prof.Length; i++)
                {
                    if (prof[i] <= 0) continue;
                    // sector centre angle, matching StickStats (atan2 + PI over 2*PI)
                    double a = (i + 0.5) / prof.Length * 2 * Math.PI - Math.PI;
                    double rr = Math.Min(prof[i], 1.15) * r;
                    var pt = new Point(c.X + Math.Cos(a) * rr, c.Y + Math.Sin(a) * rr);
                    if (!started) { ctx.BeginFigure(pt, true, true); started = true; }
                    else ctx.LineTo(pt, true, true);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(ProfileFill, ProfilePen, geo);
        }

        double nx = (X - 127.5) / 127.5, ny = (Y - 127.5) / 127.5;
        var dot = new Point(c.X + nx * r, c.Y + ny * r);
        dc.DrawLine(new Pen(Accent, 1.5), c, dot);
        dc.DrawEllipse(Accent, new Pen(Brushes.White, 1.5), dot, 5, 5);
    }

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
