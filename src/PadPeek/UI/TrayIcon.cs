using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace PadPeek.UI;

/// <summary>Notification-area icon with a live battery bar and a context menu.</summary>
public sealed class TrayIcon : IDisposable
{
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);

    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _startup;
    private IntPtr _hIcon;
    private string _lastKey = "";

    public event Action? ShowPopupRequested;
    public event Action? OpenRequested;
    public event Action? ExitRequested;
    public event Action<bool>? StartupToggled;

    public TrayIcon()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add("Mostra stato", null, (_, _) => ShowPopupRequested?.Invoke());
        menu.Items.Add("Apri PadPeek", null, (_, _) => OpenRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        _startup = new ToolStripMenuItem("Avvia con Windows") { CheckOnClick = true };
        _startup.CheckedChanged += (_, _) => StartupToggled?.Invoke(_startup.Checked);
        menu.Items.Add(_startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Esci", null, (_, _) => ExitRequested?.Invoke());
        ((ToolStripMenuItem)menu.Items[1]).Font = new Font(menu.Font, System.Drawing.FontStyle.Bold);

        _icon = new NotifyIcon { ContextMenuStrip = menu, Text = "PadPeek" };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPopupRequested?.Invoke(); };
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenRequested?.Invoke(); };
        Update(null, false, false, "PadPeek — nessun controller");
        _icon.Visible = true;
    }

    public void SetStartupChecked(bool value)
    {
        if (_startup.Checked != value) _startup.Checked = value;
    }

    /// <param name="percent">Battery of the lowest pad, or null.</param>
    /// <param name="connected">Any pad connected.</param>
    public void Update(int? percent, bool charging, bool connected, string tooltip, bool showBar = true)
    {
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        string key = $"{percent}|{charging}|{connected}|{showBar}";
        if (key == _lastKey) return;
        _lastKey = key;

        using var bmp = Render(percent, charging, connected, showBar);
        IntPtr h = bmp.GetHicon();
        _icon.Icon = Icon.FromHandle(h);
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
        _hIcon = h;
    }

    /// <summary>The same artwork as a WPF image, for window icons.</summary>
    public static BitmapSource AppIcon()
    {
        using var bmp = Render(null, false, true, false, 64);
        IntPtr h = bmp.GetHicon();
        try
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(h, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally
        {
            DestroyIcon(h);
        }
    }

    private static Bitmap Render(int? percent, bool charging, bool connected, bool showBar, int size = 0)
    {
        if (size == 0) size = 32;
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        float s = size / 32f;
        var glyphColor = connected ? Color.White : Color.FromArgb(150, 255, 255, 255);
        using (var font = new Font("Segoe Fluent Icons", 22 * s, GraphicsUnit.Pixel))
        using (var fallback = new Font("Segoe MDL2 Assets", 22 * s, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(glyphColor))
        {
            var f = font.Name == "Segoe Fluent Icons" ? font : fallback;
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            float glyphTop = showBar && percent is not null ? -3 * s : 0;
            g.DrawString("", f, brush, new RectangleF(0, glyphTop, size, size), fmt);
        }

        if (showBar && percent is int p)
        {
            var color = charging ? Color.FromArgb(0x30, 0xD1, 0x58)
                : p <= 20 ? Color.FromArgb(0xFF, 0x5F, 0x57)
                : p <= 40 ? Color.FromArgb(0xFF, 0xB3, 0x40)
                : Color.FromArgb(0x30, 0xD1, 0x58);
            var track = new RectangleF(4 * s, 25 * s, 24 * s, 5 * s);
            using var trackBrush = new SolidBrush(Color.FromArgb(110, 255, 255, 255));
            using var fill = new SolidBrush(color);
            FillRounded(g, trackBrush, track, 2 * s);
            var fillRect = new RectangleF(track.X, track.Y, Math.Max(track.Width * p / 100f, 3 * s), track.Height);
            FillRounded(g, fill, fillRect, 2 * s);
        }
        return bmp;
    }

    private static void FillRounded(Graphics g, Brush b, RectangleF r, float radius)
    {
        using var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        g.FillPath(b, path);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
    }
}
