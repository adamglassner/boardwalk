using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BoardHawk.Dialogs;
using BoardHawk.Services;

namespace BoardHawk.Pages;

/// <summary>Settings, as a page of cards (like Sumthing and WillowWallet). Every change applies straight away.</summary>
public sealed class SettingsPage : UserControl
{
    private readonly MainWindow _main;
    private readonly StackPanel _root = new() { MaxWidth = 920, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly WrapPanel _accents = new();

    public SettingsPage(MainWindow main)
    {
        _main = main;
        Content = _root;
        Build();
        ThemeManager.ThemeChanged += BuildAccents;
        Unloaded += (_, _) => ThemeManager.ThemeChanged -= BuildAccents;
        Loaded += (_, _) => { ThemeManager.ThemeChanged -= BuildAccents; ThemeManager.ThemeChanged += BuildAccents; };
    }

    private void Build()
    {
        var s = SettingsService.Current;
        _root.Children.Add(Ui.Header("", "Settings", "Appearance, reminders, GitHub, your boards and what's new."));

        // ---------- Appearance ----------
        var look = new StackPanel();
        look.Children.Add(Ui.Section("Theme", 0));
        var themes = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -10, 0) };
        foreach (var (mode, title, text) in new[] { (ThemeMode.System, "Follow Windows", "Light or dark, as Windows is"), (ThemeMode.Light, "Light", "Always light"), (ThemeMode.Dark, "Dark", "Always dark") })
        {
            var m = mode;
            themes.Children.Add(Ui.ChoiceTile("theme", title, text, s.Theme == mode, () => { s.Theme = m; SettingsService.Commit(); }));
        }
        look.Children.Add(themes);
        look.Children.Add(Ui.Section("Accent colour"));
        look.Children.Add(_accents);
        BuildAccents();
        look.Children.Add(Ui.Section("Column width"));
        var widths = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -10, 0) };
        int current = s.ColumnWidth < 270 ? 0 : s.ColumnWidth > 310 ? 2 : 1;
        foreach (var (i, title, text, px) in new[] { (0, "Narrow", "More columns on screen", 250.0), (1, "Normal", "A good fit for most cards", 290.0), (2, "Wide", "Room for longer titles", 340.0) })
        {
            var w = px;
            widths.Children.Add(Ui.ChoiceTile("width", title, text, current == i, () => { s.ColumnWidth = w; SettingsService.Commit(); }));
        }
        look.Children.Add(widths);
        look.Children.Add(Ui.Section("Cards"));
        look.Children.Add(Check("Compact cards (titles and labels only)", s.CompactCards, v => s.CompactCards = v));
        look.Children.Add(Check("Show the start of a card's notes on the card", s.ShowNotesPreview, v => s.ShowNotesPreview = v));
        _root.Children.Add(Ui.Card(look, "Appearance"));

        // ---------- Sync ----------
        var sync = new DockPanel();
        var open = Ui.Primary("", SyncEngine.IsConnected ? "Open Sync & Devices" : "Set up sync", () => _main.ShowSync());
        DockPanel.SetDock(open, Dock.Right);
        open.VerticalAlignment = VerticalAlignment.Center;
        sync.Children.Add(open);
        var syncTile = Ui.IconTile("", 44);
        DockPanel.SetDock(syncTile, Dock.Left);
        sync.Children.Add(syncTile);
        var syncText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        syncText.Children.Add(Ui.Text(SyncEngine.IsConnected ? $"{SyncEngine.StatusText} · {SyncEngine.Settings.Username} on {SyncEngine.Settings.ServerName}" : "Boards are saved on this PC only", 14, bold: true));
        syncText.Children.Add(Ui.Muted("Sync keeps your boards the same on every PC, through a BoardHawk Server you run yourself. Everything is encrypted on this PC before it's sent."));
        sync.Children.Add(syncText);
        _root.Children.Add(Ui.Card(sync, "Sync"));

        // ---------- Reminders ----------
        var rem = new StackPanel();
        rem.Children.Add(Check("Remind me about cards due today or overdue", s.RemindersOn, v => s.RemindersOn = v));
        var timeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(28, 2, 0, 10) };
        timeRow.Children.Add(new TextBlock { Text = "Once a day, from", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        var hour = new ComboBox { Width = 130 };
        for (int h = 0; h < 24; h++) hour.Items.Add(DateTime.Today.AddHours(h).ToString("h:mm tt"));
        hour.SelectedIndex = s.ReminderHour;
        hour.SelectionChanged += (_, _) => { s.ReminderHour = Math.Max(0, hour.SelectedIndex); s.LastReminderDay = ""; SettingsService.Commit(); };
        timeRow.Children.Add(hour);
        rem.Children.Add(timeRow);
        rem.Children.Add(Check("Keep BoardHawk running in the notification area when its window is closed", s.CloseToTray, v => s.CloseToTray = v));
        rem.Children.Add(Check("Start BoardHawk when Windows starts (in the notification area)", s.StartWithWindows, v => { s.StartWithWindows = v; if (v) s.CloseToTray = true; }));
        rem.Children.Add(Ui.Muted("Reminders appear as Windows notifications while BoardHawk is running. Keep it in the notification area to get them with the window closed.", 12.5).Also(t => t.Margin = new Thickness(0, 6, 0, 12)));
        rem.Children.Add(Ui.Ghost("", "Show today's reminder now", () =>
        {
            if (ReminderService.ReminderText(out _) == null) _main.Toast("Nothing is due today or overdue.");
            else ReminderService.CheckReminder(force: true);
        }));
        _root.Children.Add(Ui.Card(rem, "Reminders"));

        // ---------- GitHub ----------
        var gh = new StackPanel();
        gh.Children.Add(Ui.Muted("Public repositories work without a token. To import issues from private repositories, or to close issues when cards are completed, add a fine-grained personal access token with Issues: Read and write.").Also(t => t.Margin = new Thickness(0, 0, 0, 10)));
        var tokenStatus = new TextBlock { Margin = new Thickness(0, 0, 0, 8), FontWeight = FontWeights.SemiBold };
        void ShowTokenStatus() => tokenStatus.Text = SettingsService.GitHubToken.Length > 0 ? "✓ A token is saved (encrypted for your Windows account)" : "No token saved";
        ShowTokenStatus();
        gh.Children.Add(tokenStatus);
        var tokenRow = new DockPanel();
        var tokenBox = new PasswordBox { ToolTip = "Paste the token here", Padding = new Thickness(10, 9, 10, 9) };
        var removeToken = Ui.Ghost(null, "Remove", () => { SettingsService.GitHubToken = ""; ShowTokenStatus(); }).Also(b => b.Margin = new Thickness(8, 0, 0, 0));
        var saveToken = Ui.Primary(null, "Save token", () => { if (tokenBox.Password.Trim().Length == 0) return; SettingsService.GitHubToken = tokenBox.Password; tokenBox.Clear(); ShowTokenStatus(); }).Also(b => b.Margin = new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(removeToken, Dock.Right);
        DockPanel.SetDock(saveToken, Dock.Right);
        tokenRow.Children.Add(removeToken);
        tokenRow.Children.Add(saveToken);
        tokenRow.Children.Add(tokenBox);
        gh.Children.Add(tokenRow);
        gh.Children.Add(Ui.Link("Make a token on GitHub", () => CardDialog.OpenUrl("https://github.com/settings/personal-access-tokens/new")).Also(b => b.Margin = new Thickness(0, 12, 0, 0)));
        _root.Children.Add(Ui.Card(gh, "GitHub"));

        // ---------- Your boards ----------
        var data = new StackPanel();
        data.Children.Add(Check("Ask before deleting a card, column or board", s.ConfirmDeletes, v => s.ConfirmDeletes = v));
        data.Children.Add(Ui.Muted("Undo (Ctrl+Z) brings back anything deleted since BoardHawk started.", 12.5).Also(t => t.Margin = new Thickness(28, 0, 0, 12)));
        data.Children.Add(Ui.Muted($"Boards are saved on this PC after every change, in {BoardStore.Folder}. The previous version is kept as boards.json.bak."));
        var dataRow = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        dataRow.Children.Add(Ui.Ghost("", "Open folder", () =>
        {
            Directory.CreateDirectory(BoardStore.Folder);
            try { Process.Start(new ProcessStartInfo(BoardStore.Folder) { UseShellExecute = true }); } catch { }
        }).Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        dataRow.Children.Add(Ui.Ghost("", "Back up all boards…", ExportAll).Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        dataRow.Children.Add(Ui.Ghost("", "Import boards…", Import).Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        data.Children.Add(dataRow);
        _root.Children.Add(Ui.Card(data, "Your boards"));

        // ---------- About ----------
        var about = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new Image
        {
            Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/boardhawk-256.png")),
            Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 0),
        });
        var aboutText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        aboutText.Children.Add(new TextBlock { Text = "BoardHawk " + App.Version, FontWeight = FontWeights.SemiBold, FontSize = 16 });
        aboutText.Children.Add(Ui.Muted("Kanban boards for Windows 10 and 11 · © 2026 Bytehawk Studio"));
        head.Children.Add(aboutText);
        about.Children.Add(head);
        about.Children.Add(Ui.Section("What's new", 0));
        about.Children.Add(new TextBox
        {
            Text = WhatsNew(), IsReadOnly = true, Height = 170, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(10, 8, 10, 8),
            VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });
        about.Children.Add(Ui.Muted("Keyboard: Ctrl+Shift+N new board · Ctrl+N add a card · Ctrl+Z / Ctrl+Y undo / redo · Ctrl+F search · Ctrl+Shift+W My week · Ctrl+Tab next board · F2 rename · Ctrl+, Settings", 12.5).Also(t => t.Margin = new Thickness(0, 12, 0, 0)));
        _root.Children.Add(Ui.Card(about, "About"));
    }

    private void BuildAccents()
    {
        var s = SettingsService.Current;
        _accents.Children.Clear();
        foreach (var a in ThemeManager.Accents)
        {
            var acc = a;
            bool on = s.Accent == a.Name;
            var sp = new StackPanel();
            sp.Children.Add(new Border { Height = 28, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(ThemeManager.IsDark ? a.Dark : a.Light) });
            sp.Children.Add(new TextBlock { Text = a.Name, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0), FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal });
            var tile = new Border { Width = 112, Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.5), Cursor = System.Windows.Input.Cursors.Hand, Child = sp, ToolTip = a.Name };
            tile.SetResourceReference(Border.BackgroundProperty, on ? "AccentSoft" : "CardBg");
            tile.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "ControlBorder");
            tile.MouseLeftButtonUp += (_, _) => { s.Accent = acc.Name; SettingsService.Commit(); };
            _accents.Children.Add(tile);
        }
    }

    private static CheckBox Check(string text, bool value, Action<bool> set)
    {
        var cb = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0, 2, 0, 8) };
        cb.Checked += (_, _) => { set(true); SettingsService.Commit(); };
        cb.Unchecked += (_, _) => { set(false); SettingsService.Commit(); };
        return cb;
    }

    private void ExportAll()
    {
        var owner = Window.GetWindow(this);
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "BoardHawk boards (*.json)|*.json", FileName = $"BoardHawk backup {DateTime.Now:yyyy-MM-dd}.json" };
        if (dlg.ShowDialog(owner) != true) return;
        try
        {
            BoardStore.Save();
            File.Copy(BoardStore.FilePath, dlg.FileName, true);
            _main.Toast($"Saved {BoardStore.Boards.Count} board{(BoardStore.Boards.Count == 1 ? "" : "s")} to {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex) { MessageDialog.Show(owner, "Back up", "Couldn't save the backup.\n\n" + ex.Message, MessageDialog.Kind.Error); }
    }

    private void Import()
    {
        var owner = Window.GetWindow(this);
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "BoardHawk boards (*.json)|*.json" };
        if (dlg.ShowDialog(owner) != true) return;
        try
        {
            var added = BoardStore.ImportBoards(dlg.FileName);
            if (added.Count > 0) _main.RefreshBoardList(added.FirstOrDefault());
            _main.Toast(added.Count == 0 ? "That file has no boards in it." : $"Added {added.Count} board{(added.Count == 1 ? "" : "s")}.");
        }
        catch (Exception ex) { MessageDialog.Show(owner, "Import", "That file couldn't be read as BoardHawk boards.\n\n" + ex.Message, MessageDialog.Kind.Error); }
    }

    internal static string WhatsNew()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CHANGELOG.md");
            if (stream == null) return "";
            var lines = new StreamReader(stream).ReadToEnd().Replace("\r", "").Split('\n');
            int start = Array.FindIndex(lines, l => l.StartsWith("## "));
            if (start < 0) return "";
            var section = new List<string> { lines[start][3..] };
            for (int i = start + 1; i < lines.Length && !lines[i].StartsWith("## "); i++) section.Add(lines[i].Replace("**", "").Replace("### ", ""));
            return string.Join("\n", section).Trim();
        }
        catch { return ""; }
    }
}
