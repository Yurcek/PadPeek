using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Input;
using PadPeek.Services;

namespace PadPeek.ViewModels;

public sealed record Option<T>(T Value, string Label);

public sealed class MainViewModel : ObservableObject
{
    private ControllerViewModel? _selected;

    public MainViewModel(AppSettings settings)
    {
        Settings = settings;
        Controllers.CollectionChanged += OnControllersChanged;
        OpenDataFolderCommand = new RelayCommand(_ =>
        {
            System.IO.Directory.CreateDirectory(Storage.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", Storage.Folder) { UseShellExecute = true });
        });
    }

    public AppSettings Settings { get; }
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
    public ICommand? TestPopupCommand { get; set; }
    public ICommand? ReconnectCommand { get; set; }

    public string VersionText => "Versione " + (Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0");

    public IReadOnlyList<Option<PsTrigger>> PsTriggerOptions { get; } = new[]
    {
        new Option<PsTrigger>(PsTrigger.SinglePress, "Pressione singola"),
        new Option<PsTrigger>(PsTrigger.DoublePress, "Doppia pressione"),
        new Option<PsTrigger>(PsTrigger.Hold, "Tieni premuto (0,6 s)"),
    };

    public IReadOnlyList<Option<PopupCorner>> CornerOptions { get; } = new[]
    {
        new Option<PopupCorner>(PopupCorner.BottomRight, "In basso a destra"),
        new Option<PopupCorner>(PopupCorner.BottomCenter, "In basso al centro"),
        new Option<PopupCorner>(PopupCorner.BottomLeft, "In basso a sinistra"),
        new Option<PopupCorner>(PopupCorner.TopRight, "In alto a destra"),
        new Option<PopupCorner>(PopupCorner.TopLeft, "In alto a sinistra"),
    };

    public IReadOnlyList<Option<int>> DurationOptions { get; } = new[]
    {
        new Option<int>(3, "3 secondi"), new Option<int>(5, "5 secondi"),
        new Option<int>(8, "8 secondi"), new Option<int>(12, "12 secondi"),
    };

    public IReadOnlyList<Option<int>> ThresholdOptions { get; } = new[]
    {
        new Option<int>(10, "10%"), new Option<int>(15, "15%"), new Option<int>(20, "20%"),
        new Option<int>(30, "30%"),
    };

    public IReadOnlyList<Option<int>> AutoOffOptions { get; } = new[]
    {
        new Option<int>(0, "Mai"), new Option<int>(5, "Dopo 5 minuti"), new Option<int>(10, "Dopo 10 minuti"),
        new Option<int>(15, "Dopo 15 minuti"), new Option<int>(30, "Dopo 30 minuti"), new Option<int>(60, "Dopo 1 ora"),
    };

    private void OnControllersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Selected is null || !Controllers.Contains(Selected))
            Selected = Controllers.Count > 0 ? Controllers[0] : null;
        OnPropertyChanged(nameof(HasControllers));
    }
}
