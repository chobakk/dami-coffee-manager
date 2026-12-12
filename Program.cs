using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CafeDami.Components;
using CafeDami.Data;
using CafeDami.Services;
using Microsoft.EntityFrameworkCore;

// ---- update step 2 (running from the downloaded copy): replace DamiCafe.exe and restart it ----
if (Updater.FinishUpdate(args)) return;

// ---- started by an update: wait for the previous process to exit ----
var waitIdx = Array.IndexOf(args, "--wait-pid");
if (waitIdx >= 0 && waitIdx + 1 < args.Length && int.TryParse(args[waitIdx + 1], out var oldPid))
{
    try { Process.GetProcessById(oldPid).WaitForExit(30_000); } catch { /* already gone */ }
    args = args.Where((_, i) => i != waitIdx && i != waitIdx + 1).ToArray();
}
var openBrowser = !args.Contains("--no-browser");
args = args.Where(a => a != "--no-browser").ToArray();

var isDev = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development";
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // the installed app keeps everything next to DamiCafe.exe, wherever it is started from
    ContentRootPath = isDev ? null : AppContext.BaseDirectory,
});

// keep the console window readable for café staff
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Error);
if (!isDev) builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

// ---- address: the installed app listens on the café network, port 5000 by default ----
var port = int.TryParse(builder.Configuration["Port"], out var p) ? p : 5000;
var urlsGiven = builder.Configuration["urls"] != null || Environment.GetEnvironmentVariable("ASPNETCORE_URLS") != null;
if (!isDev && !urlsGiven)
{
    if (!PortFree(port))
    {
        // already running: just open it
        Console.WriteLine($"Dami is already running on port {port}.");
        if (openBrowser) OpenBrowser($"http://localhost:{port}");
        return;
    }
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// ---- database: one file. Installed app: cafe.db next to DamiCafe.exe. Development: ./data/cafe.db ----
var dbPath = builder.Configuration["Database:Path"]
    ?? (isDev ? Path.Combine(builder.Environment.ContentRootPath, "data", "cafe.db") : Path.Combine(AppContext.BaseDirectory, "cafe.db"));
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbPath))!);
builder.Services.AddDbContextFactory<CafeDb>(o => o.UseSqlite($"Data Source={dbPath}"));
builder.Services.AddSingleton<CafeStore>();
builder.Services.AddSingleton<Updater>();
builder.Services.AddHostedService<UpdateCheckLoop>();
builder.Services.AddScoped<Session>();
builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var app = builder.Build();
Updater.CleanUp();
app.Services.GetRequiredService<CafeStore>(); // create + seed the database at start-up

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error", createScopeForErrors: true);
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

var embedded = new EmbeddedWeb();
if (embedded.HasFiles) app.UseStaticFiles(new StaticFileOptions { FileProvider = embedded }); // single-file release
app.UseAntiforgery();
if (!embedded.HasFiles) app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Lifetime.ApplicationStarted.Register(() =>
{
    if (isDev || urlsGiven) return;
    Console.WriteLine();
    Console.WriteLine($"  Dami café manager v{Updater.Current} is running.  Keep this window open.");
    Console.WriteLine($"  On this computer:      http://localhost:{port}");
    foreach (var ip in LanAddresses()) Console.WriteLine($"  Tablets / phones:      http://{ip}:{port}");
    Console.WriteLine($"  Database:              {Path.GetFullPath(dbPath)}");
    Console.WriteLine();
    if (openBrowser) OpenBrowser($"http://localhost:{port}");
});
app.Run();

static bool PortFree(int port)
{
    try { var l = new TcpListener(IPAddress.Any, port); l.Start(); l.Stop(); return true; }
    catch (SocketException) { return false; }
}

static void OpenBrowser(string url)
{
    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* no browser on this machine */ }
}

static IEnumerable<string> LanAddresses() =>
    System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
        .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
        .Select(a => a.ToString()).Distinct();
