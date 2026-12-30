using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CafeDami.Components;
using CafeDami.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeDami.Services;

/// <summary>
/// Builds the café's web host. Used by the Windows desktop app (DamiCafe.exe, which also shows the app in its own window)
/// and by the plain server build (tablets, Linux, development).
/// </summary>
public static class CafeHost
{
    public static int Port { get; private set; } = 5000;
    public static string DbPath { get; private set; } = "";
    /// <summary>True in the Windows desktop app (its own window instead of a browser).</summary>
    public static bool IsDesktop { get; set; }
    /// <summary>True when the web server for tablets/phones is listening on the network.</summary>
    public static bool Lan { get; private set; }

    /// <summary>Handles the restart after an update. Returns null when this process should exit now.</summary>
    public static string[]? Prepare(string[] args)
    {
        if (Updater.FinishUpdate(args)) return null;
        var i = Array.IndexOf(args, "--wait-pid");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var pid))
        {
            try { Process.GetProcessById(pid).WaitForExit(30_000); } catch { /* already gone */ }
            args = args.Where((_, k) => k != i && k != i + 1).ToArray();
        }
        return args;
    }

    public static bool IsDev => Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development";

    /// <summary>Port number from settings (default 5000) and whether something already uses it.</summary>
    public static bool PortBusy(string[] args)
    {
        var cfg = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory).AddJsonFile("appsettings.json", optional: true).AddCommandLine(args).Build();
        Port = int.TryParse(cfg["Port"], out var p) ? p : 5000;
        return !PortFree(Port);
    }

    public static WebApplication Build(string[] args, Action<IServiceCollection>? extra = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // the installed app keeps everything next to DamiCafe.exe, wherever it is started from
            ContentRootPath = IsDev ? null : AppContext.BaseDirectory,
        });
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Error);
        if (!IsDev) builder.Logging.AddFilter("Microsoft", LogLevel.Warning);

        // the web server lets tablets, phones and the QR menu reach the café (port 5000 by default)
        Port = int.TryParse(builder.Configuration["Port"], out var p) ? p : 5000;
        var urlsGiven = builder.Configuration["urls"] != null || Environment.GetEnvironmentVariable("ASPNETCORE_URLS") != null;
        if (!IsDev && !urlsGiven) builder.WebHost.UseUrls($"http://0.0.0.0:{Port}");
        Lan = !IsDev || urlsGiven;

        // one database file: next to DamiCafe.exe when installed, ./data/cafe.db in development
        DbPath = builder.Configuration["Database:Path"]
            ?? (IsDev ? Path.Combine(builder.Environment.ContentRootPath, "data", "cafe.db") : Path.Combine(AppContext.BaseDirectory, "cafe.db"));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(DbPath))!);
        builder.Services.AddDbContextFactory<CafeDb>(o => o.UseSqlite($"Data Source={DbPath}"));
        builder.Services.AddSingleton<CafeStore>();
        builder.Services.AddSingleton<Updater>();
        builder.Services.AddHostedService<UpdateCheckLoop>();
        builder.Services.AddSingleton<Sms>();
        builder.Services.AddHostedService<BirthdaySmsLoop>();
        builder.Services.AddScoped<Session>();
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
#if WIN7
        builder.Services.AddRazorPages();
        builder.Services.AddServerSideBlazor();
#else
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
#endif
        extra?.Invoke(builder.Services);

        var app = builder.Build();
        Updater.CleanUp();
        app.Services.GetRequiredService<CafeStore>(); // open (or wait for first-run setup of) the database

#if !WIN7
        if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error", createScopeForErrors: true);
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
#endif
        var embedded = new EmbeddedWeb();
        if (embedded.HasFiles) app.UseStaticFiles(new StaticFileOptions { FileProvider = embedded }); // single-file release
#if WIN7
        app.UseStaticFiles();   // wwwroot in development, and Blazor's own _framework scripts
        app.UseRouting();
        app.MapBlazorHub();
        app.MapFallbackToPage("/_Host");
#else
        app.UseAntiforgery();
        if (!embedded.HasFiles) app.MapStaticAssets();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
#endif
        return app;
    }

    public static bool PortFree(int port)
    {
        try { var l = new TcpListener(IPAddress.Any, port); l.Start(); l.Stop(); return true; }
        catch (SocketException) { return false; }
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { /* nothing to open it with */ }
    }

    public static List<string> LanAddresses() =>
        System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .Select(a => a.ToString()).Distinct().ToList();

    /// <summary>The address tablets and phones should open (first network address, or localhost).</summary>
    public static string NetworkUrl => $"http://{LanAddresses().FirstOrDefault() ?? "localhost"}:{Port}/";
}
