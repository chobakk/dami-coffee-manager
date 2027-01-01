using CafeDami.Services;

// Server build: runs the café in the browser (tablets, Linux, development).
// The Windows app is Desktop/DamiCafe.Desktop.csproj, which shows the same screens in its own window.
var a = CafeHost.Prepare(args);
if (a == null) return;
var openBrowser = !a.Contains("--no-browser");
a = a.Where(x => x != "--no-browser").ToArray();

if (!CafeHost.IsDev && CafeHost.PortBusy(a))
{
    Console.WriteLine($"Dami is already running on port {CafeHost.Port}.");
    if (openBrowser) CafeHost.OpenUrl($"http://localhost:{CafeHost.Port}");
    return;
}

var app = CafeHost.Build(a);
if (app.Services.GetRequiredService<Updater>().InstallDownloaded()) return;
if (!CafeHost.IsDev) Reporter.Default.Start();
app.Lifetime.ApplicationStarted.Register(() =>
{
    if (CafeHost.IsDev) return;
    Console.WriteLine();
    Console.WriteLine($"  Dami café manager v{Updater.Current} is running.  Keep this window open.");
    Console.WriteLine($"  On this computer:      http://localhost:{CafeHost.Port}");
    foreach (var ip in CafeHost.LanAddresses()) Console.WriteLine($"  Tablets / phones:      http://{ip}:{CafeHost.Port}");
    Console.WriteLine($"  Database:              {Path.GetFullPath(CafeHost.DbPath)}");
    Console.WriteLine();
    if (openBrowser) CafeHost.OpenUrl($"http://localhost:{CafeHost.Port}");
});
app.Run();
