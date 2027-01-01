using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using CafeDami.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeDami.Services;

public record ReleaseInfo(Version Version, string Tag, string Notes, DateTime Published, string AssetUrl, long Size, string Page, string? Digest);

/// <summary>
/// Checks GitHub Releases for a newer DamiCafe.exe and downloads it in the background. The next start (or "update now")
/// backs up the database and swaps the program file.
/// The database (cafe.db) is never replaced by an update.
/// </summary>
public class Updater(IConfiguration cfg, IDbContextFactory<CafeDb> dbf, IHostApplicationLifetime life, ILogger<Updater> log)
{
    public static readonly Version Current = ParseVersion(typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0");

    /// <summary>Set when this run was started by an update (the version that was replaced).</summary>
    public static readonly Version? UpdatedFrom = ReadUpdatedFrom();

    static Version? ReadUpdatedFrom()
    {
        var a = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(a, "--updated-from");
        return i >= 0 && i + 1 < a.Length ? ParseVersion(a[i + 1]) : null;
    }

    /// <summary>"Later" on the update popup: don't ask again for this version until the app restarts.</summary>
    public string? DismissedTag { get; set; }
    /// <summary>The "updated to vX" note after a restart, shown once.</summary>
    public bool ShowUpdatedNote { get; set; } = UpdatedFrom != null && UpdatedFrom < Current;
    /// <summary>The user asked for the popup; otherwise it waits until the download is done.</summary>
    bool _asked;
    public bool ShouldPrompt => UpdateAvailable && !Busy && DismissedTag != Latest!.Tag && (_asked || Ready);
    public void Dismiss() { DismissedTag = Latest?.Tag; _asked = false; Notify(); }
    public void Remind() { DismissedTag = null; _asked = true; Notify(); }

    string Repo => cfg["Update:Repo"] ?? "chobakk/dami-coffee-manager";
    string ApiBase => (cfg["Update:Api"] ?? "https://api.github.com").TrimEnd('/');
    string? Token => cfg["Update:Token"];
#if WIN7
    static string AssetName => "DamiCafe-win7.exe";
#else
    static string AssetName => OperatingSystem.IsWindows() ? "DamiCafe.exe" : "DamiCafe-linux-x64";
#endif

    public ReleaseInfo? Latest { get; private set; }
    public DateTime? LastCheck { get; private set; }
    public string? Error { get; private set; }
    public string Status { get; private set; } = "";
    public double Progress { get; private set; }
    /// <summary>An update is being installed and the app is about to restart. Downloading in the background is not busy.</summary>
    public bool Busy { get; private set; }
    public bool Downloading => _download is { IsCompleted: false };
    /// <summary>The newest version is downloaded and is installed by the next start.</summary>
    public bool Ready => UpdateAvailable && File.Exists(StagedFile(Latest!.Version));
    public bool UpdateAvailable => Latest != null && Latest.Version > Current;
    public event Action? Changed;

    /// <summary>Only a published program can replace itself (not "dotnet run"). On Windows that is the DamiCafe.exe desktop app.</summary>
    public static bool CanSelfUpdate => Environment.ProcessPath is { } p && !Path.GetFileNameWithoutExtension(p).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
        && (OperatingSystem.IsWindows() ? CafeHost.IsDesktop : true);

    // A finished download waits next to the program as DamiCafe.update-1.4.0.exe; ".tried" beside it means a start already tried to install it.
    static string Exe => Environment.ProcessPath!;
    static string StagedPrefix => Path.GetFileNameWithoutExtension(Exe) + ".update-";
    static string StagedFile(Version v) => Path.Combine(Path.GetDirectoryName(Exe)!, StagedPrefix + v + Path.GetExtension(Exe));
    static Version? StagedVersion(string file)
    {
        var s = Path.GetFileName(file)[StagedPrefix.Length..];
        var ext = Path.GetExtension(Exe);
        return s.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && Version.TryParse(s[..^ext.Length], out var v) ? v : null;
    }
    static string[] StagedFiles() => Directory.GetFiles(Path.GetDirectoryName(Exe)!, StagedPrefix + "*");

    static Version ParseVersion(string s)
    {
        s = s.Split('+', '-')[0].TrimStart('v', 'V');
        return Version.TryParse(s, out var v) ? v : new Version(0, 0, 0);
    }

    /// <summary>An HttpClient that also works on Windows 7 (TLS 1.2 is off there by default; GitHub and SMS services need it).</summary>
    public static HttpClient Http(TimeSpan timeout)
    {
#if WIN7
        return new HttpClient(new SocketsHttpHandler { SslOptions = { EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12 } }) { Timeout = timeout };
#else
        return new HttpClient { Timeout = timeout };
#endif
    }

    HttpClient Client()
    {
        var h = Http(TimeSpan.FromMinutes(10));
        h.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("DamiCafe-Updater", Current.ToString()));
        if (!string.IsNullOrWhiteSpace(Token)) h.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return h;
    }

