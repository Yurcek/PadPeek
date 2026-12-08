using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using PadPeek.Core;
using PadPeek.Services;

namespace PadPeek.ViewModels;

/// <summary>Stick analysis, temporary calibration and permanent save for one pad.</summary>
public sealed class CalibrationViewModel : ObservableObject
{
    private enum Measure { None, Rest, Sweep }

    private readonly Controller _c;
    private readonly StickCalibrator _cal;
    private readonly StickStats _left = new(), _right = new();
    private volatile Measure _measure;

    private bool _probed, _probing, _genuine;
    private NvState _nv = NvState.Unknown;
    private bool _busy, _rangeActive, _tempDone, _risksAccepted, _sweepActive;
    private int _progress;
    private Func<string> _status = () => "";
    private bool _statusIsError;
    private double[]? _leftProfile, _rightProfile;
    private bool _hasRest, _hasSweep;

    public CalibrationViewModel(Controller controller)
    {
        _c = controller;
        _cal = new StickCalibrator(controller);

        MeasureRestCommand = new RelayCommand(_ => _ = MeasureRestAsync(), _ => !_busy && !_sweepActive && !_rangeActive);
        SweepCommand = new RelayCommand(_ => ToggleSweep(), _ => !_busy && !_rangeActive && _measure != Measure.Rest);
        CenterCommand = new RelayCommand(_ => _ = CalibrateCenterAsync(), _ => CanCalibrate && !_busy && !_rangeActive && !_sweepActive);
        RangeCommand = new RelayCommand(_ => _ = ToggleRangeAsync(), _ => CanCalibrate && !_busy && !_sweepActive);
        RebootCommand = new RelayCommand(_ => Reboot(), _ => CanCalibrate && !_busy && !_rangeActive);
        SaveCommand = new RelayCommand(_ => _ = SaveAsync(),
            _ => CanCalibrate && _tempDone && _risksAccepted && !_busy && !_rangeActive && !_sweepActive);
        FollowLanguage();
    }

    public ICommand MeasureRestCommand { get; }
    public ICommand SweepCommand { get; }
    public ICommand CenterCommand { get; }
    public ICommand RangeCommand { get; }
    public ICommand RebootCommand { get; }
    public ICommand SaveCommand { get; }

    // ------------------------------------------------------------ requirements

