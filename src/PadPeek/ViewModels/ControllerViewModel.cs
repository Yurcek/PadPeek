using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PadPeek.Core;
using PadPeek.Services;

namespace PadPeek.ViewModels;

public sealed record ButtonStat(string Name, long Count, double Fraction);

public sealed class Swatch : ObservableObject
{
    private readonly string _key;

    public Swatch(string key, string hex)
    {
        _key = key;
        Hex = hex;
        Brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        FollowLanguage();
    }

    public string Hex { get; }
    public Brush Brush { get; }
    public string Name => Loc.T("color." + _key);
}

public sealed class ControllerViewModel : ObservableObject
{
    public static readonly IReadOnlyList<Swatch> Swatches = new[]
    {
        new Swatch("blue", "#2F6BFF"), new Swatch("cyan", "#00C8FF"), new Swatch("green", "#20E070"),
        new Swatch("yellow", "#FFD000"), new Swatch("orange", "#FF7A00"), new Swatch("red", "#FF2030"),
        new Swatch("pink", "#FF40B0"), new Swatch("purple", "#9040FF"), new Swatch("white", "#FFFFFF"),
        new Swatch("off", "#000000"),
    };

    private static readonly Color DefaultLightbar = Color.FromRgb(0x2F, 0x6B, 0xFF);

    private readonly AppSettings _settings;
    private ControllerState _state = ControllerState.Empty;
    private int _historyCount = -1;
    private DateTime _historyStamp;
    private IReadOnlyList<BatterySample> _history = Array.Empty<BatterySample>();
    private IReadOnlyList<ButtonStat> _topButtons = Array.Empty<ButtonStat>();

    public ControllerViewModel(Controller controller, ControllerProfile profile, AppSettings settings)
    {
        Controller = controller;
        Profile = profile;
        _settings = settings;
        SetLightbarCommand = new RelayCommand(p => SetLightbar(p as string));
        DisconnectCommand = new RelayCommand(_ => Controller.DisconnectBluetooth(), _ => CanDisconnect);
        Calib = new CalibrationViewModel(controller);
        DownloadViGEmCommand = new RelayCommand(_ => OpenUrl(Loc.ViGEmBusUrl));
        DownloadHidHideCommand = new RelayCommand(_ => OpenUrl(Loc.HidHideUrl));
        RetryXboxCommand = new RelayCommand(_ => { StopXbox(); if (Profile.XboxMode) StartXbox(); });
        Refresh();
        FollowLanguage();
        if (SupportsXboxMode && Profile.XboxMode) StartXbox();
    }

    public Controller Controller { get; }
    public CalibrationViewModel Calib { get; }
    public ControllerProfile Profile { get; }

    public ICommand SetLightbarCommand { get; }
    public ICommand DownloadViGEmCommand { get; }
    public ICommand DownloadHidHideCommand { get; }
    public ICommand RetryXboxCommand { get; }
    public ICommand DisconnectCommand { get; }
    public IReadOnlyList<Swatch> LightbarSwatches => Swatches;

    // ------------------------------------------------------------ identity

    public string Name => string.IsNullOrWhiteSpace(Profile.Nickname) ? Controller.ModelName : Profile.Nickname!;