    void Notify() => Changed?.Invoke();

    public async Task<ReleaseInfo?> CheckAsync()
    {
        try
        {
            using var h = Client();
            h.Timeout = TimeSpan.FromSeconds(30);   // a blocked GitHub often hangs instead of failing
            h.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var res = await h.GetAsync($"{ApiBase}/repos/{Repo}/releases/latest");
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                throw new Exception("نسخه‌ای در گیت‌هاب پیدا نشد (اگر مخزن خصوصی است، توکن لازم است)");
            res.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var r = doc.RootElement;
            var asset = r.GetProperty("assets").EnumerateArray().FirstOrDefault(a => a.GetProperty("name").GetString() == AssetName);
            if (asset.ValueKind == JsonValueKind.Undefined) throw new Exception($"فایل {AssetName} در آخرین نسخه نیست");
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            // with a token, the API asset url downloads private files; without, the public browser url is fine
            var url = string.IsNullOrWhiteSpace(Token) ? asset.GetProperty("browser_download_url").GetString()! : asset.GetProperty("url").GetString()!;
            Latest = new ReleaseInfo(ParseVersion(tag), tag, r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
                r.TryGetProperty("published_at", out var p) && p.ValueKind == JsonValueKind.String ? p.GetDateTime().ToLocalTime() : DateTime.Now,
                url, asset.GetProperty("size").GetInt64(), r.GetProperty("html_url").GetString() ?? "",
                asset.TryGetProperty("digest", out var d) ? d.GetString() : null);
            Error = null;
            // a release that was taken back must not be installed by the next start
            if (CanSelfUpdate)
                foreach (var f in StagedFiles().Where(f => StagedVersion(f) > Latest.Version)) File.Delete(f);
        }
        catch (Exception e)
        {
            Error = e is HttpRequestException or TaskCanceledException ? "اتصال به گیت‌هاب برقرار نشد" : e.Message;
            log.LogWarning("Update check failed: {Msg}", e.Message);
        }
        LastCheck = DateTime.Now;
        Notify();
        return Latest;
    }

    readonly object _gate = new();
    Task<string?>? _download;

    /// <summary>Downloads the latest version next to the program, or joins the download that is running. Returns the file, or null (see Error).</summary>
    public Task<string?> DownloadAsync()
    {
        lock (_gate) return Downloading ? _download! : _download = Task.Run(() => Download(Latest!));
    }

