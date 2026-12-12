using CafeDami.Data;

namespace CafeDami.Services;

public record Totals(long Subtotal, long Discount, long Points, long Service, long Tax, long Total, long Paid, long Due);
public record Tier(string Key, string Name, long Min, int Discount, string Cls);

public static class Calc
{
    public static Totals OrderTotals(Order o, Settings s) => OrderTotals(o.Lines, o.Discount, o.PointsRedeemed, o.Type, o.Payments, s);

    public static Totals OrderTotals(IEnumerable<OrderLine> lines, Discount? disc, int points, OrderType type, IEnumerable<Payment> payments, Settings s)
    {
        long subtotal = lines.Sum(l => l.Total);
        long discount = disc == null ? 0 : disc.Kind == DiscountKind.Percent ? (long)Math.Round(subtotal * disc.Value / 100.0) : disc.Value;
        discount = Math.Min(discount, subtotal);
        long pts = Math.Min(points * s.PointValue, subtotal - discount);
        long baseAmt = subtotal - discount - pts;
        long service = !s.ServiceDineInOnly || type == OrderType.DineIn ? (long)Math.Round(baseAmt * s.ServiceRate / 100) : 0;
        long tax = (long)Math.Round((baseAmt + service) * s.TaxRate / 100);
        long total = baseAmt + service + tax;
        long paid = payments.Sum(p => p.Amount);
        return new(subtotal, discount, pts, service, tax, total, paid, Math.Max(0, total - paid));
    }

    public static double ItemCost(MenuItem? item, IReadOnlyList<Ingredient> ings) =>
        item == null ? 0 : item.Recipe.Sum(r => r.Qty * (ings.FirstOrDefault(i => i.Id == r.IngredientId)?.CostPerUnit ?? 0));

    public static long OrderCogs(Order o, IReadOnlyList<MenuItem> items, IReadOnlyList<Ingredient> ings) =>
        (long)Math.Round(o.Lines.Sum(l => ItemCost(items.FirstOrDefault(i => i.Id == l.ItemId), ings) * l.Qty));

    /// <summary>How many of an item current stock can still make, and the ingredient that runs out first. Null count = no recipe.</summary>
    public static (int? Count, Ingredient? Limiting) CanMake(MenuItem item, IReadOnlyList<Ingredient> ings)
    {
        int? count = null; Ingredient? lim = null;
        foreach (var r in item.Recipe)
        {
            if (r.Qty <= 0) continue;
            var ing = ings.FirstOrDefault(i => i.Id == r.IngredientId);
            if (ing == null) continue;
            var n = (int)Math.Max(0, Math.Floor(ing.Stock / r.Qty));
            if (count == null || n < count) { count = n; lim = ing; }
        }
        return (count, lim);
    }

    public static readonly Tier[] Tiers =
    [
        new("gold", "طلایی", 200_000_000, 10, "bg-amber-100 text-amber-800 dark:bg-amber-500/20 dark:text-amber-300"),
        new("silver", "نقره‌ای", 80_000_000, 5, "bg-slate-200 text-slate-700 dark:bg-slate-500/20 dark:text-slate-300"),
        new("bronze", "برنزی", 0, 0, "bg-orange-100 text-orange-800 dark:bg-orange-500/20 dark:text-orange-300"),
    ];
    public static Tier TierOf(Customer c) => Tiers.First(t => c.TotalSpent >= t.Min);
    public static double PctChange(double a, double b) => b == 0 ? 0 : (a - b) / b * 100;
}
