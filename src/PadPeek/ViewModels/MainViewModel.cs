using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Input;
using PadPeek.Services;

namespace PadPeek.ViewModels;

/// <summary>A combo-box entry whose label follows the UI language.</summary>
public sealed class Option<T> : ObservableObject
{
    private readonly Func<string> _label;

    public Option(T value, Func<string> label)
    {
        Value = value;
        _label = label;
        FollowLanguage();
    }

    public T Value { get; }
    public string Label => _label();
}

public sealed class MainViewModel : ObservableObject
{
    private ControllerViewModel? _selected;

    public MainViewModel(AppSettings settings)
    {
        Settings = settings;
        Updates = new UpdateViewModel(settings);
        Controllers.CollectionChanged += OnControllersChanged;
        OpenDataFolderCommand = new RelayCommand(_ =>
        {
            System.IO.Directory.CreateDirectory(Storage.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", Storage.Folder) { UseShellExecute = true });
        });
        ContributeCommand = new RelayCommand(_ =>
            Process.Start(new ProcessStartInfo(Loc.ContributeUrl) { UseShellExecute = true }));
        DonateCommand = new RelayCommand(_ =>
            Process.Start(new ProcessStartInfo(Loc.DonateUrl) { UseShellExecute = true }));
        ModelCreditCommand = new RelayCommand(url =>
            Process.Start(new ProcessStartInfo(url as string ?? Loc.Ds4ModelUrl) { UseShellExecute = true }));
        LanguageOptions = new[] { new Option<string>("", () => Loc.T("settings.languageAuto")) }
            .Concat(Loc.Languages.Select(l => new Option<string>(l.Code, () => l.NativeName)))
            .ToList();
        FollowLanguage();
    }

    public AppSettings Settings { get; }
    public UpdateViewModel Updates { get; }
    public ObservableCollection<ControllerViewModel> Controllers { get; } = new();

    public ControllerViewModel? Selected { get => _selected; set => SetField(ref _selected, value); }
    public bool HasControllers => Controllers.Count > 0;

    public bool StartWithWindows
    {
        get => StartupService.IsEnabled;
        set
        {
            StartupService.SetEnabled(value);
            OnPropertyChanged();
        }
    }

    public ICommand OpenDataFolderCommand { get; }
    public ICommand ContributeCommand { get; }
    public ICommand DonateCommand { get; }
    public ICommand ModelCreditCommand { get; }
    public ICommand? TestPopupCommand { get; set; }
    public ICommand? ReconnectCommand { get; set; }
    public ICommand? UnhideAllCommand { get; set; }

    private bool _hasHiddenPads;

    /// <summary>Some pad is hidden from games through HidHide (shown in settings as a way back).</summary>
    public bool HasHiddenPads { get => _hasHiddenPads; set => SetField(ref _hasHiddenPads, value); }

    public string VersionText => Loc.T("app.version", Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0");

    public IReadOnlyList<Option<string>> LanguageOptions { get; }

    public IReadOnlyList<Option<PsTrigger>> PsTriggerOptions { get; } = new[]
    {
        new Option<PsTrigger>(PsTrigger.SinglePress, () => Loc.T("opt.ps.single")),
        new Option<PsTrigger>(PsTrigger.DoublePress, () => Loc.T("opt.ps.double")),
        new Option<PsTrigger>(PsTrigger.Hold, () => Loc.T("opt.ps.hold")),
    };

    public IReadOnlyList<Option<PopupCorner>> CornerOptions { get; } = new[]
    {
        new Option<PopupCorner>(PopupCorner.BottomRight, () => Loc.T("opt.corner.bottomRight")),
        new Option<PopupCorner>(PopupCorner.BottomCenter, () => Loc.T("opt.corner.bottomCenter")),
        new Option<PopupCorner>(PopupCorner.BottomLeft, () => Loc.T("opt.corner.bottomLeft")),
        new Option<PopupCorner>(PopupCorner.TopRight, () => Loc.T("opt.corner.topRight")),
        new Option<PopupCorner>(PopupCorner.TopLeft, () => Loc.T("opt.corner.topLeft")),
    };

    public IReadOnlyList<Option<int>> DurationOptions { get; } = new[]
    {
        new Option<int>(3, () => Loc.Plural("opt.seconds", 3)), new Option<int>(5, () => Loc.Plural("opt.seconds", 5)),
        new Option<int>(8, () => Loc.Plural("opt.seconds", 8)), new Option<int>(12, () => Loc.Plural("opt.seconds", 12)),
    };

    public IReadOnlyList<Option<int>> ThresholdOptions { get; } = new[]
    {
        new Option<int>(10, () => Loc.T("opt.percent", 10)), new Option<int>(15, () => Loc.T("opt.percent", 15)), new Option<int>(20, () => Loc.T("opt.percent", 20)),
        new Option<int>(30, () => Loc.T("opt.percent", 30)),
    };

    public IReadOnlyList<Option<int>> AutoOffOptions { get; } = new[]
    {
        new Option<int>(0, () => Loc.T("opt.never")), new Option<int>(5, () => Loc.Plural("opt.afterMinutes", 5)), new Option<int>(10, () => Loc.Plural("opt.afterMinutes", 10)),
        new Option<int>(15, () => Loc.Plural("opt.afterMinutes", 15)), new Option<int>(30, () => Loc.Plural("opt.afterMinutes", 30)), new Option<int>(60, () => Loc.Plural("opt.afterHours", 1)),
    };

    private void OnControllersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Selected is null || !Controllers.Contains(Selected))
            Selected = Controllers.Count > 0 ? Controllers[0] : null;
        OnPropertyChanged(nameof(HasControllers));
    }
}
