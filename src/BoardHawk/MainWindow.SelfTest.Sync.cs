using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using BoardHawk.Services;
using BoardHawk.Sync;

namespace BoardHawk;

/// <summary>Self-test for the Sync &amp; Devices and Settings pages, the collapsed sidebar and sync with a real server.</summary>
public partial class MainWindow
{
    private async Task PageTests()
    {
        foreach (var dark in new[] { false, true })
        {
            SettingsService.Current.Theme = dark ? ThemeMode.Dark : ThemeMode.Light;
            SettingsService.Commit();
            var suffix = dark ? "-dark" : "";
            await Test("Settings page" + suffix, async () =>
            {
                Settings_Click(null, null);
                await Settle();
                Shot(this, "settings" + suffix);
                return CurrentPage == Page.Settings && PageView.Visibility == Visibility.Visible && BoardPage.Visibility == Visibility.Collapsed
                    && SettingsNav.IsChecked == true && BoardList.SelectedItem == null && ContainsText(PageHost, "Appearance");
            });
            await Test("Sync & Devices page" + suffix, async () =>
            {
                SyncNav_Click(null, null);
                await Settle();
                Shot(this, "sync" + suffix);
                return CurrentPage == Page.Sync && SyncNav.IsChecked == true && SettingsNav.IsChecked == false && ContainsText(PageHost, "Sync & Devices");
            });
        }

        await Test("Sync is off until you connect", () =>
            SyncEngine.Status == SyncEngine.State.Off && !SyncEngine.IsConnected && SyncTitle.Text == "Saved on this PC"
            && StatusText.Text == "All changes saved on this PC" && Pages.SettingsPage.WhatsNew().Length > 0);

        await Test("Picking a board leaves the page", async () =>
        {
            var b = BoardStore.Boards[0];
            SelectInList(b);
            ShowBoard(b);
            await Settle();
            return CurrentPage == Page.Board && PageView.Visibility == Visibility.Collapsed && BoardPage.Visibility == Visibility.Visible && SyncNav.IsChecked == false;
        });

        await Test("Ctrl+, opens Settings and the toolbar's Add card goes back to the board", async () =>
        {
            ShowSettings();
            await Settle();
            bool settings = CurrentPage == Page.Settings;
            AddCard_Click(null, null);
            await Settle();
            bool adding = CurrentPage == Page.Board && _addingKey != null;
            _addingKey = null;
            Render();
            return settings && adding;
        });

        await Test("The sidebar collapses to icons and back", async () =>
        {
            Collapse_Click(null, null);
            await Settle();
            Shot(this, "sidebar-collapsed");
            bool narrow = SidebarColumn.Width.Value < 100 && LogoRow.Visibility == Visibility.Collapsed && SyncCard.Visibility == Visibility.Collapsed
                && ((ListBoxItem)BoardList.Items[0]).Content is Border;
            Collapse_Click(null, null);
            await Settle();
            return narrow && SidebarColumn.Width.Value > 200 && ((ListBoxItem)BoardList.Items[0]).Content is DockPanel && !SettingsService.Current.SidebarCollapsed;
        });

        SettingsService.Current.Theme = ThemeMode.Light;
        SettingsService.Commit();
        await Settle();
    }

    // ----- Sync with a real BoardHawk Server (CI starts one and sets BH_TEST_SERVER) -----

