using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using PadPeek.Core;
using PadPeek.Services;
using PadPeek.UI;
using PadPeek.ViewModels;

namespace PadPeek;

public partial class App : Application
{
    private const string MutexName = "PadPeek.SingleInstance";
    private const string ShowEventName = "PadPeek.ShowWindow";
    private const string QuitEventName = "PadPeek.Quit";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _quitEvent;
    private AppSettings _settings = null!;
    private ProfileStore _profiles = null!;
    private ControllerManager? _manager;
    private MainViewModel _vm = null!;
    private PopupWindow _popup = null!;
    private MainWindow? _main;
    private TrayIcon? _tray;

    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _settingsSave = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly Dictionary<ControllerViewModel, PsGesture> _ps = new();
    private readonly HashSet<string> _lowBatteryWarned = new();
    private readonly Dictionary<string, DateTime> _autoOffTried = new();
    private DateTime _lastTick = DateTime.Now;
    private DateTime _lastProfileSave = DateTime.Now;
    private bool _exiting;

    private sealed class PsGesture
    {
        public DateTime LastPress = DateTime.MinValue;
        public DispatcherTimer? HoldTimer;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        // "--exit": ask the running instance to save and quit (used by the installer).
        if (e.Args.Any(a => a.Equals("--exit", StringComparison.OrdinalIgnoreCase)))
        {
            try { EventWaitHandle.OpenExisting(QuitEventName).Set(); } catch { /* not running */ }
            Shutdown();
            return;
        }

        _mutex = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { /* old instance is closing */ }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);
        new Thread(() =>
        {
            var handles = new WaitHandle[] { _showEvent, _quitEvent };
            while (true)
            {
                if (WaitHandle.WaitAny(handles) == 0) Dispatcher.BeginInvoke(ShowMain);
                else { Dispatcher.BeginInvoke(ExitApp); return; }
            }
        }) { IsBackground = true, Name = "Second instance listener" }.Start();

        base.OnStartup(e);
        DispatcherUnhandledException += (_, a) =>
        {
            Log(a.Exception);
            a.Handled = true;
        };

        _settings = Storage.Load<AppSettings>("settings.json");
        _profiles = Storage.Load<ProfileStore>("profiles.json");
        Loc.I.Apply(_settings.Language);

        _vm = new MainViewModel(_settings)
        {
            TestPopupCommand = new RelayCommand(_ => _popup.ShowPopup(hint: Loc.T("popup.preview"))),
            ReconnectCommand = new RelayCommand(_ => Task.Run(() => _manager?.Reconnect())),
            UnhideAllCommand = new RelayCommand(_ => UnhideAll()),
        };

        _popup = new PopupWindow(_settings) { DataContext = _vm };
        _popup.OpenRequested += ShowMain;

