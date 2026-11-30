using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI;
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

namespace PulseJiggler.App;

public sealed partial class MainWindow : Window
{
    private readonly AppRuntime runtime;
    private readonly EventWaitHandle restore;
    private readonly WindowsTray tray;
    private readonly bool smokeMode;
    private readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly DispatcherTimer previewTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch previewClock = Stopwatch.StartNew();
    private readonly global::Windows.UI.ViewManagement.UISettings systemUi = new();
    private readonly CancellationTokenSource lifetimeCts = new();

    private readonly NavigationView navigation = new()
    {
        IsSettingsVisible = false,
        PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
        OpenPaneLength = 216,
        IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed
    };

    private readonly Grid contentShell = new();
    private readonly Grid host = new();
    private readonly Dictionary<string, UIElement> pages = [];
    private readonly List<Border> cards = [];
    private readonly List<StackPanel> flexibleRows = [];
    private readonly List<Border> scheduleCards = [];
    private readonly List<StackPanel> scheduleRows = [];
    private readonly Dictionary<NumberBox, Slider> timeSliders = [];

    private Grid? motionGrid;
    private Grid? metricGrid;
    private FrameworkElement[] motionInputs = [];

    private readonly TextBlock status = Text("Stopped", 30, true);
    private readonly TextBlock detail = Text("Ready when you are", 14);
    private readonly TextBlock pulses = Text("0", 25, true);
    private readonly TextBlock remaining = Text("30:00", 25, true);
    private readonly TextBlock power = Text("Off", 25, true);
    private readonly TextBlock next = Text("—", 25, true);
    private readonly TextBlock miniStatus = Text("Stopped", 17, true);
    private readonly TextBlock miniDetail = Text("Ready", 12);
    private readonly TextBlock saveNote = Text("Motion changes apply immediately", 12);
    private readonly TextBlock updateStatusLabel = Text("", 12);

    private readonly Button start = new() { Content = "Start session", MinWidth = 180, Height = 44 };
    private readonly Button miniStart = new() { Content = "Start", MinWidth = 88 };
    private readonly Button pause5Button;
    private readonly Button resumeButton;
    private readonly Button checkUpdatesButton;
    private readonly InfoBar feedback = new()
    {
        IsOpen = false,
        IsClosable = true,
        Margin = new Thickness(28, 12, 28, 0)
    };

    private readonly ToggleSwitch move = new() { Header = "Move pointer" };
    private readonly ToggleSwitch awake = new() { Header = "Keep computer awake" };
    private readonly ToggleSwitch display = new() { Header = "Keep display on" };
    private readonly ToggleSwitch fullscreen = new() { Header = "Pause during fullscreen applications" };
    private readonly ToggleSwitch battery = new() { Header = "Pause on low battery" };
    private readonly ToggleSwitch closeToTray = new() { Header = "Close button hides to tray" };
    private readonly ToggleSwitch launchAtLogin = new() { Header = "Launch at Windows sign-in (starts stopped)" };
    private readonly ToggleSwitch checkUpdatesAtStartup = new() { Header = "Check for updates at startup (optional; stays offline when off)" };

    private readonly ComboBox duration = new() { Header = "Session duration", MinWidth = 180 };
    private readonly ComboBox pattern = new() { Header = "Trajectory", MinWidth = 200 };
    private readonly ComboBox boundary = new() { Header = "Movement boundary", MinWidth = 200 };
    private readonly ComboBox keyPulse = new() { Header = "Optional keyboard pulse", MinWidth = 200 };
    private readonly ComboBox theme = new() { Header = "Appearance", MinWidth = 200 };
    private readonly ComboBox animation = new() { Header = "Interface animation", MinWidth = 200 };
    private readonly ComboBox hotkey = new() { Header = "Global Start / Stop", MinWidth = 200 };

