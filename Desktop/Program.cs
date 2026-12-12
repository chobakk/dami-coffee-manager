using System.IO;
using System.Windows;
using CafeDami.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CafeDami.Desktop;

public static class Program
{
    /// <summary>Where the app keeps browser-engine cache and crash notes (not next to the exe).</summary>
    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dami");

    [STAThread]
    public static int Main(string[] args)
    {
        CafeHost.IsDesktop = true;
        var a = CafeHost.Prepare(args);       // finish an update / wait for the previous version
        if (a == null) return 0;
        a = a.Where(x => x != "--no-browser").ToArray();

        using var single = new Mutex(true, "Dami.CafeManager.Desktop", out var first);
        if (!first)
        {
            MessageBox.Show("برنامه دمی همین الان باز است.", "دمی", MessageBoxButton.OK, MessageBoxImage.Information,
                MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            return 0;
        }

        // the built-in web server is for tablets, phones and the QR menu; pick a free port if 5000 is taken
        CafeHost.PortBusy(a);
        var port = CafeHost.Port;
        for (var i = 0; i < 10 && !CafeHost.PortFree(port); i++) port++;
        a = [.. a.Where(x => !x.StartsWith("--Port", StringComparison.OrdinalIgnoreCase)), $"--Port={port}"];

        WebApplication host;
        try
        {
            host = CafeHost.Build(a, s => { s.AddWpfBlazorWebView(); s.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider, ErrorLogProvider>(); });
            host.StartAsync().GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            Crash(e);
            return 1;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) => { Crash(e.Exception); e.Handled = true; };
        // an update stops the web host: close the window too, the new version opens by itself
        host.Lifetime.ApplicationStopping.Register(() => app.Dispatcher.BeginInvoke(() => app.Shutdown()));
        app.Run(new MainWindow(host.Services));

        try { host.StopAsync().Wait(TimeSpan.FromSeconds(5)); } catch { }
        return 0;
    }

    static void Crash(Exception e)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "crash.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] v{Updater.Current}\n{e}\n\n");
        }
        catch { }
        MessageBox.Show("خطایی پیش آمد:\n" + e.Message + "\n\nجزئیات در " + Path.Combine(DataDir, "crash.log"), "دمی",
            MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
    }
}
