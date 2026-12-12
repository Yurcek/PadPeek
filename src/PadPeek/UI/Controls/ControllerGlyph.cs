using System;
using System.Windows;
using System.Windows.Media;
using PadPeek.Core;

namespace PadPeek.UI.Controls;

/// <summary>
/// Vector drawing of a PlayStation-style pad (or, with <see cref="IsXbox"/>, an Xbox-layout pad) on a 240×160 canvas.
/// With <see cref="Live"/> it lights pressed buttons, moves the sticks and fills the triggers.
/// </summary>
public sealed class ControllerGlyph : FrameworkElement
{
    private const double CanvasW = 240, CanvasH = 160;

    private static readonly Geometry Body = Frozen(
        "M120,26 C140,26 158,18 180,18 C200,18 214,26 220,40 C228,60 238,100 236,126 " +
        "C234,146 222,156 208,154 C196,152 188,140 181,126 C174,112 166,104 150,104 L90,104 " +
        "C74,104 66,112 59,126 C52,140 44,152 32,154 C18,156 6,146 4,126 C2,100 12,60 20,40 " +
        "C26,26 40,18 60,18 C82,18 100,26 120,26 Z");

    private static readonly Geometry Plate = Frozen(
        "M86,62 L154,62 C162,76 166,92 162,108 L78,108 C74,92 78,76 86,62 Z");

    private static readonly Geometry Touchpad = Frozen(
        "M84,22 C100,27 140,27 156,22 L152,60 C134,64 106,64 88,60 Z");

