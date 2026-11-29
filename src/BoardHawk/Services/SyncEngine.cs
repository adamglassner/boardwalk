using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using BoardHawk.Sync;

namespace BoardHawk.Services;

/// <summary>What this PC remembers about sync (sync.json next to boards.json; the session and data key are protected with Windows DPAPI).</summary>
public sealed class SyncSettings
{
    public string ServerUrl { get; set; } = "";
    public string ServerName { get; set; } = "";
    public string Username { get; set; } = "";
    public string ProtectedToken { get; set; } = "";
    public string ProtectedKey { get; set; } = "";
    /// <summary>Server sequence number pulled up to.</summary>
    public long LastSeq { get; set; }
    /// <summary>"boards/id" → hash of the version the server has. A board whose hash differs needs sending; a key whose board is gone was deleted here.</summary>
    public Dictionary<string, string> SyncedHash { get; set; } = new();
    /// <summary>"boards/id" → edit time (Unix ms) of the version the server has.</summary>
    public Dictionary<string, long> SyncedModified { get; set; } = new();
    /// <summary>Attachment files the server has ("attachment/…").</summary>
    public HashSet<string> Files { get; set; } = new();
    public DateTime? LastSync { get; set; }
}

/// <summary>
/// Keeps this PC's boards in sync with a BoardHawk Server: sends local changes, applies changes from other PCs
/// (newest edit of a board wins), and copies card attachments both ways. Everything is encrypted before it
/// leaves the PC. Without a server BoardHawk works exactly as before, with everything saved on this PC.
/// </summary>
public static class SyncEngine
{
    public enum State { Off, Idle, Syncing, Offline, Paused, SignedOut, Error }

    public const string BoardsCollection = "boards";

    public static State Status { get; private set; } = State.Off;
    /// <summary>Why the last sync didn't finish (for the Sync page and sidebar).</summary>
    public static string Problem { get; private set; }
    public static SyncSettings Settings => _s;
    public static bool IsConnected => _s != null && _api?.Token != null && _key != null;
    public static DateTime? LastSync => _s?.LastSync;
    public static event Action StatusChanged;

    private static SyncSettings _s;
    private static byte[] _key;
    private static SyncApiClient _api;
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DispatcherTimer _timer, _debounce;
    private static string FilePath => Path.Combine(BoardStore.Folder, "sync.json");
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("BoardHawk sync");

    public static DeviceInfo Device => new(Environment.MachineName, "Windows", App.Version);

    // ---------------- start-up ----------------