        _tray = new TrayIcon();
        _tray.SetStartupChecked(StartupService.IsEnabled);
        _tray.ShowPopupRequested += () => _popup.Toggle();
        _tray.OpenRequested += ShowMain;
        _tray.ExitRequested += ExitApp;
        _tray.StartupToggled += on =>
        {
            if (on != StartupService.IsEnabled) StartupService.SetEnabled(on);
            _vm.StartWithWindows = on;
        };
        _vm.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName == nameof(MainViewModel.StartWithWindows)) _tray.SetStartupChecked(StartupService.IsEnabled);
        };

        var updates = _vm.Updates;
        _tray.UpdateRequested += () =>
        {
            ShowMain();
            if (updates.InstallCommand.CanExecute(null)) updates.InstallCommand.Execute(null);
        };
        updates.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName is "" or nameof(UpdateViewModel.TrayText))
                _tray?.SetUpdateItem(updates.IsAvailable ? updates.TrayText : null);
        };
        updates.UpdateFound += r =>
        {
            // One notification per version; the banner and the tray item stay until it is installed.
            if (_settings.NotifiedUpdate == r.Tag) return;
            _settings.NotifiedUpdate = r.Tag;
            _tray?.ShowBalloon(Loc.T("update.toastTitle"), Loc.T("update.toastBody", r.Version.ToString(3)));
        };
        updates.ExitRequested += ExitApp;
        updates.Start();

        _settings.PropertyChanged += OnSettingChanged;
        _settingsSave.Tick += (_, _) =>
        {
            _settingsSave.Stop();
            Storage.Save("settings.json", _settings);
        };

        _manager = new ControllerManager(() => _settings.ExtendedBluetooth);
        _manager.ControllerAdded += c => Dispatcher.BeginInvoke(() => OnControllerAdded(c));
        _manager.ControllerRemoved += c => Dispatcher.BeginInvoke(() => OnControllerRemoved(c));

        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
        _manager.Start();

        bool startHidden = e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        if (!startHidden) ShowMain();
        if (!_settings.FirstRunDone) _settings.FirstRunDone = true;
    }

    // ------------------------------------------------------------ controllers

    private async void OnControllerAdded(Controller c)
    {
        if (_exiting) return;
        var profile = _profiles.Get(c);
        profile.Sessions++;
        profile.LastSeen = DateTime.Now;

        var vm = new ControllerViewModel(c, profile, _settings);
        _vm.Controllers.Add(vm);
        _ps[vm] = new PsGesture();
        c.PsButtonChanged += (_, down) => Dispatcher.BeginInvoke(() => OnPsButton(vm, down));

        _ = Task.Run(vm.ApplySavedLights);
        UpdateTray();

        if (_settings.PopupOnConnect)
        {
            await Task.Delay(700); // let the first full reports (battery) arrive
            if (_vm.Controllers.Contains(vm))
            {
                vm.Refresh();
                _popup.ShowPopup();
            }
        }
    }

    private void OnControllerRemoved(Controller c)
    {
        var vm = _vm.Controllers.FirstOrDefault(x => x.Controller == c);
        if (vm is null) return;
        vm.StopXbox();
        FlushStats(vm, 0);
        _ps.Remove(vm);
        _vm.Controllers.Remove(vm);
        Storage.Save("profiles.json", _profiles);
        UpdateTray();
    }

    private void OnPsButton(ControllerViewModel vm, bool down)
    {
        if (!_settings.PopupOnPsButton || !_ps.TryGetValue(vm, out var g)) return;

        switch (_settings.PsTrigger)
        {
            case PsTrigger.SinglePress:
                if (down) _popup.Toggle();
                break;

            case PsTrigger.DoublePress:
                if (!down) break;
                var now = DateTime.Now;
                if (now - g.LastPress < TimeSpan.FromMilliseconds(400))
                {
                    g.LastPress = DateTime.MinValue;
                    _popup.Toggle();
                }
                else
                {
                    g.LastPress = now;
                }
                break;

            case PsTrigger.Hold:
                if (down)
                {
                    g.HoldTimer ??= CreateHoldTimer();
                    g.HoldTimer.Stop();
                    g.HoldTimer.Start();
                }
                else
                {
                    g.HoldTimer?.Stop();
                }
                break;
        }
    }

    private DispatcherTimer CreateHoldTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            _popup.Toggle();
        };
        return t;
    }

    // ------------------------------------------------------------ periodic work

    private void OnTick()
    {
        var now = DateTime.Now;
        double elapsed = Math.Clamp((now - _lastTick).TotalSeconds, 0, 5);
        _lastTick = now;

        foreach (var vm in _vm.Controllers.ToList())
        {
            FlushStats(vm, elapsed);
            var p = vm.Profile;
            var s = vm.Controller.State;

            if (s.BatteryPercent is int pct && s.BatteryStatus != BatteryStatus.Error)
            {
                bool charging = s.BatteryStatus is BatteryStatus.Charging;
                if (p.AddBatterySample(pct, charging)) BatteryEstimator.Learn(p);
                CheckLowBattery(vm, pct, s.BatteryStatus);
            }

            CheckAutoOff(vm);
            vm.Refresh();
        }

        UpdateTray();
        _vm.HasHiddenPads = _profiles.Profiles.Values.Any(p => p.HiddenInstanceId is not null);

        if (now - _lastProfileSave > TimeSpan.FromMinutes(1))
        {
            _lastProfileSave = now;
            Storage.Save("profiles.json", _profiles);
        }
    }

    private static void FlushStats(ControllerViewModel vm, double elapsedSeconds)
    {
        var p = vm.Profile;
        var c = vm.Controller;
        p.TotalSeconds += elapsedSeconds;
        p.LastSeen = DateTime.Now;
        p.LongestSessionSeconds = Math.Max(p.LongestSessionSeconds, (DateTime.Now - c.ConnectedAt).TotalSeconds);

        var counts = c.DrainPressCounts();
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] == 0) continue;
            string key = ((Buttons)(1u << i)).ToString();
            p.ButtonPresses[key] = p.ButtonPresses.GetValueOrDefault(key) + counts[i];
        }
    }

    private void CheckLowBattery(ControllerViewModel vm, int pct, BatteryStatus status)
    {
        string id = vm.Controller.Id;
        if (status != BatteryStatus.Discharging || pct > _settings.LowBatteryThreshold + 5)
        {
            _lowBatteryWarned.Remove(id);
            return;
        }
        if (!_settings.LowBatteryAlert || pct > _settings.LowBatteryThreshold || !_lowBatteryWarned.Add(id)) return;
        _popup.ShowPopup(Loc.T(vm.UsesDisposableBatteries ? "popup.lowBatteryAA" : "popup.lowBattery", vm.Name, pct));
    }

    /// <summary>Makes every pad PadPeek hid with HidHide visible again (also those not connected now).</summary>
    private async void UnhideAll()
    {
        foreach (var p in _profiles.Profiles.Values.Where(p => p.HiddenInstanceId is not null).ToList())
        {
            string id = p.HiddenInstanceId!;
            if (await Task.Run(() => HidHide.Unhide(id))) p.HiddenInstanceId = null;
        }
        Storage.Save("profiles.json", _profiles);
        _vm.HasHiddenPads = _profiles.Profiles.Values.Any(p => p.HiddenInstanceId is not null);
        _ = Task.Run(() => _manager?.Reconnect());
    }

        private void CheckAutoOff(ControllerViewModel vm)
    {
        int minutes = _settings.AutoDisconnectMinutes;
        var c = vm.Controller;
        if (minutes <= 0 || c.Connection != ConnectionType.Bluetooth) return;
        if (DateTime.UtcNow - c.LastActivityUtc < TimeSpan.FromMinutes(minutes)) return;
        if (_autoOffTried.TryGetValue(c.Id, out var last) && DateTime.UtcNow - last < TimeSpan.FromMinutes(1)) return;
        _autoOffTried[c.Id] = DateTime.UtcNow;
        Task.Run(c.DisconnectBluetooth);
    }

    private void UpdateTray()
    {
        if (_tray is null) return;
        var list = _vm.Controllers.ToList();
        if (list.Count == 0)
        {
            _tray.Update(null, false, false, Loc.T("tray.noController"));
            return;
        }

        var lowest = list
            .Where(v => v.Controller.State.BatteryPercent is not null)
            .OrderBy(v => v.Controller.State.BatteryPercent)
            .FirstOrDefault();
        var tip = "PadPeek\n" + string.Join("\n", list.Select(v =>
        {
            var st = v.Controller.State;
            string b = st.BatteryPercent is int p ? p + "%" : "—";
            return st.BatteryStatus switch
            {
                BatteryStatus.Charging => Loc.T("tray.lineCharging", v.Name, b),
                BatteryStatus.Full => Loc.T("tray.lineFull", v.Name, b),
                _ => Loc.T("tray.line", v.Name, b),
            };
        }));
        var ls = lowest?.Controller.State;
        _tray.Update(ls?.BatteryPercent, ls?.BatteryStatus is BatteryStatus.Charging or BatteryStatus.Full,
            true, tip, _settings.TrayShowsBattery);
    }

    // ------------------------------------------------------------ settings & windows

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        _settingsSave.Stop();
        _settingsSave.Start();

        if (e.PropertyName == nameof(AppSettings.ExtendedBluetooth))
            Task.Run(() => _manager?.Reconnect());
        if (e.PropertyName is nameof(AppSettings.TrayShowsBattery) or nameof(AppSettings.LowBatteryThreshold))
            UpdateTray();
        if (e.PropertyName == nameof(AppSettings.Language))
        {
            Loc.I.Apply(_settings.Language);
            UpdateTray();
        }
    }

    private void ShowMain()
    {
        if (_exiting) return;
        if (_main is null)
        {
            _main = new MainWindow(_vm);
        }
        if (!_main.IsVisible) _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        _tick.Stop();
        foreach (var vm in _vm.Controllers)
        {
            vm.StopXbox();
            FlushStats(vm, 0);
        }
        Storage.Save("profiles.json", _profiles);
        Storage.Save("settings.json", _settings);
        if (_main is not null)
        {
            _main.AllowClose = true;
            _main.Close();
        }
        _popup.Close();
        _manager?.Dispose();
        _tray?.Dispose();
        _tray = null;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Storage.Folder);
            File.AppendAllText(Path.Combine(Storage.Folder, "error.log"), $"[{DateTime.Now:s}] {ex}\n\n");
        }
        catch { /* nothing else to do */ }
    }
}
