using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using PadPeek.Services;

namespace PadPeek.UI;

/// <summary>Notification-area icon (the PadPeek mark with a battery status light) and its context menu.</summary>
public sealed class TrayIcon : IDisposable
{
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);

    private static readonly Color Brand = Color.FromArgb(0x4C, 0x8D, 0xFF);

    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _startup, _show, _open, _exit, _update;
    private readonly ToolStripSeparator _updateSep = new() { Visible = false };
    private IntPtr _hIcon;
    private string _lastKey = "";
    private (int? Percent, bool Charging, bool Connected, bool ShowBar) _last;

    public event Action? ShowPopupRequested;
    public event Action? OpenRequested;
    public event Action? ExitRequested;
    public event Action<bool>? StartupToggled;
    public event Action? UpdateRequested;

    public TrayIcon()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        _show = new ToolStripMenuItem("", null, (_, _) => ShowPopupRequested?.Invoke());
        _open = new ToolStripMenuItem("", null, (_, _) => OpenRequested?.Invoke());
        _open.Font = new Font(menu.Font, System.Drawing.FontStyle.Bold);
        _startup = new ToolStripMenuItem("") { CheckOnClick = true };
        _startup.CheckedChanged += (_, _) => StartupToggled?.Invoke(_startup.Checked);
        _exit = new ToolStripMenuItem("", null, (_, _) => ExitRequested?.Invoke());
        _update = new ToolStripMenuItem("", null, (_, _) => UpdateRequested?.Invoke())
        {
            Visible = false,
            ForeColor = Brand,
        };
        menu.Items.AddRange(new ToolStripItem[]
        {
            _update, _updateSep, _show, _open, new ToolStripSeparator(), _startup, new ToolStripSeparator(), _exit,
        });
        SetMenuTexts();
        Loc.I.PropertyChanged += OnLanguageChanged;

        _icon = new NotifyIcon { ContextMenuStrip = menu, Text = "PadPeek" };
        _icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowPopupRequested?.Invoke(); };
        _icon.BalloonTipClicked += (_, _) => OpenRequested?.Invoke();
        _icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenRequested?.Invoke(); };
        Update(null, false, false, Loc.T("tray.noController"));
        _icon.Visible = true;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    private void SetMenuTexts()
    {
        _show.Text = Loc.T("tray.showStatus");
        _open.Text = Loc.T("tray.open");
        _startup.Text = Loc.T("tray.startup");
        _exit.Text = Loc.T("tray.exit");
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => SetMenuTexts();

    /// <summary>Shows (text) or hides (null) the "Update to X…" item at the top of the menu.</summary>
    public void SetUpdateItem(string? text)
    {
        _update.Text = text ?? "";
        _update.Visible = _updateSep.Visible = text is not null;
    }

    /// <summary>Windows notification; clicking it opens the main window.</summary>
    public void ShowBalloon(string title, string text) =>
        _icon.ShowBalloonTip(8000, title, text, ToolTipIcon.Info);

    public void SetStartupChecked(bool value)
    {
        if (_startup.Checked != value) _startup.Checked = value;
    }

    /// <param name="percent">Battery of the lowest pad, or null.</param>
    /// <param name="connected">Any pad connected.</param>
    /// <param name="showBar">Colour the stick cap by battery state.</param>
    public void Update(int? percent, bool charging, bool connected, string tooltip, bool showBar = true)
    {
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        _last = (percent, charging, connected, showBar);
        Redraw();
    }

    private void Redraw()
    {
        var (percent, charging, connected, showBar) = _last;
        int size = Math.Clamp(SystemInformation.SmallIconSize.Width, 16, 64);
        bool light = LightTaskbar();
        string key = $"{percent}|{charging}|{connected}|{showBar}|{size}|{light}";
        if (key == _lastKey) return;
        _lastKey = key;

        using var bmp = Render(percent, charging, connected, showBar, size, light);
        IntPtr h = bmp.GetHicon();
        _icon.Icon = Icon.FromHandle(h);
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
        _hIcon = h;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        // The taskbar theme (or DPI) may have changed: redraw on the UI thread.
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            _lastKey = "";
            Redraw();
        });
    }

    private static bool LightTaskbar()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int v && v == 1;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// The PadPeek mark (design/logo/build.py, 256 grid) for the notification area: the P in the taskbar's
    /// foreground colour, the stick cap as a status light. Small cut up to 24 px, regular from 32.
    /// </summary>
    public static Bitmap Render(int? percent, bool charging, bool connected, bool showBar, int size, bool light)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);
        g.ScaleTransform(size / 256f, size / 256f);

        bool small = size < 32;
        const float cx = 128, cy = 112;
        float R = small ? 96 : 80, r = small ? 64 : 48, stemX = small ? 32 : 48, foot = small ? 240 : 224;
        float capR = small ? 32 : 22, capX = cx + (small ? 16 : 14);
        float w = R - r;

        using var p = new GraphicsPath(FillMode.Winding);
        p.AddEllipse(cx - R, cy - R, 2 * R, 2 * R);          // bowl, clockwise
        p.StartFigure();
        p.AddArc(cx - r, cy - r, 2 * r, 2 * r, 0, -360);     // counter, counter-clockwise = hole
        p.CloseFigure();
        p.StartFigure();                                      // stem with round foot, clockwise
        p.AddLine(stemX, cy, stemX + w, cy);
        p.AddLine(stemX + w, cy, stemX + w, foot - w / 2);
        p.AddArc(stemX, foot - w, w, w, 0, 180);
        p.CloseFigure();

        var fg = light ? Color.FromArgb(0x1A, 0x1A, 0x1A) : Color.White;
        if (!connected) fg = Color.FromArgb(140, fg);
        Color cap = !connected ? fg
            : showBar && percent is int pc
                ? charging ? Color.FromArgb(0x30, 0xD1, 0x58)
                : pc <= 20 ? Color.FromArgb(0xFF, 0x5F, 0x57)
                : pc <= 40 ? Color.FromArgb(0xFF, 0xB3, 0x40)
                : Brand
            : Brand;

        using (var b = new SolidBrush(fg)) g.FillPath(b, p);
        using (var b = new SolidBrush(cap)) g.FillEllipse(b, capX - capR, cy - capR, 2 * capR, 2 * capR);
        return bmp;
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        Loc.I.PropertyChanged -= OnLanguageChanged;
        _icon.Visible = false;
        _icon.Dispose();
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
    }
}
