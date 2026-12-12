using CafeDami.Data;

namespace CafeDami.Components;

public record NavItem(string Href, string Label, string Icon, Role[] Roles, string Group);

public static class NavInfo
{
    static readonly Role[] All = [Role.Admin, Role.Cashier, Role.Barista, Role.Waiter];
    public static readonly NavItem[] Items =
    [
        new("dashboard", "داشبورد", "layout-dashboard", [Role.Admin, Role.Cashier], "فروش"),
        new("pos", "صندوق فروش", "shopping-bag", All, "فروش"),
        new("orders", "سفارش‌ها", "clipboard-list", All, "فروش"),
        new("kitchen", "بار و آشپزخانه", "chef-hat", All, "فروش"),
        new("tables", "میزها و رزرو", "armchair", All, "فروش"),
        new("menu", "منو و رسپی", "coffee", [Role.Admin], "مدیریت"),
        new("menu-sheets", "منوی قیمت و هزینه", "file-text", [Role.Admin], "مدیریت"),
        new("inventory", "انبار", "boxes", [Role.Admin, Role.Barista], "مدیریت"),
        new("customers", "باشگاه مشتریان", "users", [Role.Admin, Role.Cashier], "مدیریت"),
        new("staff", "پرسنل و حضور", "user-cog", [Role.Admin], "مدیریت"),
        new("cash", "شیفت صندوق", "vault", [Role.Admin, Role.Cashier], "مالی"),
        new("expenses", "هزینه‌ها", "wallet", [Role.Admin], "مالی"),
        new("reports", "گزارش‌ها", "chart-column", [Role.Admin], "مالی"),
        new("cafe-info", "اطلاعات کافه", "map-pin", [Role.Admin], "تنظیمات"),
        new("digital-menu", "منوی دیجیتال QR", "qr-code", [Role.Admin], "تنظیمات"),
        new("settings", "تنظیمات", "settings", [Role.Admin], "تنظیمات"),
    ];

    public static IEnumerable<NavItem> For(Role r) => Items.Where(i => i.Roles.Contains(r));
    public static bool Allowed(Role r, string path) => Items.FirstOrDefault(i => i.Href == path) is not { } n || n.Roles.Contains(r);
}