    private readonly NumberBox interval = Number("Wait after each movement (seconds)", 0, 3600);
    private readonly NumberBox distance = Number("Excursion (pixels)", 1, 500);
    private readonly NumberBox motionSeconds = Number("Movement duration (seconds)", 0.15, 20);
    private readonly NumberBox idle = Number("Resume after interaction (seconds)", 0, 300);
    private readonly NumberBox jitter = Number("Interval variation (±%)", 0, 50);
    private readonly NumberBox minimumBattery = Number("Battery threshold (%)", 5, 95);

    private readonly ListView log = new() { SelectionMode = ListViewSelectionMode.None, MaxHeight = 360 };
    private readonly StackPanel scheduleList = new() { Spacing = 12 };
    private readonly ComboBox profiles = new() { Header = "Profile", MinWidth = 220 };
    private readonly Canvas preview = new() { Height = 230, MinWidth = 250 };
    private readonly Polyline previewPath = new()
    {
        StrokeThickness = 2.4,
        Stroke = new SolidColorBrush(ColorHelper.FromArgb(255, 45, 174, 144))
    };
    private readonly Ellipse previewDot = new()
    {
        Width = 10,
        Height = 10,
        Fill = new SolidColorBrush(ColorHelper.FromArgb(255, 67, 232, 175))
    };
    private readonly Grid mini = new() { Padding = new Thickness(20) };

