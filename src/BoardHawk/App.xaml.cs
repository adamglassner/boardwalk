using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using BoardHawk.Services;

namespace BoardHawk;

public partial class App : Application
{
    /// <summary>Set by "--self-test &lt;output.txt&gt; [screenshot folder]" (used by the build to test BoardHawk).</summary>
    public static string SelfTestOutput { get; private set; }
    public static string SelfTestShots { get; private set; }
    public static bool IsSelfTest => SelfTestOutput != null;
    internal static string MainWindowTestName = "(starting)";

    public static string Version =>
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;

        int st = Array.FindIndex(e.Args, a => a.Equals("--self-test", StringComparison.OrdinalIgnoreCase));
        if (st >= 0)
        {
            SelfTestOutput = st + 1 < e.Args.Length ? Path.GetFullPath(e.Args[st + 1]) : Path.Combine(Path.GetTempPath(), "boardhawk-selftest.txt");
            SelfTestShots = st + 2 < e.Args.Length ? Path.GetFullPath(e.Args[st + 2]) : null;
            // Never touch the real settings or boards while testing.
            var temp = Path.Combine(Path.GetTempPath(), "BoardHawkSelfTest-" + Guid.NewGuid().ToString("N")[..8]);
            SettingsService.Folder = temp;
            BoardStore.Folder = temp;
        }

        bool startHidden = e.Args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        if (!IsSelfTest && !ClaimSingleInstance())
        {
            Shutdown();
            return;
        }

        if (!IsSelfTest) MoveOldBoardwalkData();
        if (!IsSelfTest) MoveOldData();
        SettingsService.Load();
        ThemeManager.Apply(SettingsService.Current);
        SettingsService.Changed += () => ThemeManager.Apply(SettingsService.Current);

        BoardStore.Load();
        if (!IsSelfTest) BoardStore.CleanUpAttachments();
        SyncEngine.Start(timers: !IsSelfTest);

        var win = new MainWindow();
        MainWindow = win;
        if (!IsSelfTest)
        {
            ReminderService.OpenRequested += week => win.BringToFront(week);
            ReminderService.ExitRequested += win.ExitApp;
            ReminderService.Start();
        }
        // Started with Windows: stay in the notification area until opened.
        if (!(startHidden && SettingsService.Current.CloseToTray)) win.Show();
    }

    /// <summary>BoardHawk used to be called Boardwalk: bring its boards and settings across once.</summary>
    private static void MoveOldBoardwalkData()
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var old = Path.Combine(appData, "Boardwalk");
            if (Directory.Exists(old) && !Directory.Exists(BoardStore.Folder)) Directory.Move(old, BoardStore.Folder);
            using var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (run?.GetValue("Boardwalk") != null)
            {
                run.DeleteValue("Boardwalk", false);
                if (Environment.ProcessPath is string exe) run.SetValue("BoardHawk", $"\"{exe}\" --tray");
            }
        }
        catch { }
    }

    /// <summary>BoardHawk was called Boardwalk up to 1.1.1: move its boards and settings to the new folder once.</summary>
    private static void MoveOldData()
    {
        try
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var oldFolder = Path.Combine(appData, "Boardwalk");
            if (Directory.Exists(oldFolder) && !Directory.Exists(BoardStore.Folder)) Directory.Move(oldFolder, BoardStore.Folder);
            using var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (run?.GetValue("Boardwalk") != null)
            {
                run.DeleteValue("Boardwalk", false);
                if (Environment.ProcessPath is string exe) run.SetValue("BoardHawk", $"\"{exe}\" --tray");
            }
        }
        catch { }
    }

    private static Mutex _instanceMutex;
    private static EventWaitHandle _showSignal;

    /// <summary>
    /// Only one BoardHawk runs at a time (it may be in the notification area). A second start
    /// asks the first to show its window, then exits.
    /// </summary>
    private bool ClaimSingleInstance()
    {
        var name = "BoardHawk-" + Environment.UserName;
        _instanceMutex = new Mutex(true, name, out bool first);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-show", out _);
        if (!first)
        {
            _showSignal.Set();
            return false;
        }
        var t = new Thread(() =>
        {
            while (true)
            {
                _showSignal.WaitOne();
                Dispatcher.BeginInvoke(new Action(() => (MainWindow as MainWindow)?.BringToFront(false)));
            }
        }) { IsBackground = true, Name = "BoardHawk show signal" };
        t.Start();
        return true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ReminderService.Stop();
        try { _instanceMutex?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Exception is ResourceReferenceKeyNotFoundException rk)
        {
            if (IsSelfTest)
            {
                try { File.AppendAllText(SelfTestOutput, $"FAIL missing resource '{rk.Key}' during \"{MainWindowTestName}\"\r\n"); } catch { }
            }
            e.Handled = true;
            return;
        }
        if (IsSelfTest)
        {
            try { File.AppendAllText(SelfTestOutput, $"FAIL unhandled exception during \"{MainWindowTestName}\": {e.Exception}\r\n"); } catch { }
            e.Handled = true;
            Environment.Exit(99);
            return;
        }
        // Boards are saved after every change, so make one last attempt and report the problem.
        try { BoardStore.Save(); } catch { }
        try
        {
            Directory.CreateDirectory(SettingsService.Folder);
            File.AppendAllText(Path.Combine(SettingsService.Folder, "error.log"), $"[{DateTime.Now:u}] {e.Exception}\r\n\r\n");
        }
        catch { }
        Dialogs.MessageDialog.Show(MainWindow, "Something went wrong",
            "BoardHawk hit an unexpected error. Your boards were saved.\n\n" + e.Exception.Message, Dialogs.MessageDialog.Kind.Error);
        e.Handled = true;
    }
}