    public string Nickname
    {
        get => Profile.Nickname ?? Controller.ModelName;
        set
        {
            string? v = string.IsNullOrWhiteSpace(value) || value.Trim() == Controller.ModelName ? null : value.Trim();
            if (Profile.Nickname == v) return;
            Profile.Nickname = v;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(Subtitle));
        }
    }

    public string ModelName => Controller.ModelName;
    public string Subtitle => Profile.Nickname is null ? Loc.T("overview.renameHint") : Controller.ModelName;
    public bool IsDarkBody => Controller.Kind is ControllerKind.DualShock4 or ControllerKind.XiaomiGamepad or ControllerKind.Xbox;
    public bool IsXiaomi => Controller.Kind == ControllerKind.XiaomiGamepad;
    public bool IsXbox => Controller.Kind == ControllerKind.Xbox;

    /// <summary>Layered 3D render of this model (Assets/Renders/&lt;name&gt;), or null to use the vector drawing.</summary>
    public string? RenderModel => Controller.Kind switch
    {
        ControllerKind.DualShock4 when UI.Controls.ControllerRender.Exists("dualshock4") => "dualshock4",
        // the Edge looks the same from the front
        ControllerKind.DualSense or ControllerKind.DualSenseEdge when UI.Controls.ControllerRender.Exists("dualsense") => "dualsense",
        ControllerKind.Xbox when UI.Controls.ControllerRender.Exists("xbox") => "xbox",
        // in Xbox mode games see the Xiaomi pad as an Xbox controller: show it as one too
        ControllerKind.XiaomiGamepad when _xboxStatus == XboxBridgeStatus.Active
                                          && UI.Controls.ControllerRender.Exists("xbox") => "xbox",
        _ => null,
    };

    public bool HasRender => RenderModel is not null;
    public bool IsXboxLayout => IsXiaomi || IsXbox;

    /// <summary>Name of the button that opens the popup on this pad (PS, Mi, Xbox).</summary>
    public string HomeButtonName => DeviceIds.HomeButtonName(Controller.Kind);

    /// <summary>AA cells to replace rather than a battery to charge.</summary>
    public bool UsesDisposableBatteries => IsXiaomi || State.DisposableBatteries;
    public bool IsSony => Controller.IsSony;
    public bool SupportsLightbar => Controller.SupportsLightbar;
    public bool SupportsCalibration => Controller.IsSony; // the stick analysis (read-only) works on every pad
    public bool HasTouchpad => Controller.IsSony;
    public bool HasAudioJack => Controller.IsSony;
    public string L2Label => IsXboxLayout ? "LT" : "L2";
    public string R2Label => IsXboxLayout ? "RT" : "R2";
    public bool IsBluetooth => Controller.Connection == ConnectionType.Bluetooth;
    public string ConnectionText => Controller.Connection switch
    {
        ConnectionType.Bluetooth => "Bluetooth",
        ConnectionType.Wireless => Loc.T("connection.wireless"),
        _ => "USB",
    };
    public string ConnectionGlyph => Controller.Connection switch
    {
        ConnectionType.Bluetooth => "",
        ConnectionType.Wireless => "",
        _ => "",
    };
    public string MacText => Controller.Mac ?? Loc.T("common.notAvailable");
    public string FirmwareText => Controller.FirmwareVersion ?? Loc.T("common.notAvailable");
    public string HardwareText => Controller.HardwareVersion ?? Loc.T("common.notAvailable");
    public bool CanDisconnect => IsBluetooth && Controller.Mac is not null;
    public bool SupportsPlayerLeds => Controller.SupportsPlayerLeds;
    public Size TouchpadSize
    {
        get
        {
            var (w, h) = DeviceIds.TouchpadSize(Controller.Kind);
            return new Size(w, h);
        }
    }

    // ------------------------------------------------------------ live state

    public ControllerState State { get => _state; private set => SetField(ref _state, value); }

    public int BatteryValue => State.BatteryPercent ?? -1;
    public BatteryStatus BatteryStatus => State.BatteryStatus;
    public bool IsCharging => State.BatteryStatus == BatteryStatus.Charging;

    public string BatteryText => State.BatteryPercent is int p ? p + "%" : "—";

    public string StatusText => State.CablePlugged && State.BatteryPercent is null && !IsSony
        ? Loc.T("status.wired") // a wired Xbox pad has no battery to report
        : State.BatteryStatus switch
    {
        BatteryStatus.Charging => Loc.T("status.charging"),
        BatteryStatus.Full => Loc.T("status.full"),
        BatteryStatus.Discharging => State.BatteryPercent <= _settings.LowBatteryThreshold ? Loc.T("status.low") : Loc.T("status.inUse"),
        BatteryStatus.NotCharging => Loc.T("status.notCharging"),
        BatteryStatus.Error => Loc.T("status.error"),
        _ => IsSony && IsBluetooth && !State.Extended ? Loc.T("status.unavailable") : Loc.T("status.waiting"),
    };

    public string RemainingText
    {
        get
        {
            var est = BatteryEstimator.Estimate(Profile, State);
            if (est is null) return IsSony && IsBluetooth && !State.Extended ? Loc.T("remaining.enableExtended") : "";
            return State.BatteryStatus == BatteryStatus.Charging
                ? Loc.T("remaining.fullIn", Fmt.Duration(est.Value))
                : Loc.T("remaining.left", Fmt.Duration(est.Value));
        }
    }

    public string RemainingShort
    {
        get
        {
            if (State.BatteryStatus == BatteryStatus.Full) return "100%";
            var est = BatteryEstimator.Estimate(Profile, State);
            return est is null ? "—" : Fmt.Duration(est.Value);
        }
    }

    public string RemainingCaption => State.BatteryStatus switch
    {
        BatteryStatus.Charging => Loc.T("remaining.captionCharging"),
        BatteryStatus.Full => Loc.T("remaining.captionFull"),
        _ => Loc.T("remaining.captionEstimate"),
    };

    public string SessionText => Fmt.Duration(DateTime.Now - Controller.ConnectedAt);
    public string SessionLine => Loc.T("session.connectedFor", SessionText);
    public string RateText => Controller.ReportRate > 0 ? Math.Round(Controller.ReportRate) + " Hz" : "—";
    public string ReportModeText => State.Extended ? Loc.T("report.full") : Loc.T("report.basic");
    public string AudioText => State.HeadphonesPlugged ? Loc.T("audio.headphones")
        : State.MicPlugged ? Loc.T("audio.mic") : Loc.T("audio.free");

    // ------------------------------------------------------------ stats

    public string TotalTimeText => Fmt.Duration(TimeSpan.FromSeconds(Profile.TotalSeconds));
    public string SessionsText => Loc.Plural("stats.sessions", Profile.Sessions);
    public string LongestText => Fmt.Duration(TimeSpan.FromSeconds(Profile.LongestSessionSeconds));
    public string FirstSeenText => Profile.FirstSeen.ToString(Loc.T("fmt.date"), Loc.I.Culture);
    public string PressesText => Profile.TotalPresses.ToString("N0", Loc.I.Culture);
    public string PressesCaption => Loc.T("stats.pressesSince", Profile.FirstSeen.ToString(Loc.T("fmt.dateShort"), Loc.I.Culture));
    public string DrainText => Profile.DrainPerHour > 0 ? Loc.T("unit.perHour", Profile.DrainPerHour) : Loc.T("common.learning");
    public string ChargeText => Profile.ChargePerHour > 0 ? Loc.T("unit.perHour", Profile.ChargePerHour) : Loc.T("common.learning");
    public string FullDrainText => Profile.DrainPerHour > 0 ? "~" + Fmt.Duration(TimeSpan.FromHours(100 / Profile.DrainPerHour)) : "—";

    public IReadOnlyList<BatterySample> History { get => _history; private set => SetField(ref _history, value); }
    public IReadOnlyList<ButtonStat> TopButtons { get => _topButtons; private set => SetField(ref _topButtons, value); }

    // ------------------------------------------------------------ live input page

    public double L2Value => State.L2 / 255.0;
    public double R2Value => State.R2 / 255.0;
    public string L2Text => $"{State.L2 * 100 / 255}%";
    public string R2Text => $"{State.R2 * 100 / 255}%";
    public string LeftStickText => Loc.T("input.leftShort") + "  " + StickText(State.LX, State.LY);
    public string RightStickText => Loc.T("input.rightShort") + "  " + StickText(State.RX, State.RY);
    public string LeftDriftText => DriftText(Loc.T("input.left"), State.LX, State.LY);
    public string RightDriftText => DriftText(Loc.T("input.right"), State.RX, State.RY);
    public string TouchText
    {
        get
        {
            var t = new[] { State.Touch1, State.Touch2 }.Where(x => x.Active).ToList();
            if (!State.Extended) return Loc.T("input.touchBasic");
            return t.Count == 0 ? Loc.T("input.noTouch") : string.Join("   ", t.Select(x => $"({x.X}, {x.Y})"));
        }
    }
    public string PressedText
    {
        get
        {
            var names = Enumerable.Range(0, ControllerState.ButtonBitCount)
                .Select(i => (Buttons)(1u << i))
                .Where(b => State.IsPressed(b))
                .Select(b => DeviceIds.ButtonName(b, Controller.Kind))
                .ToList();
            return names.Count == 0 ? Loc.T("input.none") : string.Join(" · ", names);
        }
    }

    private static string StickText(byte x, byte y) => string.Format(CultureInfo.InvariantCulture,
        "X {0:+0.00;-0.00; 0.00}   Y {1:+0.00;-0.00; 0.00}", (x - 128) / 128.0, (128 - y) / 128.0);

    private static string DriftText(string side, byte x, byte y)
    {
        double d = Math.Min(100, Math.Sqrt(Math.Pow(x - 127.5, 2) + Math.Pow(y - 127.5, 2)) / 127.5 * 100);
        return Loc.T("input.driftLine", side, d);
    }

    // ------------------------------------------------------------ lights

    public Color LightbarColor =>
        Profile.LightbarColor is { } hex ? (Color)ColorConverter.ConvertFromString(hex) : DefaultLightbar;

    public bool ApplyLightbarOnConnect
    {
        get => Profile.ApplyLightbarOnConnect;
        set
        {
            Profile.ApplyLightbarOnConnect = value;
            OnPropertyChanged();
        }
    }

    public int PlayerLeds
    {
        get => Profile.PlayerLeds;
        set
        {
            Profile.PlayerLeds = value;
            Controller.SetPlayerLeds(value);
            OnPropertyChanged();
        }
    }

    private void SetLightbar(string? hex)
    {
        if (hex is null) return;
        var c = (Color)ColorConverter.ConvertFromString(hex);
        Profile.LightbarColor = hex;
        Controller.SetLightbar(c.R, c.G, c.B);
        OnPropertyChanged(nameof(LightbarColor));
    }

    /// <summary>Re-applies the saved lightbar / player LEDs (on connect).</summary>
    public void ApplySavedLights()
    {
        if (!Profile.ApplyLightbarOnConnect || !SupportsLightbar) return;
        if (Profile.LightbarColor is { } hex)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            Controller.SetLightbar(c.R, c.G, c.B);
        }
        if (Profile.PlayerLeds >= 0 && SupportsPlayerLeds) Controller.SetPlayerLeds(Profile.PlayerLeds);
    }

    // ------------------------------------------------------------ Xbox mode

    private XboxBridge? _bridge;
    private XboxBridgeStatus _xboxStatus = XboxBridgeStatus.Off;
    private string? _xboxError;
    private bool _hideBusy;
    private DateTime _lastDriverCheck;

    public bool SupportsXboxMode => IsXiaomi;

    public bool XboxMode
    {
        get => Profile.XboxMode;
        set
        {
            if (Profile.XboxMode == value) return;
            Profile.XboxMode = value;
            if (value) StartXbox();
            else StopXbox();
            OnPropertyChanged();
        }
    }

    public XboxBridgeStatus XboxStatus => _xboxStatus;
    public bool XboxDriverMissing => _xboxStatus == XboxBridgeStatus.DriverMissing;
    public bool XboxFailed => _xboxStatus == XboxBridgeStatus.Failed;

    public string XboxStatusText => _xboxStatus switch
    {
        XboxBridgeStatus.Active => Loc.T("xbox.statusActive"),
        XboxBridgeStatus.DriverMissing => Loc.T("xbox.statusNoDriver"),
        XboxBridgeStatus.Failed => Loc.T("xbox.statusFailed", _xboxError ?? ""),
        _ => Loc.T("xbox.statusOff"),
    };

    public bool HidHideInstalled => HidHide.IsInstalled;
    public bool CanChangeHide => HidHideInstalled && !_hideBusy;

    public bool HideFromGames
    {
        get => Profile.HiddenInstanceId is not null;
        set
        {
            if (value == HideFromGames || _hideBusy) return;
            _ = SetHiddenAsync(value);
        }
    }

    private async Task SetHiddenAsync(bool hide)
    {
        _hideBusy = true;
        OnPropertyChanged(nameof(CanChangeHide));
        string? id = hide ? HidHide.InstanceIdFromPath(Controller.DevicePath) : Profile.HiddenInstanceId;
        bool ok = id is not null && await Task.Run(() => hide ? HidHide.Hide(id) : HidHide.Unhide(id));
        if (ok) Profile.HiddenInstanceId = hide ? id : null;
        _hideBusy = false;
        OnPropertyChanged(nameof(HideFromGames)); // also snaps the switch back when the UAC prompt was declined
        OnPropertyChanged(nameof(CanChangeHide));
    }

    private void StartXbox()
    {
        if (!SupportsXboxMode || _bridge is not null) return;
        _bridge = XboxBridge.Start(Controller, out _xboxStatus, out _xboxError);
        RaiseXbox();
    }

    /// <summary>Unplugs the virtual controller (pad removed, Xbox mode off, app exiting).</summary>
    public void StopXbox()
    {
        _bridge?.Dispose();
        _bridge = null;
        _xboxStatus = XboxBridgeStatus.Off;
        _xboxError = null;
        RaiseXbox();
    }

    private void RaiseXbox()
    {
        OnPropertyChanged(nameof(XboxStatus));
        OnPropertyChanged(nameof(XboxStatusText));
        OnPropertyChanged(nameof(XboxDriverMissing));
        OnPropertyChanged(nameof(XboxFailed));
        OnPropertyChanged(nameof(RenderModel));
        OnPropertyChanged(nameof(HasRender));
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* no browser */ }
    }

    // ------------------------------------------------------------ refresh

    private static readonly string[] SlowProps =
    {
        nameof(BatteryValue), nameof(BatteryStatus), nameof(IsCharging), nameof(BatteryText), nameof(StatusText),
        nameof(RemainingText), nameof(RemainingShort), nameof(RemainingCaption), nameof(SessionText), nameof(SessionLine),
        nameof(RateText), nameof(ReportModeText), nameof(AudioText), nameof(TotalTimeText), nameof(SessionsText),
        nameof(LongestText), nameof(PressesText), nameof(DrainText), nameof(ChargeText), nameof(FullDrainText),
        nameof(FirmwareText), nameof(HardwareText), nameof(MacText), nameof(CanDisconnect),
        nameof(XboxStatusText), nameof(HidHideInstalled), nameof(CanChangeHide), nameof(HideFromGames),
    };

    private static readonly string[] LiveProps =
    {
        nameof(L2Value), nameof(R2Value), nameof(L2Text), nameof(R2Text), nameof(LeftStickText), nameof(RightStickText),
        nameof(LeftDriftText), nameof(RightDriftText), nameof(TouchText), nameof(PressedText),
    };

    /// <summary>Once per second: battery, timers, stats.</summary>
    public void Refresh()
    {
        State = Controller.State;

        // Xbox mode waiting for ViGEmBus: pick it up as soon as it's installed.
        if (_xboxStatus == XboxBridgeStatus.DriverMissing && Profile.XboxMode
            && DateTime.Now - _lastDriverCheck > TimeSpan.FromSeconds(5))
        {
            _lastDriverCheck = DateTime.Now;
            if (XboxBridge.DriverPresent()) StartXbox();
        }

        foreach (var p in SlowProps) OnPropertyChanged(p);

        if (Profile.BatteryHistory.Count != _historyCount || DateTime.Now - _historyStamp > TimeSpan.FromMinutes(1))
        {
            _historyCount = Profile.BatteryHistory.Count;
            _historyStamp = DateTime.Now;
            History = Profile.BatteryHistory.ToList();
        }

        long max = Profile.ButtonPresses.Values.DefaultIfEmpty(0).Max();
        var top = Profile.ButtonPresses
            .Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Value)
            .Take(10)
            .Select(kv => new ButtonStat(
                Enum.TryParse<Buttons>(kv.Key, out var b) ? DeviceIds.ButtonName(b, Controller.Kind) : kv.Key,
                kv.Value, max > 0 ? (double)kv.Value / max : 0))
            .ToList();
        if (!top.SequenceEqual(TopButtons)) TopButtons = top;
    }

    /// <summary>~30 Hz while the input page is visible.</summary>
    public void RefreshLive()
    {
        State = Controller.State;
        foreach (var p in LiveProps) OnPropertyChanged(p);
        Calib.Tick();
    }
}

public static class Fmt
{
    public static string Duration(TimeSpan t)
    {
        if (t.TotalMinutes < 1) return Loc.T("dur.lessThanMinute");
        if (t.TotalHours < 1) return Loc.T("dur.minutes", (int)t.TotalMinutes);
        if (t.TotalHours < 100) return Loc.T("dur.hoursMinutes", (int)t.TotalHours, t.Minutes);
        return Loc.T("dur.hours", (int)t.TotalHours);
    }
}
