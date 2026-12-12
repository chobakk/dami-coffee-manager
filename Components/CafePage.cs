using CafeDami.Data;
using CafeDami.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace CafeDami.Components;

/// <summary>Base for every screen: gives access to the store and session, and re-renders when any device changes data.</summary>
public abstract class CafePage : ComponentBase, IDisposable
{
    [Inject] protected CafeStore S { get; set; } = default!;
    [Inject] protected Session Ses { get; set; } = default!;
    [Inject] protected IJSRuntime JS { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    protected Settings Set => S.Settings;

    protected override void OnInitialized()
    {
        S.Changed += Refresh;
        Ses.Changed += Refresh;
    }

    void Refresh() => _ = InvokeAsync(StateHasChanged);

    protected Task Download(string name, string content, string mime = "text/csv") => JS.InvokeVoidAsync("cafe.download", name, content, mime).AsTask();
    protected ValueTask<bool> Confirm(string msg) => JS.InvokeAsync<bool>("cafe.confirm", msg);
    protected ValueTask<string?> Prompt(string msg) => JS.InvokeAsync<string?>("cafe.prompt", msg);

    public virtual void Dispose()
    {
        S.Changed -= Refresh;
        Ses.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }
}
