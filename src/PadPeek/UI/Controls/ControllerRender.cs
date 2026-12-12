using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PadPeek.Core;

namespace PadPeek.UI.Controls;

/// <summary>
/// Layered 3D render of a pad (Assets/Renders/&lt;model&gt;/, made by launch/models/render_layers.py).
/// Always shows the lightbar colour on the strip atop the touchpad; with <see cref="Live"/> it also lights pressed buttons,
/// fills the triggers, moves the stick caps and draws touchpad contacts.
/// </summary>
public sealed class ControllerRender : FrameworkElement
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
        nameof(Model), typeof(string), typeof(ControllerRender),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(ControllerState), typeof(ControllerRender),
        new FrameworkPropertyMetadata(ControllerState.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LiveProperty = DependencyProperty.Register(
        nameof(Live), typeof(bool), typeof(ControllerRender),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LightbarColorProperty = DependencyProperty.Register(
        nameof(LightbarColor), typeof(Color), typeof(ControllerRender),
        new FrameworkPropertyMetadata(Color.FromRgb(0x4C, 0x8D, 0xFF), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TouchpadSizeProperty = DependencyProperty.Register(
        nameof(TouchpadSize), typeof(Size), typeof(ControllerRender),
        new FrameworkPropertyMetadata(new Size(1920, 942), FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Folder name under Assets/Renders, e.g. "dualshock4".</summary>
    public string? Model { get => (string?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public ControllerState State { get => (ControllerState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public bool Live { get => (bool)GetValue(LiveProperty); set => SetValue(LiveProperty, value); }
    public Color LightbarColor { get => (Color)GetValue(LightbarColorProperty); set => SetValue(LightbarColorProperty, value); }
    public Size TouchpadSize { get => (Size)GetValue(TouchpadSizeProperty); set => SetValue(TouchpadSizeProperty, value); }

    private static readonly Color AccentColor = Color.FromRgb(0x4C, 0x8D, 0xFF);
    private static readonly Brush Accent = Frozen(new SolidColorBrush(AccentColor));
    private static readonly Brush AccentGlow = Frozen(new SolidColorBrush(Color.FromArgb(0x66, 0x4C, 0x8D, 0xFF)));

    private static readonly (string Layer, Buttons Button)[] Digital =
    {
        ("m_up", Buttons.DpadUp), ("m_down", Buttons.DpadDown), ("m_left", Buttons.DpadLeft), ("m_right", Buttons.DpadRight),
        ("m_triangle", Buttons.Triangle), ("m_circle", Buttons.Circle), ("m_cross", Buttons.Cross), ("m_square", Buttons.Square),
        ("m_ps", Buttons.PS), ("m_share", Buttons.Create), ("m_options", Buttons.Options),
        ("m_touchpad", Buttons.Touchpad), ("m_l1", Buttons.L1), ("m_r1", Buttons.R1), ("m_mute", Buttons.Mute),
    };

    public ControllerRender()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    /// <summary>True when the model's layers are embedded and load.</summary>
    public static bool Exists(string? model) => model is not null && PadRender.Get(model) is not null;

    protected override Size MeasureOverride(Size available)
    {
        var r = Model is null ? null : PadRender.Get(Model);
        if (r is null) return new Size(0, 0);
        double w = double.IsInfinity(available.Width) ? r.Width : available.Width;
        double h = double.IsInfinity(available.Height) ? r.Height : available.Height;
        double s = Math.Min(w / r.Width, h / r.Height);
        return new Size(r.Width * s, r.Height * s);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var r = Model is null ? null : PadRender.Get(Model);
        if (r is null) return;
        double s = Math.Min(ActualWidth / r.Width, ActualHeight / r.Height);
        if (s <= 0) return;
        dc.PushTransform(new MatrixTransform(s, 0, 0, s, (ActualWidth - r.Width * s) / 2, (ActualHeight - r.Height * s) / 2));

        var c = LightbarColor;
        var st = Live ? State : ControllerState.Empty;

        dc.DrawImage(r.Base, new Rect(0, 0, r.Width, r.Height));

        // lightbar, as a neon tube: wide soft glow, coloured core, near-white hot centre
        var hot = Color.FromRgb((byte)(c.R + (255 - c.R) * 0.65), (byte)(c.G + (255 - c.G) * 0.65), (byte)(c.B + (255 - c.B) * 0.65));
        if (r.Layers.ContainsKey("lightbar"))
        {
            // the model's own light strips (DualSense): tint their rendered glow
            var colour = new SolidColorBrush(c);
            Tint(dc, r, "lightbar_glow", 1, colour);
            Tint(dc, r, "lightbar_glow", 0.6, colour);
            Tint(dc, r, "lightbar", 1, colour);
            Tint(dc, r, "lightbar", 0.55, new SolidColorBrush(hot));
        }
        // DualShock 4: the bar itself faces away from the viewer, so draw the strip of light that runs
        // along the top of the touchpad, kept inside the touchpad's outline
        else if (r.Strip is { } strip && r.Layers.TryGetValue("m_touchpad", out var pad))
        {
            var (a, b) = strip;
            dc.PushOpacityMask(pad.Mask);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(pad.Origin, new Size(pad.Image.Width, pad.Image.Height)));
            Neon(dc, a, b, Color.FromArgb(22, c.R, c.G, c.B), 18);
            Neon(dc, a, b, Color.FromArgb(50, c.R, c.G, c.B), 10);
            Neon(dc, a, b, Color.FromArgb(110, c.R, c.G, c.B), 5);
            Neon(dc, a, b, c, 2.6);
            Neon(dc, a, b, hot, 1.1);
            dc.Pop();
        }

        if (Live)
        {
            foreach (var (layer, button) in Digital)
                if (st.IsPressed(button)) Tint(dc, r, layer, 0.75);
            Trigger(dc, r, "m_l2", st.L2, st.IsPressed(Buttons.L2));
            Trigger(dc, r, "m_r2", st.R2, st.IsPressed(Buttons.R2));
        }

        Stick(dc, r, "stick_l", st.LX, st.LY, st.IsPressed(Buttons.L3));
        Stick(dc, r, "stick_r", st.RX, st.RY, st.IsPressed(Buttons.R3));

        if (Live) DrawTouches(dc, r, st);
        dc.Pop();
    }

    private static void Tint(DrawingContext dc, PadRender r, string layer, double opacity, Vector offset = default) =>
        Tint(dc, r, layer, opacity, Accent, offset);

    /// <summary>Paints <paramref name="brush"/> through a layer's alpha.</summary>
    private static void Tint(DrawingContext dc, PadRender r, string layer, double opacity, Brush brush, Vector offset = default)
    {
        if (!r.Layers.TryGetValue(layer, out var l)) return;
        var rect = new Rect(l.Origin + offset, new Size(l.Image.Width, l.Image.Height));
        dc.PushOpacity(opacity);
        dc.PushOpacityMask(l.Mask);
        dc.DrawRectangle(brush, null, rect);
        dc.Pop();
        dc.Pop();
    }

    private static void Trigger(DrawingContext dc, PadRender r, string layer, byte value, bool pressed)
    {
        if (pressed) Tint(dc, r, layer, 0.75);
        else if (value > 4) Tint(dc, r, layer, 0.12 + 0.55 * value / 255.0);
    }

    private void Stick(DrawingContext dc, PadRender r, string layer, byte x, byte y, bool pressed)
    {
        if (!r.Layers.TryGetValue(layer, out var l)) return;
        var off = new Vector((x - 128) / 128.0 * r.StickTravel, (y - 128) / 128.0 * r.StickTravel);
        dc.DrawImage(l.Image, new Rect(l.Origin + off, new Size(l.Image.Width, l.Image.Height)));
        if (pressed) Tint(dc, r, layer, 0.6, off);
    }

    private void DrawTouches(DrawingContext dc, PadRender r, ControllerState st)
    {
        if (r.Touchpad.Length < 4) return;
        var size = TouchpadSize;
        foreach (var t in new[] { st.Touch1, st.Touch2 })
        {
            if (!t.Active) continue;
            double u = Math.Clamp(t.X / size.Width, 0, 1), v = Math.Clamp(t.Y / size.Height, 0, 1);
            var p = Lerp(Lerp(r.Touchpad[0], r.Touchpad[1], u), Lerp(r.Touchpad[3], r.Touchpad[2], u), v);
            dc.DrawEllipse(AccentGlow, null, p, 16, 16);
            dc.DrawEllipse(Accent, null, p, 8, 8);
        }
    }

    private static void Neon(DrawingContext dc, Point a, Point b, Color color, double width) =>
        dc.DrawLine(new Pen(new SolidColorBrush(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, a, b);

    private static Point Lerp(Point a, Point b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    /// <summary>A model's layers and layout, loaded once from the embedded resources.</summary>
    private sealed class PadRender
    {
        private static readonly Dictionary<string, PadRender?> Cache = new();

        public double Width, Height, StickTravel;
        /// <summary>Ends of the lightbar strip: across the touchpad, just above its dotted area.</summary>
        public (Point A, Point B)? Strip;
        public Point[] Touchpad = Array.Empty<Point>();
        public BitmapSource Base = null!;
        public readonly Dictionary<string, (BitmapSource Image, Point Origin, Brush Mask)> Layers = new();

        public static PadRender? Get(string model)
        {
            if (Cache.TryGetValue(model, out var r)) return r;
            try { r = Load(model); }
            catch { r = null; } // missing or broken assets: callers fall back to the vector drawing
            Cache[model] = r;
            return r;
        }

        private static PadRender Load(string model)
        {
            string root = "pack://application:,,,/Assets/Renders/" + model + "/";
            using var json = Application.GetResourceStream(new Uri(root + "layout.json"))!.Stream;
            using var doc = JsonDocument.Parse(json);
            var j = doc.RootElement;
            static Point P(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble());

            var r = new PadRender
            {
                Width = j.GetProperty("width").GetDouble(),
                Height = j.GetProperty("height").GetDouble(),
                Base = Bitmap(root + "base.png"),
            };
            var tp = new List<Point>();
            if (j.TryGetProperty("touchpad", out var tpj))
                foreach (var e in tpj.EnumerateArray()) tp.Add(P(e));
            r.Touchpad = tp.ToArray();
            foreach (var l in j.GetProperty("layers").EnumerateObject())
            {
                var img = Bitmap(root + l.Name + ".png");
                var mask = new ImageBrush(img);
                mask.Freeze();
                r.Layers[l.Name] = (img, P(l.Value), mask);
            }
            // a full stick deflection moves the cap by about a fifth of its width
            if (r.Layers.TryGetValue("stick_l", out var stick)) r.StickTravel = stick.Image.Width * 0.18;
            bool drawStrip = !j.TryGetProperty("lightStrip", out var ls) || ls.GetBoolean();
            if (drawStrip && r.Touchpad.Length == 4 && r.Layers.TryGetValue("m_touchpad", out var pad))
                r.Strip = FindStrip(r, pad.Image, pad.Origin);
            return r;
        }

        /// <summary>
        /// Walks a line 20% of the way down the touchpad and finds where it enters and leaves the touchpad mask,
        /// so the strip spans what is actually visible, with a margin at each end.
        /// </summary>
        private static (Point, Point)? FindStrip(PadRender r, BitmapSource mask, Point origin)
        {
            // the left side is farther from the camera, so it gets the larger inset to look even
            const double depth = 0.2, insetLeft = 0.09, insetRight = 0.065;
            Point left = Lerp(r.Touchpad[0], r.Touchpad[3], depth), right = Lerp(r.Touchpad[1], r.Touchpad[2], depth);
            var bgra = new FormatConvertedBitmap(mask, PixelFormats.Bgra32, null, 0);
            int w = bgra.PixelWidth, h = bgra.PixelHeight;
            var px = new byte[w * h * 4];
            bgra.CopyPixels(px, w * 4, 0);
            double first = double.NaN, last = double.NaN;
            for (double t = -0.5; t <= 1.5; t += 0.001)
            {
                var p = Lerp(left, right, t);
                int x = (int)(p.X - origin.X), y = (int)(p.Y - origin.Y);
                if (x < 0 || y < 0 || x >= w || y >= h || px[(y * w + x) * 4 + 3] < 128) continue;
                if (double.IsNaN(first)) first = t;
                last = t;
            }
            if (double.IsNaN(first)) return null;
            double len = last - first;
            return (Lerp(left, right, first + len * insetLeft), Lerp(left, right, last - len * insetRight));
        }

        /// <summary>Loads a PNG at 96 dpi so one image pixel is one layout unit.</summary>
        private static BitmapSource Bitmap(string uri)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(uri);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            BitmapSource src = bmp;
            if (Math.Abs(bmp.DpiX - 96) > 0.1)
            {
                int stride = bmp.PixelWidth * 4;
                var px = new byte[stride * bmp.PixelHeight];
                var conv = new FormatConvertedBitmap(bmp, PixelFormats.Pbgra32, null, 0);
                conv.CopyPixels(px, stride, 0);
                src = BitmapSource.Create(bmp.PixelWidth, bmp.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            }
            src.Freeze();
            return src;
        }
    }
}
