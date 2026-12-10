using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using PulseJiggler.Core;
using PulseJiggler.Windows;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage.Pickers;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace PulseJiggler.App;

public sealed partial class MainWindow : Window
{
    private const double HexPerimeter = 320.0;

    private readonly AppRuntime runtime;
    private readonly EventWaitHandle restore;
    private readonly WindowsTray tray;
    private readonly bool smokeMode;
    private readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer previewTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch previewClock = Stopwatch.StartNew();
    private readonly UISettings systemUi = new();
    private readonly CancellationTokenSource lifetimeCts = new();
    private readonly nint hwnd;

    private readonly Grid shellGrid = new();
    private readonly Border railBorder = new();
    private readonly Border topBarBorder = new();
    private readonly Border workspaceSurface = new();
    private readonly Grid contentShell = new();
    private readonly Grid host = new();

    private readonly Dictionary<string, UIElement> pages = [];
    private readonly Dictionary<string, NavEntry> navEntries = [];
    private readonly List<Border> cards = [];
    private readonly List<Border> insetSurfaces = [];
    private readonly List<Border> scheduleCards = [];
    private readonly List<StackPanel> flexibleRows = [];
    private readonly List<StackPanel> scheduleRows = [];
    private readonly List<(TextBlock Block, TextTone Tone)> themedTexts = [];
    private readonly Dictionary<NumberBox, Slider> timeSliders = [];
    private readonly Dictionary<int, Button> durationButtons = [];
    private readonly Dictionary<MotionPattern, Button> patternChips = [];
    private readonly Dictionary<string, Button> themeChips = [];
    private readonly Dictionary<string, Button> profileChips = [];

    private Grid? metricGrid;
    private Grid? homeStageGrid;
    private Grid? motionStageGrid;
    private Grid? motionParamsGrid;
    private Grid? settingsStageGrid;
    private Grid? diagStatsGrid;
    private Grid? scheduleGrid;
    private Grid? modeTilesGrid;
    private Grid? durationStrip;
    private Grid? patternChipGrid;
    private Grid? themeChipGrid;
    private StackPanel? profileChipWrap;
    private FrameworkElement[] motionInputs = [];

    private Border awakeTile = new();
    private Border displayTile = new();
    private Border moveTile = new();
    private Border miniCard = new();

