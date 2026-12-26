using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using MouseMover.App.Services;
using MouseMover.App.ViewModels;
using MouseMover.Core.Lifecycle;

namespace MouseMover.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly TrayIconService _trayIcon;
    private readonly Func<bool> _isQuitting;

    public MainWindow(MainViewModel viewModel, TrayIconService trayIcon, Func<bool> isQuitting)
    {
        InitializeComponent();
        MaxHeight = Math.Max(480, SystemParameters.WorkArea.Height - 40);
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _trayIcon = trayIcon ?? throw new ArgumentNullException(nameof(trayIcon));
        _isQuitting = isQuitting ?? throw new ArgumentNullException(nameof(isQuitting));

        DataContext = _viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SizeChanged += (_, _) => UpdateSpotlightCutout();

        ApplyLifecycleVisuals();
        UpdateSpotlightCutout();
    }

    public void RestoreFromTrayOrActivation()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.CurrentState)
            or nameof(MainViewModel.StatusBgBrushKey)
            or nameof(MainViewModel.StatusFgBrushKey))
        {
            ApplyLifecycleVisuals();
        }

        if (e.PropertyName is nameof(MainViewModel.IsTutorialActive)
            or nameof(MainViewModel.TutorialTargetId))
        {
            Dispatcher.BeginInvoke(UpdateSpotlightCutout);
        }
    }

    private void ApplyLifecycleVisuals()
    {
        AppLifecycleState state = _viewModel.CurrentState;

        if (TryFindResource(_viewModel.StatusBgBrushKey) is System.Windows.Media.Brush bg)
        {
            StatusPill.Background = bg;
        }

        if (TryFindResource(_viewModel.StatusFgBrushKey) is System.Windows.Media.Brush fg)
        {
            StatusGlyphText.Foreground = fg;
            StatusLabelText.Foreground = fg;
        }

        if (TryFindResource(state is AppLifecycleState.Active or AppLifecycleState.YieldingToUser
                ? "DangerBrush"
                : "AccentBrush") is System.Windows.Media.Brush primaryBg)
        {
            PrimaryStartStopButton.Background = primaryBg;
        }

        TaskbarInfo.Overlay = IconFactory.CreateTaskbarOverlay(state);

        bool showPause = state is AppLifecycleState.Active or AppLifecycleState.YieldingToUser;
        ThumbToggleButton.Description = showPause ? "Pause" : state == AppLifecycleState.Paused ? "Resume" : "Start";
        ThumbToggleButton.ImageSource = IconFactory.CreateThumbButtonIcon(showPause);
    }

    private void UpdateSpotlightCutout()
    {
        double width = RootGrid.ActualWidth > 0 ? RootGrid.ActualWidth : ActualWidth;
        double height = RootGrid.ActualHeight > 0 ? RootGrid.ActualHeight : ActualHeight;
        BackdropFullRect.Rect = new Rect(0, 0, width, height);

        if (!_viewModel.IsTutorialActive)
        {
            SpotlightCutoutRect.Rect = Rect.Empty;
            SpotlightRing.Visibility = Visibility.Collapsed;
            return;
        }

        FrameworkElement? target = _viewModel.TutorialTargetId switch
        {
            "PrimaryStartStopButton" => PrimaryStartStopButton,
            "TimingAndAutoStopPanel" => TimingAndAutoStopPanel,
            "StatusPill" => StatusPill,
            _ => null,
        };

        if (target is null || !target.IsLoaded || target.ActualWidth <= 0 || target.ActualHeight <= 0)
        {
            SpotlightCutoutRect.Rect = Rect.Empty;
            SpotlightRing.Visibility = Visibility.Collapsed;
            TutorialCallout.VerticalAlignment = VerticalAlignment.Center;
            return;
        }

        const double padding = 8;
        System.Windows.Point origin = target.TransformToAncestor(RootGrid).Transform(new System.Windows.Point(0, 0));
        Rect cutout = new(
            Math.Max(0, origin.X - padding),
            Math.Max(0, origin.Y - padding),
            target.ActualWidth + (padding * 2),
            target.ActualHeight + (padding * 2));

        SpotlightCutoutRect.Rect = cutout;
        SpotlightRing.Visibility = Visibility.Visible;
        SpotlightRing.Width = cutout.Width;
        SpotlightRing.Height = cutout.Height;
        SpotlightRing.Margin = new Thickness(cutout.X, cutout.Y, 0, 0);

        // Auto-flip callout card so it never covers the spotlighted target.
        bool targetInLowerHalf = (cutout.Y + (cutout.Height / 2)) > (height / 2);
        TutorialCallout.VerticalAlignment = targetInLowerHalf ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        TutorialCallout.Margin = targetInLowerHalf ? new Thickness(20, 20, 20, 0) : new Thickness(20, 0, 20, 20);
    }

    private void ThumbToggleButton_Click(object? sender, EventArgs e)
    {
        _viewModel.TrayToggleCommand.Execute(null);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_viewModel.IsTutorialActive)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            _viewModel.HandleTutorialEscape();
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Space && Keyboard.FocusedElement is not System.Windows.Controls.Button)
        {
            _viewModel.HandleTutorialAdvanceKey();
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_isQuitting())
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            return;
        }

        // Close (X) tucks Mouse Mover neatly into the System Tray while keeping protection active.
        e.Cancel = true;
        ShowInTaskbar = false;
        Hide();

        if (!_viewModel.HasSeenCloseToTrayTip)
        {
            _viewModel.MarkCloseToTrayTipSeen();
            _trayIcon.ShowOneTimeCloseTip(_viewModel.IsActiveOrYielding);
        }
    }
}
