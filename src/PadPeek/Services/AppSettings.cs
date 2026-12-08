using PadPeek.Core;
using PadPeek.ViewModels;

namespace PadPeek.Services;

public enum PsTrigger { SinglePress, DoublePress, Hold }

public enum PopupCorner { BottomRight, BottomLeft, TopRight, TopLeft, BottomCenter }

public sealed class AppSettings : ObservableObject
{
    private bool _popupOnPs = true;
    private PsTrigger _psTrigger = PsTrigger.SinglePress;
    private bool _popupOnConnect = true;
    private int _popupSeconds = 5;
    private PopupCorner _corner = PopupCorner.BottomRight;
    private bool _lowBatteryAlert = true;
    private int _lowBatteryThreshold = 20;
    private bool _extendedBluetooth = true;
    private int _autoDisconnectMinutes;
    private bool _trayShowsBattery = true;
    private bool _firstRunDone;
    private string _language = "";
    private bool _autoCheckUpdates = true;
    private string _notifiedUpdate = "";

    public bool PopupOnPsButton { get => _popupOnPs; set => SetField(ref _popupOnPs, value); }
    public PsTrigger PsTrigger { get => _psTrigger; set => SetField(ref _psTrigger, value); }
    public bool PopupOnConnect { get => _popupOnConnect; set => SetField(ref _popupOnConnect, value); }
    public int PopupSeconds { get => _popupSeconds; set => SetField(ref _popupSeconds, value); }
    public PopupCorner PopupCorner { get => _corner; set => SetField(ref _corner, value); }
    public bool LowBatteryAlert { get => _lowBatteryAlert; set => SetField(ref _lowBatteryAlert, value); }
    public int LowBatteryThreshold { get => _lowBatteryThreshold; set => SetField(ref _lowBatteryThreshold, value); }

    /// <summary>Switch BT pads to the full report (needed for battery; may confuse very old DirectInput games).</summary>
    public bool ExtendedBluetooth { get => _extendedBluetooth; set => SetField(ref _extendedBluetooth, value); }

    /// <summary>Turn BT pads off after this many idle minutes (0 = never).</summary>
    public int AutoDisconnectMinutes { get => _autoDisconnectMinutes; set => SetField(ref _autoDisconnectMinutes, value); }

    public bool TrayShowsBattery { get => _trayShowsBattery; set => SetField(ref _trayShowsBattery, value); }
    public bool FirstRunDone { get => _firstRunDone; set => SetField(ref _firstRunDone, value); }

    /// <summary>UI language code (see <see cref="Loc.Languages"/>); empty = follow Windows.</summary>
    public string Language { get => _language; set => SetField(ref _language, value ?? ""); }

    /// <summary>Look for a new release on GitHub at startup and every few hours.</summary>
    public bool AutoCheckUpdates { get => _autoCheckUpdates; set => SetField(ref _autoCheckUpdates, value); }

    /// <summary>Last release tag announced with a notification, so each version is announced once.</summary>
    public string NotifiedUpdate { get => _notifiedUpdate; set => SetField(ref _notifiedUpdate, value ?? ""); }
}