    private static readonly Geometry TriangleSymbol = Frozen("M0,-3.4 L3.1,2.2 L-3.1,2.2 Z");

    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(ControllerState), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(ControllerState.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDarkProperty = DependencyProperty.Register(
        nameof(IsDark), typeof(bool), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsXboxProperty = DependencyProperty.Register(
        nameof(IsXbox), typeof(bool), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LiveProperty = DependencyProperty.Register(
        nameof(Live), typeof(bool), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LightbarColorProperty = DependencyProperty.Register(
        nameof(LightbarColor), typeof(Color), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(Color.FromRgb(0x4C, 0x8D, 0xFF), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TouchpadSizeProperty = DependencyProperty.Register(
        nameof(TouchpadSize), typeof(Size), typeof(ControllerGlyph),
        new FrameworkPropertyMetadata(new Size(1920, 1080), FrameworkPropertyMetadataOptions.AffectsRender));

    public ControllerState State { get => (ControllerState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public bool IsDark { get => (bool)GetValue(IsDarkProperty); set => SetValue(IsDarkProperty, value); }
    /// <summary>Offset sticks, A/B/X/Y and a home button instead of touchpad and lightbar (Xiaomi gamepad).</summary>
    public bool IsXbox { get => (bool)GetValue(IsXboxProperty); set => SetValue(IsXboxProperty, value); }
    public bool Live { get => (bool)GetValue(LiveProperty); set => SetValue(LiveProperty, value); }
    public Color LightbarColor { get => (Color)GetValue(LightbarColorProperty); set => SetValue(LightbarColorProperty, value); }
    public Size TouchpadSize { get => (Size)GetValue(TouchpadSizeProperty); set => SetValue(TouchpadSizeProperty, value); }

    private sealed record Palette(
        Brush Body, Pen Outline, Brush Plate, Brush Touchpad, Pen TouchpadStroke,
        Brush Dpad, Brush Face, Pen Symbol, Brush Stick, Brush StickCap, Brush Small, Brush Bumper);

    private static readonly Palette Light = new(
        Vertical("#FFF7F8FB", "#FFD3D7DF"), Pen("#FFB6BCC7", 1),
        Solid("#FF1B1D23"), Vertical("#FFEFF1F5", "#FFDFE2E8"), Pen("#FFC3C8D1", 0.8),
        Solid("#FF3B3F49"), Solid("#FFEDEFF3"), Pen("#FF7E8796", 1.1),
        Solid("#FF2A2D35"), Vertical("#FF3A3E48", "#FF22252B"), Solid("#FF9AA1AD"), Solid("#FF22252B"));

    private static readonly Palette Dark = new(
        Vertical("#FF30333C", "#FF17181D"), Pen("#FF464B56", 1),
        Solid("#FF121317"), Vertical("#FF262930", "#FF1D1F25"), Pen("#FF3B3F49", 0.8),
        Solid("#FF3B3F49"), Solid("#FF2B2E36"), Pen("#FFA3ABB9", 1.1),
        Solid("#FF22252B"), Vertical("#FF3C404A", "#FF24272E"), Solid("#FF5A606C"), Solid("#FF1B1D22"));

    private static readonly Brush Accent = Solid("#FF4C8DFF");
    private static readonly Brush AccentGlow = Solid("#664C8DFF");
    private static readonly Pen AccentPen = new Pen(Solid("#FF4C8DFF"), 1.6).Frozen();
    private static readonly Brush White = Brushes.White;

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? CanvasW : available.Width;
        double h = double.IsInfinity(available.Height) ? CanvasH : available.Height;
        double s = Math.Min(w / CanvasW, h / CanvasH);
        return new Size(CanvasW * s, CanvasH * s);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double s = Math.Min(ActualWidth / CanvasW, ActualHeight / CanvasH);
        if (s <= 0) return;
        double ox = (ActualWidth - CanvasW * s) / 2, oy = (ActualHeight - CanvasH * s) / 2;
        dc.PushTransform(new MatrixTransform(s, 0, 0, s, ox, oy));

        var p = IsDark ? Dark : Light;
        var st = Live ? State : ControllerState.Empty;

        DrawShoulders(dc, p, st);

        // soft ground shadow
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0, 0, 0), Color.FromArgb(0, 0, 0, 0)),
            null, new Point(120, 150), 105, 10);

        dc.DrawGeometry(p.Body, p.Outline, Body);

        if (IsXbox)
        {
            DrawDpad(dc, p, st, 94, 92);
            DrawXboxFaceButtons(dc, p, st);
            DrawSticks(dc, p, st, new Point(60, 58), new Point(146, 92));
            DrawXboxCenterButtons(dc, p, st);
            dc.Pop();
            return;
        }

        dc.PushClip(Body);
        dc.DrawGeometry(p.Plate, null, Plate);
        DrawTouchpad(dc, p, st);
        dc.Pop();

        DrawDpad(dc, p, st, 48, 58);
        DrawFaceButtons(dc, p, st);
        DrawSticks(dc, p, st, new Point(96, 86), new Point(144, 86));
        DrawCenterButtons(dc, p, st);

        dc.Pop();
    }

    private void DrawShoulders(DrawingContext dc, Palette p, ControllerState st)
    {
        DrawTrigger(dc, p, new Rect(38, 3, 32, 8), -9, st.L2, st.IsPressed(Buttons.L2));
        DrawTrigger(dc, p, new Rect(170, 3, 32, 8), 9, st.R2, st.IsPressed(Buttons.R2));
        DrawBumper(dc, p, new Rect(34, 12, 38, 7), -9, st.IsPressed(Buttons.L1));
        DrawBumper(dc, p, new Rect(168, 12, 38, 7), 9, st.IsPressed(Buttons.R1));
    }

    private void DrawBumper(DrawingContext dc, Palette p, Rect r, double angle, bool pressed)
    {
        dc.PushTransform(new RotateTransform(angle, r.X + r.Width / 2, r.Y + r.Height / 2));
        dc.DrawRoundedRectangle(pressed ? Accent : p.Bumper, null, r, 3.5, 3.5);
        dc.Pop();
    }

    private void DrawTrigger(DrawingContext dc, Palette p, Rect r, double angle, byte value, bool pressed)
    {
        dc.PushTransform(new RotateTransform(angle, r.X + r.Width / 2, r.Y + r.Height / 2));
        dc.DrawRoundedRectangle(p.Bumper, null, r, 4, 4);
        if (Live && value > 4)
        {
            double w = r.Width * value / 255.0;
            var fill = angle < 0 ? new Rect(r.X, r.Y, w, r.Height) : new Rect(r.Right - w, r.Y, w, r.Height);
            dc.PushClip(new RectangleGeometry(r, 4, 4));
            dc.DrawRectangle(pressed ? Accent : AccentGlow, null, fill);
            dc.Pop();
        }
        dc.Pop();
    }

    private void DrawTouchpad(DrawingContext dc, Palette p, ControllerState st)
    {
        dc.DrawGeometry(st.IsPressed(Buttons.Touchpad) ? AccentGlow : p.Touchpad, p.TouchpadStroke, Touchpad);

        // lightbar strips along both edges of the touchpad
        var c = LightbarColor;
        var glow = new Pen(new SolidColorBrush(Color.FromArgb(90, c.R, c.G, c.B)), 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        var core = new Pen(new SolidColorBrush(c), 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        foreach (var pen in new[] { glow, core })
        {
            dc.DrawLine(pen, new Point(84.5, 25), new Point(88, 57));
            dc.DrawLine(pen, new Point(155.5, 25), new Point(152, 57));
        }

        if (!Live) return;
        var size = TouchpadSize;
        foreach (var t in new[] { st.Touch1, st.Touch2 })
        {
            if (!t.Active) continue;
            double x = 90 + Math.Clamp(t.X / size.Width, 0, 1) * 60;
            double y = 26 + Math.Clamp(t.Y / size.Height, 0, 1) * 32;
            dc.DrawEllipse(AccentGlow, null, new Point(x, y), 5, 5);
            dc.DrawEllipse(Accent, null, new Point(x, y), 2.6, 2.6);
        }
    }

    private void DrawDpad(DrawingContext dc, Palette p, ControllerState st, double cx, double cy)
    {
        void Arm(Rect r, Buttons b) =>
            dc.DrawRoundedRectangle(st.IsPressed(b) ? Accent : p.Dpad, null, r, 2.2, 2.2);
        Arm(new Rect(cx - 4.5, cy - 15, 9, 11), Buttons.DpadUp);
        Arm(new Rect(cx - 4.5, cy + 4, 9, 11), Buttons.DpadDown);
        Arm(new Rect(cx - 15, cy - 4.5, 11, 9), Buttons.DpadLeft);
        Arm(new Rect(cx + 4, cy - 4.5, 11, 9), Buttons.DpadRight);
    }

    private void DrawFaceButtons(DrawingContext dc, Palette p, ControllerState st)
    {
        const double cx = 192, cy = 58, d = 13, r = 6.6;
        void Btn(Point c, Buttons b, Action<Point, Pen> symbol)
        {
            bool on = st.IsPressed(b);
            dc.DrawEllipse(on ? Accent : p.Face, p.Outline, c, r, r);
            symbol(c, on ? new Pen(White, 1.1) : p.Symbol);
        }

        Btn(new Point(cx, cy - d), Buttons.Triangle, (c, pen) =>
        {
            dc.PushTransform(new TranslateTransform(c.X, c.Y));
            dc.DrawGeometry(null, pen, TriangleSymbol);
            dc.Pop();
        });
        Btn(new Point(cx + d, cy), Buttons.Circle, (c, pen) => dc.DrawEllipse(null, pen, c, 3, 3));
        Btn(new Point(cx, cy + d), Buttons.Cross, (c, pen) =>
        {
            dc.DrawLine(pen, new Point(c.X - 2.8, c.Y - 2.8), new Point(c.X + 2.8, c.Y + 2.8));
            dc.DrawLine(pen, new Point(c.X - 2.8, c.Y + 2.8), new Point(c.X + 2.8, c.Y - 2.8));
        });
        Btn(new Point(cx - d, cy), Buttons.Square, (c, pen) =>
            dc.DrawRectangle(null, pen, new Rect(c.X - 2.7, c.Y - 2.7, 5.4, 5.4)));
    }

    private void DrawSticks(DrawingContext dc, Palette p, ControllerState st, Point left, Point right)
    {
        void Stick(Point c, byte x, byte y, bool pressed)
        {
            dc.DrawEllipse(p.Stick, null, c, 12.5, 12.5);
            var cap = new Point(c.X + (x - 128) / 128.0 * 4.5, c.Y + (y - 128) / 128.0 * 4.5);
            dc.DrawEllipse(p.StickCap, pressed ? AccentPen : new Pen(Solid("#FF4A4F5A"), 0.8), cap, 9, 9);
            dc.DrawEllipse(null, new Pen(Solid("#30FFFFFF"), 0.8), cap, 6, 6);
        }
        Stick(left, st.LX, st.LY, st.IsPressed(Buttons.L3));
        Stick(right, st.RX, st.RY, st.IsPressed(Buttons.R3));
    }

    // ------------------------------------------------------------ Xbox layout

    private static readonly Typeface LetterFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private void DrawXboxFaceButtons(DrawingContext dc, Palette p, ControllerState st)
    {
        const double cx = 186, cy = 58, d = 13, r = 6.6;
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Btn(Point c, Buttons b, string letter)
        {
            bool on = st.IsPressed(b);
            dc.DrawEllipse(on ? Accent : p.Face, p.Outline, c, r, r);
            var text = new FormattedText(letter, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                LetterFace, 7.5, on ? White : p.Symbol.Brush, dip);
            dc.DrawText(text, new Point(c.X - text.Width / 2, c.Y - text.Height / 2));
        }
        Btn(new Point(cx, cy - d), Buttons.Triangle, "Y");
        Btn(new Point(cx + d, cy), Buttons.Circle, "B");
        Btn(new Point(cx, cy + d), Buttons.Cross, "A");
        Btn(new Point(cx - d, cy), Buttons.Square, "X");
    }

    private void DrawXboxCenterButtons(DrawingContext dc, Palette p, ControllerState st)
    {
        // home (Mi) button with a ring, back and start either side of it
        dc.DrawEllipse(null, new Pen(p.Small, 0.8), new Point(120, 46), 8, 8);
        dc.DrawEllipse(st.IsPressed(Buttons.PS) ? Accent : Solid("#FF3A3E48"), null, new Point(120, 46), 5.6, 5.6);
        dc.DrawRoundedRectangle(st.IsPressed(Buttons.Create) ? Accent : p.Small, null, new Rect(96, 60, 9, 4.4), 2.2, 2.2);
        dc.DrawRoundedRectangle(st.IsPressed(Buttons.Options) ? Accent : p.Small, null, new Rect(135, 60, 9, 4.4), 2.2, 2.2);
    }

    private void DrawCenterButtons(DrawingContext dc, Palette p, ControllerState st)
    {
        dc.DrawEllipse(st.IsPressed(Buttons.PS) ? Accent : Solid("#FF3A3E48"), null, new Point(120, 88), 4.4, 4.4);
        dc.DrawRoundedRectangle(st.IsPressed(Buttons.Mute) ? Accent : Solid("#FF3A3E48"), null,
            new Rect(115, 97, 10, 3.4), 1.7, 1.7);
        dc.DrawRoundedRectangle(st.IsPressed(Buttons.Create) ? Accent : p.Small, null, new Rect(75, 27, 4.5, 10), 2.2, 2.2);
        dc.DrawRoundedRectangle(st.IsPressed(Buttons.Options) ? Accent : p.Small, null, new Rect(160.5, 27, 4.5, 10), 2.2, 2.2);
    }

    // ------------------------------------------------------------ helpers

    private static Geometry Frozen(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    private static SolidColorBrush Solid(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static Brush Vertical(string top, string bottom)
    {
        var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top),
            (Color)ColorConverter.ConvertFromString(bottom), 90);
        b.Freeze();
        return b;
    }

    private static Pen Pen(string hex, double thickness) => new Pen(Solid(hex), thickness).Frozen();
}

internal static class FreezeExtensions
{
    public static Pen Frozen(this Pen p)
    {
        p.Freeze();
        return p;
    }
}
