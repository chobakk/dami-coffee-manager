using System.Globalization;
using System.Text.RegularExpressions;

namespace CafeDami.Components.Shared;

/// <summary>Map links for a café location, and reading a location out of a pasted map link.</summary>
public static partial class MapLinks
{
    static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
    public static string Neshan(double lat, double lng) => $"https://neshan.org/maps/@{F(lat)},{F(lng)},16z,0p";
    public static string Balad(double lat, double lng) => $"https://balad.ir/location?latitude={F(lat)}&longitude={F(lng)}&zoom=16";
    public static string Google(double lat, double lng) => $"https://www.google.com/maps/search/?api=1&query={F(lat)},{F(lng)}";
    public static string Text(double lat, double lng) => $"{F(lat)}, {F(lng)}";

    /// <summary>Accepts a Google Maps / Neshan / Balad link or plain "35.7, 51.4".</summary>
    public static (double Lat, double Lng)? Parse(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var s = Services.Fmt.ToEn(Uri.UnescapeDataString(input.Trim()));
        var m = Balad().Match(s);
        if (m.Success) return Ok(m.Groups[1].Value, m.Groups[2].Value);
        m = Pair().Match(s);
        return m.Success ? Ok(m.Groups[1].Value, m.Groups[2].Value) : null;
    }

    static (double, double)? Ok(string a, string b)
    {
        if (!double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var lng)) return null;
        return lat is >= -90 and <= 90 && lng is >= -180 and <= 180 ? (lat, lng) : null;
    }

    const string BaladRx = @"latitude=(-?\d+(?:\.\d+)?)&longitude=(-?\d+(?:\.\d+)?)";
    const string PairRx = @"(-?\d{1,2}\.\d{3,})\s*,\s*(-?\d{1,3}\.\d{3,})";
#if WIN7
    static readonly Regex BaladR = new(BaladRx), PairR = new(PairRx);
    static Regex Balad() => BaladR;
    static Regex Pair() => PairR;
#else
    [GeneratedRegex(BaladRx)] private static partial Regex Balad();
    [GeneratedRegex(PairRx)] private static partial Regex Pair();
#endif
}
