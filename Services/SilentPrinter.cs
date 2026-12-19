namespace CafeDami.Services;

/// <summary>
/// Prints the page straight to a printer, with no print dialog. Only the desktop window registers it (WebView2 can do this);
/// a tablet or phone in a browser does not have it and gets the normal print dialog.
/// </summary>
public class SilentPrinter
{
    /// <summary>Printer name ("" = Windows default) → true if it printed. Set once the window's WebView2 is ready.</summary>
    public Func<string, Task<bool>>? Print { get; set; }
    public string[] Printers { get; set; } = [];
}
