using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using CafeDami.Data;

namespace CafeDami.Services;

/// <summary>Customer-club SMS through an Iranian panel (Kavenegar or SMS.ir); key and sender line come from Settings.</summary>
public class Sms(CafeStore store)
{
    static readonly PersianCalendar Pc = new();
    static readonly HttpClient Client = Updater.Http(TimeSpan.FromSeconds(30));

    public bool Enabled => store.Settings.SmsProvider != "" && store.Settings.SmsApiKey.Trim() != "";

    /// <summary>"0912 345 6789", "+98912…", "۰۹۱۲…" → "09123456789"; null when it is not an Iranian mobile.</summary>
    public static string? Mobile(string phone)
    {
        var d = new string(Fmt.ToEn(phone).Where(char.IsDigit).ToArray());
        if (d.StartsWith("0098")) d = d[4..]; else if (d.StartsWith("98") && d.Length == 12) d = d[2..];
        if (d.Length == 10 && d[0] == '9') d = "0" + d;
        return d.Length == 11 && d.StartsWith("09") ? d : null;
    }

    /// <summary>Fills {name} and {cafe} in a message for one customer.</summary>
    public string Text(string template, Customer c) => template.Replace("{name}", c.Name).Replace("{cafe}", store.Settings.CafeName);

    /// <summary>Customers who can get an SMS (valid mobile, not opted out).</summary>
    public static IEnumerable<Customer> Reachable(IEnumerable<Customer> list) => list.Where(c => !c.SmsOff && Mobile(c.Phone) != null);

    /// <summary>Sends one text per customer (same texts go in one request). Returns how many were accepted, or the panel's error.</summary>
    public async Task<(int Sent, string? Error)> SendAsync(IEnumerable<Customer> to, string template)
    {
        if (!Enabled) return (0, "پیامک در تنظیمات فعال نشده (سرویس و کلید API)");
        var sent = 0;
        foreach (var g in Reachable(to).GroupBy(c => Text(template, c)))
        {
            var err = await SendRawAsync(g.Select(c => Mobile(c.Phone)!).Distinct().ToList(), g.Key);
            if (err != null) return (sent, err);
            sent += g.Count();
        }
        return (sent, null);
    }

    public async Task<string?> SendRawAsync(List<string> mobiles, string text)
    {
        var s = store.Settings;
        try
        {
            foreach (var chunk in mobiles.Chunk(100)) // both panels cap one request's recipients
            {
                HttpResponseMessage r;
                if (s.SmsProvider == "kavenegar")
                {
                    var form = new Dictionary<string, string> { ["receptor"] = string.Join(",", chunk), ["message"] = text };
                    if (s.SmsSender.Trim() != "") form["sender"] = s.SmsSender.Trim(); // empty = the panel's default line
                    r = await Client.PostAsync($"https://api.kavenegar.com/v1/{Uri.EscapeDataString(s.SmsApiKey.Trim())}/sms/send.json", new FormUrlEncodedContent(form));
                    var j = await Json(r);
                    if (j?.TryGetProperty("return", out var ret) != true || ret.GetProperty("status").GetInt32() != 200)
                        return "کاوه‌نگار: " + (j?.TryGetProperty("return", out var e) == true ? e.GetProperty("message").GetString() : $"HTTP {(int)r.StatusCode}");
                }
                else
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.sms.ir/v1/send/bulk")
                    {
                        Content = JsonContent.Create(new { lineNumber = long.TryParse(s.SmsSender.Trim(), out var ln) ? ln : 0, messageText = text, mobiles = chunk }),
                    };
                    req.Headers.Add("X-API-KEY", s.SmsApiKey.Trim());
                    r = await Client.SendAsync(req);
                    var j = await Json(r);
                    if (j?.TryGetProperty("status", out var st) != true || st.GetInt32() != 1)
                        return "SMS.ir: " + (j?.TryGetProperty("message", out var m) == true ? m.GetString() : $"HTTP {(int)r.StatusCode}");
                }
            }
            return null;
        }
        catch (Exception ex) { return "ارسال نشد (اینترنت؟): " + ex.Message; }
    }

    static async Task<JsonElement?> Json(HttpResponseMessage r)
    {
        try { return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement; } catch { return null; }
    }

    /// <summary>Is today this customer's birthday? Birthday is Jalali "1375/04/12" (any digits, / or -).</summary>
    public static bool BirthdayToday(Customer c, DateTime today)
    {
        var p = Fmt.ToEn(c.Birthday).Split('/', '-', '.');
        return p.Length == 3 && int.TryParse(p[1], out var m) && int.TryParse(p[2], out var d)
            && m == Pc.GetMonth(today) && d == Pc.GetDayOfMonth(today);
    }

    /// <summary>Today's birthdays that have not had their SMS this year.</summary>
    public List<Customer> BirthdaysDue(DateTime today) =>
        Reachable(store.Customers).Where(c => BirthdayToday(c, today) && c.BirthdaySmsYear != Pc.GetYear(today)).ToList();

    public async Task<(int Sent, string? Error)> SendBirthdaysAsync()
    {
        var today = DateTime.Today;
        var due = BirthdaysDue(today);
        if (due.Count == 0) return (0, null);
        var res = await SendAsync(due, store.Settings.SmsBirthdayText);
        if (res.Error == null)
            foreach (var c in due) { var u = CafeStore.Clone(c); u.BirthdaySmsYear = Pc.GetYear(today); store.Upsert(u); }
        return res;
    }
}

/// <summary>Sends birthday SMS on its own once the café opens (when switched on in settings).</summary>
public class BirthdaySmsLoop(Sms sms, CafeStore store, ILogger<BirthdaySmsLoop> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stop);
            while (!stop.IsCancellationRequested)
            {
                // not before 9 AM, so nobody gets a text at midnight
                if (store.Settings.SmsBirthdayAuto && sms.Enabled && DateTime.Now.Hour >= 9)
                {
                    var (_, err) = await sms.SendBirthdaysAsync();
                    if (err != null) log.LogWarning("Birthday SMS: {Error}", err);
                }
                await Task.Delay(TimeSpan.FromMinutes(30), stop);
            }
        }
        catch (OperationCanceledException) { }
    }
}
