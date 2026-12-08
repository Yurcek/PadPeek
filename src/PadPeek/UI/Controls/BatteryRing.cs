using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PadPeek.Core;

namespace PadPeek.UI.Controls;

/// <summary>Circular battery gauge with the percentage (and a bolt while charging) in the middle.</summary>
public sealed class BatteryRing : FrameworkElement
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
        nameof(Percent), typeof(int), typeof(BatteryRing),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
        nameof(Status), typeof(BatteryStatus), typeof(BatteryRing),
        new FrameworkPropertyMetadata(BatteryStatus.Unknown, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(BatteryRing),
        new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LowThresholdProperty = DependencyProperty.Register(
        nameof(LowThreshold), typeof(int), typeof(BatteryRing),
        new FrameworkPropertyMetadata(20, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>0..100, or -1 when unknown.</summary>
    public int Percent { get => (int)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
    public BatteryStatus Status { get => (BatteryStatus)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public int LowThreshold { get => (int)GetValue(LowThresholdProperty); set => SetValue(LowThresholdProperty, value); }

    public static Color LevelColor(int percent, BatteryStatus status, int low = 20)
    {
        if (percent < 0) return Color.FromRgb(0x8A, 0x8F, 0x99);
        if (status is BatteryStatus.Charging or BatteryStatus.Full) return Color.FromRgb(0x30, 0xD1, 0x58);
        if (percent <= low) return Color.FromRgb(0xFF, 0x5F, 0x57);
        if (percent <= 40) return Color.FromRgb(0xFF, 0xB3, 0x40);
        return Color.FromRgb(0x30, 0xD1, 0x58);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        double t = Thickness;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = (size - t) / 2;

        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x26, 255, 255, 255)), t), c, r, r);

        int pct = Percent;
        var color = LevelColor(pct, Status, LowThreshold);
        if (pct > 0)
        {
            var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            if (pct >= 100)
            {
                dc.DrawEllipse(null, pen, c, r, r);
            }
            else
            {
                double a = pct / 100.0 * 2 * Math.PI;
                var start = new Point(c.X, c.Y - r);
                var end = new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a));
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(start, false, false);
                    ctx.ArcTo(end, new Size(r, r), 0, pct > 50, SweepDirection.Clockwise, true, false);
                }
                g.Freeze();
                dc.DrawGeometry(null, pen, g);
            }
        }

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        string label = pct < 0 ? "—" : pct + "%";
        var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            size * 0.24, Brushes.White, dpi);

        bool charging = Status is BatteryStatus.Charging;
        if (charging)
        {
            var bolt = new FormattedText("", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                size * 0.15, new SolidColorBrush(color), dpi);
            double total = bolt.Height * 0.8 + text.Height;
            double top = c.Y - total / 2;
            dc.DrawText(bolt, new Point(c.X - bolt.Width / 2, top));
            dc.DrawText(text, new Point(c.X - text.Width / 2, top + bolt.Height * 0.8));
        }
        else
        {
            dc.DrawText(text, new Point(c.X - text.Width / 2, c.Y - text.Height / 2));
        }
    }
}
