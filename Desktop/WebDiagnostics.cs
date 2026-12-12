using System.IO;
using Microsoft.Web.WebView2.Core;

namespace CafeDami.Desktop;

/// <summary>Writes page errors (script errors, console.error, failed loads) to %LOCALAPPDATA%\Dami\error.log.</summary>
static class WebDiagnostics
{
    static void Write(string text)
    {
        try
        {
            Directory.CreateDirectory(Program.DataDir);
            File.AppendAllText(ErrorLogProvider.FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] page: {text}\n\n");
        }
        catch { }
    }

    public static async void Attach(CoreWebView2 core)
    {
        try
        {
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) Write($"navigation failed: {core.Source} ({e.WebErrorStatus}, HTTP {e.HttpStatusCode})");
            };
            core.GetDevToolsProtocolEventReceiver("Runtime.exceptionThrown")
                .DevToolsProtocolEventReceived += (_, e) => Write("exception " + e.ParameterObjectAsJson);
            core.GetDevToolsProtocolEventReceiver("Runtime.consoleAPICalled")
                .DevToolsProtocolEventReceived += (_, e) =>
                {
                    if (e.ParameterObjectAsJson.Contains("\"type\":\"error\"") || e.ParameterObjectAsJson.Contains("\"type\":\"warning\""))
                        Write("console " + e.ParameterObjectAsJson);
                };
            core.GetDevToolsProtocolEventReceiver("Log.entryAdded")
                .DevToolsProtocolEventReceived += (_, e) =>
                {
                    if (e.ParameterObjectAsJson.Contains("\"level\":\"error\"")) Write("log " + e.ParameterObjectAsJson);
                };
            await core.CallDevToolsProtocolMethodAsync("Runtime.enable", "{}");
            await core.CallDevToolsProtocolMethodAsync("Log.enable", "{}");
        }
        catch (Exception ex) { Write("diagnostics off: " + ex.Message); }
    }
}
