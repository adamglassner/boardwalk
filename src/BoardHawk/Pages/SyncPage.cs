using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using BoardHawk.Dialogs;
using BoardHawk.Services;
using BoardHawk.Sync;

namespace BoardHawk.Pages;

/// <summary>
/// Sync & Devices: connect this PC to a BoardHawk Server (sign in or create an account), see sync status and the
/// PCs on the account. Without a server, BoardHawk keeps everything on this PC as before.
/// </summary>
public sealed class SyncPage : UserControl
{
    // Kept between rebuilds so typing isn't lost
    private static string _url = "", _user = "", _invite = "";
    private static bool _create;
    /// <summary>A PC that already has boards: upload them (combined with the server's), or switch to the server's.</summary>
    private static bool _upload = true;
    private static ServerInfo _checked;
    private static AccountResponse _account;
    private static DateTime _accountAt;
    private string _error;
    private bool _busy;
    private readonly MainWindow _main;
    private readonly StackPanel _root = new();

    public const string ServerReleases = "https://github.com/adamglassner/boardwalk/releases?q=server-v";

    public SyncPage(MainWindow main)
    {
        _main = main;
        Content = _root;
        Loaded += (_, _) => { SyncEngine.StatusChanged += OnSync; Rebuild(); };
        Unloaded += (_, _) => SyncEngine.StatusChanged -= OnSync;
        Rebuild();
    }

    private void OnSync() => Dispatcher.BeginInvoke(new Action(Rebuild));

