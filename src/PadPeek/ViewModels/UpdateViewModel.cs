using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using PadPeek.Services;

namespace PadPeek.ViewModels;

public enum UpdateState { Idle, Checking, UpToDate, Available, Downloading, Installing, Error }

/// <summary>Update check (startup + every 6 h), banner, one-click download and silent install.</summary>
public sealed class UpdateViewModel : ObservableObject
{
    private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    private readonly AppSettings _settings;
    private readonly DispatcherTimer _timer = new();
    private UpdateState _state = UpdateState.Idle;
    private ReleaseInfo? _release;
    private double _progress;
    private string _error = "";
    private DateTime? _lastCheck;
    private bool _bannerHidden;

    public UpdateViewModel(AppSettings settings)
    {
        _settings = settings;
        CheckCommand = new RelayCommand(_ => _ = CheckAsync(manual: true), _ => !IsBusy);
        InstallCommand = new RelayCommand(_ => _ = InstallAsync(), _ => _release is not null && !IsBusy);
        NotesCommand = new RelayCommand(_ => Open(_release?.PageUrl ?? UpdateService.ReleasesUrl));
        LaterCommand = new RelayCommand(_ =>
        {
            _bannerHidden = true;
            OnPropertyChanged(nameof(ShowBanner));
        }, _ => !IsDownloading);
        _timer.Tick += (_, _) =>
        {
            if (_timer.Interval == FirstCheckDelay) Task.Run(UpdateService.CleanupDownloads);
            _timer.Interval = CheckInterval;
            if (_settings.AutoCheckUpdates) _ = CheckAsync(manual: false);
        };
        FollowLanguage();
    }

    /// <summary>Raised once per check that finds a newer release (the app shows a notification).</summary>
    public event Action<ReleaseInfo>? UpdateFound;

    /// <summary>Raised after the installer started: the app must save and quit so it can be replaced.</summary>
    public event Action? ExitRequested;

    public ICommand CheckCommand { get; }
    public ICommand InstallCommand { get; }
    public ICommand NotesCommand { get; }
    public ICommand LaterCommand { get; }

    public void Start()
    {
        _timer.Interval = FirstCheckDelay;
        _timer.Start();
    }

    // ------------------------------------------------------------ state for the UI

    public UpdateState State
    {
        get => _state;
        private set
        {
            if (!SetField(ref _state, value)) return;
            foreach (var p in new[] { nameof(IsBusy), nameof(IsDownloading), nameof(ShowBanner), nameof(BannerTitle),
                         nameof(BannerBody), nameof(StatusText), nameof(IsAvailable), nameof(TrayText), nameof(ErrorDetail) })
                OnPropertyChanged(p);
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool IsBusy => State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Installing;
    public bool IsDownloading => State is UpdateState.Downloading or UpdateState.Installing;
    public bool IsAvailable => _release is not null;
    public bool ShowBanner => _release is not null && !_bannerHidden;
    public double Progress { get => _progress; private set => SetField(ref _progress, value); }

    public string BannerTitle => _release is null ? "" : Loc.T("update.available", _release.Version.ToString(3));

    public string BannerBody => State switch
    {
        UpdateState.Downloading => Loc.T("update.downloading", Progress * 100),
        UpdateState.Installing => Loc.T("update.installing"),
        UpdateState.Error when _release is not null => Loc.T("update.failed", _error),
        _ => Loc.T("update.availableHint", UpdateService.Current.ToString(3)),
    };

    /// <summary>Caption under "Check for updates" in Settings.</summary>
    public string StatusText => State switch
    {
        UpdateState.Checking => Loc.T("update.checking"),
        UpdateState.UpToDate => Loc.T("update.upToDate", UpdateService.Current.ToString(3), _lastCheck ?? DateTime.Now),
        UpdateState.Error when _release is null => Loc.T("update.checkFailed"),
        _ when _release is not null => Loc.T("update.statusAvailable", _release.Version.ToString(3)),
        _ => Loc.T("update.idle"),
    };

    /// <summary>Technical reason of the last failure (tooltip in Settings).</summary>
    public string? ErrorDetail => State == UpdateState.Error && _error.Length > 0 ? _error : null;

    public string CurrentVersionText => Loc.T("update.current", UpdateService.Current.ToString(3));

    public string TrayText => _release is null ? "" : Loc.T("update.trayItem", _release.Version.ToString(3));

    public ReleaseInfo? Release => _release;

    // ------------------------------------------------------------ work

    public async Task CheckAsync(bool manual)
    {
        if (IsBusy) return;
        State = UpdateState.Checking;
        try
        {
            var latest = await UpdateService.GetLatestAsync();
            _lastCheck = DateTime.Now;
            if (latest is not null && UpdateService.IsNewer(latest))
            {
                bool isNew = _release?.Tag != latest.Tag;
                _release = latest;
                if (isNew || manual) _bannerHidden = false;
                State = UpdateState.Available;
                OnPropertyChanged(nameof(ShowBanner));
                if (isNew) UpdateFound?.Invoke(latest);
            }
            else
            {
                State = UpdateState.UpToDate;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _error = ex.Message;
            // Automatic checks fail quietly (offline, rate limit): only Settings shows it.
            State = _release is not null ? UpdateState.Available : UpdateState.Error;
            if (manual && _release is null) State = UpdateState.Error;
        }
    }

    private async Task InstallAsync()
    {
        if (_release is null || IsBusy) return;
        _bannerHidden = false;
        Progress = 0;
        State = UpdateState.Downloading;
        try
        {
            var progress = new Progress<double>(p =>
            {
                Progress = p;
                OnPropertyChanged(nameof(BannerBody));
            });
            string path = await UpdateService.DownloadAsync(_release, progress);
            State = UpdateState.Installing;
            UpdateService.LaunchInstaller(path);
            await Task.Delay(800); // let the installer start before we quit
            ExitRequested?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _error = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 }
                ? Loc.T("update.err.cancelled")
                : ex.Message;
            State = UpdateState.Error;
        }
    }

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* no browser */ }
    }
}
