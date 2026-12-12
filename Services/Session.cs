using CafeDami.Data;

namespace CafeDami.Services;

public record Toast(string Id, string Text, string Tone);
public record PrintJob(string Kind, string Id);

/// <summary>Per-browser-tab state: who is signed in, toasts and what to print.</summary>
public class Session(CafeStore store)
{
    public string? UserId { get; private set; }
    public Staff? Me => store.Staff.FirstOrDefault(s => s.Id == UserId);
    public List<Toast> Toasts { get; } = [];
    public PrintJob? Print { get; private set; }
    public bool PrintPending { get; set; }
    public event Action? Changed;

    public bool Login(string pin)
    {
        var s = store.Staff.FirstOrDefault(x => x.Active && x.Pin == pin);
        if (s == null) return false;
        UserId = s.Id; Changed?.Invoke();
        return true;
    }
    public void Restore(string id)
    {
        if (store.Staff.Any(x => x.Id == id && x.Active)) { UserId = id; Changed?.Invoke(); }
    }
    public void Logout() { UserId = null; Changed?.Invoke(); }

    public void Toast(string text, string tone = "ok")
    {
        var t = new Toast(NewId.Make(), text, tone);
        Toasts.Add(t); Changed?.Invoke();
        _ = Task.Delay(2800).ContinueWith(_ => { Toasts.Remove(t); Changed?.Invoke(); });
    }

    public void PrintDoc(string kind, string id) { Print = new(kind, id); PrintPending = true; Changed?.Invoke(); }

    public bool Can(params Role[] roles) => Me != null && roles.Contains(Me.Role);
}