    public void Rebuild()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Header("", "Sync & Devices", "Keep your boards the same on every PC you use, with a BoardHawk Server you run yourself."));
        if (SyncEngine.IsConnected) BuildConnected();
        else BuildConnect();
    }

    // ---------------- not connected ----------------

    private void BuildConnect()
    {
        var s = SyncEngine.Settings;
        bool signedOut = SyncEngine.Status == SyncEngine.State.SignedOut && s != null;
        if (signedOut)
        {
            _url = s.ServerUrl;
            _user = s.Username;
            _create = false;
        }

        var cols = Ui.Columns(1.25, 0.06, 1);
        var form = new StackPanel();
        if (signedOut) form.Children.Add(Ui.Banner("", SyncEngine.Problem ?? "Sign in again to keep syncing.", danger: true));

        form.Children.Add(Label("Server address"));
        var urlRow = new DockPanel();
        var check = Ui.Ghost("", "Check", () => _ = CheckServer());
        check.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(check, Dock.Right);
        urlRow.Children.Add(check);
        var url = new TextBox { Text = _url, IsEnabled = !signedOut, Padding = new Thickness(10, 9, 10, 9) };
        System.Windows.Automation.AutomationProperties.SetName(url, "Server address");
        url.TextChanged += (_, _) => { _url = url.Text; _checked = null; };
        urlRow.Children.Add(url);
        form.Children.Add(urlRow);
        form.Children.Add(Hint(_checked != null
            ? $"✓ {_checked.Name} · version {_checked.Version}" + (_checked.Syncing ? "" : " · syncing is stopped right now") + (_checked.OpenSignup ? " · anyone can sign up" : " · sign-up needs an invite code")
            : $"The address of your BoardHawk Server, like http://192.168.1.20:{BoardHawk.Sync.Protocol.DefaultPort}. The person who runs it can tell you."));

        if (!signedOut)
        {
            var mode = new WrapPanel { Margin = new Thickness(0, 16, 0, 4) };
            mode.Children.Add(Ui.ChoiceTile("syncmode", "Sign in", null, !_create, () => { _create = false; Rebuild(); }));
            mode.Children.Add(Ui.ChoiceTile("syncmode", "Create an account", null, _create, () => { _create = true; Rebuild(); }));
            form.Children.Add(mode);
        }

        form.Children.Add(Label("Username"));
        var user = new TextBox { Text = _user, IsEnabled = !signedOut, Padding = new Thickness(10, 9, 10, 9) };
        System.Windows.Automation.AutomationProperties.SetName(user, "Username");
        user.TextChanged += (_, _) => _user = user.Text;
        form.Children.Add(user);
        if (_create) form.Children.Add(Hint("3 to 32 letters, numbers, dots, dashes or underscores."));

        form.Children.Add(Label("Password"));
        var pass = new PasswordBox { Padding = new Thickness(10, 9, 10, 9) };
        System.Windows.Automation.AutomationProperties.SetName(pass, "Password");
        form.Children.Add(pass);
        PasswordBox confirm = null;
        TextBox invite = null;
        if (_create)
        {
            form.Children.Add(Hint("At least 8 characters. It encrypts your boards, so nobody else (not even the server's admin) can read them."));
            form.Children.Add(Label("Type it again"));
            confirm = new PasswordBox { Padding = new Thickness(10, 9, 10, 9) };
            form.Children.Add(confirm);
            form.Children.Add(Label("Invite code"));
            invite = new TextBox { Text = _invite, CharacterCasing = CharacterCasing.Upper, Padding = new Thickness(10, 9, 10, 9) };
            invite.TextChanged += (_, _) => _invite = invite.Text;
            form.Children.Add(invite);
            form.Children.Add(Hint(_checked?.OpenSignup == true ? "Not needed on this server." : "Ask the person who runs the server for one."));
        }

        // Already using BoardHawk on this PC: say what happens to its boards, and let them choose
        int local = BoardStore.Boards.Count;
        if (!signedOut && local > 0)
        {
            form.Children.Add(Label("Your boards on this PC"));
            form.Children.Add(Ui.ChoiceTile("upload", "Upload them to the server (recommended)",
                $"All {local} board{(local == 1 ? "" : "s")} and their attachments are encrypted and copied to your account, and stay on this PC. If the account already has boards from another PC, the two are combined.",
                _upload, () => { _upload = true; Rebuild(); }).Also(r => r.HorizontalAlignment = HorizontalAlignment.Stretch));
            form.Children.Add(Ui.ChoiceTile("upload", "Don't upload them",
                "This PC switches to your account's boards on the server. A copy of what's here now is saved to Documents\\BoardHawk backups first.",
                !_upload, () => { _upload = false; Rebuild(); }).Also(r => r.HorizontalAlignment = HorizontalAlignment.Stretch));
        }

        if (_error != null) form.Children.Add(Ui.Banner("", _error, danger: true).Also(b => b.Margin = new Thickness(0, 12, 0, 0)));

        var go = Ui.Primary(_create ? "" : "", _busy ? (local > 0 && _upload && !signedOut ? $"Uploading {local} board{(local == 1 ? "" : "s")}…" : "Working…")
                : _create ? (local > 0 && _upload ? "Create account and upload" : "Create account and sync")
                : local > 0 && _upload && !signedOut ? "Sign in and upload" : "Sign in and sync",
            () => _ = Connect(pass.Password, confirm?.Password, invite?.Text));
        go.IsEnabled = !_busy;
        go.Margin = new Thickness(0, 18, 0, 0);
        form.Children.Add(go);
        pass.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter && !_create) _ = Connect(pass.Password, null, null); };

        var links = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        links.Children.Add(Ui.Link("Forgot your password?", () => _ = Recover()).Also(b => b.Margin = new Thickness(0, 0, 18, 0)));
        if (signedOut) links.Children.Add(Ui.Link("Stop syncing on this PC", () => _ = StopSyncing()));
        form.Children.Add(links);

        cols.Children.Add(Ui.Card(form, signedOut ? "Sign in again" : "Connect to a BoardHawk Server").At(0));
        cols.Children.Add(HowItWorks().At(2));
        _root.Children.Add(cols);
    }

    private static Border HowItWorks()
    {
        var panel = new StackPanel();
        foreach (var (glyph, title, text) in new[]
                 {
                     ("", "Your boards stay on this PC", "Sync adds a copy on your server. BoardHawk keeps working offline and catches up when it can reach the server."),
                     ("", "Encrypted before it leaves", "Your boards, cards, notes and attachments are locked with your password. The server stores them but can't read them."),
                     ("", "Every PC you use", "Sign in with the same account on your other PCs to see the same boards everywhere. Changes arrive within seconds."),
                     ("", "Your own server", "Run BoardHawk Server on a PC, a Raspberry Pi, a NAS or with Docker. Get it from Bytehawk Servers in the Bytehawk Studio Launcher, or from GitHub."),
                 })
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var tile = Ui.IconTile(glyph);
            DockPanel.SetDock(tile, Dock.Left);
            row.Children.Add(tile);
            var words = new StackPanel();
            words.Children.Add(Ui.Text(title, 14, bold: true));
            words.Children.Add(Ui.Muted(text).Also(t => t.Margin = new Thickness(0, 3, 0, 0)));
            row.Children.Add(words);
            panel.Children.Add(row);
        }
        panel.Children.Add(Ui.Ghost("", "Get BoardHawk Server", () => CardDialog.OpenUrl(ServerReleases)));
        return Ui.Card(panel, "How sync works");
    }

    private async Task CheckServer()
    {
        _error = null;
        try { _checked = await SyncEngine.CheckServerAsync(_url); }
        catch (SyncApiException e) { _checked = null; _error = e.Message; }
        catch (Exception e) when (e is UriFormatException or ArgumentException) { _checked = null; _error = "That doesn't look like a server address. Try something like http://192.168.1.20:" + BoardHawk.Sync.Protocol.DefaultPort; }
        Rebuild();
    }

    private async Task Connect(string password, string confirm, string invite)
    {
        _error = null;
        if (string.IsNullOrWhiteSpace(_url)) { _error = "Enter the server's address."; Rebuild(); return; }
        if (string.IsNullOrWhiteSpace(_user)) { _error = "Enter your username."; Rebuild(); return; }
        if (password.Length == 0) { _error = "Enter your password."; Rebuild(); return; }
        if (_create && password != confirm) { _error = "The two passwords don't match."; Rebuild(); return; }
        bool wasSignedOut = SyncEngine.Status == SyncEngine.State.SignedOut && SyncEngine.Settings != null;
        _busy = true;
        Rebuild();
        try
        {
            var (session, recovery) = await SyncEngine.ConnectAsync(_url, _user, password, _create, invite);
            if (recovery != null) new RecoveryKeyDialog(recovery) { Owner = Window.GetWindow(this) }.ShowDialog();
            await FirstSync(session.LatestSeq > 0, choseOnPage: !wasSignedOut);
            _invite = "";
        }
        catch (SyncApiException e) { _error = e.Message; }
        catch (Exception e) when (e is UriFormatException or ArgumentException) { _error = "That doesn't look like a server address."; }
        finally
        {
            _busy = false;
            Rebuild();
        }
    }

    private async Task FirstSync(bool serverHasBoards, bool choseOnPage)
    {
        bool serverOnly = false;
        int local = BoardStore.Boards.Count;
        string backup = null;
        if (local > 0 && choseOnPage) serverOnly = !_upload;
        else if (serverHasBoards && local > 0)
        {
            var choose = new SyncMergeDialog(local) { Owner = Window.GetWindow(this) };
            choose.ShowDialog();
            serverOnly = choose.UseServerOnly;
        }
        if (serverOnly && local > 0)
        {
            try { backup = SyncEngine.BackupBeforeSwitch(); }
            catch (Exception ex)
            {
                _error = $"Couldn't save a backup first ({ex.Message}), so nothing on this PC was changed. Choose \"Upload them\" or try again.";
                await SyncEngine.SignOutAsync();
                return;
            }
        }
        if (await SyncEngine.FirstSyncAsync(serverOnly))
        {
            _main.AfterSyncConnected();
            _main.Toast(serverOnly
                ? backup != null ? "Signed in. This PC now has your account's boards; the old ones are backed up in Documents\\BoardHawk backups." : "Signed in. This PC now has your account's boards."
                : local > 0 ? $"Uploaded {local} board{(local == 1 ? "" : "s")} to {SyncEngine.Settings?.ServerName ?? "your server"}. Changes now sync automatically."
                : "Signed in and synced. Changes now go to your other PCs automatically.");
        }
    }

    private async Task Recover()
    {
        if (string.IsNullOrWhiteSpace(_url)) { _error = "Enter the server's address first."; Rebuild(); return; }
        var dlg = new SyncRecoverDialog(_user) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;
        _error = null;
        _busy = true;
        Rebuild();
        try
        {
            var session = await SyncEngine.RecoverAsync(_url, dlg.Username, dlg.RecoveryKey, dlg.NewPassword);
            _main.Toast("New password set. Your other PCs need to sign in with it.");
            await FirstSync(session.LatestSeq > 0, choseOnPage: false);
        }
        catch (SyncApiException e) { _error = e.Message; }
        finally
        {
            _busy = false;
            Rebuild();
        }
    }

    // ---------------- connected ----------------

    private void BuildConnected()
    {
        var s = SyncEngine.Settings;
        var state = SyncEngine.Status;
        int pending = SyncEngine.PendingCount;
        bool ok = state is SyncEngine.State.Idle or SyncEngine.State.Syncing;
        _root.Children.Add(Ui.KpiRow(
            Ui.Kpi("Status", SyncEngine.StatusText, ok ? "Encrypted before upload" : SyncEngine.Problem, hero: true),
            Ui.Kpi("Server", s.ServerName, s.ServerUrl.TrimEnd('/')),
            Ui.Kpi("Waiting to sync", pending == 0 ? "Nothing" : $"{pending} board{(pending == 1 ? "" : "s")}", pending == 0 ? "Everything is on the server" : "Sent at the next sync"),
            Ui.Kpi("PCs", _account?.Devices.Count.ToString() ?? "…", "Signed in to " + s.Username)));

        var cols = Ui.Columns(1, 0.04, 1);
        var left = new StackPanel();
        var right = new StackPanel().At(2);
        cols.Children.Add(left);
        cols.Children.Add(right);

        var now = new StackPanel();
        if (!ok && SyncEngine.Problem != null) now.Children.Add(Ui.Banner(state == SyncEngine.State.Paused ? "" : "", SyncEngine.Problem, danger: state != SyncEngine.State.Paused));
        now.Children.Add(Ui.Muted(state == SyncEngine.State.Syncing ? "Syncing now…" :
            SyncEngine.LastSync is DateTime t ? $"Last synced {t:dddd, MMMM d} at {t:h:mm tt}. BoardHawk syncs a few seconds after each change and every minute while it's open." :
            "Not synced yet.").Also(x => x.Margin = new Thickness(0, 0, 0, 14)));
        var syncNow = Ui.Primary("", state == SyncEngine.State.Syncing ? "Syncing…" : "Sync now", async () =>
        {
            if (await SyncEngine.SyncNowAsync(manual: true)) _main.Toast("Synced");
            else if (SyncEngine.Problem != null) _main.Toast(SyncEngine.Problem);
        });
        syncNow.IsEnabled = state != SyncEngine.State.Syncing;
        now.Children.Add(syncNow);
        left.Children.Add(Ui.Card(now, "Sync"));

        var acct = new StackPanel();
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int r = 0;
        foreach (var (k, v) in new[] { ("Username", s.Username), ("Server", s.ServerUrl.TrimEnd('/')), ("This PC", Environment.MachineName),
                     ("On the server", _account == null ? "…" : $"{_account.Records} board{(_account.Records == 1 ? "" : "s")} · {Bytes(_account.FileBytes)} of attachments") })
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var key = Ui.Muted(k).Also(x => { x.Margin = new Thickness(0, 0, 18, 8); Grid.SetRow(x, r); });
            var val = Ui.Text(v).Also(x => { x.Margin = new Thickness(0, 0, 0, 8); Grid.SetRow(x, r); Grid.SetColumn(x, 1); });
            grid.Children.Add(key);
            grid.Children.Add(val);
            r++;
        }
        acct.Children.Add(grid);
        var buttons = new WrapPanel();
        buttons.Children.Add(Ui.Ghost("", "Change password", () => _ = ChangePassword()).Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        buttons.Children.Add(Ui.Ghost("", "Stop syncing on this PC", () => _ = StopSyncing()).Also(b => b.Margin = new Thickness(0, 0, 8, 8)));
        acct.Children.Add(buttons);
        left.Children.Add(Ui.Card(acct, "Account"));

        var devs = new StackPanel();
        if (_account == null) devs.Children.Add(Ui.Muted("Loading…"));
        else
        {
            bool first = true;
            foreach (var d in _account.Devices)
            {
                if (!first) devs.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 4, 0, 10) }.Also(b => b.SetResourceReference(Border.BackgroundProperty, "Divider")));
                first = false;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var tile = Ui.IconTile("");
                DockPanel.SetDock(tile, Dock.Left);
                row.Children.Add(tile);
                if (d.IsThisDevice)
                {
                    var pill = Ui.Pill("This PC", "Accent");
                    DockPanel.SetDock(pill, Dock.Right);
                    row.Children.Add(pill);
                }
                else
                {
                    string id = d.Id, name = d.Name;
                    var signOut = Ui.Link("Sign out", () => _ = SignOutDevice(id, name));
                    DockPanel.SetDock(signOut, Dock.Right);
                    row.Children.Add(signOut);
                }
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(Ui.Text(d.Name, 14, bold: true));
                words.Children.Add(Ui.Muted($"{d.Platform} · BoardHawk {d.AppVersion} · {(d.IsThisDevice ? "now" : SyncEngine.Ago(d.LastSeen.ToLocalTime()))}", 12.5));
                row.Children.Add(words);
                devs.Children.Add(row);
            }
            devs.Children.Add(Ui.Muted("To add another PC, install BoardHawk on it and sign in with the same server, username and password.", 12.5)
                .Also(t => t.Margin = new Thickness(0, 12, 0, 0)));
        }
        right.Children.Add(Ui.Card(devs, "PCs on this account"));
        right.Children.Add(HowItWorks());
        _root.Children.Add(cols);

        if (_account == null || DateTime.Now - _accountAt > TimeSpan.FromSeconds(30)) _ = LoadAccount();
    }

    private static string Bytes(long b) => b < 1024 ? $"{b} bytes" : b < 1024 * 1024 ? $"{b / 1024.0:0.#} KB" : $"{b / 1048576.0:0.#} MB";

    private async Task LoadAccount()
    {
        _accountAt = DateTime.Now;
        try
        {
            _account = await SyncEngine.AccountAsync();
            Rebuild();
        }
        catch (SyncApiException) { }
    }

    private async Task ChangePassword()
    {
        var dlg = new SyncPasswordDialog { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;
        try
        {
            await SyncEngine.ChangePasswordAsync(dlg.Current, dlg.Next);
            _main.Toast("Password changed. Your other PCs need to sign in with the new one.");
            _account = null;
            Rebuild();
        }
        catch (SyncApiException e) { _main.Toast(e.Message); }
    }

    private async Task SignOutDevice(string id, string name)
    {
        if (!MessageDialog.Ask(Window.GetWindow(this), $"Sign out {name}?", "It stops syncing until someone signs in on it again. Its own copy of the boards stays on it.")) return;
        try
        {
            await SyncEngine.SignOutDeviceAsync(id);
            _account = null;
            Rebuild();
        }
        catch (SyncApiException e) { _main.Toast(e.Message); }
    }

    private async Task StopSyncing()
    {
        if (!MessageDialog.Ask(Window.GetWindow(this), "Stop syncing on this PC?", "Your boards stay on this PC and BoardHawk keeps working as before. The copy on the server stays too, so you can sign in again any time.")) return;
        await SyncEngine.SignOutAsync();
        _account = null;
        _checked = null;
        _main.Toast("Sync is off. Everything is saved on this PC.");
        Rebuild();
    }

    /// <summary>Forget what was typed (self-test).</summary>
    internal static void Reset() { _url = _user = _invite = ""; _create = false; _upload = true; _checked = null; _account = null; }

    private static TextBlock Label(string text) => new() { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 6) };

    private static TextBlock Hint(string text) => Ui.Muted(text, 12.5).Also(t => t.Margin = new Thickness(0, 5, 0, 0));
}
