using CafeDami.Data;

namespace CafeDami.Services;

public record Summary(long Sales, long Discount, long Tax, long Cogs, long Net, int Items, int Count, double Avg, long Gross);
public record ItemStat(string ItemId, string Name, string Emoji, int Qty, long Revenue);

public static class Stats
{
    public static List<Order> PaidIn(IEnumerable<Order> orders, DateTime from, DateTime to) =>
        orders.Where(o => o.Status == OrderStatus.Paid && o.PaidAt >= from && o.PaidAt < to).ToList();

    public static Summary Summarize(List<Order> orders, Settings s)
    {
        long sales = 0, disc = 0, tax = 0, cogs = 0; int items = 0;
        foreach (var o in orders)
        {
            var t = Calc.OrderTotals(o, s);
            sales += t.Total; disc += t.Discount + t.Points; tax += t.Tax; cogs += o.Cogs; items += o.Lines.Sum(l => l.Qty);
        }
        var net = sales - tax;
        return new(sales, disc, tax, cogs, net, items, orders.Count, orders.Count == 0 ? 0 : (double)sales / orders.Count, net - cogs);
    }

    public static List<(string Label, double Value)> Daily(IEnumerable<Order> orders, Settings s, int days, DateTime end)
    {
        var start = end.Date.AddDays(-(days - 1));
        var map = PaidIn(orders, start, end.Date.AddDays(1)).GroupBy(o => o.PaidAt!.Value.Date).ToDictionary(g => g.Key, g => g.Sum(o => Calc.OrderTotals(o, s).Total));
        return Enumerable.Range(0, days).Select(i => { var d = start.AddDays(i); return (Fmt.JShort(d), (double)map.GetValueOrDefault(d)); }).ToList();
    }

    public static List<(int Hour, int Count)> Hourly(IEnumerable<Order> orders) =>
        Enumerable.Range(7, 17).Select(h => (h, orders.Count(o => (o.PaidAt ?? o.CreatedAt).Hour == h))).ToList();

    public static List<ItemStat> TopItems(IEnumerable<Order> orders) =>
        orders.SelectMany(o => o.Lines).GroupBy(l => l.ItemId)
            .Select(g => new ItemStat(g.Key, g.First().Name, g.First().Emoji, g.Sum(l => l.Qty), g.Sum(l => l.Total)))
            .OrderByDescending(x => x.Revenue).ToList();

    public static List<(string Name, double Value, string Color)> ByCategory(IEnumerable<Order> orders, CafeStore st)
    {
        var map = orders.SelectMany(o => o.Lines).GroupBy(l => st.Items.FirstOrDefault(i => i.Id == l.ItemId)?.CategoryId ?? "").ToDictionary(g => g.Key, g => g.Sum(l => l.Total));
        return st.Categories.Select(c => (c.Name, (double)map.GetValueOrDefault(c.Id), c.Color)).Where(x => x.Item2 > 0).ToList();
    }

    public static Dictionary<PayMethod, long> ByPayment(IEnumerable<Order> orders) =>
        orders.SelectMany(o => o.Payments).GroupBy(p => p.Method).ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));
}