    private async Task SyncTests()
    {
        string url = Environment.GetEnvironmentVariable("BH_TEST_SERVER");
        string adminPassword = Environment.GetEnvironmentVariable("BH_TEST_ADMIN_PASSWORD");
        if (url == null || adminPassword == null)
        {
            Log("SKIP Sync with a real server (BH_TEST_SERVER not set)");
            return;
        }
        const string user = "selftest", password = "self-test-password";
        try
        {
            var board = BoardStore.Boards.FirstOrDefault(b => b.AllCards.Any(c => c.Attachments.Count > 0)) ?? BoardStore.Boards[0];
            string invite = await TestServerAdmin.Invite(url, adminPassword);
            int boards = BoardStore.Boards.Count;
            string recovery = null;

            await Test("Create a sync account (recovery key shown)", async () =>
            {
                (_, recovery) = await SyncEngine.ConnectAsync(url, user, password, create: true, invite, iterations: 100_000);
                return recovery != null && SyncCrypto.ParseRecoveryKey(recovery) != null;
            });
            await Test("First sync uploads every board", async () => await SyncEngine.FirstSyncAsync(useServerOnly: false) && SyncEngine.PendingCount == 0);
            await Test("Sidebar and status bar show it's synced", async () =>
            {
                AfterSyncConnected();
                SyncNav_Click(null, null);
                await Settle();
                Shot(this, "sync-connected");
                return SyncTitle.Text == "Synced" && StatusText.Text.Contains("Synced") && ContainsText(PageHost, "Sync now");
            });

            // Another PC sees it all, encrypted on the server
            using var other = new SyncApiClient(url);
            var signed = await SyncAccount.LoginAsync(other, user, password, new DeviceInfo("Test PC 2", "Windows", App.Version));
            var server = await PullAll(other, signed.DataKey);
            await Test("Another PC can read every board", () =>
                server.Count == boards && BoardStore.Boards.All(b => server.ContainsKey("boards/" + b.Id) && server["boards/" + b.Id].Contains(b.Name)));
            var fileName = board.AllCards.SelectMany(c => c.Attachments).FirstOrDefault();
            if (fileName != null)
                await Test("Attachments upload encrypted", async () =>
                {
                    var name = SyncEngine.ServerFileName(fileName);
                    var sealedFile = await other.DownloadFileAsync(name);
                    return sealedFile != null && SyncCrypto.OpenBytes(signed.DataKey, sealedFile, SyncCrypto.FileAad(name))
                        .SequenceEqual(File.ReadAllBytes(BoardStore.AttachmentPath(fileName)));
                });

            // Changes from the other PC: rename a board, add one, delete one
            var renamed = BoardStore.Boards[0];
            var deleted = BoardStore.Boards[^1];
            var renamedCopy = JsonSerializer.Deserialize<Board>(server["boards/" + renamed.Id], SettingsService.Options);
            renamedCopy.Name = "Renamed on the other PC";
            var added = JsonSerializer.Deserialize<Board>(server["boards/" + renamed.Id], SettingsService.Options);
            added.Id = Guid.NewGuid().ToString("N");
            added.Name = "Made on the other PC";
            long later = DateTimeOffset.UtcNow.AddSeconds(5).ToUnixTimeMilliseconds();
            await other.PushAsync(new PushRequest([
                Remote(signed.DataKey, renamedCopy, later),
                Remote(signed.DataKey, added, later),
                new PushChange("boards", deleted.Id, later, true, null),
            ]));
            await Test("Sync now brings the other PC's changes", async () =>
            {
                bool ok = await SyncEngine.SyncNowAsync(manual: true);
                await Settle();
                return ok && BoardStore.Boards.Any(b => b.Name == "Renamed on the other PC") && BoardStore.Boards.Any(b => b.Name == "Made on the other PC")
                    && BoardStore.Boards.All(b => b.Id != deleted.Id) && BoardList.Items.Count == BoardStore.Boards.Count;
            });
            await Test("Applying them didn't queue them to send back", () => SyncEngine.PendingCount == 0);

            // A change here reaches the other PC
            var mine = BoardStore.Boards.First(b => b.Name == "Made on the other PC");
            await Test("A card added here reaches the other PC", async () =>
            {
                BoardStore.AddCard(mine, mine.FirstOpenColumn, "Added on this PC");
                bool waiting = SyncEngine.PendingCount == 1;
                await SyncEngine.SyncNowAsync(manual: true);
                server = await PullAll(other, signed.DataKey);
                return waiting && server["boards/" + mine.Id].Contains("Added on this PC");
            });

            await Test("Deleting a board here deletes it on the other PC", async () =>
            {
                BoardStore.DeleteBoard(mine);
                RefreshBoardList();
                await SyncEngine.SyncNowAsync(manual: true);
                server = await PullAll(other, signed.DataKey);
                return !server.ContainsKey("boards/" + mine.Id);
            });

            await Test("Stopped on the server: changes wait, then catch up", async () =>
            {
                await TestServerAdmin.Post(url, adminPassword, "/admin/api/service/stop");
                var b = BoardStore.Boards[0];
                b.Description = "Changed while sync was stopped";
                BoardStore.Touch(b);
                bool paused = !await SyncEngine.SyncNowAsync() && SyncEngine.Status == SyncEngine.State.Paused;
                await TestServerAdmin.Post(url, adminPassword, "/admin/api/service/start");
                return paused && await SyncEngine.SyncNowAsync(manual: true) && SyncEngine.PendingCount == 0;
            });

            await Test("Stop syncing keeps the boards here", async () =>
            {
                int before = BoardStore.Boards.Count;
                await SyncEngine.SignOutAsync();
                await Settle();
                return SyncEngine.Status == SyncEngine.State.Off && BoardStore.Boards.Count == before && SyncTitle.Text == "Saved on this PC";
            });

            await Test("Recovery key sets a new password", async () =>
            {
                await SyncEngine.RecoverAsync(url, user, recovery, "a-new-password-1", iterations: 100_000);
                bool ok = SyncEngine.IsConnected && await SyncEngine.SyncNowAsync(manual: true);
                await SyncEngine.SignOutAsync();
                return ok;
            });
        }
        catch (Exception ex)
        {
            Check("Sync with a real server", false, ex.ToString().Replace("\r\n", " | "));
            try { await SyncEngine.SignOutAsync(); } catch { }
        }
        ShowBoard(BoardStore.Boards.FirstOrDefault());
        RefreshBoardList();
        await Settle();
    }

    private static PushChange Remote(byte[] key, Board b, long modified) =>
        new("boards", b.Id, modified, false, SyncAccount.SealRecord(key, "boards", b.Id, JsonSerializer.Serialize(b, SettingsService.Options)));

    /// <summary>Everything on the server for this account, decrypted: "collection/id" → JSON.</summary>
    private static async Task<Dictionary<string, string>> PullAll(SyncApiClient api, byte[] key)
    {
        var all = new Dictionary<string, string>();
        long since = 0;
        while (true)
        {
            var page = await api.ChangesAsync(since);
            foreach (var c in page.Changes)
            {
                if (c.Deleted) all.Remove(c.Collection + "/" + c.Id);
                else all[c.Collection + "/" + c.Id] = SyncAccount.OpenRecord(key, c.Collection, c.Id, c.Payload);
            }
            since = page.Changes.Count > 0 ? page.Changes[^1].Seq : page.Latest;
            if (!page.More) return all;
        }
    }
}