    private readonly TextBlock headerBrand = Text("PULSEJIGGLER", 11, true, TextTone.Accent);
    private readonly TextBlock headerSlash = Text("/", 13, false, TextTone.Dim);
    private readonly TextBlock headerPageTitle = Text("Home Deck", 15, true, TextTone.Main);
    private readonly Border headerStatusPill = new() { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 4), BorderThickness = new Thickness(1) };
    private readonly Ellipse headerStatusDot = new() { Width = 7, Height = 7 };
    private readonly TextBlock headerStatusText = Text("READY", 10.5, true, TextTone.Main);
    private readonly Border headerTimerPill = new() { CornerRadius = new CornerRadius(10), Padding = new Thickness(11, 5, 11, 5), BorderThickness = new Thickness(1) };
    private readonly TextBlock headerTimerText = Text("30:00", 12.5, true, TextTone.Main);
    private readonly Button topStartBtn = new() { Content = "Start", Height = 32, MinWidth = 76, Padding = new Thickness(12, 0, 12, 0) };
    private readonly Button topThemeBtn = new() { Content = "Obsidian", Height = 32, Padding = new Thickness(10, 0, 10, 0) };

    private readonly TextBlock metricPowerVal = Text("Off", 18, true, TextTone.Main);
    private readonly TextBlock metricPowerSub = Text("Sleep allowed", 11, false, TextTone.Muted);
    private readonly Border metricPowerBar = new() { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock metricRhythmVal = Text("Power only", 18, true, TextTone.Main);
    private readonly TextBlock metricRhythmSub = Text("Pointer idle", 11, false, TextTone.Muted);
    private readonly Border metricRhythmBar = new() { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock metricPulsesVal = Text("0", 18, true, TextTone.Main);
    private readonly TextBlock metricPulsesSub = Text("15s cadence", 11, false, TextTone.Muted);
    private readonly Border metricPulsesBar = new() { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock metricGuardVal = Text("All clear", 18, true, TextTone.Main);
    private readonly TextBlock metricGuardSub = Text("Ready to run", 11, false, TextTone.Muted);
    private readonly Border metricGuardBar = new() { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };

    private readonly Polygon hexTrackPoly = new()
    {
        Points = HexPoints(),
        StrokeThickness = 7,
        StrokeLineJoin = PenLineJoin.Round
    };
    private readonly Polygon hexProgressPoly = new()
    {
        Points = HexPoints(),
        StrokeThickness = 7,
        StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round
    };
    private readonly TextBlock hexCenterMain = Text("READY", 17, true, TextTone.Main);
    private readonly TextBlock hexCenterSub = Text("30:00", 10.5, true, TextTone.Muted);

    private readonly TextBlock status = Text("Ready when you are", 22, true, TextTone.Main);
    private readonly TextBlock detail = Text("Power requests and pointer control stay local.", 13, false, TextTone.Muted);
    private readonly TextBlock miniStatus = Text("Stopped", 16, true, TextTone.Main);
    private readonly TextBlock miniDetail = Text("Ready when you are", 11.5, false, TextTone.Muted);
    private readonly Ellipse miniDot = new() { Width = 8, Height = 8 };
    private readonly TextBlock saveNote = Text("Changes save automatically and apply live.", 11.5, false, TextTone.Muted);
    private readonly TextBlock updateStatusLabel = Text("", 12, false, TextTone.Muted);
    private readonly TextBlock homeScopeCaption = Text("Bezier spline · 40 px every 15s", 11.5, false, TextTone.Muted);
    private readonly TextBlock diagObserverVal = Text("Ready", 16, true, TextTone.Main);
    private readonly TextBlock diagHotkeyVal = Text("Ctrl+Alt+F9", 16, true, TextTone.Main);

    private readonly Button start = new() { Content = "Start session", MinWidth = 152, Height = 40, FontWeight = FontWeights.SemiBold };
    private readonly Button miniStart = new() { Content = "Start", MinWidth = 84, Height = 32, FontWeight = FontWeights.SemiBold };
    private readonly Button pause5Button;
    private readonly Button resumeButton;
    private readonly Button checkUpdatesButton;
    private readonly InfoBar feedback = new()
    {
        IsOpen = false,
        IsClosable = true,
        Margin = new Thickness(24, 12, 24, 0)
    };

    private readonly ToggleSwitch move = new() { OnContent = "On", OffContent = "Off" };
    private readonly ToggleSwitch awake = new() { OnContent = "On", OffContent = "Off" };
    private readonly ToggleSwitch display = new() { OnContent = "On", OffContent = "Off" };
    private readonly ToggleSwitch fullscreen = new() { Header = "Pause during fullscreen applications" };
    private readonly ToggleSwitch battery = new() { Header = "Pause on low battery" };
    private readonly ToggleSwitch closeToTray = new() { Header = "Close button hides to tray" };
    private readonly ToggleSwitch launchAtLogin = new() { Header = "Launch at Windows sign-in (starts stopped)" };
    private readonly ToggleSwitch checkUpdatesAtStartup = new() { Header = "Check for updates at startup (stays offline when off)" };

    private readonly ComboBox boundary = new() { Header = "Movement boundary", MinWidth = 180 };
    private readonly ComboBox keyPulse = new() { Header = "Optional keyboard pulse", MinWidth = 180 };
    private readonly ComboBox animation = new() { Header = "Interface animation", MinWidth = 180 };
    private readonly ComboBox hotkey = new() { Header = "Global Start / Stop", MinWidth = 180 };

    private readonly NumberBox interval = Number("Wait after each movement (seconds)", 0, 3600);
    private readonly NumberBox distance = Number("Excursion (pixels)", 1, 500);
    private readonly NumberBox motionSeconds = Number("Movement duration (seconds)", 0.15, 20);
    private readonly NumberBox idle = Number("Resume after interaction (seconds)", 0, 300);
    private readonly NumberBox jitter = Number("Interval variation (±%)", 0, 50);
    private readonly NumberBox minimumBattery = Number("Battery threshold (%)", 5, 95);

    private readonly ListView log = new() { SelectionMode = ListViewSelectionMode.None, MaxHeight = 320 };
    private readonly Canvas homePreview = new() { Height = 148, MinWidth = 220 };
    private readonly Polyline homePreviewPath = new() { StrokeThickness = 2.2 };
    private readonly Ellipse homePreviewDot = new() { Width = 8, Height = 8 };
    private readonly Canvas preview = new() { Height = 220, MinWidth = 240 };
    private readonly Polyline previewPath = new() { StrokeThickness = 2.5 };
    private readonly Ellipse previewDot = new() { Width = 10, Height = 10 };
    private readonly Grid mini = new() { Padding = new Thickness(12) };

    private readonly List<string> builtInProfiles = ["Keep awake", "Gentle motion", "Continuous motion"];
    private readonly (int Minutes, string Label)[] durationOptions =
    [
        (15, "15m"),
        (30, "30m"),
        (60, "1h"),
        (120, "2h"),
        (240, "4h"),
        (480, "8h"),
        (0, "∞")
    ];

    private ThemePalette palette = ThemePalette.Obsidian;
    private string selectedProfileName = "Keep awake";
    private bool initializing = true;
    private bool exiting;
    private bool inTray;
    private bool compact;
    private bool checkingUpdates;
    private string activePage = "Home";
    private string lastLog = "";

    private enum TextTone
    {
        Main,
        Muted,
        Dim,
        Accent,
        Accent2
    }

    private sealed record NavEntry(string Tag, string PageTitle, Button Button, Border Pill, SymbolIcon Icon, TextBlock Label);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);

    private static PointCollection HexPoints() =>
    [
        new Point(59, 6),
        new Point(105, 32),
        new Point(105, 86),
        new Point(59, 112),
        new Point(13, 86),
        new Point(13, 32)
    ];

    public MainWindow(EventWaitHandle restore, string? dataDirectoryOverride = null, bool smokeMode = false)
    {
        this.restore = restore;
        this.smokeMode = smokeMode;
        runtime = new AppRuntime(dataDirectoryOverride);

        InitializeComponent();
        Title = "PulseJiggler";
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        SizeWindowForDisplay(false);
        AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "mouse_jiggler.ico"));

        pause5Button = SmallButton("Pause 5m", () => runtime.PauseFor(5));
        resumeButton = SmallButton("Resume", runtime.Resume);
        checkUpdatesButton = SmallButton("Check for updates", () => _ = CheckForUpdatesAsync(true));
        updateStatusLabel.Text = "Installed version v" + UpdateChecker.GetCurrentVersion(typeof(MainWindow).Assembly);

        PopulateOptions();
        BuildShell();

        pages["Home"] = BuildHome();
        pages["Motion"] = BuildMotion();
        pages["Schedule"] = BuildSchedule();
        pages["Settings"] = BuildSettings();
        pages["Diagnostics"] = BuildDiagnostics();

        BuildCompactHud();
        AppRoot.Children.Add(shellGrid);
        AppRoot.Children.Add(mini);

        start.Click += (_, _) => Toggle();
        topStartBtn.Click += (_, _) => Toggle();
        miniStart.Click += (_, _) => Toggle();

        LoadControls();

        tray = new WindowsTray(
            hwnd,
            System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "mouse_jiggler.ico"),
            RestoreWindow,
            Toggle,
            ExitApp,
            () =>
            {
                RestoreWindow();
                SetCompact(!compact);
            });

        if (!smokeMode && !tray.SetHotkey(runtime.Settings.Hotkey))
        {
            runtime.Log("Global shortcut is already registered by another application");
            Notice("Shortcut unavailable", "Choose another global shortcut in Settings. The studio controls remain available.");
        }

        if (!tray.IsReady)
        {
            runtime.Log("System tray unavailable; the window will remain accessible");
        }

        AppWindow.Closing += (_, e) =>
        {
            if (!exiting && !smokeMode && runtime.Settings.CloseToTray && tray.IsReady)
            {
                e.Cancel = true;
                HideToTray();
            }
        };

        Closed += (_, _) =>
        {
            lifetimeCts.Cancel();
            lifetimeCts.Dispose();
            refresh.Stop();
            previewTimer.Stop();
            tray.Dispose();
            runtime.Dispose();
        };

        refresh.Tick += (_, _) => Refresh();
        previewTimer.Tick += (_, _) => DrawPreviews();
        preview.SizeChanged += (_, _) => DrawPreviews();
        homePreview.SizeChanged += (_, _) => DrawPreviews();
        AppRoot.ActualThemeChanged += (_, _) => ApplyAppearance();
        AppRoot.SizeChanged += (_, _) => Reflow();

        initializing = false;
        ApplyAppearance();
        ShowPage("Home");
        refresh.Start();
        Refresh();

        if (!smokeMode && runtime.Settings.CheckForUpdatesOnStartup)
        {
            _ = CheckForUpdatesAsync(false);
        }

        if (smokeMode)
        {
            var smokeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            smokeTimer.Tick += async (_, _) =>
            {
                smokeTimer.Stop();
                try
                {
                    await CaptureSmoke();
                    runtime.Log("UI smoke test completed without starting a session");
                }
                catch (Exception ex)
                {
                    runtime.Log($"UI smoke failure: {ex}");
                }

                Directory.CreateDirectory(runtime.DataDirectory);
                runtime.Export(System.IO.Path.Combine(runtime.DataDirectory, "ui-smoke.log"));
                ExitApp();
            };
            smokeTimer.Start();
        }
    }

    private void PopulateOptions()
    {
        foreach (var b in Enum.GetValues<BoundaryMode>())
        {
            boundary.Items.Add(new ComboBoxItem
            {
                Content = b == BoundaryMode.CurrentMonitor ? "Current monitor" : "Entire desktop",
                Tag = b.ToString()
            });
        }

        foreach (var k in Enum.GetValues<KeyPulse>())
        {
            keyPulse.Items.Add(new ComboBoxItem
            {
                Content = k == KeyPulse.None ? "Off (recommended)" : k.ToString(),
                Tag = k.ToString()
            });
        }

        foreach (var a in new[] { "System", "Full", "Reduced", "Off" })
        {
            animation.Items.Add(a);
        }

        foreach (var h in new[] { "Ctrl+Alt+F9", "Ctrl+Alt+F8", "Ctrl+Alt+F10", "None" })
        {
            hotkey.Items.Add(h);
        }
    }

    private void BuildShell()
    {
        shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
        shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        railBorder.BorderThickness = new Thickness(0, 0, 1, 0);
        railBorder.Padding = new Thickness(7, 14, 7, 14);
        Grid.SetColumn(railBorder, 0);

        var railStack = new Grid();
        railStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        railStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        railStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var emblemWrap = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 0, 14),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Image
            {
                Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/logo.png")),
                Width = 38,
                Height = 38
            }
        };
        Grid.SetRow(emblemWrap, 0);
        railStack.Children.Add(emblemWrap);

        var navStack = new StackPanel { Spacing = 6 };
        foreach (var (tag, label, pageTitle, symbol) in new[]
                 {
                     ("Home", "Home", "Home Deck", Symbol.Home),
                     ("Motion", "Motion", "Motion Studio", Symbol.Edit),
                     ("Schedule", "Schedule", "Schedule", Symbol.Calendar),
                     ("Settings", "Settings", "Settings", Symbol.Setting),
                     ("Diagnostics", "Logs", "Diagnostics", Symbol.Document)
                 })
        {
            navStack.Children.Add(CreateNavButton(tag, label, pageTitle, symbol));
        }

        Grid.SetRow(navStack, 1);
        railStack.Children.Add(navStack);

        var compactRailBtn = CreateRailUtilityButton("HUD", "Switch to compact always-on-top HUD", Symbol.Pin, () => SetCompact(true));
        var trayRailBtn = CreateRailUtilityButton("Tray", "Minimize to Windows notification tray", Symbol.Download, HideToTray);
        var railBottom = new StackPanel { Spacing = 6, Children = { compactRailBtn, trayRailBtn } };
        Grid.SetRow(railBottom, 2);
        railStack.Children.Add(railBottom);

        railBorder.Child = railStack;
        shellGrid.Children.Add(railBorder);

        workspaceSurface.SetValue(Grid.ColumnProperty, 1);
        var mainCol = new Grid();
        mainCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        mainCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        mainCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        topBarBorder.BorderThickness = new Thickness(0, 0, 0, 1);
        topBarBorder.Padding = new Thickness(24, 10, 24, 10);
        Grid.SetRow(topBarBorder, 0);

        var barGrid = new Grid();
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center
        };
        leftBar.Children.Add(headerBrand);
        leftBar.Children.Add(headerSlash);
        leftBar.Children.Add(headerPageTitle);

        headerStatusPill.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { headerStatusDot, headerStatusText }
        };
        leftBar.Children.Add(headerStatusPill);
        Grid.SetColumn(leftBar, 0);
        barGrid.Children.Add(leftBar);

        topThemeBtn.Click += (_, _) => Safe(() =>
        {
            string nextTheme = ThemePalette.CycleNext(runtime.Settings.Theme, IsSystemDark());
            ChangeSettings(runtime.Settings with
            {
                Theme = nextTheme
            });
            UpdateThemeChipSelection();
            ApplyAppearance();
        });
        ToolTipService.SetToolTip(topThemeBtn, "Cycle visual color theme");

        var topCompactBtn = SmallButton("Compact HUD", () => SetCompact(true));
        var topTrayBtn = SmallButton("Hide to tray", HideToTray);
        headerTimerPill.Child = headerTimerText;

        var rightBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { headerTimerPill, topStartBtn, topThemeBtn, topCompactBtn, topTrayBtn }
        };
        Grid.SetColumn(rightBar, 1);
        barGrid.Children.Add(rightBar);
        topBarBorder.Child = barGrid;

        Grid.SetRow(feedback, 1);
        Grid.SetRow(contentShell, 2);
        contentShell.Children.Add(host);

        mainCol.Children.Add(topBarBorder);
        mainCol.Children.Add(feedback);
        mainCol.Children.Add(contentShell);
        workspaceSurface.Child = mainCol;
        shellGrid.Children.Add(workspaceSurface);
    }

    private Button CreateNavButton(string tag, string label, string pageTitle, Symbol symbol)
    {
        var pill = new Border
        {
            Width = 3.5,
            Height = 24,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        var icon = new SymbolIcon(symbol);
        var text = Text(label, 10.5, true, TextTone.Dim);
        text.HorizontalAlignment = HorizontalAlignment.Center;

        var stack = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { icon, text }
        };

        var layout = new Grid { Width = 64 };
        layout.Children.Add(pill);
        layout.Children.Add(stack);

        var button = new Button
        {
            Content = layout,
            Width = 68,
            Height = 54,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => ShowPage(tag);

        navEntries[tag] = new NavEntry(tag, pageTitle, button, pill, icon, text);
        return button;
    }

    private Button CreateRailUtilityButton(string label, string tooltip, Symbol symbol, Action action)
    {
        var icon = new SymbolIcon(symbol);
        var text = Text(label, 10, true, TextTone.Muted);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        var button = new Button
        {
            Content = new StackPanel { Spacing = 3, Children = { icon, text } },
            Width = 68,
            Height = 46,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        ToolTipService.SetToolTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += (_, _) => Safe(action);
        return button;
    }

    private void BuildCompactHud()
    {
        var dotTitle = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { miniDot, miniStatus }
        };
        var textCol = new StackPanel { Spacing = 3, Children = { dotTitle, miniDetail } };

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { miniStart, SmallButton("Studio", () => SetCompact(false)), SmallButton("Tray", HideToTray) }
        };

        var layout = new Grid { ColumnSpacing = 14 };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(textCol, 0);
        Grid.SetColumn(btnRow, 1);
        layout.Children.Add(textCol);
        layout.Children.Add(btnRow);

        miniCard = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Child = layout
        };
        mini.Children.Add(miniCard);
        mini.Visibility = Visibility.Collapsed;
    }

    private static TextBlock Text(string text, double size = 13, bool bold = false, TextTone tone = TextTone.Main) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        Tag = tone
    };

    private TextBlock TrackedText(string text, double size = 13, bool bold = false, TextTone tone = TextTone.Main)
    {
        var block = Text(text, size, bold, tone);
        themedTexts.Add((block, tone));
        return block;
    }

    private static NumberBox Number(string label, double min, double max) => new()
    {
        Header = label,
        Minimum = min,
        Maximum = max,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        MinWidth = 180,
        SmallChange = min == 0.15 ? 0.1 : 1
    };

    private StackPanel WithSlider(NumberBox number, double? sliderMaximum = null)
    {
        var slider = new Slider
        {
            Minimum = number.Minimum,
            Maximum = sliderMaximum ?? number.Maximum,
            StepFrequency = number.Minimum == 0.15 ? 0.05 : 1,
            MinWidth = 180
        };
        AutomationProperties.SetName(slider, number.Header?.ToString() ?? "Value");

        if (sliderMaximum == null)
        {
            slider.SetBinding(Slider.ValueProperty, new Binding
            {
                Source = number,
                Path = new PropertyPath("Value"),
                Mode = BindingMode.TwoWay
            });
            return Column(8, number, slider);
        }

        timeSliders[number] = slider;
        bool syncing = false;
        number.ValueChanged += (_, _) =>
        {
            if (syncing || !double.IsFinite(number.Value))
            {
                return;
            }

            syncing = true;
            try
            {
                slider.Value = Math.Clamp(number.Value, slider.Minimum, slider.Maximum);
            }
            finally
            {
                syncing = false;
            }
        };
        slider.ValueChanged += (_, e) =>
        {
            if (syncing)
            {
                return;
            }

            syncing = true;
            try
            {
                number.Value = e.NewValue;
            }
            finally
            {
                syncing = false;
            }
        };

        return Column(6, number, slider, TrackedText($"Slider: 0–{sliderMaximum:0}s · type longer values above", 11, false, TextTone.Dim));
    }

    private Button SmallButton(string label, Action action)
    {
        var button = new Button
        {
            Content = label,
            Height = 32,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(8)
        };
        button.Click += (_, _) => Safe(action);
        AutomationProperties.SetName(button, label);
        return button;
    }

    private StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var item in items)
        {
            row.Children.Add(item);
        }

        flexibleRows.Add(row);
        return row;
    }

    private static StackPanel Column(double spacing, params UIElement[] items)
    {
        var col = new StackPanel { Spacing = spacing };
        foreach (var item in items)
        {
            col.Children.Add(item);
        }

        return col;
    }

    private static StackPanel Column(params UIElement[] items) => Column(12, items);

    private Border Card(UIElement child, double padding = 18)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(padding),
            BorderThickness = new Thickness(1),
            Child = child
        };
        cards.Add(card);
        return card;
    }

    private Border InsetBox(UIElement child, double padding = 12)
    {
        var box = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(padding),
            BorderThickness = new Thickness(1),
            Child = child
        };
        insetSurfaces.Add(box);
        return box;
    }

    private static ScrollViewer PageScroll(UIElement content) => new()
    {
        Content = content,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private static string PatternName(MotionPattern p) => p switch
    {
        MotionPattern.Bezier => "Bezier spline",
        MotionPattern.FigureEight => "Figure eight",
        MotionPattern.RandomWalk => "Harmonic walk",
        MotionPattern.Micro => "One-pixel nudge",
        _ => p.ToString()
    };

    private static T SelectedEnum<T>(ComboBox box, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>((box.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var value) ? value : fallback;

    private static void SelectEnum<T>(ComboBox box, T value) where T : struct, Enum =>
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().First(i => i.Tag?.ToString() == value.ToString());

    private Border BuildMetricTile(string title, TextBlock value, TextBlock sub, Border bar, TextTone tagTone)
    {
        themedTexts.Add((value, TextTone.Main));
        themedTexts.Add((sub, TextTone.Muted));

        var barTrack = InsetBox(bar, 0);
        barTrack.Height = 4;
        barTrack.CornerRadius = new CornerRadius(2);
        barTrack.BorderThickness = new Thickness(0);

        return Card(Column(
            6,
            TrackedText(title, 10, true, tagTone),
            value,
            sub,
            barTrack), 14);
    }

    private UIElement BuildHome()
    {
        metricGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        var metricTiles = new[]
        {
            BuildMetricTile("SYSTEM POWER", metricPowerVal, metricPowerSub, metricPowerBar, TextTone.Accent),
            BuildMetricTile("POINTER RHYTHM", metricRhythmVal, metricRhythmSub, metricRhythmBar, TextTone.Accent2),
            BuildMetricTile("MOVEMENTS", metricPulsesVal, metricPulsesSub, metricPulsesBar, TextTone.Accent),
            BuildMetricTile("SAFEGUARDS", metricGuardVal, metricGuardSub, metricGuardBar, TextTone.Accent2)
        };
        for (int i = 0; i < metricTiles.Length; i++)
        {
            metricGrid.Children.Add(metricTiles[i]);
        }

        // Hexagonal telemetry gauge
        var hexCanvas = new Canvas { Width = 118, Height = 118 };
        hexCanvas.Children.Add(hexTrackPoly);
        hexCanvas.Children.Add(hexProgressPoly);
        themedTexts.Add((hexCenterMain, TextTone.Main));
        themedTexts.Add((hexCenterSub, TextTone.Muted));
        var hexOverlay = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
            Children = { hexCenterMain, hexCenterSub }
        };
        hexCenterMain.HorizontalAlignment = HorizontalAlignment.Center;
        hexCenterSub.HorizontalAlignment = HorizontalAlignment.Center;
        var hexBox = new Grid { Width = 118, Height = 118 };
        hexBox.Children.Add(hexCanvas);
        hexBox.Children.Add(hexOverlay);

        themedTexts.Add((status, TextTone.Main));
        themedTexts.Add((detail, TextTone.Muted));

        var heroInfo = Column(
            8,
            TrackedText("SESSION CONTROL DECK", 10.5, true, TextTone.Accent),
            status,
            detail,
            Row(start, pause5Button, resumeButton));
        heroInfo.VerticalAlignment = VerticalAlignment.Center;

        var heroGrid = new Grid { ColumnSpacing = 18 };
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(hexBox, 0);
        Grid.SetColumn(heroInfo, 1);
        heroGrid.Children.Add(hexBox);
        heroGrid.Children.Add(heroInfo);

        // One-click duration pills
        durationStrip = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        for (int i = 0; i < durationOptions.Length; i++)
        {
            durationStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var (minutes, label) = durationOptions[i];
            var btn = new Button
            {
                Content = label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = 32,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            AutomationProperties.SetName(btn, $"Session duration {label}");
            int captured = minutes;
            btn.Click += (_, _) =>
            {
                if (!initializing)
                {
                    ApplyDurationChoice(captured);
                }
            };
            Grid.SetColumn(btn, i);
            durationStrip.Children.Add(btn);
            durationButtons[minutes] = btn;
        }

        // 3 tactile behavior tiles
        modeTilesGrid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        for (int i = 0; i < 3; i++)
        {
            modeTilesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        awakeTile = BuildModeTile("Keep awake", "System PowerRequest", awake);
        displayTile = BuildModeTile("Display on", "Prevent screen dim", display);
        moveTile = BuildModeTile("Move pointer", "Closed-loop cursor", move);
        Grid.SetColumn(awakeTile, 0);
        Grid.SetColumn(displayTile, 1);
        Grid.SetColumn(moveTile, 2);
        modeTilesGrid.Children.Add(awakeTile);
        modeTilesGrid.Children.Add(displayTile);
        modeTilesGrid.Children.Add(moveTile);

        var leftControlCard = Card(Column(
            16,
            heroGrid,
            Column(6, TrackedText("SESSION DURATION", 10, true, TextTone.Muted), durationStrip),
            modeTilesGrid), 18);

        // Right column: mini trajectory scope + quick profiles
        AddCrosshairLines(homePreview);
        homePreview.Children.Add(homePreviewPath);
        homePreview.Children.Add(homePreviewDot);
        var scopeInset = InsetBox(homePreview, 6);
        var tuneBtn = SmallButton("Tune Motion", () => ShowPage("Motion"));
        var scopeHeader = new Grid();
        scopeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scopeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        scopeHeader.Children.Add(TrackedText("LIVE TRAJECTORY SCOPE", 10.5, true, TextTone.Accent));
        Grid.SetColumn(tuneBtn, 1);
        scopeHeader.Children.Add(tuneBtn);
        themedTexts.Add((homeScopeCaption, TextTone.Muted));

        var scopeCard = Card(Column(10, scopeHeader, scopeInset, homeScopeCaption), 16);

        var profHeader = new Grid();
        profHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        profHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        profHeader.Children.Add(TrackedText("QUICK PROFILES", 10.5, true, TextTone.Accent));
        var profBtns = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                SmallButton("Save...", () => _ = SaveProfile()),
                SmallButton("Delete", DeleteProfile)
            }
        };
        Grid.SetColumn(profBtns, 1);
        profHeader.Children.Add(profBtns);

        profileChipWrap = new StackPanel { Spacing = 8 };
        themedTexts.Add((saveNote, TextTone.Muted));
        var profilesCard = Card(Column(10, profHeader, profileChipWrap, saveNote), 16);

        var rightCol = Column(12, scopeCard, profilesCard);

        homeStageGrid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        homeStageGrid.Children.Add(leftControlCard);
        homeStageGrid.Children.Add(rightCol);

        var root = Column(14, metricGrid, homeStageGrid);
        root.Margin = new Thickness(24, 16, 24, 24);
        return PageScroll(root);
    }

    private Border BuildModeTile(string title, string sub, ToggleSwitch toggle) => InsetBox(Column(
        4,
        TrackedText(title, 12.5, true, TextTone.Main),
        TrackedText(sub, 11, false, TextTone.Dim),
        toggle), 12);

    private UIElement BuildMotion()
    {
        AddCrosshairLines(preview);
        preview.Children.Add(previewPath);
        preview.Children.Add(previewDot);
        var scopeInset = InsetBox(preview, 8);

        var scopeCard = Card(Column(
            10,
            TrackedText("LIVE TRAJECTORY SCOPE", 10.5, true, TextTone.Accent),
            scopeInset,
            TrackedText("Preview only · edits apply live without moving your pointer", 11.5, false, TextTone.Muted)), 16);

        patternChipGrid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        var allPatterns = Enum.GetValues<MotionPattern>();
        for (int c = 0; c < 3; c++)
        {
            patternChipGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int r = 0; r < (allPatterns.Length + 2) / 3; r++)
        {
            patternChipGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (int i = 0; i < allPatterns.Length; i++)
        {
            var pat = allPatterns[i];
            var chip = new Button
            {
                Content = PatternName(pat),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            AutomationProperties.SetName(chip, PatternName(pat));
            chip.Click += (_, _) =>
            {
                if (!initializing)
                {
                    ApplyPatternChoice(pat);
                }
            };
            Grid.SetColumn(chip, i % 3);
            Grid.SetRow(chip, i / 3);
            patternChipGrid.Children.Add(chip);
            patternChips[pat] = chip;
        }

        var patternsCard = Card(Column(
            10,
            TrackedText("PATTERN GALLERY", 10.5, true, TextTone.Accent),
            patternChipGrid,
            SmallButton("Test 1-minute motion check…", () => _ = TestMotion())), 16);

        var leftCol = Column(12, scopeCard, patternsCard);

        motionParamsGrid = new Grid { ColumnSpacing = 18, RowSpacing = 14 };
        motionInputs =
        [
            WithSlider(distance),
            WithSlider(motionSeconds),
            WithSlider(interval, 60),
            WithSlider(jitter),
            WithSlider(idle, 30),
            boundary,
            keyPulse
        ];

        foreach (var input in motionInputs)
        {
            motionParamsGrid.Children.Add(input);
        }

        foreach (var n in new[] { distance, motionSeconds, interval, jitter, idle })
        {
            n.ValueChanged += (_, _) =>
            {
                if (!initializing && double.IsFinite(n.Value))
                {
                    SaveSession();
                }
            };
        }

        boundary.SelectionChanged += (_, _) =>
        {
            if (!initializing)
            {
                SaveSession();
            }
        };
        keyPulse.SelectionChanged += (_, _) =>
        {
            if (!initializing)
            {
                SaveSession();
            }
        };

        var geometryCard = Card(Column(
            12,
            TrackedText("GEOMETRY & CADENCE", 10.5, true, TextTone.Accent),
            motionParamsGrid), 18);

        var safeguardsCard = Card(Column(
            10,
            TrackedText("INTERACTION SAFEGUARDS", 10.5, true, TextTone.Accent2),
            fullscreen,
            battery,
            minimumBattery,
            TrackedText("Keyboard pulses emit optional software F15/F16 events only after an uninterrupted cycle.", 11.5, false, TextTone.Dim)), 18);

        var rightCol = Column(12, geometryCard, safeguardsCard);

        motionStageGrid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        motionStageGrid.Children.Add(leftCol);
        motionStageGrid.Children.Add(rightCol);

        var root = Column(14, motionStageGrid);
        root.Margin = new Thickness(24, 16, 24, 24);
        return PageScroll(root);
    }

    private static void AddCrosshairLines(Canvas canvas)
    {
        canvas.SizeChanged += (_, _) =>
        {
            double w = canvas.ActualWidth;
            double h = canvas.ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            foreach (var old in canvas.Children.OfType<Line>().ToArray())
            {
                canvas.Children.Remove(old);
            }

            var gridBrush = new SolidColorBrush(ColorHelper.FromArgb(26, 148, 163, 184));
            var axisBrush = new SolidColorBrush(ColorHelper.FromArgb(44, 148, 163, 184));
            foreach (double frac in new[] { 0.25, 0.5, 0.75 })
            {
                var v = new Line { X1 = w * frac, X2 = w * frac, Y1 = 0, Y2 = h, Stroke = Math.Abs(frac - 0.5) < 0.01 ? axisBrush : gridBrush, StrokeThickness = 1 };
                var hz = new Line { X1 = 0, X2 = w, Y1 = h * frac, Y2 = h * frac, Stroke = Math.Abs(frac - 0.5) < 0.01 ? axisBrush : gridBrush, StrokeThickness = 1 };
                canvas.Children.Insert(0, v);
                canvas.Children.Insert(0, hz);
            }
        };
    }

    private UIElement BuildSchedule()
    {
        scheduleGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        var topCard = Card(Column(
            10,
            TrackedText("AUTOMATED WINDOWS & BREAKS", 10.5, true, TextTone.Accent),
            TrackedText("Enabled session windows start automatically during their local clock interval. Manual Stop suppresses the active occurrence.", 12.5, false, TextTone.Muted),
            Row(
                SmallButton("Add session window", () => _ = EditSchedule(false)),
                SmallButton("Add break", () => _ = EditSchedule(true)))), 18);

        var root = Column(14, topCard, scheduleGrid);
        root.Margin = new Thickness(24, 16, 24, 24);
        return PageScroll(root);
    }

    private UIElement BuildSettings()
    {
        closeToTray.Toggled += (_, _) =>
        {
            if (!initializing)
            {
                ChangeSettings(runtime.Settings with
                {
                    CloseToTray = closeToTray.IsOn
                });
            }
        };

        launchAtLogin.Toggled += (_, _) =>
        {
            if (initializing)
            {
                return;
            }

            try
            {
                StartupRegistration.SetEnabled(launchAtLogin.IsOn);
                runtime.UpdateSettings(runtime.Settings with
                {
                    LaunchAtLogin = launchAtLogin.IsOn
                });
            }
            catch (Exception ex)
            {
                initializing = true;
                launchAtLogin.IsOn = StartupRegistration.IsEnabled;
                initializing = false;
                runtime.Log(ex.Message);
                Notice("Could not update startup setting", ex.Message);
            }
        };

        checkUpdatesAtStartup.Toggled += (_, _) =>
        {
            if (!initializing)
            {
                ChangeSettings(runtime.Settings with
                {
                    CheckForUpdatesOnStartup = checkUpdatesAtStartup.IsOn
                });
            }
        };

        animation.SelectionChanged += (_, _) =>
        {
            if (!initializing)
            {
                ChangeSettings(runtime.Settings with
                {
                    Animation = animation.SelectedItem?.ToString() ?? "System"
                });
                ApplyAppearance();
            }
        };

        hotkey.SelectionChanged += (_, _) =>
        {
            if (initializing)
            {
                return;
            }

            Safe(() =>
            {
                string key = hotkey.SelectedItem?.ToString() ?? "None";
                if (!tray.SetHotkey(key))
                {
                    initializing = true;
                    hotkey.SelectedItem = runtime.Settings.Hotkey;
                    initializing = false;
                    throw new InvalidOperationException("That global shortcut is already in use. Your previous shortcut was kept.");
                }

                ChangeSettings(runtime.Settings with
                {
                    Hotkey = key
                });
                diagHotkeyVal.Text = key;
            });
        };

        themeChipGrid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        var themeDefs = new (string Name, Color Primary, Color Secondary, Color Bg)[]
        {
            ("System", ColorHelper.FromArgb(255, 0x64, 0x74, 0x8B), ColorHelper.FromArgb(255, 0x38, 0xBD, 0xF8), ColorHelper.FromArgb(255, 0x1E, 0x29, 0x3B)),
            ("Obsidian", ThemePalette.Obsidian.Accent, ThemePalette.Obsidian.Accent2, ThemePalette.Obsidian.Base),
            ("Aurora", ThemePalette.Aurora.Accent, ThemePalette.Aurora.Accent2, ThemePalette.Aurora.Base),
            ("OLED", ThemePalette.OLED.Accent, ThemePalette.OLED.Accent2, ThemePalette.OLED.Base),
            ("Daylight", ThemePalette.Daylight.Accent, ThemePalette.Daylight.Accent2, ThemePalette.Daylight.Base)
        };
        for (int c = 0; c < themeDefs.Length; c++)
        {
            themeChipGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var def = themeDefs[c];
            var dotRow = new StackPanel
            {
                Spacing = 5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 4,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Children =
                        {
                            new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(def.Bg), Stroke = new SolidColorBrush(def.Primary), StrokeThickness = 1.5 },
                            new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(def.Primary) },
                            new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush(def.Secondary) }
                        }
                    },
                    new TextBlock { Text = def.Name, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }
                }
            };
            var chip = new Button
            {
                Content = dotRow,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = 52,
                Padding = new Thickness(4),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1)
            };
            AutomationProperties.SetName(chip, $"Theme {def.Name}");
            string captured = def.Name;
            chip.Click += (_, _) =>
            {
                if (!initializing)
                {
                    ChangeSettings(runtime.Settings with
                    {
                        Theme = captured
                    });
                    UpdateThemeChipSelection();
                    ApplyAppearance();
                }
            };
            Grid.SetColumn(chip, c);
            themeChipGrid.Children.Add(chip);
            themeChips[def.Name] = chip;
        }

        var appearanceCard = Card(Column(
            12,
            TrackedText("VISUAL STUDIO THEME", 10.5, true, TextTone.Accent),
            themeChipGrid,
            animation), 18);

        var windowsCard = Card(Column(
            12,
            TrackedText("WINDOWS INTEGRATION", 10.5, true, TextTone.Accent),
            hotkey,
            closeToTray,
            launchAtLogin), 18);

        themedTexts.Add((updateStatusLabel, TextTone.Muted));
        var updatesCard = Card(Column(
            12,
            TrackedText("SOFTWARE UPDATES", 10.5, true, TextTone.Accent2),
            checkUpdatesAtStartup,
            Row(checkUpdatesButton, updateStatusLabel),
            TrackedText("PulseJiggler makes zero network requests unless you enable startup checks or click Check for updates.", 11.5, false, TextTone.Dim)), 18);

        var dataActionsGrid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        dataActionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dataActionsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dataActionsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        dataActionsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var importBtn = SmallButton("Import settings…", () => _ = ImportSettings());
        var exportBtn = SmallButton("Export settings…", () => _ = ExportSettings());
        var folderBtn = SmallButton("Open data folder", () =>
        {
            Directory.CreateDirectory(runtime.DataDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{runtime.DataDirectory}\"") { UseShellExecute = true });
        });
        var exitBtn = SmallButton("Exit PulseJiggler", ExitApp);
        foreach (var b in new[] { importBtn, exportBtn, folderBtn, exitBtn })
        {
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        Grid.SetColumn(importBtn, 0);
        Grid.SetRow(importBtn, 0);
        Grid.SetColumn(exportBtn, 1);
        Grid.SetRow(exportBtn, 0);
        Grid.SetColumn(folderBtn, 0);
        Grid.SetRow(folderBtn, 1);
        Grid.SetColumn(exitBtn, 1);
        Grid.SetRow(exitBtn, 1);
        dataActionsGrid.Children.Add(importBtn);
        dataActionsGrid.Children.Add(exportBtn);
        dataActionsGrid.Children.Add(folderBtn);
        dataActionsGrid.Children.Add(exitBtn);

        var dataCard = Card(Column(
            12,
            TrackedText("PROFILES & LOCAL DATA", 10.5, true, TextTone.Accent),
            TrackedText("All settings and schedules live locally under %LOCALAPPDATA%\\PulseJiggler.", 12.5, false, TextTone.Muted),
            dataActionsGrid), 18);

        settingsStageGrid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        var leftSettings = Column(12, appearanceCard, updatesCard);
        var rightSettings = Column(12, windowsCard, dataCard);
        settingsStageGrid.Children.Add(leftSettings);
        settingsStageGrid.Children.Add(rightSettings);

        var root = Column(14, settingsStageGrid);
        root.Margin = new Thickness(24, 16, 24, 24);
        return PageScroll(root);
    }

    private UIElement BuildDiagnostics()
    {
        string version = UpdateChecker.GetCurrentVersion(typeof(MainWindow).Assembly);
        diagObserverVal.Text = runtime.ObserverError == null ? "Hooks Active" : "Fallback";
        diagHotkeyVal.Text = runtime.Settings.Hotkey;

        var verVal = TrackedText($"v{version}", 16, true, TextTone.Accent);
        themedTexts.Add((diagObserverVal, TextTone.Main));
        themedTexts.Add((diagHotkeyVal, TextTone.Main));

        diagStatsGrid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        diagStatsGrid.Children.Add(Card(Column(4, TrackedText("APPLICATION VERSION", 10, true, TextTone.Muted), verVal), 14));
        diagStatsGrid.Children.Add(Card(Column(4, TrackedText("INPUT OBSERVER", 10, true, TextTone.Muted), diagObserverVal), 14));
        diagStatsGrid.Children.Add(Card(Column(4, TrackedText("GLOBAL SHORTCUT", 10, true, TextTone.Muted), diagHotkeyVal), 14));

        log.FontFamily = new FontFamily("Consolas");
        log.FontSize = 12;
        var consoleInset = InsetBox(log, 8);

        var consoleCard = Card(Column(
            12,
            TrackedText("SESSION EVENTS & RECOVERY LOG (TYPED INPUT IS NEVER RECORDED)", 10.5, true, TextTone.Accent),
            consoleInset,
            Row(
                SmallButton("Export event log…", () => _ = ExportLog()),
                SmallButton("Clear log", () =>
                {
                    while (runtime.Events.TryDequeue(out _))
                    {
                    }

                    lastLog = "";
                    log.ItemsSource = Array.Empty<string>();
                    runtime.Log("Event log cleared");
                }))), 18);

        var root = Column(14, diagStatsGrid, consoleCard);
        root.Margin = new Thickness(24, 16, 24, 24);
        return PageScroll(root);
    }

    private void LoadControls()
    {
        bool was = initializing;
        initializing = true;
        var s = runtime.Settings;
        var o = s.Session;

        move.IsOn = o.MovePointer;
        awake.IsOn = o.KeepAwake;
        display.IsOn = o.KeepDisplayOn;
        SelectEnum(boundary, o.Boundary);
        SelectEnum(keyPulse, o.KeyboardPulse);

        distance.Value = o.Distance;
        motionSeconds.Value = o.MotionSeconds;
        interval.Value = o.IntervalSeconds;
        jitter.Value = o.JitterPercent;
        idle.Value = o.IdleSeconds;
        minimumBattery.Value = o.MinimumBattery;
        fullscreen.IsOn = o.PauseFullscreen;
        battery.IsOn = o.BatteryGuard;

        animation.SelectedItem = s.Animation;
        hotkey.SelectedItem = s.Hotkey;
        closeToTray.IsOn = s.CloseToTray;
        launchAtLogin.IsOn = StartupRegistration.IsEnabled;
        checkUpdatesAtStartup.IsOn = s.CheckForUpdatesOnStartup;

        RebuildProfileChips();
        RenderSchedules();
        UpdateSelectionChips();
        initializing = was;

        if (was)
        {
            foreach (var toggle in new[] { move, awake, display, fullscreen, battery })
            {
                toggle.Toggled += (_, _) =>
                {
                    if (!initializing)
                    {
                        SaveSession();
                    }
                };
            }

            minimumBattery.ValueChanged += (_, _) =>
            {
                if (!initializing && double.IsFinite(minimumBattery.Value))
                {
                    SaveSession();
                }
            };
        }
    }

    private void RebuildProfileChips()
    {
        if (profileChipWrap == null)
        {
            return;
        }

        profileChipWrap.Children.Clear();
        profileChips.Clear();

        var names = builtInProfiles.Concat(runtime.Settings.Profiles.Keys).Distinct().ToArray();
        var grid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        int cols = 2;
        for (int c = 0; c < cols; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        for (int r = 0; r < (names.Length + cols - 1) / cols; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            var btn = new Button
            {
                Content = name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Height = 34,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            AutomationProperties.SetName(btn, $"Apply profile {name}");
            string captured = name;
            btn.Click += (_, _) => ApplyProfile(captured);
            Grid.SetColumn(btn, i % cols);
            Grid.SetRow(btn, i / cols);
            grid.Children.Add(btn);
            profileChips[name] = btn;
        }

        profileChipWrap.Children.Add(grid);
        UpdateProfileChipSelection();
    }

    private SessionOptions ReadSession()
    {
        var fallback = runtime.Settings.Session;
        return fallback with
        {
            MovePointer = move.IsOn,
            KeepAwake = awake.IsOn,
            KeepDisplayOn = display.IsOn,
            Boundary = SelectedEnum(boundary, fallback.Boundary),
            KeyboardPulse = SelectedEnum(keyPulse, fallback.KeyboardPulse),
            Distance = double.IsFinite(distance.Value) ? (int)Math.Round(distance.Value) : fallback.Distance,
            MotionSeconds = double.IsFinite(motionSeconds.Value) ? motionSeconds.Value : fallback.MotionSeconds,
            IntervalSeconds = double.IsFinite(interval.Value) ? interval.Value : fallback.IntervalSeconds,
            JitterPercent = double.IsFinite(jitter.Value) ? (int)Math.Round(jitter.Value) : fallback.JitterPercent,
            IdleSeconds = double.IsFinite(idle.Value) ? (int)Math.Round(idle.Value) : fallback.IdleSeconds,
            PauseFullscreen = fullscreen.IsOn,
            BatteryGuard = battery.IsOn,
            MinimumBattery = double.IsFinite(minimumBattery.Value) ? (int)Math.Round(minimumBattery.Value) : fallback.MinimumBattery
        };
    }

    private void ApplyDurationChoice(int minutes)
    {
        try
        {
            var nextSession = ReadSession() with
            {
                DurationMinutes = minutes
            };
            runtime.UpdateSettings(runtime.Settings with
            {
                Session = nextSession
            });
            UpdateSelectionChips();
            saveNote.Text = minutes == 0 ? "Session duration: Until stopped" : $"Session duration: {minutes} min";
            Refresh();
        }
        catch (Exception ex)
        {
            runtime.Log(ex.Message);
            Notice("Could not apply duration", ex.Message);
            LoadControls();
        }
    }

    private void ApplyPatternChoice(MotionPattern pat)
    {
        try
        {
            var nextSession = ReadSession() with
            {
                Pattern = pat
            };
            runtime.UpdateSettings(runtime.Settings with
            {
                Session = nextSession
            });
            UpdateSelectionChips();
            DrawPreviews();
            saveNote.Text = $"Trajectory set to {PatternName(pat)}";
            Refresh();
        }
        catch (Exception ex)
        {
            runtime.Log(ex.Message);
            Notice("Could not update pattern", ex.Message);
            LoadControls();
        }
    }

    private void SaveSession()
    {
        try
        {
            var nextSession = ReadSession();
            runtime.UpdateSettings(runtime.Settings with
            {
                Session = nextSession
            });
            saveNote.Text = $"Applied · interval {nextSession.IntervalSeconds:0.##}s, variation ±{nextSession.JitterPercent}%";
            UpdateSelectionChips();
            DrawPreviews();
        }
        catch (Exception ex)
        {
            runtime.Log(ex.Message);
            Notice("Could not apply setting", ex.Message);
            LoadControls();
        }
    }

    private void ChangeSettings(AppSettings settings) => Safe(() => runtime.UpdateSettings(settings));

    private void ApplyProfile(string name) => Safe(() =>
    {
        var options = name switch
        {
            "Keep awake" => new SessionOptions(),
            "Gentle motion" => new SessionOptions { MovePointer = true, Distance = 25, IntervalSeconds = 30 },
            "Continuous motion" => new SessionOptions
            {
                MovePointer = true,
                Pattern = MotionPattern.Circle,
                IntervalSeconds = 0,
                Distance = 30,
                MotionSeconds = 2.5
            },
            _ => runtime.Settings.Profiles[name]
        };

        selectedProfileName = name;
        ChangeSettings(runtime.Settings with
        {
            Session = options
        });
        LoadControls();
        saveNote.Text = $"{name} applied immediately";
        DrawPreviews();
    });

    private async Task SaveProfile()
    {
        var name = new TextBox { Header = "Profile name", MaxLength = 60, PlaceholderText = "Focus session" };
        var dialog = Dialog("Save your settings as a profile", name, "Save profile");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        Safe(() =>
        {
            string trimmed = name.Text.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                throw new ArgumentException("Enter a profile name");
            }

            if (builtInProfiles.Contains(trimmed))
            {
                throw new ArgumentException("Choose a custom name; built-in profiles cannot be overwritten");
            }

            var updated = new Dictionary<string, SessionOptions>(runtime.Settings.Profiles)
            {
                [trimmed] = ReadSession()
            };
            selectedProfileName = trimmed;
            ChangeSettings(runtime.Settings with
            {
                Profiles = updated
            });
            RebuildProfileChips();
        });
    }

    private void DeleteProfile() => Safe(() =>
    {
        if (!runtime.Settings.Profiles.ContainsKey(selectedProfileName))
        {
            Notice("Built-in profile", "Select one of your custom saved profiles to delete.");
            return;
        }

        var updated = new Dictionary<string, SessionOptions>(runtime.Settings.Profiles);
        updated.Remove(selectedProfileName);
        selectedProfileName = "Keep awake";
        runtime.UpdateSettings(runtime.Settings with
        {
            Profiles = updated
        });
        RebuildProfileChips();
    });

    private void Toggle() => Safe(() =>
    {
        if (runtime.Snapshot.State is EngineState.Stopped or EngineState.Error)
        {
            runtime.UpdateSettings(runtime.Settings with
            {
                Session = ReadSession()
            });
            runtime.Start();
        }
        else
        {
            runtime.Stop();
        }

        Refresh();
    });

    private void Refresh()
    {
        if (restore.WaitOne(0))
        {
            RestoreWindow();
        }

        var s = runtime.Snapshot;
        var opt = runtime.Settings.Session;
        bool running = s.State is not (EngineState.Stopped or EngineState.Error);

        status.Text = s.State switch
        {
            EngineState.Stopped => "Ready when you are",
            EngineState.Paused => "Taking a pause",
            EngineState.Moving => "A little movement",
            EngineState.Error => "Attention needed",
            _ => "Session active"
        };
        detail.Text = s.State == EngineState.Stopped && s.Message == "Ready when you are"
            ? "Local power requests and pointer rhythm ready."
            : s.Message;

        start.Content = running ? "Stop session" : "Start session";
        topStartBtn.Content = running ? "Stop" : "Start";
        miniStart.Content = running ? "Stop" : "Start";
        pause5Button.IsEnabled = running;
        resumeButton.IsEnabled = running && runtime.IsManuallyPaused;
        miniStatus.Text = s.State.ToString();
        miniDetail.Text = s.Message;

        var startBg = new SolidColorBrush(running ? palette.Rose : palette.Accent2);
        var startFg = new SolidColorBrush(ColorHelper.FromArgb(255, 7, 13, 19));
        start.Background = startBg;
        start.Foreground = startFg;
        topStartBtn.Background = startBg;
        topStartBtn.Foreground = startFg;
        miniStart.Background = startBg;
        miniStart.Foreground = startFg;

        DateTime? scheduleEndsAt = running ? runtime.ScheduleEnd : null;
        DateTime nowLocal = DateTime.Now;
        string remainingDisplay;
        if (s.RemainingSeconds > 0)
        {
            remainingDisplay = TimeSpan.FromSeconds(s.RemainingSeconds).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        }
        else if (scheduleEndsAt is { } endsAt && endsAt > nowLocal)
        {
            remainingDisplay = (endsAt - nowLocal).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        }
        else if (running)
        {
            remainingDisplay = "Unlimited";
        }
        else
        {
            remainingDisplay = opt.DurationMinutes == 0
                ? "Unlimited"
                : TimeSpan.FromMinutes(opt.DurationMinutes).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        }

        headerTimerText.Text = remainingDisplay;
        headerStatusText.Text = s.State switch
        {
            EngineState.Stopped => "READY",
            EngineState.Waiting => "AWAKE",
            EngineState.Moving => "MOVING",
            EngineState.Paused => "PAUSED",
            _ => "ERROR"
        };

        Color stateColor = s.State switch
        {
            EngineState.Moving => palette.Accent2,
            EngineState.Waiting => palette.Accent,
            EngineState.Paused => palette.Amber,
            EngineState.Error => palette.Rose,
            _ => palette.Accent
        };
        headerStatusDot.Fill = new SolidColorBrush(stateColor);
        miniDot.Fill = new SolidColorBrush(stateColor);

        // Hex gauge readout & progress ring
        double progressRatio = 1.0;
        if (running && s.RemainingSeconds > 0 && opt.DurationMinutes > 0)
        {
            progressRatio = Math.Clamp(s.RemainingSeconds / (opt.DurationMinutes * 60.0), 0.04, 1.0);
        }
        else if (!running)
        {
            progressRatio = 0.28;
        }

        double filledLen = HexPerimeter * progressRatio;
        hexProgressPoly.StrokeDashArray = [filledLen / 7.0, HexPerimeter / 7.0];
        hexProgressPoly.Stroke = new SolidColorBrush(stateColor);
        hexCenterMain.Text = running
            ? (remainingDisplay == "Unlimited" ? "∞" : remainingDisplay)
            : (opt.DurationMinutes == 0 ? "∞" : $"{opt.DurationMinutes}m");
        hexCenterSub.Text = s.State switch
        {
            EngineState.Moving => "MOVING",
            EngineState.Waiting when s.NextSeconds > 0 => $"NEXT {s.NextSeconds:0}S",
            EngineState.Waiting => "ACTIVE",
            EngineState.Paused => "PAUSED",
            EngineState.Error => "ERROR",
            _ => "READY"
        };

        // Top 4 metric tiles
        metricPowerVal.Text = s.DisplayActive ? "System + Display" : s.PowerActive ? "System Awake" : "Standby";
        metricPowerSub.Text = s.DisplayActive ? "Display lock active" : s.PowerActive ? "Sleep prevented" : (opt.KeepAwake ? "Armed on start" : "Manual");
        metricPowerBar.Width = s.DisplayActive ? 140 : s.PowerActive ? 105 : 28;
        metricPowerBar.Background = new SolidColorBrush(s.PowerActive ? palette.Accent : palette.TextDim);

        metricRhythmVal.Text = opt.MovePointer ? PatternName(opt.Pattern) : "Power Only";
        metricRhythmSub.Text = opt.MovePointer ? $"{opt.Distance}px · {opt.MotionSeconds:0.#}s loop" : "No cursor injection";
        metricRhythmBar.Width = opt.MovePointer ? 120 : 32;
        metricRhythmBar.Background = new SolidColorBrush(opt.MovePointer ? palette.Accent2 : palette.TextDim);

        metricPulsesVal.Text = s.Pulses.ToString(CultureInfo.CurrentCulture);
        metricPulsesSub.Text = s.NextSeconds > 0 ? $"Next in {s.NextSeconds:0.0}s" : $"{opt.IntervalSeconds:0.#}s interval";
        metricPulsesBar.Width = Math.Clamp(24 + s.Pulses * 8, 24, 140);
        metricPulsesBar.Background = new SolidColorBrush(palette.Accent);

        bool guardPaused = s.State == EngineState.Paused;
        metricGuardVal.Text = guardPaused ? "Paused" : "All Clear";
        metricGuardSub.Text = guardPaused ? s.Message : (opt.PauseFullscreen || opt.BatteryGuard ? "Fullscreen & battery" : "Guards off");
        metricGuardBar.Width = guardPaused ? 120 : 140;
        metricGuardBar.Background = new SolidColorBrush(guardPaused ? palette.Amber : palette.Accent2);

        homeScopeCaption.Text = $"{PatternName(opt.Pattern)} · {opt.Distance}px every {opt.IntervalSeconds:0.#}s (±{opt.JitterPercent}%)";
        tray.Update(s.State.ToString());

        if (activePage == "Diagnostics" && !inTray)
        {
            RefreshDiagnosticsLog();
        }
    }

    private void RefreshDiagnosticsLog()
    {
        var events = runtime.Events.ToArray();
        string newest = events.LastOrDefault() ?? "";
        if (newest != lastLog)
        {
            Array.Reverse(events);
            log.ItemsSource = events;
            lastLog = newest;
        }
    }

    private void ShowPage(string name)
    {
        activePage = name;
        if (navEntries.TryGetValue(name, out var entry))
        {
            headerPageTitle.Text = entry.PageTitle;
        }

        host.ChildrenTransitions = AnimationsEnabled()
            ? new TransitionCollection { new EntranceThemeTransition { IsStaggeringEnabled = false } }
            : null;
        host.Children.Clear();
        host.Children.Add(pages[name]);
        UpdateNavSelection();
        Reflow();

        if (name == "Diagnostics")
        {
            RefreshDiagnosticsLog();
        }

        if ((name == "Home" || name == "Motion") && !inTray && !compact && AnimationsEnabled())
        {
            previewTimer.Start();
        }
        else
        {
            previewTimer.Stop();
        }

        DrawPreviews();
    }

    private void Reflow()
    {
        double w = AppRoot.ActualWidth;
        if (w <= 0)
        {
            return;
        }

        bool narrow = w < 900;
        foreach (var row in flexibleRows)
        {
            row.Orientation = w < 680 && !compact ? Orientation.Vertical : Orientation.Horizontal;
        }

        if (metricGrid != null)
        {
            int count = narrow ? 2 : 4;
            SetUniformGrid(metricGrid, count, 1.0);
        }

        if (diagStatsGrid != null)
        {
            SetUniformGrid(diagStatsGrid, narrow ? 1 : 3, 1.0);
        }

        if (scheduleGrid != null)
        {
            SetUniformGrid(scheduleGrid, narrow ? 1 : 2, 1.0);
        }

        if (homeStageGrid != null)
        {
            SetTwoPaneGrid(homeStageGrid, narrow, 1.28, 0.72);
        }

        if (motionStageGrid != null)
        {
            SetTwoPaneGrid(motionStageGrid, narrow, 0.95, 1.05);
        }

        if (settingsStageGrid != null)
        {
            SetTwoPaneGrid(settingsStageGrid, narrow, 1.0, 1.0);
        }

        if (motionParamsGrid != null)
        {
            SetUniformGrid(motionParamsGrid, narrow ? 1 : 2, 1.0);
        }

        if (modeTilesGrid != null)
        {
            SetUniformGrid(modeTilesGrid, w < 640 ? 1 : 3, 1.0);
        }
    }

    private static void SetUniformGrid(Grid grid, int cols, double ratio)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        for (int c = 0; c < cols; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
        }

        int rows = Math.Max(1, (grid.Children.Count + cols - 1) / cols);
        for (int r = 0; r < rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        for (int i = 0; i < grid.Children.Count; i++)
        {
            Grid.SetColumn((FrameworkElement)grid.Children[i], i % cols);
            Grid.SetRow((FrameworkElement)grid.Children[i], i / cols);
        }
    }

    private static void SetTwoPaneGrid(Grid grid, bool stacked, double leftWeight, double rightWeight)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();
        if (grid.Children.Count < 2)
        {
            return;
        }

        var first = (FrameworkElement)grid.Children[0];
        var second = (FrameworkElement)grid.Children[1];

        if (stacked)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(first, 0);
            Grid.SetRow(first, 0);
            Grid.SetColumn(second, 0);
            Grid.SetRow(second, 1);
        }
        else
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(leftWeight, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rightWeight, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(first, 0);
            Grid.SetRow(first, 0);
            Grid.SetColumn(second, 1);
            Grid.SetRow(second, 0);
        }
    }

    private bool AnimationsEnabled() =>
        runtime.Settings.Animation == "Full" ||
        (runtime.Settings.Animation == "System" && systemUi.AnimationsEnabled);

    private void DrawPreviews()
    {
        if (inTray || compact)
        {
            return;
        }

        var opt = runtime.Settings.Session;
        double progress = AnimationsEnabled()
            ? (previewClock.Elapsed.TotalSeconds / Math.Max(0.15, opt.MotionSeconds)) % 1
            : 0.25;
        double easedProgress = 0.5 - 0.5 * Math.Cos(Math.PI * progress);

        if (activePage == "Motion")
        {
            DrawScopeCanvas(preview, previewPath, previewDot, opt.Pattern, easedProgress, 220, 10);
        }
        else if (activePage == "Home")
        {
            DrawScopeCanvas(homePreview, homePreviewPath, homePreviewDot, opt.Pattern, easedProgress, 148, 8);
        }
    }

    private static void DrawScopeCanvas(
        Canvas canvas,
        Polyline line,
        Ellipse dot,
        MotionPattern pattern,
        double easedProgress,
        double fixedHeight,
        double dotDiameter)
    {
        double width = Math.Max(200, canvas.ActualWidth);
        double height = fixedHeight;
        double cx = width / 2;
        double cy = height / 2;

        var points = Enumerable.Range(0, 201)
            .Select(i => MotionPath.SampleContinuous(pattern, i / 200.0, 100))
            .ToArray();

        double minX = points.Min(v => v.X);
        double maxX = points.Max(v => v.X);
        double minY = points.Min(v => v.Y);
        double maxY = points.Max(v => v.Y);
        double scale = Math.Min((width - 60) / Math.Max(1, maxX - minX), (height - 40) / Math.Max(1, maxY - minY));
        scale = Math.Min(scale, 55);

        double offsetX = cx - (minX + maxX) * 0.5 * scale;
        double offsetY = cy - (minY + maxY) * 0.5 * scale;

        line.Points.Clear();
        foreach (var point in points)
        {
            line.Points.Add(new Point(offsetX + point.X * scale, offsetY + point.Y * scale));
        }

        var pos = MotionPath.SampleContinuous(pattern, easedProgress, 100);
        double half = dotDiameter / 2.0;
        Canvas.SetLeft(dot, offsetX + pos.X * scale - half);
        Canvas.SetTop(dot, offsetY + pos.Y * scale - half);
    }

    private bool IsSystemDark() => systemUi.GetColorValue(UIColorType.Background).R < 128;

    private void ApplyAppearance()
    {
        palette = ThemePalette.Resolve(runtime.Settings.Theme, IsSystemDark());
        AppRoot.RequestedTheme = palette.IsDark ? ElementTheme.Dark : ElementTheme.Light;
        topThemeBtn.Content = palette.Name;
        ApplyColors();

        if ((activePage == "Home" || activePage == "Motion") && AnimationsEnabled() && !inTray && !compact)
        {
            previewTimer.Start();
        }
        else
        {
            previewTimer.Stop();
        }
    }

    private void ApplyColors()
    {
        var baseBrush = new SolidColorBrush(palette.Base);
        var railBrush = new SolidColorBrush(palette.Rail);
        var cardBrush = new SolidColorBrush(palette.Card);
        var insetBrush = new SolidColorBrush(palette.Inset);
        var elevatedBrush = new SolidColorBrush(palette.Elevated);
        var borderBrush = new SolidColorBrush(palette.Border);
        var borderStrongBrush = new SolidColorBrush(palette.BorderStrong);

        AppRoot.Background = baseBrush;
        railBorder.Background = railBrush;
        railBorder.BorderBrush = borderBrush;
        topBarBorder.Background = railBrush;
        topBarBorder.BorderBrush = borderBrush;

        workspaceSurface.Background = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 0.35),
            GradientStops =
            {
                new GradientStop { Color = ColorHelper.FromArgb((byte)(palette.IsDark ? 34 : 20), palette.Accent.R, palette.Accent.G, palette.Accent.B), Offset = 0 },
                new GradientStop { Color = palette.Base, Offset = 1 }
            }
        };

        headerStatusPill.Background = new SolidColorBrush(ColorHelper.FromArgb(30, palette.Accent.R, palette.Accent.G, palette.Accent.B));
        headerStatusPill.BorderBrush = borderStrongBrush;
        headerTimerPill.Background = insetBrush;
        headerTimerPill.BorderBrush = borderBrush;
        topThemeBtn.Background = elevatedBrush;
        topThemeBtn.BorderBrush = borderBrush;
        topThemeBtn.Foreground = new SolidColorBrush(palette.TextMain);

        miniCard.Background = cardBrush;
        miniCard.BorderBrush = borderStrongBrush;

        foreach (var card in cards)
        {
            card.Background = cardBrush;
            card.BorderBrush = borderBrush;
        }

        foreach (var box in insetSurfaces)
        {
            box.Background = insetBrush;
            box.BorderBrush = borderBrush;
        }

        awakeTile.BorderBrush = runtime.Settings.Session.KeepAwake ? borderStrongBrush : borderBrush;
        displayTile.BorderBrush = runtime.Settings.Session.KeepDisplayOn ? borderStrongBrush : borderBrush;
        moveTile.BorderBrush = runtime.Settings.Session.MovePointer ? borderStrongBrush : borderBrush;

        foreach (var (block, tone) in themedTexts)
        {
            block.Foreground = new SolidColorBrush(tone switch
            {
                TextTone.Muted => palette.TextMuted,
                TextTone.Dim => palette.TextDim,
                TextTone.Accent => palette.Accent,
                TextTone.Accent2 => palette.Accent2,
                _ => palette.TextMain
            });
        }

        hexTrackPoly.Stroke = new SolidColorBrush(ColorHelper.FromArgb((byte)(palette.IsDark ? 64 : 42), palette.TextMuted.R, palette.TextMuted.G, palette.TextMuted.B));
        previewPath.Stroke = new SolidColorBrush(palette.Accent);
        previewDot.Fill = new SolidColorBrush(palette.Accent2);
        homePreviewPath.Stroke = new SolidColorBrush(palette.Accent);
        homePreviewDot.Fill = new SolidColorBrush(palette.Accent2);

        UpdateNavSelection();
        UpdateSelectionChips();
    }

    private void UpdateNavSelection()
    {
        var accentBg = new SolidColorBrush(ColorHelper.FromArgb(36, palette.Accent.R, palette.Accent.G, palette.Accent.B));
        var accentBrush = new SolidColorBrush(palette.Accent);
        var strongBorder = new SolidColorBrush(palette.BorderStrong);
        var transparentBrush = new SolidColorBrush(Colors.Transparent);
        var dimBrush = new SolidColorBrush(palette.TextDim);
        var mainBrush = new SolidColorBrush(palette.TextMain);

        foreach (var entry in navEntries.Values)
        {
            bool active = entry.Tag == activePage;
            entry.Button.Background = active ? accentBg : transparentBrush;
            entry.Button.BorderBrush = active ? strongBorder : transparentBrush;
            entry.Pill.Background = active ? accentBrush : transparentBrush;
            entry.Icon.Foreground = active ? accentBrush : dimBrush;
            entry.Label.Foreground = active ? mainBrush : dimBrush;
        }
    }

    private void UpdateSelectionChips()
    {
        var session = runtime.Settings.Session;
        var activeBg = new SolidColorBrush(ColorHelper.FromArgb(40, palette.Accent.R, palette.Accent.G, palette.Accent.B));
        var inactiveBg = new SolidColorBrush(palette.Elevated);
        var activeBorder = new SolidColorBrush(palette.BorderStrong);
        var inactiveBorder = new SolidColorBrush(palette.Border);
        var activeFg = new SolidColorBrush(palette.TextMain);
        var inactiveFg = new SolidColorBrush(palette.TextMuted);

        foreach (var (minutes, btn) in durationButtons)
        {
            bool selected = session.DurationMinutes == minutes;
            btn.Background = selected ? activeBg : inactiveBg;
            btn.BorderBrush = selected ? activeBorder : inactiveBorder;
            btn.Foreground = selected ? activeFg : inactiveFg;
        }

        foreach (var (pat, btn) in patternChips)
        {
            bool selected = session.Pattern == pat;
            btn.Background = selected ? activeBg : inactiveBg;
            btn.BorderBrush = selected ? activeBorder : inactiveBorder;
            btn.Foreground = selected ? activeFg : inactiveFg;
        }

        UpdateThemeChipSelection();
        UpdateProfileChipSelection();
    }

    private void UpdateThemeChipSelection()
    {
        var activeBg = new SolidColorBrush(ColorHelper.FromArgb(40, palette.Accent.R, palette.Accent.G, palette.Accent.B));
        var inactiveBg = new SolidColorBrush(palette.Elevated);
        var activeBorder = new SolidColorBrush(palette.BorderStrong);
        var inactiveBorder = new SolidColorBrush(palette.Border);
        var activeFg = new SolidColorBrush(palette.TextMain);

        foreach (var (name, btn) in themeChips)
        {
            bool selected = string.Equals(runtime.Settings.Theme, name, StringComparison.OrdinalIgnoreCase) ||
                            (runtime.Settings.Theme == "Dark" && name == "Obsidian") ||
                            (runtime.Settings.Theme == "Light" && name == "Daylight");
            btn.Background = selected ? activeBg : inactiveBg;
            btn.BorderBrush = selected ? activeBorder : inactiveBorder;
            btn.Foreground = activeFg;
        }
    }

    private void UpdateProfileChipSelection()
    {
        var activeBg = new SolidColorBrush(ColorHelper.FromArgb(40, palette.Accent2.R, palette.Accent2.G, palette.Accent2.B));
        var inactiveBg = new SolidColorBrush(palette.Elevated);
        var activeBorder = new SolidColorBrush(palette.Accent2);
        var inactiveBorder = new SolidColorBrush(palette.Border);
        var activeFg = new SolidColorBrush(palette.TextMain);
        var inactiveFg = new SolidColorBrush(palette.TextMuted);

        foreach (var (name, btn) in profileChips)
        {
            bool selected = string.Equals(selectedProfileName, name, StringComparison.Ordinal);
            btn.Background = selected ? activeBg : inactiveBg;
            btn.BorderBrush = selected ? activeBorder : inactiveBorder;
            btn.Foreground = selected ? activeFg : inactiveFg;
        }
    }

    public void HideToTray()
    {
        if (!tray.IsReady)
        {
            Notice("Tray unavailable", "The window stays open so you can always regain control.");
            return;
        }

        inTray = true;
        previewTimer.Stop();
        AppWindow.Hide();
    }

    private void RestoreWindow()
    {
        inTray = false;
        AppWindow.Show();
        Activate();
        if ((activePage == "Home" || activePage == "Motion") && !compact && AnimationsEnabled())
        {
            previewTimer.Start();
        }
    }

    private void SetCompact(bool value)
    {
        compact = value;
        shellGrid.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        mini.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        SizeWindowForDisplay(value);
        if (value)
        {
            previewTimer.Stop();
        }
        else if ((activePage == "Home" || activePage == "Motion") && AnimationsEnabled())
        {
            previewTimer.Start();
        }
    }

    private void SizeWindowForDisplay(bool isCompact)
    {
        double scale = Math.Max(96u, GetDpiForWindow(hwnd)) / 96d;
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int margin = (int)Math.Round(16 * scale);
        int width = Math.Min((int)Math.Round((isCompact ? 420 : 1160) * scale), Math.Max(1, work.Width - 2 * margin));
        int height = Math.Min((int)Math.Round((isCompact ? 118 : 780) * scale), Math.Max(1, work.Height - 2 * margin));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min(width, (int)Math.Round((isCompact ? 380 : 680) * scale));
            presenter.PreferredMinimumHeight = Math.Min(height, (int)Math.Round((isCompact ? 110 : 520) * scale));
            presenter.IsAlwaysOnTop = isCompact;
        }

        AppWindow.Resize(new SizeInt32(width, height));
        AppWindow.Move(new PointInt32(
            work.X + (work.Width - AppWindow.Size.Width) / 2,
            work.Y + (work.Height - AppWindow.Size.Height) / 2));
    }

    internal void EmergencyStop()
    {
        try
        {
            runtime.Stop();
        }
        catch
        {
            // Best-effort power release when tearing down after an unhandled exception.
        }
    }

    private void ExitApp()
    {
        exiting = true;
        runtime.Stop();
        Close();
    }

    private void Safe(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            runtime.Log(ex.Message);
            Notice("Could not complete that action", ex.Message);
        }
    }

    private void Notice(string title, string message, InfoBarSeverity severity = InfoBarSeverity.Warning)
    {
        feedback.Title = title;
        feedback.Message = message;
        feedback.Severity = severity;
        feedback.IsOpen = true;
    }

    private ContentDialog Dialog(string title, UIElement content, string primary) => new()
    {
        Title = title,
        Content = content,
        PrimaryButtonText = primary,
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Close,
        XamlRoot = AppRoot.XamlRoot,
        RequestedTheme = AppRoot.ActualTheme
    };

    private async Task CheckForUpdatesAsync(bool interactive)
    {
        if (checkingUpdates || lifetimeCts.IsCancellationRequested)
        {
            return;
        }

        checkingUpdates = true;
        checkUpdatesButton.IsEnabled = false;
        if (interactive)
        {
            updateStatusLabel.Text = "Checking for updates...";
        }

        try
        {
            string current = UpdateChecker.GetCurrentVersion(typeof(MainWindow).Assembly);
            string repoUrl = UpdateChecker.GetRepositoryUrl(typeof(MainWindow).Assembly);
            var result = await UpdateChecker.CheckLatestAsync(current, repoUrl, lifetimeCts.Token);
            if (lifetimeCts.IsCancellationRequested)
            {
                return;
            }

            updateStatusLabel.Text = result.Message;
            if (result.Status == UpdateCheckStatus.UpdateAvailable)
            {
                if (interactive)
                {
                    var dialog = Dialog(
                        "Update available",
                        Text($"PulseJiggler {result.ReleaseTag} is available (installed: v{result.CurrentVersion}).\n\nOpen the official GitHub Releases page to download the updated installer?", 14),
                        "Open GitHub Releases");
                    if (await dialog.ShowAsync() == ContentDialogResult.Primary &&
                        UpdateChecker.TryParseGitHubRepository(repoUrl, out string owner, out string repo) &&
                        UpdateChecker.IsTrustedReleaseUrl(result.ReleaseUrl, owner, repo))
                    {
                        Safe(() => Process.Start(new ProcessStartInfo(result.ReleaseUrl) { UseShellExecute = true }));
                    }
                }
                else
                {
                    Notice("Update available", $"PulseJiggler {result.ReleaseTag} is available on GitHub Releases.", InfoBarSeverity.Informational);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            checkingUpdates = false;
            checkUpdatesButton.IsEnabled = true;
        }
    }

    private async Task TestMotion()
    {
        var confirm = Dialog(
            "Test 1-minute motion check?",
            Text("Starts a temporary 1-minute run using your selected trajectory without modifying your saved session duration or keyboard settings. It yields immediately to your input.", 14),
            "Start 1-minute test");
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var counter = Text("Starting in 3 seconds…", 20, true);
        var countdown = Dialog("Get ready", counter, "");
        countdown.PrimaryButtonText = "";
        bool cancelled = false;
        countdown.Closing += (_, _) => cancelled = true;
        var shown = countdown.ShowAsync();
        try
        {
            for (int s = 3; s > 0 && !cancelled; s--)
            {
                counter.Text = $"Starting in {s}…";
                await Task.Delay(1000, lifetimeCts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        bool begin = !cancelled;
        countdown.Hide();
        await shown;
        if (!begin)
        {
            return;
        }

        Safe(() =>
        {
            var testOptions = ReadSession() with
            {
                MovePointer = true,
                DurationMinutes = 1,
                KeyboardPulse = KeyPulse.None
            };
            runtime.StartTemporaryTest(testOptions);
            ShowPage("Home");
        });
    }

    private void RenderSchedules()
    {
        if (scheduleGrid == null)
        {
            return;
        }

        foreach (var oldCard in scheduleCards)
        {
            cards.Remove(oldCard);
        }

        scheduleCards.Clear();
        foreach (var oldRow in scheduleRows)
        {
            flexibleRows.Remove(oldRow);
        }

        scheduleRows.Clear();
        scheduleGrid.Children.Clear();
        if (runtime.Settings.Schedules.Count == 0)
        {
            var emptyCard = Card(Column(
                8,
                TrackedText("Your time is yours.", 18, true, TextTone.Main),
                TrackedText("Add a session window or scheduled break. Nothing starts automatically until enabled.", 13, false, TextTone.Muted)), 18);
            scheduleCards.Add(emptyCard);
            scheduleGrid.Children.Add(emptyCard);
            ApplyColors();
            Reflow();
            return;
        }

        foreach (var rule in runtime.Settings.Schedules)
        {
            var enabled = new ToggleSwitch { IsOn = rule.Enabled, OnContent = "Active", OffContent = "Off" };
            enabled.Toggled += (_, _) =>
            {
                if (initializing)
                {
                    return;
                }

                ChangeSettings(runtime.Settings with
                {
                    Schedules = runtime.Settings.Schedules
                        .Select(r => r.Id == rule.Id ? r with { Enabled = enabled.IsOn } : r)
                        .ToList()
                });
            };

            var badge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Background = new SolidColorBrush(rule.IsBreak
                    ? ColorHelper.FromArgb(40, palette.Amber.R, palette.Amber.G, palette.Amber.B)
                    : ColorHelper.FromArgb(40, palette.Accent.R, palette.Accent.G, palette.Accent.B)),
                Child = TrackedText(rule.IsBreak ? "BREAK" : "SESSION", 10, true, rule.IsBreak ? TextTone.Main : TextTone.Accent)
            };

            var headGrid = new Grid();
            headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headGrid.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { badge, TrackedText(rule.Name, 15, true, TextTone.Main) } });
            Grid.SetColumn(enabled, 1);
            headGrid.Children.Add(enabled);

            string daysSummary = string.Join(" · ", rule.Days.Select(d => d.ToString()[..3]));
            var actionRow = Row(
                SmallButton("Edit", () => _ = EditSchedule(rule.IsBreak, rule)),
                SmallButton("Remove", () =>
                {
                    ChangeSettings(runtime.Settings with
                    {
                        Schedules = runtime.Settings.Schedules.Where(r => r.Id != rule.Id).ToList()
                    });
                    RenderSchedules();
                }));
            scheduleRows.Add(actionRow);

            var ruleCard = Card(Column(
                10,
                headGrid,
                TrackedText($"{rule.Start} – {rule.End}", 19, true, TextTone.Main),
                TrackedText(daysSummary, 12, false, TextTone.Muted),
                actionRow), 16);
            scheduleCards.Add(ruleCard);
            scheduleGrid.Children.Add(ruleCard);
        }

        ApplyColors();
        Reflow();
    }

    private async Task EditSchedule(bool isBreak, ScheduleRule? existing = null)
    {
        var name = new TextBox
        {
            Header = "Name",
            Text = existing?.Name ?? (isBreak ? "Lunch break" : "Workday"),
            MaxLength = 80
        };

        TimeSpan startSpan = existing != null && TimeOnly.TryParseExact(existing.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedStart)
            ? parsedStart.ToTimeSpan()
            : TimeSpan.FromHours(isBreak ? 12 : 9).Add(TimeSpan.FromMinutes(isBreak ? 30 : 0));
        TimeSpan endSpan = existing != null && TimeOnly.TryParseExact(existing.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedEnd)
            ? parsedEnd.ToTimeSpan()
            : TimeSpan.FromHours(isBreak ? 13 : 17).Add(TimeSpan.FromMinutes(isBreak ? 15 : 0));

        var startPicker = new TimePicker { Header = "Start", ClockIdentifier = "24HourClock", Time = startSpan };
        var endPicker = new TimePicker { Header = "End", ClockIdentifier = "24HourClock", Time = endSpan };
        var enabled = new ToggleSwitch { Header = "Enable this rule", IsOn = existing?.Enabled ?? false };

        var selectedDays = existing?.Days.ToHashSet() ??
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
        var days = Enum.GetValues<DayOfWeek>()
            .OrderBy(d => ((int)d + 6) % 7)
            .Select(d => new CheckBox { Content = d.ToString(), Tag = d, IsChecked = selectedDays.Contains(d) })
            .ToArray();

        var content = Column(10, name, startPicker, endPicker, Text("Weekdays", 12, true));
        foreach (var day in days)
        {
            content.Children.Add(day);
        }

        content.Children.Add(enabled);
        string title = existing != null
            ? (isBreak ? "Edit scheduled break" : "Edit session window")
            : (isBreak ? "Add a scheduled break" : "Add a session window");
        var dialog = Dialog(title, new ScrollViewer { Content = content, MaxHeight = 440 }, "Save rule");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        Safe(() =>
        {
            string startStr = string.Create(CultureInfo.InvariantCulture, $"{startPicker.Time.Hours:00}:{startPicker.Time.Minutes:00}");
            string endStr = string.Create(CultureInfo.InvariantCulture, $"{endPicker.Time.Hours:00}:{endPicker.Time.Minutes:00}");
            var updatedRule = new ScheduleRule
            {
                Id = existing?.Id ?? Guid.NewGuid().ToString("N"),
                Name = name.Text.Trim(),
                Start = startStr,
                End = endStr,
                Days = days.Where(d => d.IsChecked == true).Select(d => (DayOfWeek)d.Tag).ToArray(),
                Enabled = enabled.IsOn,
                IsBreak = isBreak
            };

            List<ScheduleRule> nextSchedules = existing == null
                ? [.. runtime.Settings.Schedules, updatedRule]
                : runtime.Settings.Schedules.Select(r => r.Id == existing.Id ? updatedRule : r).ToList();

            runtime.UpdateSettings(runtime.Settings with
            {
                Schedules = nextSchedules
            });
            RenderSchedules();
        });
    }

    private async Task ImportSettings()
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add(".json");
        var file = await picker.PickSingleFileAsync();
        if (file == null)
        {
            return;
        }

        Safe(() =>
        {
            var imported = SettingsStore.Import(File.ReadAllText(file.Path));
            string previousHotkey = tray.ActiveHotkey;
            runtime.ImportSettings(imported);
            if (!tray.SetHotkey(runtime.Settings.Hotkey))
            {
                runtime.UpdateSettings(runtime.Settings with
                {
                    Hotkey = previousHotkey
                });
                Notice("Shortcut unavailable", "The imported shortcut is already in use; your previous binding remains active.");
            }

            LoadControls();
            ApplyAppearance();
        });
    }

    private async Task ExportSettings()
    {
        var file = await SaveFile("PulseJiggler-settings", ".json");
        if (file != null)
        {
            Safe(() => File.WriteAllText(
                file.Path,
                System.Text.Json.JsonSerializer.Serialize(runtime.Settings, SettingsStore.JsonOptions)));
        }
    }

    private async Task ExportLog()
    {
        var file = await SaveFile("PulseJiggler-events", ".txt");
        if (file != null)
        {
            Safe(() => runtime.Export(file.Path));
        }
    }

    private async Task<global::Windows.Storage.StorageFile?> SaveFile(string name, string extension)
    {
        var picker = new FileSavePicker { SuggestedFileName = name };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeChoices.Add(extension == ".json" ? "JSON settings" : "Text log", [extension]);
        return await picker.PickSaveFileAsync();
    }

    private async Task CaptureSmoke()
    {
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        double scale = AppRoot.XamlRoot.RasterizationScale;
        if (workArea.Width >= 1140 * scale && AppRoot.ActualWidth < 1000)
        {
            throw new InvalidOperationException($"Startup window is too narrow at {scale:P0} scaling: {AppRoot.ActualWidth:F0} logical pixels.");
        }

        if (workArea.Height >= 800 * scale && AppRoot.ActualHeight < 700)
        {
            throw new InvalidOperationException($"Startup window is too short at {scale:P0} scaling: {AppRoot.ActualHeight:F0} logical pixels.");
        }

        runtime.Log($"Startup window smoke passed: {AppWindow.Size.Width}x{AppWindow.Size.Height} physical pixels; {AppRoot.ActualWidth:F0}x{AppRoot.ActualHeight:F0} logical pixels; scale {scale:P0}");

        double oldInterval = interval.Value;
        double oldIdle = idle.Value;
        bool wasInitializing = initializing;
        initializing = true;
        try
        {
            interval.Value = 120;
            idle.Value = 60;
            if (interval.Value != 120 || idle.Value != 60)
            {
                throw new InvalidOperationException("Short slider ranges clamped manual values");
            }

            timeSliders[interval].Value = 15;
            timeSliders[idle].Value = 5;
            if (interval.Value != 15 || idle.Value != 5)
            {
                throw new InvalidOperationException("Time sliders did not update their number fields");
            }

            runtime.Log("Time slider smoke passed: practical ranges, longer manual values preserved");
        }
        finally
        {
            interval.Value = oldInterval;
            idle.Value = oldIdle;
            initializing = wasInitializing;
        }

        string? arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--capture-dir=", StringComparison.Ordinal));
        if (arg == null)
        {
            return;
        }

        initializing = true;
        runtime.UpdateSettings(runtime.Settings with
        {
            Theme = "Obsidian",
            Session = runtime.Settings.Session with
            {
                MovePointer = true,
                Pattern = MotionPattern.Bezier,
                Distance = 40
            },
            Schedules =
            [
                new ScheduleRule
                {
                    Name = "Engineering Focus Window",
                    Start = "09:00",
                    End = "17:00",
                    Enabled = true,
                    IsBreak = false
                },
                new ScheduleRule
                {
                    Name = "Midday Lunch Break",
                    Start = "12:30",
                    End = "13:15",
                    Enabled = true,
                    IsBreak = true
                }
            ]
        });
        LoadControls();
        ApplyAppearance();
        initializing = false;

        string path = System.IO.Path.GetFullPath(arg[14..]);
        Directory.CreateDirectory(path);
        var folder = await global::Windows.Storage.StorageFolder.GetFolderFromPathAsync(path);

        var captures = new (string Name, string Page)[]
        {
            ("home", "Home"),
            ("motion", "Motion"),
            ("schedule", "Schedule"),
            ("settings", "Settings"),
            ("diagnostics", "Diagnostics"),
            ("home-light", "Home"),
            ("compact", "Home")
        };

        foreach (var capture in captures)
        {
            if (capture.Name == "home-light")
            {
                SizeWindowForDisplay(false);
                initializing = true;
                runtime.UpdateSettings(runtime.Settings with
                {
                    Theme = "Daylight"
                });
                initializing = false;
                ApplyAppearance();
            }
            else if (capture.Name == "compact")
            {
                initializing = true;
                runtime.UpdateSettings(runtime.Settings with
                {
                    Theme = "Obsidian"
                });
                initializing = false;
                ApplyAppearance();
                SetCompact(true);
            }

            ShowPage(capture.Page);
            await Task.Delay(320);
            DrawPreviews();
            await Task.Delay(120);

            var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
            await bitmap.RenderAsync(AppRoot);
            var buffer = await bitmap.GetPixelsAsync();
            byte[] pixels = new byte[buffer.Length];
            using (var reader = global::Windows.Storage.Streams.DataReader.FromBuffer(buffer))
            {
                reader.ReadBytes(pixels);
            }

            var file = await folder.CreateFileAsync($"{capture.Name}.png", global::Windows.Storage.CreationCollisionOption.ReplaceExisting);
            using var stream = await file.OpenAsync(global::Windows.Storage.FileAccessMode.ReadWrite);
            var encoder = await global::Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(
                global::Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId,
                stream);
            encoder.SetPixelData(
                global::Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
                global::Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
                (uint)bitmap.PixelWidth,
                (uint)bitmap.PixelHeight,
                96,
                96,
                pixels);
            await encoder.FlushAsync();
            runtime.Log($"UI capture {capture.Name}: {bitmap.PixelWidth}x{bitmap.PixelHeight}; state={runtime.Snapshot.State}");
        }
    }
}
