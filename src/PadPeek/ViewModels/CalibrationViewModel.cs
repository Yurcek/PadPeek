using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using PadPeek.Core;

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
    private string _status = "";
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
            if (_probing || !_probed) return "Verifica del controller in corso…";
            if (!_genuine)
                return "Il controller non risponde ai comandi di calibrazione come un originale Sony: per sicurezza la calibrazione è disattivata.";
            return _nv switch
            {
                NvState.Locked => "Collegato via USB · controller originale · memoria bloccata: le calibrazioni restano temporanee finché non le salvi.",
                NvState.Unlocked => "Collegato via USB · controller originale · memoria sbloccata.",
                NvState.PendingReboot => "Il controller chiede un riavvio: scollegalo e ricollegalo, poi riprova.",
                _ => "Non è stato possibile leggere lo stato della memoria del controller: calibrazione disattivata.",
            };
        }
    }

    // ------------------------------------------------------------ 1 · analysis

    public double[]? LeftProfile { get => _leftProfile; private set => SetField(ref _leftProfile, value); }
    public double[]? RightProfile { get => _rightProfile; private set => SetField(ref _rightProfile, value); }

    public string SweepButtonText => _sweepActive ? "Termina misura" : "Misura la circolarità";

    public string LeftRestText => RestText(_left);
    public string RightRestText => RestText(_right);
    public string LeftSweepText => SweepText(_left);
    public string RightSweepText => SweepText(_right);

    public string AnalysisHint => _measure switch
    {
        Measure.Rest => "Non toccare le levette…",
        Measure.Sweep => $"Ruota lentamente entrambe le levette lungo il bordo. Settori coperti: {Math.Min(_left.FilledBins, _right.FilledBins)}/{StickStats.Bins}.",
        _ => "Prima misura il centro a levette ferme, poi la circolarità ruotandole fino al bordo.",
    };

    public string Recommendation
    {
        get
        {
            if (!_hasRest && !_hasSweep) return "";
            double off = Max(_left.OffsetPercent, _right.OffsetPercent);
            double circ = _hasSweep ? Max(_left.CircularityErrorPercent, _right.CircularityErrorPercent) : double.NaN;
            if (off >= 40)
                return "Una levetta resta lontana dal centro anche a riposo: è probabile un guasto meccanico o del potenziometro, che la calibrazione non può correggere.";
            if (off >= 6 || circ >= 12)
                return "Consigliata la calibrazione: prova prima quella temporanea e ripeti l'analisi.";
            if (!_hasSweep) return "Centro in buono stato. Misura anche la circolarità per un giudizio completo.";
            return "Le levette sono in buono stato: non serve calibrare.";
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
        if (double.IsNaN(off)) return "Centro: non misurato";
        string verdict = off < 3 ? "ottimo" : off < 6 ? "buono" : off < 15 ? "da calibrare" : off < 40 ? "molto fuori centro" : "probabile guasto";
        return $"Centro: scarto {off:0.0}% · rumore {noise:0.0}% · {verdict}";
    }

    private static string SweepText(StickStats s)
    {
        int f = s.FilledBins;
        if (f == 0) return "Circolarità: non misurata";
        if (f < StickStats.Bins * 0.8) return $"Circolarità: giro incompleto ({f}/{StickStats.Bins}), ruota fino al bordo";
        double e = s.CircularityErrorPercent;
        string verdict = e < 6 ? "ottima" : e < 10 ? "buona" : e < 18 ? "da calibrare" : "scarsa";
        return $"Circolarità: errore medio {e:0.0}% · {verdict}";
    }

    private static double Max(double a, double b) =>
        double.IsNaN(a) ? b : double.IsNaN(b) ? a : Math.Max(a, b);

    // ------------------------------------------------------------ 2 · temporary calibration

    public bool IsBusy => _busy;
    public int Progress { get => _progress; private set => SetField(ref _progress, value); }
    public string Status { get => _status; private set => SetField(ref _status, value); }
    public bool StatusIsError { get => _statusIsError; private set => SetField(ref _statusIsError, value); }
    public bool TempDone => _tempDone;
    public string RangeButtonText => _rangeActive ? "Termina calibrazione corsa" : "Calibra la corsa";

    private async Task CalibrateCenterAsync()
    {
        if (!Confirm("Calibrazione del centro",
                "Appoggia il controller su un piano, rilascia entrambe le levette e non toccarle per circa 2 secondi.\n\n" +
                "La calibrazione è temporanea: si annulla spegnendo o riavviando il controller.",
                MessageBoxImage.Information)) return;

        await RunAsync("Calibrazione del centro in corso: non toccare le levette…", () =>
            _cal.CalibrateCenter(p => Application.Current.Dispatcher.BeginInvoke(() => Progress = p)));
        if (!StatusIsError)
        {
            SetTempDone();
            Status = "Centro calibrato (temporaneo). Ripeti l'analisi per verificare il risultato.";
        }
    }

    private async Task ToggleRangeAsync()
    {
        if (!_rangeActive)
        {
            await RunAsync("Avvio della calibrazione della corsa…", _cal.BeginRange);
            if (StatusIsError) return;
            _rangeActive = true;
            _left.ResetSweep();
            _right.ResetSweep();
            StartSampling(Measure.Sweep);
            Status = "Ruota lentamente entrambe le levette lungo il bordo per 3 o 4 giri completi, poi premi \"Termina calibrazione corsa\".";
        }
        else
        {
            StopSampling();
            _rangeActive = false;
            await RunAsync("Applicazione della calibrazione della corsa…", _cal.EndRange);
            if (!StatusIsError)
            {
                SetTempDone();
                LeftProfile = RightProfile = null;
                _hasSweep = false;
                Status = "Corsa calibrata (temporanea). Ripeti la misura della circolarità per verificare il risultato.";
            }
        }
        OnPropertyChanged(nameof(RangeButtonText));
        RaiseAnalysis();
    }

    private void Reboot()
    {
        if (!Confirm("Annulla calibrazione temporanea",
                "Il controller verrà riavviato: si scollega per un istante e torna con la calibrazione salvata in precedenza.",
                MessageBoxImage.Question)) return;
        Status = "Riavvio del controller…";
        StatusIsError = false;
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

    public string SaveHint => _tempDone
        ? "La calibrazione temporanea di questa sessione verrà scritta nella memoria del controller."
        : "Esegui prima una calibrazione temporanea e verificane il risultato con l'analisi.";

    private async Task SaveAsync()
    {
        if (!Confirm("Salvataggio permanente",
                "Stai per scrivere la calibrazione nella memoria permanente del controller.\n\n" +
                "• Usa comandi interni non documentati da Sony: un errore può lasciare il controller con una calibrazione sbagliata o, raramente, inutilizzabile.\n" +
                "• Non scollegare il cavo durante il salvataggio.\n" +
                "• L'operazione può far decadere la garanzia e non si annulla riavviando.\n\n" +
                "Procedere?",
                MessageBoxImage.Warning, defaultNo: true)) return;

        await RunAsync("Salvataggio nella memoria del controller: non scollegare il cavo…", _cal.SaveToFlash);
        if (!StatusIsError)
        {
            Status = "Calibrazione salvata in modo permanente.";
            _tempDone = false;
            RisksAccepted = false;
            OnPropertyChanged(nameof(SaveHint));
        }
    }

    // ------------------------------------------------------------ plumbing

    private async Task RunAsync(string message, Action work)
    {
        _busy = true;
        Progress = 0;
        Status = message;
        StatusIsError = false;
        OnPropertyChanged(nameof(IsBusy));
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await Task.Run(work);
        }
        catch (Exception ex)
        {
            StatusIsError = true;
            Status = (ex is CalibrationException ? ex.Message : "Errore di comunicazione con il controller: " + ex.Message)
                     + " Se il controller si comporta in modo strano, usa \"Annulla\" per riavviarlo.";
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