    async Task<string?> Download(ReleaseInfo r)
    {
        var file = StagedFile(r.Version);
        if (File.Exists(file)) return file;
        var part = file + ".part";
        try
        {
            Progress = 0;
            using (var h = Client())
            await using (var dst = File.Create(part))
            {
                h.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
                using var stalled = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                using var res = await h.GetAsync(r.AssetUrl, HttpCompletionOption.ResponseHeadersRead, stalled.Token);
                res.EnsureSuccessStatusCode();
                await using var src = await res.Content.ReadAsStreamAsync();
                var buf = new byte[81920]; long done = 0; int n;
                while ((n = await src.ReadAsync(buf, stalled.Token)) > 0)
                {
                    stalled.CancelAfter(TimeSpan.FromMinutes(3));
                    await dst.WriteAsync(buf.AsMemory(0, n)); done += n;
                    var percent = Math.Floor(100.0 * done / r.Size);
                    if (percent != Progress) { Progress = percent; Notify(); }
                }
                if (done != r.Size) throw new Exception("دانلود ناقص ماند");
            }
            if (r.Digest?.StartsWith("sha256:") == true)
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                using var f = File.OpenRead(part);
                if (!Convert.ToHexString(sha.ComputeHash(f)).Equals(r.Digest[7..], StringComparison.OrdinalIgnoreCase)) throw new Exception("فایل دانلودشده سالم نیست");
            }
#if !WIN7
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(part, File.GetUnixFileMode(Exe));
#endif
            File.Move(part, file, overwrite: true);
            Notify();
            return file;
        }
        catch (Exception e)
        {
            log.LogWarning("Update download failed: {Msg}", e.Message);
            Error = e is HttpRequestException or OperationCanceledException ? "اتصال به گیت‌هاب برقرار نشد" : "دانلود نسخه جدید انجام نشد: " + e.Message;
            try { File.Delete(part); } catch { }
            Notify();
            return null;
        }
    }

    /// <summary>Install now: finish the download if needed, back up the database, swap the files and restart.</summary>
    public async Task<bool> InstallAsync()
    {
        if (Busy || Latest == null || !UpdateAvailable) return false;
        if (!CanSelfUpdate) { Error = "به‌روزرسانی خودکار فقط در نسخه نصبی (DamiCafe.exe) کار می‌کند"; Notify(); return false; }
        Busy = true; Error = null;
        try
        {
            Status = "در حال دانلود نسخه جدید…"; Notify();
            if (await DownloadAsync() is not { } file) { Busy = false; Status = ""; Notify(); return false; }
            Progress = 100;
            Status = "پشتیبان‌گیری از اطلاعات…"; Notify();
            BackUp(file);
            Status = "نصب و راه‌اندازی دوباره…"; Notify();
            StartInstaller(file, Environment.GetCommandLineArgs().Skip(1).Where(a => a != "--no-browser").Append("--no-browser"));
            _ = Task.Delay(1000).ContinueWith(_ => life.StopApplication());
            return true;
        }
        catch (Exception e)
        {
            log.LogError(e, "Update failed");
            Error = "به‌روزرسانی انجام نشد: " + e.Message;
            Busy = false; Status = ""; Notify();
            return false;
        }
    }

    /// <summary>At start-up, before the web server runs: install what the last run downloaded. Returns true when this process should exit straight away.</summary>
    public bool InstallDownloaded()
    {
        if (!CanSelfUpdate || cfg["Update:Auto"] == "false") return false;
        try
        {
            var file = StagedFiles().Where(f => StagedVersion(f) > Current).OrderByDescending(StagedVersion).FirstOrDefault();
            // one try per version: if it does not work out, the café must still be able to open the program
            if (file == null || File.Exists(file + ".tried")) return false;
            BackUp(file);
            File.WriteAllText(file + ".tried", "");
            StartInstaller(file, Environment.GetCommandLineArgs().Skip(1));
            return true;
        }
        catch (Exception e)
        {
            log.LogError(e, "Installing the downloaded update failed");
            return false;
        }
    }

    /// <summary>A consistent copy of the database, even while it is in use.</summary>
    void BackUp(string file)
    {
        if (!File.Exists(CafeHost.DbPath)) return;   // nothing to back up before first-run setup (and don't create an empty db)
        var backups = Path.Combine(Path.GetDirectoryName(Exe)!, "backups");
        Directory.CreateDirectory(backups);
        using var db = dbf.CreateDbContext();
        db.Database.ExecuteSqlRaw("VACUUM INTO {0}", Path.Combine(backups, $"cafe-before-v{StagedVersion(file)}-{DateTime.Now:yyyyMMdd-HHmmss}.db"));
    }

    /// <summary>
    /// Start the downloaded program in "finish update" mode. It waits for this one to exit, puts itself in place of
    /// DamiCafe.exe and starts it. (A running program file can't be overwritten.)
    /// </summary>
    static void StartInstaller(string file, IEnumerable<string> args)
    {
        var psi = new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Exe)! };
        psi.ArgumentList.Add("--finish-update"); psi.ArgumentList.Add(Exe);
        psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
        var old = args.ToList();
        for (var k = 0; k < old.Count; k++)
        {
            if (old[k] is "--wait-pid" or "--updated-from") { k++; continue; }   // these are per run
            psi.ArgumentList.Add(old[k]);
        }
        psi.ArgumentList.Add("--updated-from"); psi.ArgumentList.Add(Current.ToString());
        Process.Start(psi);
    }

    /// <summary>
    /// Second half of an update, run from the downloaded file: wait for the old program to exit, put a copy of this file in its
    /// place, start it and quit. If that fails, the old program is started again. Returns true when this process should exit straight away.
    /// </summary>
    public static bool FinishUpdate(string[] args)
    {
        var i = Array.IndexOf(args, "--finish-update");
        if (i < 0 || i + 1 >= args.Length) return false;
        var target = args[i + 1];
        var rest = args.Where((_, k) => k != i && k != i + 1).ToList();
        var w = rest.IndexOf("--wait-pid");
        if (w >= 0 && w + 1 < rest.Count)
        {
            if (int.TryParse(rest[w + 1], out var pid)) { try { Process.GetProcessById(pid).WaitForExit(60_000); } catch { } }
            rest.RemoveRange(w, 2);
        }
        // copy first, then swap in one step, so a full disk or a power cut can't leave half a program
        var copy = Path.Combine(Path.GetDirectoryName(target)!, Path.GetFileNameWithoutExtension(target) + ".update-copy" + Path.GetExtension(target));
        for (var n = 0; n < 40; n++)
        {
            try { File.Copy(Exe, copy, overwrite: true); File.Move(copy, target, overwrite: true); break; }
            catch { Thread.Sleep(500); }
        }
        var psi = new ProcessStartInfo(target) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target)! };
        foreach (var a in rest) psi.ArgumentList.Add(a);
        psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(psi);
        return true;
    }

    /// <summary>Remove what earlier updates and broken-off downloads left behind, but keep a newer version that is still to be installed.</summary>
    public static void CleanUp()
    {
        if (!CanSelfUpdate) return;
        var keep = StagedFiles().Where(f => StagedVersion(f) > Current).ToList();
        var dir = Path.GetDirectoryName(Exe)!;
        // ".new" is the download of versions up to 1.3.0
        foreach (var f in StagedFiles().Append(Path.Combine(dir, Path.GetFileNameWithoutExtension(Exe) + ".new" + Path.GetExtension(Exe))))
        {
            if (keep.Any(k => f == k || f == k + ".tried")) continue;
            for (var n = 0; n < 10 && File.Exists(f); n++) { try { File.Delete(f); } catch { Thread.Sleep(500); } }
        }
    }
}

/// <summary>Looks for updates at start-up and every 6 hours, and downloads them in the background.</summary>
public class UpdateCheckLoop(Updater up, IConfiguration cfg) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (cfg["Update:Auto"] == "false") return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stop);
            while (!stop.IsCancellationRequested)
            {
                await up.CheckAsync();
                // optional: install without asking (unattended PCs, and the Windows update test)
                if (cfg["Update:AutoInstall"] == "true" && up.UpdateAvailable) await up.InstallAsync();
                else if (up.UpdateAvailable && Updater.CanSelfUpdate) await up.DownloadAsync();
                // the internet may come up later than the PC does
                await Task.Delay(up.Error == null ? TimeSpan.FromHours(6) : TimeSpan.FromMinutes(30), stop);
            }
        }
        catch (OperationCanceledException) { }
    }
}
