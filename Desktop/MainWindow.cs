using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CafeDami.Components;
using CafeDami.Services;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Web.WebView2.Core;

namespace CafeDami.Desktop;

/// <summary>The app window. It hosts the café screens directly (WebView2), without a browser or a web address.</summary>
public sealed class MainWindow : Window
{
    readonly CafeStore _store;

    public MainWindow(IServiceProvider services)
    {
        _store = services.GetRequiredService<CafeStore>();
        Width = 1366; Height = 860; MinWidth = 1024; MinHeight = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Maximized;
        Background = new SolidColorBrush(Color.FromRgb(0x1c, 0x12, 0x0d));
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/dami.ico")); } catch { }
        UpdateTitle();
        _store.Changed += OnChanged;

        var view = new CafeWebView { HostPage = "wwwroot/desktop.html", Services = services };
        view.RootComponents.Add(new RootComponent { Selector = "#app", ComponentType = typeof(Routes) });
        // keep WebView2's cache in the user's AppData, so only DamiCafe.exe and cafe.db sit in the café folder
        view.BlazorWebViewInitializing += (_, e) =>
        {
            Directory.CreateDirectory(Program.DataDir);
            e.UserDataFolder = Path.Combine(Program.DataDir, "WebView2");
        };
        // feel like a normal Windows app: no browser right-click menu, devtools, zoom, status bar or Ctrl+F/print/refresh keys
        view.BlazorWebViewInitialized += (_, e) =>
        {
            var core = e.WebView.CoreWebView2;
            WebDiagnostics.Attach(core);
            var st = core.Settings;
#if !DEBUG
            st.AreDefaultContextMenusEnabled = false;
            st.AreDevToolsEnabled = false;
            st.AreBrowserAcceleratorKeysEnabled = false;
#endif
            st.IsZoomControlEnabled = false;
            st.IsStatusBarEnabled = false;
            st.IsPinchZoomEnabled = false;
            st.IsSwipeNavigationEnabled = false;
            st.IsGeneralAutofillEnabled = false;
            st.IsPasswordAutosaveEnabled = false;
            SetUpPrinting(core, services.GetRequiredService<SilentPrinter>());
        };
        // links to other sites (Neshan, Google Maps, GitHub…) open in the normal browser
        view.UrlLoading += (_, e) =>
        {
            if (!IsAppHost(e.Url.Host)) e.UrlLoadingStrategy = UrlLoadingStrategy.OpenExternally;
        };
        Content = view;
    }

    /// <summary>Receipts and kitchen tickets print straight to the chosen printer (Persian text as on screen), no dialog.</summary>
    void SetUpPrinting(CoreWebView2 core, SilentPrinter printer)
    {
        try
        {
            using var server = new LocalPrintServer();
            printer.Printers = server.GetPrintQueues([EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections])
                .Select(q => q.FullName).ToArray();
        }
        catch { } // no print spooler: the name can still be typed
        printer.Print = name => Dispatcher.Invoke(async () =>
        {
            var ps = core.Environment.CreatePrintSettings();
            ps.ShouldPrintHeaderAndFooter = false;
            ps.ShouldPrintBackgrounds = true;
            ps.MarginTop = ps.MarginBottom = ps.MarginLeft = ps.MarginRight = 0;
            if (name != "") ps.PrinterName = name;
            return await core.PrintAsync(ps) == CoreWebView2PrintStatus.Succeeded;
        });
    }

    // BlazorWebView serves the app from 0.0.0.0 or 0.0.0.1 depending on the .NET version
    static bool IsAppHost(string host) => host is "0.0.0.0" or "0.0.0.1" or "localhost";

    void OnChanged() => Dispatcher.BeginInvoke(UpdateTitle);

    void UpdateTitle()
    {
        var name = _store.NeedsSetup ? "راه‌اندازی" : _store.Settings.CafeName;
        Title = $"{name} · دمی  v{Updater.Current.ToString(3)}";
    }

    protected override void OnClosed(EventArgs e)
    {
        _store.Changed -= OnChanged;
        base.OnClosed(e);
    }
}

/// <summary>Serves the web files from inside DamiCafe.exe (single-file release).</summary>
sealed class CafeWebView : BlazorWebView
{
    public override IFileProvider CreateFileProvider(string contentRootDir)
    {
        var embedded = new EmbeddedWeb();
        return embedded.HasFiles ? embedded : base.CreateFileProvider(contentRootDir);
    }
}