    private bool initializing = true;
    private bool exiting;
    private bool inTray;
    private bool compact;
    private bool checkingUpdates;
    private string activePage = "Home";
    private string lastLog = "";
    private readonly nint hwnd;

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);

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

        pause5Button = Button("Pause 5 min", () => runtime.PauseFor(5));
        resumeButton = Button("Resume", runtime.Resume);
        checkUpdatesButton = Button("Check for updates", () => _ = CheckForUpdatesAsync(true));
        updateStatusLabel.Text = "Installed version v" + UpdateChecker.GetCurrentVersion(typeof(MainWindow).Assembly);

        contentShell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        contentShell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(feedback, 0);
        Grid.SetRow(host, 1);
        contentShell.Children.Add(feedback);
        contentShell.Children.Add(host);

        AppRoot.Children.Add(navigation);
        navigation.Content = contentShell;
        navigation.PaneHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(12, 16, 0, 20),
            Children =
            {
                new Image
                {
                    Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri("ms-appx:///Assets/logo.png")),
                    Width = 32,
                    Height = 32
                },
                new StackPanel
                {
                    Children =
                    {
                        Text("PulseJiggler", 17, true),
                        Text("DESKTOP STUDIO", 10)
                    }
                }
            }
        };

        foreach (var (name, symbol) in new[]
                 {
                     ("Home", Symbol.Home),
                     ("Motion", Symbol.Edit),
                     ("Schedule", Symbol.Calendar),
                     ("Settings", Symbol.Setting),
                     ("Diagnostics", Symbol.Document)
                 })
        {
            navigation.MenuItems.Add(new NavigationViewItem
            {
                Content = name,
                Tag = name,
                Icon = new SymbolIcon(symbol)
            });
        }

        navigation.PaneFooter = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 8,
            Children =
            {
                Button("Compact window", () => SetCompact(true)),
                Button("Hide to tray", HideToTray),
                Text("Local. Quiet. In your control.", 11)
            }
        };
        navigation.SelectionChanged += (_, e) =>
            ShowPage((e.SelectedItem as NavigationViewItem)?.Tag?.ToString() ?? "Home");

        foreach (var (value, label) in new[]
                 {
                     (0, "Until I stop it"),
                     (15, "15 minutes"),
                     (30, "30 minutes"),
                     (60, "1 hour"),
                     (120, "2 hours"),
                     (240, "4 hours"),
                     (480, "8 hours")
                 })
        {
            duration.Items.Add(new ComboBoxItem { Content = label, Tag = value });
        }

        foreach (var p in Enum.GetValues<MotionPattern>())
        {
            pattern.Items.Add(new ComboBoxItem { Content = PatternName(p), Tag = p.ToString() });
        }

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

        foreach (var t in new[] { "System", "Dark", "Light" })
        {
            theme.Items.Add(t);
        }

        foreach (var a in new[] { "System", "Full", "Reduced", "Off" })
        {
            animation.Items.Add(a);
        }

        foreach (var h in new[] { "Ctrl+Alt+F9", "Ctrl+Alt+F8", "Ctrl+Alt+F10", "None" })
        {
            hotkey.Items.Add(h);
        }

        pages["Home"] = BuildHome();
        pages["Motion"] = BuildMotion();
        pages["Schedule"] = BuildSchedule();
        pages["Settings"] = BuildSettings();
        pages["Diagnostics"] = BuildDiagnostics();

        var miniBody = new StackPanel { Spacing = 10 };
        mini.Children.Add(miniBody);
        miniBody.Children.Add(miniStatus);
        miniBody.Children.Add(miniDetail);
        miniBody.Children.Add(Row(miniStart, Button("Open studio", () => SetCompact(false)), Button("Tray", HideToTray)));
        mini.Visibility = Visibility.Collapsed;
        AppRoot.Children.Add(mini);

        start.Click += (_, _) => Toggle();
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
            Notice("Shortcut unavailable", "Choose another global shortcut in Settings. The main controls remain available.");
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
        previewTimer.Tick += (_, _) => DrawPreview();
        preview.SizeChanged += (_, _) => DrawPreview();
        AppRoot.ActualThemeChanged += (_, _) => ApplyColors();
        AppRoot.SizeChanged += (_, _) => Reflow();

        initializing = false;
        navigation.SelectedItem = navigation.MenuItems[0];
        ApplyAppearance();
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

    private static TextBlock Text(string text, double size = 14, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap
    };

    private static NumberBox Number(string label, double min, double max) => new()
    {
        Header = label,
        Minimum = min,
        Maximum = max,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        MinWidth = 200,
        SmallChange = min == 0.15 ? 0.1 : 1
    };

    private StackPanel WithSlider(NumberBox number, double? sliderMaximum = null)
    {
        var slider = new Slider
        {
            Minimum = number.Minimum,
            Maximum = sliderMaximum ?? number.Maximum,
            StepFrequency = number.Minimum == 0.15 ? 0.05 : 1,
            MinWidth = 200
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
            return Column(number, slider);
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

        return Column(number, slider, Text($"Slider: 0–{sliderMaximum:0}s · type longer values above", 11));
    }

    private Button Button(string label, Action action)
    {
        var button = new Button { Content = label, MinHeight = 34 };
        button.Click += (_, _) => Safe(action);
        AutomationProperties.SetName(button, label);
        return button;
    }

    private StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var item in items)
        {
            row.Children.Add(item);
        }

        flexibleRows.Add(row);
        return row;
    }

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

    private StackPanel Column(params UIElement[] items)
    {
        var col = new StackPanel { Spacing = 16 };
        foreach (var item in items)
        {
            col.Children.Add(item);
        }

        return col;
    }

    private Border Card(UIElement child)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(22),
            BorderThickness = new Thickness(1),
            Child = child
        };
        cards.Add(card);
        return card;
    }

    private UIElement Page(string title, string subtitle, params UIElement[] children)
    {
        var body = Column(Text(title, 30, true), Text(subtitle, 14));
        body.Margin = new Thickness(28, 20, 28, 32);
        foreach (var child in children)
        {
            body.Children.Add(child);
        }

        return new ScrollViewer
        {
            Content = body,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
    }

    private UIElement BuildHome()
    {
        var controls = Column(
            Text("YOUR SESSION", 11, true),
            status,
            detail,
            Row(awake, display, move),
            Row(start, duration, pause5Button, resumeButton));

        var metrics = metricGrid = new Grid { ColumnSpacing = 16, RowSpacing = 16 };
        for (int i = 0; i < 4; i++)
        {
            metrics.ColumnDefinitions.Add(new ColumnDefinition());
        }

        metrics.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var values = new[]
        {
            ("MOVEMENTS", pulses),
            ("REMAINING", remaining),
            ("SYSTEM POWER", power),
            ("NEXT MOVEMENT", next)
        };

        for (int i = 0; i < values.Length; i++)
        {
            var c = Card(Column(Text(values[i].Item1, 10, true), values[i].Item2));
            Grid.SetColumn(c, i);
            metrics.Children.Add(c);
        }

        return Page(
            "Your computer. Your rhythm.",
            "A quiet Windows utility for sessions that need a little longer.",
            Card(controls),
            metrics,
            Card(Column(
                profiles,
                Row(
                    Button("Apply profile", ApplyProfile),
                    Button("Save as profile", () => _ = SaveProfile()),
                    Button("Delete profile", DeleteProfile)),
                saveNote)));
    }

    private UIElement BuildMotion()
    {
        preview.Children.Add(previewPath);
        preview.Children.Add(previewDot);
        var previewCard = Card(Column(
            Text("TRAJECTORY PREVIEW", 11, true),
            preview,
            Text("Preview only · changing settings never moves your pointer", 12)));

        var geometry = motionGrid = new Grid { ColumnSpacing = 24, RowSpacing = 16 };
        motionInputs =
        [
            pattern,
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
            geometry.Children.Add(input);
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

        pattern.SelectionChanged += (_, _) =>
        {
            if (!initializing)
            {
                SaveSession();
                DrawPreview();
            }
        };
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

        return Page(
            "Motion, with intention.",
            "Edits apply live. Interval is the wait after each completed path; set variation to 0 for an exact wait.",
            previewCard,
            Card(geometry),
            Card(Column(
                Text("INTERACTION SAFEGUARDS", 11, true),
                fullscreen,
                battery,
                minimumBattery,
                Text("Keyboard pulses are optional software-generated F15/F16 events. Foreground applications may respond to them.", 12))),
            Button("Test 1-minute motion check…", () => _ = TestMotion()));
    }

    private UIElement BuildSchedule() => Page(
        "Let time handle it.",
        "Enabled rules start a session during their active window. Manual Stop suppresses the current occurrence.",
        Card(Column(
            Row(
                Button("Add session window", () => _ = EditSchedule(false)),
                Button("Add break", () => _ = EditSchedule(true))),
            Text("Times use this computer’s local clock. Overnight windows belong to their starting weekday.", 12))),
        scheduleList);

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

        theme.SelectionChanged += (_, _) =>
        {
            if (!initializing)
            {
                ChangeSettings(runtime.Settings with
                {
                    Theme = theme.SelectedItem?.ToString() ?? "System"
                });
                ApplyAppearance();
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
            });
        };

        return Page(
            "Make it yours.",
            "Appearance, Windows integration, optional update checks, and portable preferences.",
            Card(Column(
                Text("APPEARANCE", 11, true),
                theme,
                animation,
                Row(Button("Compact window", () => SetCompact(true)), Button("Hide to tray", HideToTray)))),
            Card(Column(
                Text("WINDOWS INTEGRATION", 11, true),
                hotkey,
                closeToTray,
                launchAtLogin)),
            Card(Column(
                Text("UPDATES", 11, true),
                checkUpdatesAtStartup,
                Row(checkUpdatesButton, updateStatusLabel),
                Text("PulseJiggler stays offline by default and never downloads or installs updates automatically.", 12))),
            Card(Column(
                Text("YOUR DATA", 11, true),
                Text("Settings and diagnostics remain locally in your Windows user profile.", 13),
                Row(Button("Import settings…", () => _ = ImportSettings()), Button("Export settings…", () => _ = ExportSettings())),
                Button("Open settings folder", () =>
                {
                    Directory.CreateDirectory(runtime.DataDirectory);
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{runtime.DataDirectory}\"") { UseShellExecute = true });
                }))),
            Button("Exit completely", ExitApp));
    }

    private UIElement BuildDiagnostics()
    {
        string version = UpdateChecker.GetCurrentVersion(typeof(MainWindow).Assembly);
        return Page(
            "Know what happened.",
            "Local session events and recovery details. Typed content is never recorded.",
            Card(Column(
                Text("SESSION EVENTS", 11, true),
                log,
                Row(
                    Button("Export event log…", () => _ = ExportLog()),
                    Button("Clear log", () =>
                    {
                        while (runtime.Events.TryDequeue(out _))
                        {
                        }

                        lastLog = "";
                        log.ItemsSource = Array.Empty<string>();
                        runtime.Log("Event log cleared");
                    })))),
            Card(Column(
                Text("ABOUT", 11, true),
                Text($"PulseJiggler · v{version}", 19, true),
                Text("Native C# / WinUI 3 utility engineered for deterministic pointer control, power management, and local privacy.", 13))));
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
        SelectEnum(pattern, o.Pattern);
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

        if (!duration.Items.Cast<ComboBoxItem>().Any(i => (int)i.Tag == o.DurationMinutes))
        {
            duration.Items.Add(new ComboBoxItem { Content = $"{o.DurationMinutes} minutes", Tag = o.DurationMinutes });
        }

        duration.SelectedItem = duration.Items.Cast<ComboBoxItem>().First(i => (int)i.Tag == o.DurationMinutes);
        theme.SelectedItem = s.Theme;
        animation.SelectedItem = s.Animation;
        hotkey.SelectedItem = s.Hotkey;
        closeToTray.IsOn = s.CloseToTray;
        launchAtLogin.IsOn = StartupRegistration.IsEnabled;
        checkUpdatesAtStartup.IsOn = s.CheckForUpdatesOnStartup;

        profiles.Items.Clear();
        foreach (var name in new[] { "Keep awake", "Gentle motion", "Continuous motion" }.Concat(s.Profiles.Keys).Distinct())
        {
            profiles.Items.Add(name);
        }

        profiles.SelectedIndex = 0;
        RenderSchedules();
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
            duration.SelectionChanged += (_, _) =>
            {
                if (!initializing)
                {
                    SaveSession();
                }
            };
        }
    }

    private SessionOptions ReadSession()
    {
        var fallback = runtime.Settings.Session;
        return fallback with
        {
            MovePointer = move.IsOn,
            KeepAwake = awake.IsOn,
            KeepDisplayOn = display.IsOn,
            Pattern = SelectedEnum(pattern, fallback.Pattern),
            Boundary = SelectedEnum(boundary, fallback.Boundary),
            KeyboardPulse = SelectedEnum(keyPulse, fallback.KeyboardPulse),
            Distance = double.IsFinite(distance.Value) ? (int)Math.Round(distance.Value) : fallback.Distance,
            MotionSeconds = double.IsFinite(motionSeconds.Value) ? motionSeconds.Value : fallback.MotionSeconds,
            IntervalSeconds = double.IsFinite(interval.Value) ? interval.Value : fallback.IntervalSeconds,
            JitterPercent = double.IsFinite(jitter.Value) ? (int)Math.Round(jitter.Value) : fallback.JitterPercent,
            IdleSeconds = double.IsFinite(idle.Value) ? (int)Math.Round(idle.Value) : fallback.IdleSeconds,
            DurationMinutes = duration.SelectedItem is ComboBoxItem d ? (int)d.Tag : fallback.DurationMinutes,
            PauseFullscreen = fullscreen.IsOn,
            BatteryGuard = battery.IsOn,
            MinimumBattery = double.IsFinite(minimumBattery.Value) ? (int)Math.Round(minimumBattery.Value) : fallback.MinimumBattery
        };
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
        }
        catch (Exception ex)
        {
            runtime.Log(ex.Message);
            Notice("Could not apply setting", ex.Message);
            LoadControls();
        }
    }

    private void ChangeSettings(AppSettings settings) => Safe(() => runtime.UpdateSettings(settings));

    private void ApplyProfile() => Safe(() =>
    {
        string name = profiles.SelectedItem?.ToString() ?? "Keep awake";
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

        ChangeSettings(runtime.Settings with
        {
            Session = options
        });
        LoadControls();
        saveNote.Text = $"{name} applied immediately";
    });

    private async Task SaveProfile()
    {
        var name = new TextBox { Header = "Profile name", MaxLength = 60, PlaceholderText = "My session" };
        var dialog = Dialog("Save your settings as a profile", name, "Save profile");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        Safe(() =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                throw new ArgumentException("Enter a profile name");
            }

            if (new[] { "Keep awake", "Gentle motion", "Continuous motion" }.Contains(name.Text.Trim()))
            {
                throw new ArgumentException("Choose a custom name; built-in profiles cannot be overwritten");
            }

            var updated = new Dictionary<string, SessionOptions>(runtime.Settings.Profiles)
            {
                [name.Text.Trim()] = ReadSession()
            };
            ChangeSettings(runtime.Settings with
            {
                Profiles = updated
            });
            LoadControls();
        });
    }

    private void DeleteProfile() => Safe(() =>
    {
        string? name = profiles.SelectedItem?.ToString();
        if (name == null || !runtime.Settings.Profiles.ContainsKey(name))
        {
            Notice("Built-in profile", "Choose one of your saved profiles to delete.");
            return;
        }

        var updated = new Dictionary<string, SessionOptions>(runtime.Settings.Profiles);
        updated.Remove(name);
        runtime.UpdateSettings(runtime.Settings with
        {
            Profiles = updated
        });
        LoadControls();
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
        status.Text = s.State switch
        {
            EngineState.Stopped => "Ready when you are",
            EngineState.Paused => "Taking a pause",
            EngineState.Moving => "A little movement",
            EngineState.Error => "Let’s fix this",
            _ => "Session active"
        };
        detail.Text = s.Message;

        bool running = s.State is not (EngineState.Stopped or EngineState.Error);
        start.Content = running ? "Stop session" : "Start session";
        miniStart.Content = running ? "Stop" : "Start";
        pause5Button.IsEnabled = running;
        resumeButton.IsEnabled = running && runtime.IsManuallyPaused;
        miniStatus.Text = s.State.ToString();
        miniDetail.Text = s.Message;
        start.Background = new SolidColorBrush(running
            ? ColorHelper.FromArgb(255, 247, 118, 131)
            : ColorHelper.FromArgb(255, 67, 232, 175));
        start.Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 9, 20, 17));

        pulses.Text = s.Pulses.ToString(CultureInfo.CurrentCulture);
        DateTime? scheduleEndsAt = running ? runtime.ScheduleEnd : null;
        DateTime nowLocal = DateTime.Now;
        remaining.Text = s.RemainingSeconds > 0
            ? TimeSpan.FromSeconds(s.RemainingSeconds).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : scheduleEndsAt is { } endsAt && endsAt > nowLocal
                ? (endsAt - nowLocal).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
                : running ? "Unlimited" : "—";
        power.Text = s.DisplayActive ? "System + display" : s.PowerActive ? "System awake" : "Off";
        next.Text = s.State == EngineState.Moving ? "Moving" : s.NextSeconds > 0 ? $"{s.NextSeconds:0.0}s" : "—";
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
            log.ItemsSource = events.Reverse().ToArray();
            lastLog = newest;
        }
    }

    private void ShowPage(string name)
    {
        activePage = name;
        host.ChildrenTransitions = AnimationsEnabled()
            ? new TransitionCollection { new EntranceThemeTransition { IsStaggeringEnabled = false } }
            : null;
        host.Children.Clear();
        host.Children.Add(pages[name]);
        Reflow();
        if (name == "Diagnostics")
        {
            RefreshDiagnosticsLog();
        }

        if (name == "Motion" && !inTray && AnimationsEnabled())
        {
            previewTimer.Start();
        }
        else
        {
            previewTimer.Stop();
        }

        DrawPreview();
    }

    private void Reflow()
    {
        if (AppRoot.ActualWidth <= 0)
        {
            return;
        }

        navigation.PaneDisplayMode = AppRoot.ActualWidth < 900
            ? NavigationViewPaneDisplayMode.LeftCompact
            : NavigationViewPaneDisplayMode.Left;
        if (navigation.PaneFooter is FrameworkElement footer)
        {
            footer.Visibility = AppRoot.ActualWidth < 900 ? Visibility.Collapsed : Visibility.Visible;
        }

        bool narrow = AppRoot.ActualWidth < 850;
        foreach (var row in flexibleRows)
        {
            row.Orientation = narrow && !compact ? Orientation.Vertical : Orientation.Horizontal;
        }

        if (metricGrid != null)
        {
            int count = narrow ? 2 : 4;
            metricGrid.ColumnDefinitions.Clear();
            metricGrid.RowDefinitions.Clear();
            for (int c = 0; c < count; c++)
            {
                metricGrid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            for (int r = 0; r < 4 / count; r++)
            {
                metricGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (int i = 0; i < metricGrid.Children.Count; i++)
            {
                Grid.SetColumn((FrameworkElement)metricGrid.Children[i], i % count);
                Grid.SetRow((FrameworkElement)metricGrid.Children[i], i / count);
            }
        }

        if (motionGrid != null)
        {
            int columns = narrow ? 1 : 2;
            motionGrid.ColumnDefinitions.Clear();
            motionGrid.RowDefinitions.Clear();
            for (int c = 0; c < columns; c++)
            {
                motionGrid.ColumnDefinitions.Add(new ColumnDefinition());
            }

            for (int r = 0; r < (motionInputs.Length + columns - 1) / columns; r++)
            {
                motionGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (int i = 0; i < motionInputs.Length; i++)
            {
                Grid.SetColumn(motionInputs[i], i % columns);
                Grid.SetRow(motionInputs[i], i / columns);
            }
        }
    }

    private bool AnimationsEnabled() =>
        runtime.Settings.Animation == "Full" ||
        (runtime.Settings.Animation == "System" && systemUi.AnimationsEnabled);

    private void DrawPreview()
    {
        if (inTray || compact || activePage != "Motion")
        {
            return;
        }

        double width = Math.Max(250, preview.ActualWidth);
        double height = 230;
        double cx = width / 2;
        double cy = height / 2;

        var p = SelectedEnum(pattern, MotionPattern.Bezier);
        var points = Enumerable.Range(0, 201)
            .Select(i => MotionPath.SampleContinuous(p, i / 200.0, 100))
            .ToArray();

        double minX = points.Min(v => v.X);
        double maxX = points.Max(v => v.X);
        double minY = points.Min(v => v.Y);
        double maxY = points.Max(v => v.Y);
        double scale = Math.Min((width - 70) / Math.Max(1, maxX - minX), (height - 50) / Math.Max(1, maxY - minY));
        scale = Math.Min(scale, 70);

        double offsetX = cx - (minX + maxX) * 0.5 * scale;
        double offsetY = cy - (minY + maxY) * 0.5 * scale;

        previewPath.Points.Clear();
        foreach (var point in points)
        {
            previewPath.Points.Add(new Point(offsetX + point.X * scale, offsetY + point.Y * scale));
        }

        double progress = AnimationsEnabled()
            ? (previewClock.Elapsed.TotalSeconds / Math.Max(0.15, double.IsFinite(motionSeconds.Value) ? motionSeconds.Value : 1.2)) % 1
            : 0.25;
        var dot = MotionPath.SampleContinuous(p, 0.5 - 0.5 * Math.Cos(Math.PI * progress), 100);
        Canvas.SetLeft(previewDot, offsetX + dot.X * scale - 5);
        Canvas.SetTop(previewDot, offsetY + dot.Y * scale - 5);
    }

    private void ApplyAppearance()
    {
        AppRoot.RequestedTheme = runtime.Settings.Theme switch
        {
            "Dark" => ElementTheme.Dark,
            "Light" => ElementTheme.Light,
            _ => ElementTheme.Default
        };
        navigation.IsPaneToggleButtonVisible = true;
        ApplyColors();
        if (activePage == "Motion" && AnimationsEnabled() && !inTray)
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
        bool dark = AppRoot.ActualTheme == ElementTheme.Dark;
        AppRoot.Background = new SolidColorBrush(dark
            ? ColorHelper.FromArgb(255, 11, 16, 23)
            : ColorHelper.FromArgb(255, 246, 248, 250));
        foreach (var card in cards)
        {
            card.Background = new SolidColorBrush(dark
                ? ColorHelper.FromArgb(255, 19, 27, 37)
                : Colors.White);
            card.BorderBrush = new SolidColorBrush(dark
                ? ColorHelper.FromArgb(255, 35, 48, 61)
                : ColorHelper.FromArgb(255, 225, 231, 236));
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
        if (activePage == "Motion" && AnimationsEnabled())
        {
            previewTimer.Start();
        }
    }

    private void SetCompact(bool value)
    {
        compact = value;
        navigation.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        mini.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        SizeWindowForDisplay(value);
        if (value)
        {
            previewTimer.Stop();
        }
        else if (activePage == "Motion" && AnimationsEnabled())
        {
            previewTimer.Start();
        }
    }

    private void SizeWindowForDisplay(bool isCompact)
    {
        double scale = Math.Max(96u, GetDpiForWindow(hwnd)) / 96d;
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int margin = (int)Math.Round(16 * scale);
        int width = Math.Min((int)Math.Round((isCompact ? 480 : 1100) * scale), Math.Max(1, work.Width - 2 * margin));
        int height = Math.Min((int)Math.Round((isCompact ? 210 : 800) * scale), Math.Max(1, work.Height - 2 * margin));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min(width, (int)Math.Round((isCompact ? 420 : 640) * scale));
            presenter.PreferredMinimumHeight = Math.Min(height, (int)Math.Round((isCompact ? 210 : 480) * scale));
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
            navigation.SelectedItem = navigation.MenuItems[0];
        });
    }

    private void RenderSchedules()
    {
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
        scheduleList.Children.Clear();
        if (runtime.Settings.Schedules.Count == 0)
        {
            var emptyCard = Card(Column(
                Text("Your time is yours.", 20, true),
                Text("Add a work window or a scheduled break. Nothing starts until you enable a rule.", 13)));
            scheduleCards.Add(emptyCard);
            scheduleList.Children.Add(emptyCard);
            ApplyColors();
            Reflow();
            return;
        }

        foreach (var rule in runtime.Settings.Schedules)
        {
            var enabled = new ToggleSwitch { Header = rule.Name, IsOn = rule.Enabled };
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

            string summary = $"{rule.Start} – {rule.End} · {(rule.IsBreak ? "Break" : "Session")} · {string.Join(", ", rule.Days.Select(d => d.ToString()[..3]))}";
            var actionRow = Row(
                Button("Edit", () => _ = EditSchedule(rule.IsBreak, rule)),
                Button("Remove rule", () =>
                {
                    ChangeSettings(runtime.Settings with
                    {
                        Schedules = runtime.Settings.Schedules.Where(r => r.Id != rule.Id).ToList()
                    });
                    RenderSchedules();
                }));
            scheduleRows.Add(actionRow);

            var ruleCard = Card(Column(
                enabled,
                Text(summary, 13),
                actionRow));
            scheduleCards.Add(ruleCard);
            scheduleList.Children.Add(ruleCard);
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

        var content = Column(name, startPicker, endPicker, Text("Weekdays", 12, true));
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

        if (workArea.Height >= 840 * scale && AppRoot.ActualHeight < 700)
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

        // Populate realistic schedule items in the isolated smoke database for showcase screenshots.
        initializing = true;
        runtime.UpdateSettings(runtime.Settings with
        {
            Theme = "Dark",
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
                AppWindow.Resize(new SizeInt32(1100, 800));
                AppRoot.RequestedTheme = ElementTheme.Light;
                ApplyColors();
            }
            else if (capture.Name == "compact")
            {
                AppRoot.RequestedTheme = ElementTheme.Dark;
                ApplyColors();
                SetCompact(true);
            }

            navigation.SelectedItem = navigation.MenuItems.Cast<NavigationViewItem>().First(i => i.Tag.ToString() == capture.Page);
            await Task.Delay(300);
            if (capture.Page == "Motion")
            {
                DrawPreview();
                await Task.Delay(120);
            }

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
