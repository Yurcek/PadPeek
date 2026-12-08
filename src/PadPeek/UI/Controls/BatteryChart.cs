using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using PadPeek.Services;

namespace PadPeek.UI.Controls;

/// <summary>Step chart of battery level over the last <see cref="Hours"/> hours; charging runs in blue.</summary>
public sealed class BatteryChart : FrameworkElement
{
    public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
        nameof(Samples), typeof(IReadOnlyList<BatterySample>), typeof(BatteryChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HoursProperty = DependencyProperty.Register(
        nameof(Hours), typeof(int), typeof(BatteryChart),
        new FrameworkPropertyMetadata(24, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<BatterySample>? Samples
    {
        get => (IReadOnlyList<BatterySample>?)GetValue(SamplesProperty);
        set => SetValue(SamplesProperty, value);
    }

    public int Hours { get => (int)GetValue(HoursProperty); set => SetValue(HoursProperty, value); }

    public BatteryChart()
    {
        // Weak subscription: redraw the "no data" caption in the new language.
        System.ComponentModel.PropertyChangedEventManager.AddHandler(Loc.I, OnLanguageChanged, string.Empty);
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => InvalidateVisual();

    private static readonly Color Green = Color.FromRgb(0x30, 0xD1, 0x58);
    private static readonly Color Blue = Color.FromRgb(0x4C, 0x8D, 0xFF);
    private static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(25);

    protected override void OnRender(DrawingContext dc)
    {
        const double left = 40, bottom = 24, top = 8, right = 8;
        double w = ActualWidth - left - right, h = ActualHeight - top - bottom;
        if (w <= 10 || h <= 10) return;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var labelBrush = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255));
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(0x1A, 255, 255, 255)), 1) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0) };
        var typeface = new Typeface("Segoe UI");

        var now = DateTime.Now;
        var from = now - TimeSpan.FromHours(Hours);
        double X(DateTime t) => left + (t - from).TotalSeconds / (now - from).TotalSeconds * w;
        double Y(int p) => top + (1 - p / 100.0) * h;

        foreach (int p in new[] { 0, 50, 100 })
        {
            dc.DrawLine(gridPen, new Point(left, Y(p)), new Point(left + w, Y(p)));
            var ft = new FormattedText(p + "%", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 11, labelBrush, dpi);
            dc.DrawText(ft, new Point(left - ft.Width - 8, Y(p) - ft.Height / 2));
        }

        int step = Hours <= 6 ? 1 : Hours <= 12 ? 2 : 4;
        var tick = new DateTime(from.Year, from.Month, from.Day, from.Hour, 0, 0).AddHours(1);
        while (tick.Hour % step != 0) tick = tick.AddHours(1);
        for (; tick < now; tick = tick.AddHours(step))
        {
            var ft = new FormattedText(tick.ToString("HH:mm"), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, 11, labelBrush, dpi);
            double x = X(tick);
            if (x - ft.Width / 2 < left || x + ft.Width / 2 > left + w) continue;
            dc.DrawText(ft, new Point(x - ft.Width / 2, top + h + 6));
        }

        var samples = (Samples ?? Array.Empty<BatterySample>()).OrderBy(s => s.Time).ToList();
        // keep the last sample before the window so the line starts at the left edge
        int firstIdx = samples.FindLastIndex(s => s.Time < from);
        if (firstIdx > 0) samples = samples.Skip(firstIdx).ToList();

        if (samples.Count == 0 || samples[^1].Time < from)
        {
            var ft = new FormattedText(Loc.Plural("stats.chartEmpty", Hours), CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight, typeface, 13, labelBrush, dpi);
            dc.DrawText(ft, new Point(left + (w - ft.Width) / 2, top + (h - ft.Height) / 2));
            return;
        }

        dc.PushClip(new RectangleGeometry(new Rect(left, top - 2, w, h + 4)));
        // Split into continuous segments (a gap means the pad was off / disconnected).
        for (int i = 0; i < samples.Count; i++)
        {
            var a = samples[i];
            DateTime endTime;
            if (i + 1 < samples.Count)
            {
                var b = samples[i + 1];
                endTime = b.Time - a.Time > MaxGap ? a.Time + TimeSpan.FromMinutes(10) : b.Time;
            }
            else
            {
                endTime = now - a.Time > MaxGap ? a.Time + TimeSpan.FromMinutes(10) : now;
            }

            double x1 = Math.Max(X(a.Time), left), x2 = Math.Min(X(endTime), left + w);
            if (x2 <= x1) continue;
            var color = a.Charging ? Blue : Green;
            var area = new LinearGradientBrush(Color.FromArgb(0x55, color.R, color.G, color.B),
                Color.FromArgb(0x05, color.R, color.G, color.B), 90);
            double y = Y(a.Percent);
            dc.DrawRectangle(area, null, new Rect(x1, y, x2 - x1, top + h - y));
            dc.DrawLine(new Pen(new SolidColorBrush(color), 2), new Point(x1, y), new Point(x2, y));

            if (i + 1 < samples.Count && samples[i + 1].Time - a.Time <= MaxGap)
            {
                double y2 = Y(samples[i + 1].Percent);
                dc.DrawLine(new Pen(new SolidColorBrush(color), 2), new Point(x2, y), new Point(x2, y2));
            }
        }
        dc.Pop();

        // marker on the latest reading
        var lastSample = samples[^1];
        if (now - lastSample.Time <= MaxGap)
        {
            var c = lastSample.Charging ? Blue : Green;
            var pt = new Point(left + w, Y(lastSample.Percent));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x40, c.R, c.G, c.B)), null, pt, 7, 7);
            dc.DrawEllipse(new SolidColorBrush(c), new Pen(Brushes.White, 1.5), pt, 3.5, 3.5);
        }
    }
}