    /// <summary>Called once the boards are loaded. Safe to call again.</summary>
    public static void Start(bool timers = true)
    {
        Load();
        BoardStore.Saved -= SyncSoon;
        BoardStore.Saved += SyncSoon;
        if (!timers) return;
        if (_timer == null)
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            _timer.Tick += (_, _) => _ = SyncNowAsync();
            _timer.Start();
            _debounce = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _debounce.Tick += (_, _) => { _debounce.Stop(); _ = SyncNowAsync(); };
        }
        if (IsConnected) _ = SyncNowAsync();
    }

    /// <summary>A change was made here: sync in a few seconds (several quick changes go together).</summary>
    public static void SyncSoon()
    {
        if (!IsConnected || _debounce == null) return;
        _debounce.Stop();
        _debounce.Start();
    }

    private static void Load()
    {
        _s = null; _key = null;
        _api?.Dispose(); _api = null;
        try
        {
            if (!File.Exists(FilePath)) { SetStatus(State.Off, null); return; }
            _s = JsonSerializer.Deserialize<SyncSettings>(File.ReadAllText(FilePath));
        }
        catch (Exception) { _s = null; }
        if (_s == null || string.IsNullOrEmpty(_s.ServerUrl)) { _s = null; SetStatus(State.Off, null); return; }
        _s.SyncedHash ??= new();
        _s.SyncedModified ??= new();
        _s.Files ??= new();
        _api = new SyncApiClient(_s.ServerUrl);
        try
        {
            _api.Token = Encoding.UTF8.GetString(Unprotect(_s.ProtectedToken));
            _key = Unprotect(_s.ProtectedKey);
            SetStatus(State.Idle, null);
        }
        catch (Exception)
        {
            // Copied from another PC (or a restored backup): this PC has to sign in again
            _api.Token = null;
            _key = null;
            SetStatus(State.SignedOut, "Sign in again to keep syncing on this PC.");
        }
    }

    private static void Save()
    {
        if (_s == null) return;
        try
        {
            Directory.CreateDirectory(BoardStore.Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_s));
            File.Move(tmp, FilePath, true);
        }
        catch (IOException) { }
    }

    private static byte[] Protect(byte[] data) => ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
    private static byte[] Unprotect(string b64) => ProtectedData.Unprotect(Convert.FromBase64String(b64), Entropy, DataProtectionScope.CurrentUser);

    private static void SetStatus(State state, string problem)
    {
        Status = state;
        Problem = problem;
        StatusChanged?.Invoke();
    }

    // ---------------- connecting ----------------

    /// <summary>What the server says about itself, for the "Check" step.</summary>
    public static async Task<ServerInfo> CheckServerAsync(string url)
    {
        using var api = new SyncApiClient(url);
        return await api.InfoAsync();
    }

    /// <summary>Signs in (or creates the account). Returns the recovery key for a new account, otherwise null.</summary>
    public static async Task<(SessionResponse Session, string RecoveryKey)> ConnectAsync(string url, string username, string password, bool create, string invite, int iterations = SyncCrypto.DefaultIterations)
    {
        var api = new SyncApiClient(url);
        try
        {
            var info = await api.InfoAsync();
            SignedIn signedIn;
            string recovery = null;
            if (create) (signedIn, recovery) = await SyncAccount.RegisterAsync(api, username, password, invite, Device, iterations);
            else signedIn = await SyncAccount.LoginAsync(api, username, password, Device);
            Adopt(api, info, signedIn);
            return (signedIn.Session, recovery);
        }
        catch
        {
            api.Dispose();
            throw;
        }
    }

    /// <summary>Forgot password: the recovery key opens the account and sets a new password.</summary>
    public static async Task<SessionResponse> RecoverAsync(string url, string username, string recoveryKey, string newPassword, int iterations = SyncCrypto.DefaultIterations)
    {
        var api = new SyncApiClient(url);
        try
        {
            var info = await api.InfoAsync();
            var signedIn = await SyncAccount.RecoverAsync(api, username, recoveryKey, newPassword, Device, iterations);
            Adopt(api, info, signedIn);
            return signedIn.Session;
        }
        catch
        {
            api.Dispose();
            throw;
        }
    }

    private static void Adopt(SyncApiClient api, ServerInfo info, SignedIn signedIn)
    {
        _api?.Dispose();
        _api = api;
        _key = signedIn.DataKey;
        // A different account or server than before starts from scratch; the same account picks up where it left off
        bool same = _s != null && _s.ServerUrl == api.BaseAddress.ToString() && _s.Username == signedIn.Session.Username;
        _s = same ? _s : new SyncSettings();
        _s.ServerUrl = api.BaseAddress.ToString();
        _s.ServerName = info.Name;
        _s.Username = signedIn.Session.Username;
        _s.ProtectedToken = Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(signedIn.Session.Token)));
        _s.ProtectedKey = Convert.ToBase64String(Protect(signedIn.DataKey));
        Save();
        SetStatus(State.Idle, null);
    }

    /// <summary>
    /// First sync after connecting. Combine: this PC's boards and the server's are merged (newest edit of each board wins).
    /// Server only: this PC's boards are replaced with the server's (after a backup).
    /// </summary>
    public static async Task<bool> FirstSyncAsync(bool useServerOnly)
    {
        if (_s == null) return false;
        if (useServerOnly)
        {
            BoardStore.ReplaceAllFromSync(new List<Board>());
            _s.SyncedHash.Clear();
            _s.SyncedModified.Clear();
        }
        _s.LastSeq = 0;
        Save();
        return await SyncNowAsync(manual: true);
    }

    /// <summary>Copies boards.json to Documents\BoardHawk backups before this PC switches to the server's boards. Returns the file.</summary>
    public static string BackupBeforeSwitch()
    {
        BoardStore.Save();
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BoardHawk backups");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"BoardHawk backup {DateTime.Now:yyyy-MM-dd h.mm tt} before sync.json");
        File.Copy(BoardStore.FilePath, file, true);
        return file;
    }

    public static async Task ChangePasswordAsync(string current, string next)
    {
        if (!IsConnected) throw new SyncApiException(null, "unauthorized", "Sign in first.");
        await SyncAccount.ChangePasswordAsync(_api, _s.Username, current, next, _key);
    }

    public static Task<AccountResponse> AccountAsync() =>
        IsConnected ? _api.AccountAsync() : throw new SyncApiException(null, "unauthorized", "Sign in first.");

    public static async Task SignOutDeviceAsync(string id)
    {
        if (!IsConnected) return;
        await _api.SignOutDeviceAsync(id);
    }

    /// <summary>Stops syncing on this PC. The boards stay here.</summary>
    public static async Task SignOutAsync()
    {
        if (_api?.Token != null) { try { await _api.LogoutAsync(); } catch (SyncApiException) { } }
        _api?.Dispose();
        _api = null;
        _key = null;
        _s = null;
        try { File.Delete(FilePath); } catch (IOException) { }
        SetStatus(State.Off, null);
    }

    /// <summary>After importing a backup: compare everything here with the server again.</summary>
    public static void OnDataReplaced()
    {
        if (_s == null) return;
        _s.LastSeq = 0;
        _s.SyncedHash.Clear();
        _s.SyncedModified.Clear();
        Save();
        SyncSoon();
    }

    /// <summary>Boards changed on this PC that the server doesn't have yet.</summary>
    public static int PendingCount => _s == null ? 0 : FindLocalChanges().Count;

    // ---------------- syncing ----------------

    /// <summary>Sends local changes, then fetches everyone else's. Returns true when it finished.</summary>
    public static async Task<bool> SyncNowAsync(bool manual = false)
    {
        if (!IsConnected) return false;
        if (!await Gate.WaitAsync(manual ? 30_000 : 0)) return false;
        try
        {
            SetStatus(State.Syncing, null);
            await PushAsync();
            await PullAsync();
            await SyncFilesAsync();
            _s.LastSync = DateTime.Now;
            Save();
            SetStatus(State.Idle, null);
            return true;
        }
        catch (SyncApiException e)
        {
            Save();
            if (e.IsAuthProblem)
            {
                _api.Token = null;
                _key = null;
                SetStatus(State.SignedOut, "You were signed out of sync (your password changed or the server's admin signed this PC out). Sign in again to keep syncing.");
            }
            else if (e.Error == "paused") SetStatus(State.Paused, e.Message);
            else if (e.Error == "offline") SetStatus(State.Offline, e.Message);
            else SetStatus(State.Error, e.Message);
            return false;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or IOException or HttpRequestException or TaskCanceledException)
        {
            Save();
            SetStatus(State.Error, "Sync stopped: " + e.Message);
            return false;
        }
        finally
        {
            Gate.Release();
        }
    }

    private sealed record LocalChange(string Id, bool Deleted, string Hash, long Modified, string Json);

    private static string Key(string id) => BoardsCollection + "/" + id;

    private static string Json(Board b) => JsonSerializer.Serialize(b, SettingsService.Options);

    private static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));

    private static long Ms(DateTime t) =>
        new DateTimeOffset(t.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(t, DateTimeKind.Local) : t).ToUnixTimeMilliseconds();

    private static List<LocalChange> FindLocalChanges()
    {
        var s = _s;
        var list = new List<LocalChange>();
        var present = new HashSet<string>();
        foreach (var b in BoardStore.Boards)
        {
            present.Add(b.Id);
            var json = Json(b);
            var hash = Hash(json);
            var key = Key(b.Id);
            if (s.SyncedHash.TryGetValue(key, out var h) && h == hash) continue;
            // Newer than what the server has, even after an undo brought back an older edit time
            long modified = Ms(b.Modified);
            if (s.SyncedModified.TryGetValue(key, out var was) && modified <= was) modified = Math.Max(was + 1, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            list.Add(new LocalChange(b.Id, false, hash, modified, json));
        }
        string prefix = BoardsCollection + "/";
        foreach (var key in s.SyncedHash.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && !present.Contains(k[prefix.Length..])).ToList())
        {
            long was = s.SyncedModified.TryGetValue(key, out var m) ? m : 0;
            list.Add(new LocalChange(key[prefix.Length..], true, null, Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), was + 1), null));
        }
        return list;
    }

    private static async Task PushAsync()
    {
        var changes = FindLocalChanges();
        foreach (var batch in changes.Chunk(Protocol.MaxPushBatch))
        {
            var request = new List<PushChange>();
            foreach (var c in batch)
            {
                if (!Protocol.IsValidId(c.Id)) continue;
                request.Add(c.Deleted
                    ? new PushChange(BoardsCollection, c.Id, c.Modified, true, null)
                    : new PushChange(BoardsCollection, c.Id, c.Modified, false, SyncAccount.SealRecord(_key, BoardsCollection, c.Id, c.Json)));
            }
            if (request.Count == 0) continue;
            var response = await _api.PushAsync(new PushRequest(request));
            // The server has a newer version of these: fetch them again on the pull that follows
            foreach (var r in response.Results.Where(r => r.Status == "stale"))
                if (r.Seq > 0 && r.Seq <= _s.LastSeq) _s.LastSeq = r.Seq - 1;
            foreach (var r in response.Results.Where(r => r.Status == "ok"))
            {
                var key = Key(r.Id);
                var sent = batch.First(c => c.Id == r.Id);
                if (sent.Deleted) { _s.SyncedHash.Remove(key); _s.SyncedModified.Remove(key); }
                else { _s.SyncedHash[key] = sent.Hash; _s.SyncedModified[key] = sent.Modified; }
            }
            Save();
        }
    }

    private static async Task PullAsync()
    {
        while (true)
        {
            var page = await _api.ChangesAsync(_s.LastSeq);
            ApplyChanges(page.Changes);
            _s.LastSeq = page.Changes.Count > 0 ? page.Changes[^1].Seq : Math.Max(_s.LastSeq, page.Latest);
            Save();
            if (!page.More) break;
        }
    }

    private static void ApplyChanges(List<Change> changes)
    {
        var s = _s;
        var upserts = new List<Board>();
        var deletes = new List<string>();
        var modifiedOf = new Dictionary<string, long>();
        foreach (var c in changes.Where(c => c.Collection == BoardsCollection).GroupBy(c => c.Id).Select(g => g.Last()))
        {
            var key = Key(c.Id);
            var local = BoardStore.Boards.FirstOrDefault(b => b.Id == c.Id);
            string localHash = local == null ? null : Hash(Json(local));
            bool changedHere = local != null && (!s.SyncedHash.TryGetValue(key, out var h) || h != localHash);
            if (changedHere && Ms(local.Modified) > c.Modified) continue;   // ours is newer: it gets sent next
            if (c.Deleted)
            {
                if (local != null) deletes.Add(c.Id);
                s.SyncedHash.Remove(key);
                s.SyncedModified.Remove(key);
            }
            else if (c.Payload != null)
            {
                // Our own change coming back: nothing to do
                if (local != null && !changedHere && s.SyncedModified.TryGetValue(key, out var was) && was == c.Modified) continue;
                var board = JsonSerializer.Deserialize<Board>(SyncAccount.OpenRecord(_key, BoardsCollection, c.Id, c.Payload), SettingsService.Options);
                if (board == null || board.Id != c.Id) continue;
                upserts.Add(board);
                modifiedOf[c.Id] = c.Modified;
            }
        }
        if (upserts.Count == 0 && deletes.Count == 0) return;
        BoardStore.ApplyFromSync(upserts, deletes);
        foreach (var b in upserts)
        {
            var stored = BoardStore.Boards.FirstOrDefault(x => x.Id == b.Id);
            if (stored == null) continue;
            s.SyncedHash[Key(b.Id)] = Hash(Json(stored));
            s.SyncedModified[Key(b.Id)] = modifiedOf[b.Id];
        }
    }

    // ---------------- attachments ----------------

    /// <summary>The server's name for an attachment: letters, digits, dots, dashes and underscores only.</summary>
    public static string ServerFileName(string fileName)
    {
        var parts = fileName.Split('_', 3);
        string stem = parts.Length == 3 ? parts[0] + "_" + parts[1] : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fileName)))[..20];
        string ext = new string(Path.GetExtension(fileName).Where(ch => char.IsAsciiLetterOrDigit(ch) || ch == '.').ToArray());
        if (ext.Length > 12) ext = ext[..12];
        var name = "attachment/" + new string(stem.Where(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_').ToArray()) + ext;
        return name;
    }

    private static async Task SyncFilesAsync()
    {
        var s = _s;
        var wanted = BoardStore.Boards.SelectMany(b => b.AllCards).SelectMany(c => c.Attachments).Distinct()
            .Select(f => (Name: ServerFileName(f), Path: BoardStore.AttachmentPath(f))).ToList();
        foreach (var (name, path) in wanted.DistinctBy(w => w.Name))
        {
            if (!Protocol.IsValidId(name)) continue;
            bool here = File.Exists(path);
            if (here && !s.Files.Contains(name))
            {
                var sealedBytes = SyncCrypto.SealBytes(_key, await File.ReadAllBytesAsync(path), SyncCrypto.FileAad(name));
                if (sealedBytes.Length > Protocol.MaxFileBytes) continue;   // too big for the server: stays on this PC
                await _api.UploadFileAsync(name, sealedBytes);
                s.Files.Add(name);
                Save();
            }
            else if (!here)
            {
                var sealedBytes = await _api.DownloadFileAsync(name);
                if (sealedBytes == null) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                await File.WriteAllBytesAsync(path, SyncCrypto.OpenBytes(_key, sealedBytes, SyncCrypto.FileAad(name)));
                s.Files.Add(name);
                Save();
            }
        }

        // Attachments no card uses any more: remove them from the server too
        var keep = wanted.Select(w => w.Name).ToHashSet();
        foreach (var name in s.Files.Where(f => !keep.Contains(f)).ToList())
        {
            try { await _api.DeleteFileAsync(name); }
            catch (SyncApiException e) when (e.Status == System.Net.HttpStatusCode.NotFound) { }
            s.Files.Remove(name);
            Save();
        }
    }

    // ---------------- text for the sidebar, status bar and Sync page ----------------

    public static string StatusText => Status switch
    {
        State.Off => "Saved on this PC",
        State.Syncing => "Syncing…",
        State.Offline => "Can't reach the server",
        State.Paused => "Sync is stopped on the server",
        State.SignedOut => "Signed out of sync",
        State.Error => "Sync problem",
        _ => LastSync is DateTime t ? "Synced " + Ago(t) : "Connected",
    };

    public static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalSeconds < 60) return "just now";
        if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes} min ago";
        if (d.TotalHours < 24) return $"{(int)d.TotalHours} h ago";
        return t.ToString("MMM d");
    }
}
