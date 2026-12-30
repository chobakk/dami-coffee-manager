using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using CafeDami.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeDami.Services;

public record ReleaseInfo(Version Version, string Tag, string Notes, DateTime Published, string AssetUrl, long Size, string Page);

/// <summary>
/// Checks GitHub Releases for a newer DamiCafe.exe, downloads it, backs up the database and swaps the program file.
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
    public bool ShouldPrompt => UpdateAvailable && !Busy && DismissedTag != Latest!.Tag;
    public void Dismiss() { DismissedTag = Latest?.Tag; Notify(); }
    public void Remind() { DismissedTag = null; Notify(); }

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
    public bool Busy { get; private set; }
    public bool UpdateAvailable => Latest != null && Latest.Version > Current;
    public event Action? Changed;

    /// <summary>Only a published program can replace itself (not "dotnet run"). On Windows that is the DamiCafe.exe desktop app.</summary>
    public static bool CanSelfUpdate => Environment.ProcessPath is { } p && !Path.GetFileNameWithoutExtension(p).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
        && (OperatingSystem.IsWindows() ? CafeHost.IsDesktop : true);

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
                url, asset.GetProperty("size").GetInt64(), r.GetProperty("html_url").GetString() ?? "");
            Error = null;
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

    /// <summary>Download the new program, back up the database, swap the files and restart.</summary>
    public async Task<bool> InstallAsync()
    {
        if (Busy || Latest == null || !UpdateAvailable) return false;
        if (!CanSelfUpdate) { Error = "به‌روزرسانی خودکار فقط در نسخه نصبی (DamiCafe.exe) کار می‌کند"; Notify(); return false; }
        Busy = true; Error = null; Progress = 0;
        var exe = Environment.ProcessPath!;
        var dir = Path.GetDirectoryName(exe)!;
        var newFile = Path.Combine(dir, Path.GetFileNameWithoutExtension(exe) + ".new" + Path.GetExtension(exe));
        try
        {
            // 1. download
            Status = "در حال دانلود نسخه جدید…"; Notify();
            using (var h = Client())
            {
                h.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
                using var res = await h.GetAsync(Latest.AssetUrl, HttpCompletionOption.ResponseHeadersRead);
                res.EnsureSuccessStatusCode();
                var total = res.Content.Headers.ContentLength ?? Latest.Size;
                await using var src = await res.Content.ReadAsStreamAsync();
                await using var dst = File.Create(newFile);
                var buf = new byte[81920]; long done = 0; int n; var lastTick = 0L;
                while ((n = await src.ReadAsync(buf)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n)); done += n;
                    if (total > 0 && Environment.TickCount64 - lastTick > 250) { Progress = 100.0 * done / total; lastTick = Environment.TickCount64; Notify(); }
                }
                if (total > 0 && done != total) throw new Exception("دانلود ناقص ماند");
            }
#if !WIN7
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(newFile, File.GetUnixFileMode(exe));
#endif
            Progress = 100;

            // 2. back up the database (a consistent copy, even while it is in use)
            Status = "پشتیبان‌گیری از اطلاعات…"; Notify();
            var backups = Path.Combine(dir, "backups");
            Directory.CreateDirectory(backups);
            var bak = Path.Combine(backups, $"cafe-before-{Latest.Tag}-{DateTime.Now:yyyyMMdd-HHmm}.db");
            if (File.Exists(CafeHost.DbPath))   // nothing to back up before first-run setup (and don't create an empty db)
                await using (var db = await dbf.CreateDbContextAsync())
                    await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", bak);

            // 3. start the downloaded program in "finish update" mode. It waits for this one to exit,
            //    copies itself over DamiCafe.exe and starts it. (A running program file can't be overwritten.)
            Status = "نصب و راه‌اندازی دوباره…"; Notify();
            var psi = new ProcessStartInfo(newFile) { UseShellExecute = false, WorkingDirectory = dir };
            psi.ArgumentList.Add("--finish-update"); psi.ArgumentList.Add(exe);
            psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
            var old = Environment.GetCommandLineArgs().Skip(1).ToList();
            for (var k = 0; k < old.Count; k++)
            {
                if (old[k] is "--wait-pid" or "--updated-from") { k++; continue; }   // these are per run
                if (old[k] != "--no-browser") psi.ArgumentList.Add(old[k]);
            }
            psi.ArgumentList.Add("--updated-from"); psi.ArgumentList.Add(Current.ToString());
            Process.Start(psi);
            _ = Task.Delay(1000).ContinueWith(_ => life.StopApplication());
            return true;
        }
        catch (Exception e)
        {
            log.LogError(e, "Update failed");
            Error = "به‌روزرسانی انجام نشد: " + e.Message;
            try { if (File.Exists(newFile)) File.Delete(newFile); } catch { }
            Busy = false; Status = ""; Notify();
            return false;
        }
    }

    /// <summary>
    /// Second half of an update, run from DamiCafe.new.exe: wait for the old program to exit, copy this file over it,
    /// start it and quit. Returns true when this process should exit straight away.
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
        for (var n = 0; ; n++)
        {
            try { File.Copy(Environment.ProcessPath!, target, overwrite: true); break; }
            catch when (n < 40) { Thread.Sleep(500); }
        }
        var psi = new ProcessStartInfo(target) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target)! };
        foreach (var a in rest.Where(a => a != "--no-browser")) psi.ArgumentList.Add(a);
        psi.ArgumentList.Add("--no-browser");
        psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(psi);
        return true;
    }

    /// <summary>Remove the downloaded copy left behind by an update.</summary>
    public static void CleanUp()
    {
        if (Environment.ProcessPath is not { } exe) return;
        var dir = Path.GetDirectoryName(exe)!;
        foreach (var tag in new[] { ".new", ".old" })
        {
            var f = Path.Combine(dir, Path.GetFileNameWithoutExtension(exe) + tag + Path.GetExtension(exe));
            for (var n = 0; n < 10 && File.Exists(f); n++) { try { File.Delete(f); } catch { Thread.Sleep(500); } }
        }
    }
}

/// <summary>Looks for updates at start-up and every 6 hours.</summary>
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
                await Task.Delay(TimeSpan.FromHours(6), stop);
            }
        }
        catch (OperationCanceledException) { }
    }
}
