using Microsoft.UI.Xaml;

namespace PulseJiggler.App;

public partial class App : Application
{
    private Mutex? mutex;
    private EventWaitHandle? restore;
    private MainWindow? window;
    private string? isolatedDataDir;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            try
            {
                window?.EmergencyStop();
            }
            catch
            {
                // Best-effort power-request release on unhandled crash.
            }

            try
            {
                string dir = isolatedDataDir ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PulseJiggler");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"), $"{DateTimeOffset.Now:O}\n{e.Exception}\n");
            }
            catch
            {
                // Best-effort diagnostics logging.
            }
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        string[] cli = Environment.GetCommandLineArgs();
        bool smoke = cli.Contains("--smoke-test") || cli.Contains("--test");

        string instanceName = smoke ? @"Local\PulseJiggler.Smoke" : @"Local\PulseJiggler.Instance";
        string restoreName = smoke ? @"Local\PulseJiggler.SmokeRestore" : @"Local\PulseJiggler.Restore";

        mutex = new Mutex(true, instanceName, out bool created);
        restore = new EventWaitHandle(false, EventResetMode.AutoReset, restoreName);

        if (!created)
        {
            restore.Set();
            restore.Dispose();
            mutex.Dispose();
            Exit();
            return;
        }

        if (smoke)
        {
            isolatedDataDir = Path.Combine(Path.GetTempPath(), "PulseJiggler-Smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(isolatedDataDir);
        }

        window = new MainWindow(restore, isolatedDataDir, smoke);
        window.Activate();

        if (!smoke && cli.Contains("--minimized"))
        {
            window.HideToTray();
        }

        window.Closed += (_, _) =>
        {
            restore.Dispose();
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }

            mutex.Dispose();

            if (isolatedDataDir != null && Directory.Exists(isolatedDataDir))
            {
                try
                {
                    Directory.Delete(isolatedDataDir, true);
                }
                catch
                {
                    // Temporary directory will be cleaned by the OS if handles flush slightly later.
                }
            }
        };
    }
}
