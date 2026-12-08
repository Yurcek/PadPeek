using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PadPeek.Services;
using PadPeek.ViewModels;

namespace PadPeek.UI;

public partial class MainWindow : Window
{
    private static readonly string[] Titles = { "nav.overview", "nav.stats", "nav.input", "nav.calibration", "nav.settings" };
    private const int SettingsPage = 4;

    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _liveTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };

    public MainWindow(MainViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        InitializeComponent();
        LanguageFollower.Attach(this);
        Loc.I.PropertyChanged += (_, _) => UpdatePages();
        _liveTimer.Tick += (_, _) => _vm.Selected?.RefreshLive();
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.HasControllers) or nameof(MainViewModel.Selected)) UpdatePages();
        };
        IsVisibleChanged += (_, _) => UpdatePages();
        UpdatePages();
    }

    /// <summary>Set by the app when it is really quitting, so closing doesn't just hide.</summary>
    public bool AllowClose { get; set; }

    public void ShowPage(int index)
    {
        Nav.SelectedIndex = index;
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePages();

    private void UpdatePages()
    {
        if (PageOverview is null) return;
        int page = Math.Max(Nav.SelectedIndex, 0);
        bool has = _vm.HasControllers;
        PageTitle.Text = Loc.T(Titles[page]);

        PageOverview.Visibility = page == 0 && has ? Visibility.Visible : Visibility.Collapsed;
        PageStats.Visibility = page == 1 && has ? Visibility.Visible : Visibility.Collapsed;
        PageInput.Visibility = page == 2 && has ? Visibility.Visible : Visibility.Collapsed;
        PageCalib.Visibility = page == 3 && has ? Visibility.Visible : Visibility.Collapsed;
        PageSettings.Visibility = page == SettingsPage ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = page != SettingsPage && !has ? Visibility.Visible : Visibility.Collapsed;

        if (page == 3 && has && IsVisible) _vm.Selected?.Calib.OnShown();
        bool live = (page == 2 || page == 3) && has && IsVisible;
        if (live && !_liveTimer.IsEnabled) _liveTimer.Start();
        if (!live && _liveTimer.IsEnabled) _liveTimer.Stop();
    }

    private void Nickname_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            if (e.Key == Key.Enter && sender is TextBox tb)
                tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            Keyboard.ClearFocus();
            FocusManager.SetFocusedElement(this, this);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            // Keep running in the tray, like closing WPods.
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
