namespace CafeDami.Data;

/// <summary>
/// The café's own menu («کافه نو», from the two menu PDFs the owner sent on 2026-12-12).
/// Prices on the printed menu are handwritten in thousand Toman; here they are stored in Rial (× 10,000).
/// Items whose price box was empty or unreadable get price 0 and are turned off until a price is entered.
/// </summary>
public static class CafeNoMenu
{
    public const string Name = "کافه نو";
    public const string Slogan = "سلیقه‌ی نو، لحظه‌ی نو";
    public const string Footer = "حال خوب تو، هدف ماست.";

    // (category, emoji, colour, station, items: (name, price in thousand Toman, emoji or null))
    static readonly (string Cat, string Emoji, string Color, Station St, (string Name, int K, string? Emoji)[] Items)[] Data =
    [
        ("قهوه‌های گرم", "☕", "#9e4318", Station.Bar, [
            ("اسپرسو تک", 80, null), ("اسپرسو دبل", 100, null), ("لاته", 180, null), ("لاته کارامل", 0, null), ("آمریکانو", 0, null),
            ("موکا", 0, null), ("کاپوچینو", 160, null), ("قهوه دله", 60, null), ("قهوه ترک", 0, null), ("قهوه شکلاتی", 150, null)]),
        ("قهوه‌های سرد", "🧊", "#0e7490", Station.Bar, [
            ("آیس لاته", 190, null), ("آیس کارامل ماکیاتو", 200, null), ("آیس لاته توت‌فرنگی", 200, null), ("آیس لاته فندق", 200, null),
            ("آیس لاته وانیل", 200, null), ("آیس آمریکانو", 160, null), ("آیس موکا", 0, null), ("فراپه موکا", 160, null), ("آیس چاکلت", 0, null),
            ("آفوگاتو", 180, "🍨"), ("کلد برو لیموناد", 200, "🍋")]),
        ("شیک و اسموتی", "🥤", "#be185d", Station.Bar, [
            ("شیک شکلات", 0, null), ("شیک توت‌فرنگی", 0, "🍓"), ("شیک لوتوس", 0, null), ("شیر موز", 0, "🍌"), ("شیر موز خرما", 0, "🍌"),
            ("آب هویج بستنی", 0, "🥕"), ("اسموتی طالبی", 0, "🍈"), ("اسموتی انبه", 0, "🥭"), ("اسموتی میوه‌های فصل", 0, "🍹"), ("اسموتی هندوانه", 0, "🍉"),
            ("شیک اورئو", 0, null), ("شیک بادام‌زمینی", 230, "🥜"), ("کافی براونی بستنی", 0, "🍨"), ("بستنی وانیلی", 0, "🍨"), ("بستنی شکلاتی", 0, "🍨"),
            ("بستنی سنتی", 0, "🍨"), ("بستنی سنتی زعفرانی", 0, "🍨")]),
        ("نوشیدنی‌های سرد", "🍹", "#15803d", Station.Bar, [
            ("موهیتو", 150, "🍃"), ("خاکشیر و تخم‌شربتی", 0, null), ("پرتقال لیمو", 0, "🍊"), ("پینا کولادا", 0, "🍍"), ("بلو کاراسائو", 140, "💙"),
            ("رد موهیتو", 150, "🍒"), ("آب‌لیمو", 0, "🍋"), ("عرقیجات", 0, "🌿")]),
        ("نوشیدنی‌های گرم", "🍵", "#a16207", Station.Bar, [
            ("چای", 70, null), ("چای سبز", 0, null), ("چای ترش", 0, null), ("سنبل‌الطیب", 0, "🌿"), ("چای کرک", 160, null), ("چای ماسالا", 160, null),
            ("شیر پسته", 0, "🥛"), ("شیر پسته زعفران", 170, "🥛"), ("شیر گردو خامه", 0, "🥛"), ("شیر بسکویت", 0, "🥛"), ("شیر فندق", 160, "🥛")]),
        ("کیک و دسر", "🍰", "#7c3aed", Station.Bar, [
            ("تیرامیسو", 150, null), ("چیزکیک", 160, null), ("کیک وانیلی", 0, null), ("کیک خیس کنافه", 190, null), ("کیک خیس شکلاتی", 0, null),
            ("کوکی شکلاتی", 0, "🍪"), ("کوکی نیویورکی", 0, "🍪"), ("کوکی گردویی", 0, "🍪")]),
        ("اسنک", "🥪", "#b45309", Station.Kitchen, [("اسنک کالباس", 200, null), ("اسنک مرغ", 0, null)]),
        ("پنینی", "🥖", "#c2410c", Station.Kitchen, [("پنینی سوسیس", 0, null), ("پنینی کالباس", 0, null), ("پنینی پپرونی", 0, null)]),
        ("سیب‌زمینی", "🍟", "#ca8a04", Station.Kitchen, [("سیب‌زمینی", 150, null), ("سیب‌زمینی با قارچ و پنیر", 250, null)]),
        ("نودل", "🍜", "#dc2626", Station.Kitchen, [("نودل", 0, null), ("نودل سبزیجات", 250, null), ("نودل قارچ و پنیر", 300, null), ("هات نودل", 300, "🌶️")]),
        ("میان‌وعده و سوخاری", "🍗", "#9a3412", Station.Kitchen, [
            ("ذرت مکزیکی", 240, "🌽"), ("پیاز سوخاری", 0, "🧅"), ("کتف و بال", 0, null), ("توپک مرغ سوخاری", 0, null), ("فیله مرغ سوخاری", 0, null),
            ("میگو سوخاری", 0, "🍤"), ("ژامبون سوخاری", 0, null)]),
        ("صبحانه", "🍳", "#65a30d", Station.Kitchen, [
            ("املت", 200, null), ("نیمرو", 160, null), ("سوسیس تخم‌مرغ", 200, null), ("سوسیس تخم‌مرغ با قارچ و پنیر", 270, null),
            ("تناتان (تن ماهی)", 450, "🐟"), ("لوبیا چیتی", 0, "🫘"), ("پنیر", 170, "🧀")]),
        ("سایر", "🛍️", "#57534e", Station.Bar, [("ظرف بیرون‌بر", 20, "🛍️")]),
    ];

    public static (List<Category>, List<MenuItem>) Build()
    {
        var cats = new List<Category>();
        var items = new List<MenuItem>();
        foreach (var (cat, emoji, color, st, list) in Data)
        {
            var c = new Category { Name = cat, Emoji = emoji, Color = color, Sort = cats.Count + 1 };
            cats.Add(c);
            foreach (var (name, k, e) in list)
                items.Add(new MenuItem
                {
                    Name = name, CategoryId = c.Id, Emoji = e ?? emoji, Price = k * 10_000L, Station = st,
                    Available = k > 0, Sort = items.Count + 1,
                    Popular = name is "لاته" or "آیس لاته" or "کاپوچینو" or "موهیتو" or "تیرامیسو",
                });
        }
        return (cats, items);
    }
}