    /// <summary>Called when the page is shown: checks the pad once, off the UI thread.</summary>
    public void OnShown()
    {
        if (_probed || _probing || StickCalibrator.Unsupported(_c) is not null) return;
        _probing = true;
        OnPropertyChanged(nameof(RequirementText));
        Task.Run(() =>
        {
            bool genuine = _cal.LooksGenuine();
            if (genuine) _cal.EnsureTemporaryMode();
            var nv = genuine ? _cal.QueryNv() : NvState.Unknown;
            return (genuine, nv);
        }).ContinueWith(t =>
        {
            _probing = false;
            _probed = true;
            (_genuine, _nv) = t.IsCompletedSuccessfully ? t.Result : (false, NvState.Unknown);
            RaiseRequirements();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    public bool CanCalibrate => StickCalibrator.Unsupported(_c) is null && _probed && _genuine
                                && _nv is NvState.Locked or NvState.Unlocked;

    public bool RequirementOk => CanCalibrate;

    public string RequirementText
    {
        get
        {
            if (StickCalibrator.Unsupported(_c) is string why) return why;
            if (_probing || !_probed) return Loc.T("calib.req.checking");
            if (!_genuine) return Loc.T("calib.req.notGenuine");
            return _nv switch
            {
                NvState.Locked => Loc.T("calib.req.locked"),
                NvState.Unlocked => Loc.T("calib.req.unlocked"),
                NvState.PendingReboot => Loc.T("calib.req.pendingReboot"),
                _ => Loc.T("calib.req.unknown"),
            };
        }
    }

    // ------------------------------------------------------------ 1 · analysis

    public double[]? LeftProfile { get => _leftProfile; private set => SetField(ref _leftProfile, value); }
    public double[]? RightProfile { get => _rightProfile; private set => SetField(ref _rightProfile, value); }

    public string SweepButtonText => _sweepActive ? Loc.T("calib.stopMeasure") : Loc.T("calib.measureCircularity");

    public string LeftRestText => RestText(_left);
    public string RightRestText => RestText(_right);
    public string LeftSweepText => SweepText(_left);
    public string RightSweepText => SweepText(_right);

    public string AnalysisHint => _measure switch
    {
        Measure.Rest => Loc.T("calib.hintRest"),
        Measure.Sweep => Loc.T("calib.hintSweep", Math.Min(_left.FilledBins, _right.FilledBins), StickStats.Bins),
        _ => Loc.T("calib.hintIdle"),
    };

    public string Recommendation
    {
        get
        {
            if (!_hasRest && !_hasSweep) return "";
            double off = Max(_left.OffsetPercent, _right.OffsetPercent);
            double circ = _hasSweep ? Max(_left.CircularityErrorPercent, _right.CircularityErrorPercent) : double.NaN;
            if (off >= 40) return Loc.T("calib.recFault");
            if (off >= 6 || circ >= 12) return Loc.T("calib.recCalibrate");
            if (!_hasSweep) return Loc.T("calib.recCenterOk");
            return Loc.T("calib.recGood");
        }
    }

    private async Task MeasureRestAsync()
    {
        _left.ResetRest();
        _right.ResetRest();
        StartSampling(Measure.Rest);
        await Task.Delay(2500);
        StopSampling();
        _hasRest = true;
        RaiseAnalysis();
    }

    private void ToggleSweep()
    {
        if (_sweepActive)
        {
            _sweepActive = false;
            StopSampling();
            _hasSweep = _left.FilledBins > 0 || _right.FilledBins > 0;
        }
        else
        {
            _left.ResetSweep();
            _right.ResetSweep();
            _sweepActive = true;
            StartSampling(Measure.Sweep);
        }
        RaiseAnalysis();
    }

    private void StartSampling(Measure m)
    {
        _measure = m;
        _c.Sampler = s =>
        {
            if (_measure == Measure.Rest)
            {
                _left.AddRest(s.LX, s.LY);
                _right.AddRest(s.RX, s.RY);
            }
            else if (_measure == Measure.Sweep)
            {
                _left.AddSweep(s.LX, s.LY);
                _right.AddSweep(s.RX, s.RY);
            }
        };
        OnPropertyChanged(nameof(AnalysisHint));
        CommandManager.InvalidateRequerySuggested();
    }

    private void StopSampling()
    {
        _measure = Measure.None;
        _c.Sampler = null;
        LeftProfile = _left.Profile();
        RightProfile = _right.Profile();
    }

    /// <summary>~30 Hz while the page is visible: live profile while sweeping.</summary>
    public void Tick()
    {
        if (_measure != Measure.Sweep) return;
        LeftProfile = _left.Profile();
        RightProfile = _right.Profile();
        OnPropertyChanged(nameof(AnalysisHint));
    }

    private static string RestText(StickStats s)
    {
        double off = s.OffsetPercent, noise = s.NoisePercent;
        if (double.IsNaN(off)) return Loc.T("calib.restNone");
        string verdict = Loc.T("calib.restVerdict." +
            (off < 3 ? "excellent" : off < 6 ? "good" : off < 15 ? "calibrate" : off < 40 ? "farOff" : "fault"));
        return Loc.T("calib.restLine", off, noise, verdict);
    }

    private static string SweepText(StickStats s)
    {
        int f = s.FilledBins;
        if (f == 0) return Loc.T("calib.sweepNone");
        if (f < StickStats.Bins * 0.8) return Loc.T("calib.sweepIncomplete", f, StickStats.Bins);
        double e = s.CircularityErrorPercent;
        string verdict = Loc.T("calib.sweepVerdict." + (e < 6 ? "excellent" : e < 10 ? "good" : e < 18 ? "calibrate" : "poor"));
        return Loc.T("calib.sweepLine", e, verdict);
    }

    private static double Max(double a, double b) =>
        double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b);

    // ------------------------------------------------------------ 2 · temporary calibration

    public bool IsBusy => _busy;
    public int Progress { get => _progress; private set => SetField(ref _progress, value); }
    public string Status => _status();
    public bool StatusIsError { get => _statusIsError; private set => SetField(ref _statusIsError, value); }
    public bool TempDone => _tempDone;
    public string RangeButtonText => _rangeActive ? Loc.T("calib.stopRange") : Loc.T("calib.calibrateRange");

    private async Task CalibrateCenterAsync()
    {
        if (!Confirm(Loc.T("calib.centerConfirmTitle"), Loc.T("calib.centerConfirmBody"), MessageBoxImage.Information)) return;

        await RunAsync("calib.centerRunning", () =>
            _cal.CalibrateCenter(p => Application.Current.Dispatcher.BeginInvoke(() => Progress = p)));
        if (!StatusIsError)
        {
            SetTempDone();
            SetStatus("calib.centerDone");
        }
    }

    private async Task ToggleRangeAsync()
    {
        if (!_rangeActive)
        {
            await RunAsync("calib.rangeStarting", _cal.BeginRange);
            if (StatusIsError) return;
            _rangeActive = true;
            _left.ResetSweep();
            _right.ResetSweep();
            StartSampling(Measure.Sweep);
            SetStatus("calib.rangeRotate");
        }
        else
        {
            StopSampling();
            _rangeActive = false;
            await RunAsync("calib.rangeApplying", _cal.EndRange);
            if (!StatusIsError)
            {
                SetTempDone();
                LeftProfile = RightProfile = null;
                _hasSweep = false;
                SetStatus("calib.rangeDone");
            }
        }
        OnPropertyChanged(nameof(RangeButtonText));
        RaiseAnalysis();
    }

    private void Reboot()
    {
        if (!Confirm(Loc.T("calib.undoTitle"), Loc.T("calib.undoBody"), MessageBoxImage.Question)) return;
        SetStatus("calib.rebooting");
        Task.Run(_cal.Reboot);
    }

    // ------------------------------------------------------------ 3 · permanent save

    public bool RisksAccepted
    {
        get => _risksAccepted;
        set
        {
            if (SetField(ref _risksAccepted, value)) CommandManager.InvalidateRequerySuggested();
        }
    }

    public string SaveHint => _tempDone ? Loc.T("calib.saveHintReady") : Loc.T("calib.saveHintFirst");

    private async Task SaveAsync()
    {
        if (!Confirm(Loc.T("calib.saveConfirmTitle"), Loc.T("calib.saveConfirmBody"), MessageBoxImage.Warning, defaultNo: true))
            return;

        await RunAsync("calib.saving", _cal.SaveToFlash);
        if (!StatusIsError)
        {
            SetStatus("calib.saved");
            _tempDone = false;
            RisksAccepted = false;
            OnPropertyChanged(nameof(SaveHint));
        }
    }

    // ------------------------------------------------------------ plumbing

    /// <summary>Status line by key, so it follows a language change.</summary>
    private void SetStatus(string key)
    {
        _status = () => Loc.T(key);
        StatusIsError = false;
        OnPropertyChanged(nameof(Status));
    }

    private async Task RunAsync(string messageKey, Action work)
    {
        _busy = true;
        Progress = 0;
        SetStatus(messageKey);
        OnPropertyChanged(nameof(IsBusy));
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await Task.Run(work);
        }
        catch (Exception ex)
        {
            string detail = ex.Message; // CalibrationException text is already translated
            bool known = ex is CalibrationException;
            _status = () => (known ? detail : Loc.T("calib.errorComm", detail)) + " " + Loc.T("calib.errorHint");
            StatusIsError = true;
            OnPropertyChanged(nameof(Status));
        }
        finally
        {
            _busy = false;
            OnPropertyChanged(nameof(IsBusy));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void SetTempDone()
    {
        _tempDone = true;
        OnPropertyChanged(nameof(TempDone));
        OnPropertyChanged(nameof(SaveHint));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RaiseRequirements()
    {
        OnPropertyChanged(nameof(CanCalibrate));
        OnPropertyChanged(nameof(RequirementOk));
        OnPropertyChanged(nameof(RequirementText));
        CommandManager.InvalidateRequerySuggested();
    }

    private void RaiseAnalysis()
    {
        foreach (var p in new[] { nameof(LeftRestText), nameof(RightRestText), nameof(LeftSweepText), nameof(RightSweepText),
                     nameof(AnalysisHint), nameof(Recommendation), nameof(SweepButtonText) })
            OnPropertyChanged(p);
        CommandManager.InvalidateRequerySuggested();
    }

    private static bool Confirm(string title, string text, MessageBoxImage icon, bool defaultNo = false)
    {
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var buttons = icon == MessageBoxImage.Warning ? MessageBoxButton.YesNo : MessageBoxButton.OKCancel;
        var def = defaultNo ? MessageBoxResult.No : (buttons == MessageBoxButton.YesNo ? MessageBoxResult.Yes : MessageBoxResult.OK);
        var r = owner is null
            ? MessageBox.Show(text, title, buttons, icon, def)
            : MessageBox.Show(owner, text, title, buttons, icon, def);
        return r is MessageBoxResult.OK or MessageBoxResult.Yes;
    }
}
