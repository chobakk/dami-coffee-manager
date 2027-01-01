using System.IO;
using System.Windows;
using CafeDami.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CafeDami.Desktop;

public static class Program
{
    /// <summary>Where the app keeps browser-engine cache and crash notes (not next to the exe).</summary>
    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dami");

#if WIN7
    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);

    /// <summary>
    /// .NET needs Windows 7's KB3063858 (AddDllDirectory) and only gets it after a restart. If it is missing,
    /// apply the copy that the setup left in redist\ (elevated) instead of crashing, then ask for a restart.
    /// </summary>
    static bool Windows7Ready()
    {
        if (GetProcAddress(GetModuleHandle("kernel32.dll"), "AddDllDirectory") != IntPtr.Zero) return true;
        var fix = Path.Combine(AppContext.BaseDirectory, "redist", "fix-win7.cmd");
        var rtl = MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign;
        if (!File.Exists(fix))
        {
            MessageBox.Show("ویندوز ۷ این کامپیوتر به‌روزرسانی KB3063858 را لازم دارد. دمی را با DamiSetup-win7.exe نصب کنید.", "دمی", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, rtl);
            return false;
        }
        var ok = MessageBox.Show("ویندوز ۷ این کامپیوتر یک اصلاحیه کوچک لازم دارد (فقط یک بار).\n\nاگر قبلاً نصب شده، فقط کامپیوتر را ری‌استارت کنید.\nبرای نصب الان «Yes» را بزنید و اجازه دهید.",
            "دمی", MessageBoxButton.YesNo, MessageBoxImage.Information, MessageBoxResult.Yes, rtl);
        if (ok != MessageBoxResult.Yes) return false;
        try
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c \"{fix}\"")
                { UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden });
            p?.WaitForExit();
            MessageBox.Show("انجام شد. حالا کامپیوتر را ری‌استارت کنید و دمی را دوباره باز کنید.", "دمی", MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, rtl);
        }
        catch { /* the person said no to the admin prompt */ }
        return false;
    }
#endif

    [STAThread]
    public static int Main(string[] args)
    {
#if WIN7
        if (!Windows7Ready()) return 0;
#endif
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
            host = CafeHost.Build(a, s => s.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider, ErrorLogProvider>());
            if (host.Services.GetRequiredService<Updater>().InstallDownloaded()) return 0;
            if (!CafeHost.IsDev) Reporter.Default.Start();
            host.StartAsync().GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            Crash(e);
            return 1;
        }

        // a private WebView2 next to the program (the Windows 7 setup ships one) wins over an installed one
        var ownWebView = Path.Combine(AppContext.BaseDirectory, "WebView2");
        if (File.Exists(Path.Combine(ownWebView, "msedgewebview2.exe")))
            Environment.SetEnvironmentVariable("WEBVIEW2_BROWSER_EXECUTABLE_FOLDER", ownWebView);

        // the window needs Microsoft's WebView2 (built into Windows 10/11; a one-time install on Windows 7)
        try { Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch
        {
            MessageBox.Show("برای باز شدن دمی، برنامه رایگان «Microsoft Edge WebView2» لازم است.\n\nبعد از زدن OK صفحه دانلود باز می‌شود: «Evergreen Bootstrapper» یا «Evergreen Standalone x64» را نصب کنید و دمی را دوباره باز کنید.",
                "دمی", MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            CafeHost.OpenUrl("https://developer.microsoft.com/microsoft-edge/webview2/consumer/");
            try { host.StopAsync().Wait(TimeSpan.FromSeconds(3)); } catch { }
            return 0;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) => { Crash(e.Exception); e.Handled = true; };
        // an update stops the web host: close the window too, the new version opens by itself
        host.Lifetime.ApplicationStopping.Register(() => app.Dispatcher.BeginInvoke(() => app.Shutdown()));
        app.Run(new MainWindow(WindowServices(host.Services)));

        try { host.StopAsync().Wait(TimeSpan.FromSeconds(5)); } catch { }
        return 0;
    }

    /// <summary>
    /// The window gets its own services: the web server's Blazor services (navigation, JS) are made for browsers
    /// and do not work inside the app window. The café data itself is shared, so window and tablets stay in sync.
    /// </summary>
    static IServiceProvider WindowServices(IServiceProvider web)
    {
        var s = new ServiceCollection();
        s.AddWpfBlazorWebView();
        s.AddLogging(b => b.AddProvider(new ErrorLogProvider()));
        s.AddSingleton(web.GetRequiredService<IConfiguration>());
        s.AddSingleton(web.GetRequiredService<CafeStore>());
        s.AddSingleton(web.GetRequiredService<Updater>());
        s.AddSingleton(web.GetRequiredService<Sms>());
        s.AddSingleton(web.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>());
        s.AddScoped<Session>();
        s.AddSingleton<SilentPrinter>();
        s.AddScoped<Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage.ProtectedSessionStorage>();
        return s.BuildServiceProvider();
    }

    static void Crash(Exception e)
    {
        Reporter.Default.SaveCrash(e, "window");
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
