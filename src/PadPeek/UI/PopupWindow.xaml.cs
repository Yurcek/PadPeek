using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PadPeek.Services;
using PadPeek.ViewModels;

namespace PadPeek.UI;

/// <summary>Non-activating flyout in a screen corner, like the AirPods card.</summary>
public partial class PopupWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int i, int v);

    private readonly AppSettings _settings;
    private readonly DispatcherTimer _hideTimer = new();
    private bool _hiding;

    public event Action? OpenRequested;

    public PopupWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        LanguageFollower.Attach(this);
        _hideTimer.Tick += (_, _) => HidePopup();
        MouseEnter += (_, _) => _hideTimer.Stop();
        MouseLeave += (_, _) => RestartTimer(2);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) HidePopup(); };
        SizeChanged += (_, _) => { if (IsVisible) Reposition(); };
    }

    public bool IsShown => IsVisible && !_hiding;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var h = new WindowInteropHelper(this).Handle;
        SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    /// <param name="alert">Optional warning line (e.g. low battery).</param>
    /// <param name="hint">Small text in the footer.</param>
    public void ShowPopup(string? alert = null, string? hint = null)
    {
        AlertText.Text = alert ?? "";
        AlertBanner.Visibility = string.IsNullOrEmpty(alert) ? Visibility.Collapsed : Visibility.Visible;
        HintText.Text = hint ?? (_settings.PopupOnPsButton ? HintForTrigger() : "");

        RestartTimer(_settings.PopupSeconds + (alert is null ? 0 : 3));

        if (IsShown) return;

        _hiding = false;
        bool fromTop = _settings.PopupCorner is PopupCorner.TopLeft or PopupCorner.TopRight;
        Root.BeginAnimation(OpacityProperty, null);
        Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, null);
        Root.Opacity = 0;
        Show();
        Topmost = false; // re-assert z-order over borderless-fullscreen games
        Topmost = true;
        UpdateLayout();
        Reposition();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(260);
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(fromTop ? -24 : 24, 0, dur) { EasingFunction = ease });
    }

    public void Toggle()
    {
        if (IsShown) HidePopup();
        else ShowPopup();
    }

    public void HidePopup()
    {
        _hideTimer.Stop();
        if (!IsVisible || _hiding) return;
        _hiding = true;
        bool fromTop = _settings.PopupCorner is PopupCorner.TopLeft or PopupCorner.TopRight;
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        var dur = TimeSpan.FromMilliseconds(180);
        var fade = new DoubleAnimation(0, dur) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (!_hiding) return;
            _hiding = false;
            Hide();
        };
        Root.BeginAnimation(OpacityProperty, fade);
        Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(fromTop ? -16 : 16, dur) { EasingFunction = ease });
    }

    private void RestartTimer(int seconds)
    {
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, seconds));
        if (!IsMouseOver || !IsVisible) _hideTimer.Start();
    }

    private void Reposition()
    {
        var wa = SystemParameters.WorkArea;
        double w = ActualWidth > 0 ? ActualWidth : Width;
        double h = ActualHeight;
        const double gap = -4; // Root margin already leaves room for the shadow
        (Left, Top) = _settings.PopupCorner switch
        {
            PopupCorner.BottomLeft => (wa.Left - gap, wa.Bottom - h + gap),
            PopupCorner.TopRight => (wa.Right - w + gap, wa.Top - gap),
            PopupCorner.TopLeft => (wa.Left - gap, wa.Top - gap),
            PopupCorner.BottomCenter => (wa.Left + (wa.Width - w) / 2, wa.Bottom - h + gap),
            _ => (wa.Right - w + gap, wa.Bottom - h + gap),
        };
    }

    private string HintForTrigger()
    {
        // Name the pads' own button (Mi, Xbox) when every connected pad has the same non-PS one.
        var names = DataContext is MainViewModel m ? m.Controllers.Select(c => c.HomeButtonName).Distinct().ToList() : new();
        if (names.Count == 1 && names[0] != "PS")
        {
            return _settings.PsTrigger switch
            {
                PsTrigger.DoublePress => Loc.T("popup.hint.doubleNamed", names[0]),
                PsTrigger.Hold => Loc.T("popup.hint.holdNamed", names[0]),
                _ => Loc.T("popup.hint.singleNamed", names[0]),
            };
        }
        return _settings.PsTrigger switch
        {
            PsTrigger.DoublePress => Loc.T("popup.hint.double"),
            PsTrigger.Hold => Loc.T("popup.hint.hold"),
            _ => Loc.T("popup.hint.single"),
        };
    }

    private void Close_Click(object sender, RoutedEventArgs e) => HidePopup();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        HidePopup();
        OpenRequested?.Invoke();
    }
}
