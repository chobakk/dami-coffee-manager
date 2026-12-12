using System.Globalization;
using CafeDami.Data;

namespace CafeDami.Services;

/// <summary>Persian digits, Rial amounts and Jalali (Shamsi) dates.</summary>
public static class Fmt
{
    const string FaDigits = "۰۱۲۳۴۵۶۷۸۹";
    static readonly PersianCalendar Pc = new();
    static readonly string[] Months = ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];
    static readonly string[] Days = ["یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه"];

    public static string Fa(object? v) => new((v?.ToString() ?? "").Select(c => c is >= '0' and <= '9' ? FaDigits[c - '0'] : c).ToArray());
    public static string ToEn(string s) => new(s.Select(c => FaDigits.IndexOf(c) is var i and >= 0 ? (char)('0' + i) : c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c).ToArray());
    public static string Num(double n) => Fa(Math.Round(n).ToString("N0", CultureInfo.InvariantCulture));
    public static string Money(long rial, bool unit = true) => unit ? $"{Num(rial)} ریال" : Num(rial);
    public static string Money(double rial, bool unit = true) => Money((long)Math.Round(rial), unit);
    public static string Pct(double v) => $"{Fa(Math.Round(v))}٪";

    public static string JDate(DateTime d) => $"{Fa(Pc.GetDayOfMonth(d))} {Months[Pc.GetMonth(d) - 1]} {Fa(Pc.GetYear(d))}";
    public static string JShort(DateTime d) => Fa($"{Pc.GetMonth(d):00}/{Pc.GetDayOfMonth(d):00}");
    public static string JFull(DateTime d) => $"{Days[(int)d.DayOfWeek]}، {JDate(d)}";
    public static string JTime(DateTime d) => Fa(d.ToString("HH:mm", CultureInfo.InvariantCulture));
    public static string JDateTime(DateTime d) => $"{JDate(d)} · {JTime(d)}";
    public static int MinutesSince(DateTime d) => Math.Max(0, (int)(DateTime.Now - d).TotalMinutes);
    public static string Duration(int mins) => mins < 60 ? $"{Fa(mins)} دقیقه" : $"{Fa(mins / 60)} ساعت و {Fa(mins % 60)} دقیقه";

    public static string UnitName(Unit u) => u switch { Unit.G => "گرم", Unit.Ml => "میلی‌لیتر", _ => "عدد" };
    public static string RoleName(Role r) => r switch { Role.Admin => "مدیر", Role.Cashier => "صندوقدار", Role.Barista => "باریستا", _ => "گارسون" };
    public static string PayName(PayMethod m) => m switch { PayMethod.Cash => "نقد", PayMethod.Card => "کارتخوان", PayMethod.Transfer => "کارت‌به‌کارت", _ => "نسیه" };
    public static string TypeName(OrderType t) => t switch { OrderType.DineIn => "سالن", OrderType.Takeaway => "بیرون‌بر", _ => "ارسال با پیک" };
    public static string KitchenName(KitchenStatus k) => k switch { KitchenStatus.New => "جدید", KitchenStatus.Preparing => "در حال آماده‌سازی", KitchenStatus.Ready => "آماده", _ => "تحویل شد" };
    public static string MoveName(StockMoveType t) => t switch { StockMoveType.Purchase => "خرید", StockMoveType.Sale => "مصرف فروش", StockMoveType.Waste => "ضایعات", _ => "اصلاح انبارگردانی" };

    public static string Csv(IEnumerable<IEnumerable<object?>> rows) =>
        "﻿" + string.Join("\n", rows.Select(r => string.Join(",", r.Select(c => "\"" + (c?.ToString() ?? "").Replace("\"", "\"\"") + "\""))));
}
