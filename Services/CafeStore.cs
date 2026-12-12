using System.Text.Json;
using CafeDami.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeDami.Services;

/// <summary>
/// The single source of truth for the café. Everything is loaded from SQLite into memory at start-up
/// (a café has thousands of rows, not millions), every change is written straight to the database,
/// and <see cref="Changed"/> tells every open screen (cashier PC, waiter tablet, bar display) to refresh.
/// </summary>
public class CafeStore
{
    readonly IDbContextFactory<CafeDb> _factory;
    readonly Lock _gate = new();
    public event Action? Changed;

    public Settings Settings { get; private set; } = new();
    public List<Category> Categories { get; private set; } = [];
    public List<MenuItem> Items { get; private set; } = [];
    public List<ModifierGroup> Modifiers { get; private set; } = [];
    public List<Ingredient> Ingredients { get; private set; } = [];
    public List<StockMove> StockMoves { get; private set; } = [];
    public List<CafeTable> Tables { get; private set; } = [];
    public List<Order> Orders { get; private set; } = [];
    public List<Customer> Customers { get; private set; } = [];
    public List<Staff> Staff { get; private set; } = [];
    public List<TimeEntry> TimeEntries { get; private set; } = [];
    public List<CashShift> Shifts { get; private set; } = [];
    public List<Expense> Expenses { get; private set; } = [];
    public List<Reservation> Reservations { get; private set; } = [];
    public List<Coupon> Coupons { get; private set; } = [];

    public CafeStore(IDbContextFactory<CafeDb> factory)
    {
        _factory = factory;
        using var db = factory.CreateDbContext();
        DbFile = Path.GetFullPath(db.Database.GetDbConnection().DataSource);
        // No database file beside the program = a new workplace: the first-run setup creates it.
        if (!File.Exists(DbFile)) { NeedsSetup = true; return; }
        db.Database.EnsureCreated();
        Upgrade(db);
        if (!db.Settings.Any()) { NeedsSetup = true; return; }
        Load();
    }

    public string DbFile { get; } = "";

    /// <summary>
    /// Bring a database made by an older version up to date: add any table or column the current model has
    /// and the file lacks. Data is never removed, so an update keeps every order, customer and setting.
    /// </summary>
    static void Upgrade(CafeDb db)
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
        foreach (var et in db.Model.GetEntityTypes())
        {
            var table = et.GetTableName();
            if (table == null) continue;
            var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"PRAGMA table_info(\"{table}\")";
                using var r = cmd.ExecuteReader();
                while (r.Read()) cols.Add(r.GetString(1));
            }
            if (cols.Count == 0)
            {
                // a whole new table: let EF create it from its own script
                var script = db.Database.GenerateCreateScript();
                var start = script.IndexOf($"CREATE TABLE \"{table}\"", StringComparison.Ordinal);
                if (start < 0) continue;
                var end = script.IndexOf(");", start, StringComparison.Ordinal);
                db.Database.ExecuteSqlRaw(script[start..(end + 2)]);
                continue;
            }
            var so = Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(table, null);
            object? sample = null;
            try { sample = Activator.CreateInstance(et.ClrType); } catch { }
            foreach (var p in et.GetProperties())
            {
                var col = p.GetColumnName(so);
                if (col == null || cols.Contains(col)) continue;
                var type = p.GetColumnType();
                // new columns start with the value a fresh object has (e.g. opening time 08:00)
                var v = sample != null && p.PropertyInfo != null ? p.PropertyInfo.GetValue(sample) : null;
                var def = v switch
                {
                    null => p.IsNullable ? "NULL" : type.Contains("TEXT", StringComparison.OrdinalIgnoreCase) ? "''" : "0",
                    string str => "'" + str.Replace("'", "''") + "'",
                    bool bo => bo ? "1" : "0",
                    Enum en => Convert.ToInt64(en).ToString(),
                    IFormattable num => num.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
                    _ => p.IsNullable ? "NULL" : "''",
                };
#pragma warning disable EF1002 // names come from our own model, not from users
                db.Database.ExecuteSqlRaw($"ALTER TABLE \"{table}\" ADD COLUMN \"{col}\" {type} {(p.IsNullable ? "" : "NOT NULL ")}DEFAULT {def}");
#pragma warning restore EF1002
            }
        }
    }
    public bool NeedsSetup { get; private set; }

    /// <summary>First run: create a fresh database for this café from what the owner entered.</summary>
    public void Setup(CafeSetup info)
    {
        Replace(db =>
        {
            db.Settings.Add(info.Settings);
            db.Staff.AddRange(info.Staff);
            db.Tables.AddRange(info.Tables);
            if (info.StarterMenu)
            {
                // the café's own menu (categories, items, prices); recipes and stock are added later in «منو» and «انبار»
                var (cats, items) = CafeNoMenu.Build();
                db.Categories.AddRange(cats); db.Items.AddRange(items);
                var (_, mods, _, _) = Seed.MenuData();
                db.Modifiers.AddRange(mods);
            }
            db.SaveChanges();
        });
    }

    void Load()
    {
        using var db = _factory.CreateDbContext();
        Settings = db.Settings.AsNoTracking().First();
        Categories = db.Categories.AsNoTracking().OrderBy(x => x.Sort).ToList();
        Items = db.Items.AsNoTracking().OrderBy(x => x.Sort).ToList();
        Modifiers = db.Modifiers.AsNoTracking().ToList();
        Ingredients = db.Ingredients.AsNoTracking().ToList();
        StockMoves = db.StockMoves.AsNoTracking().OrderByDescending(x => x.At).Take(3000).ToList();
        Tables = db.Tables.AsNoTracking().OrderBy(x => x.Sort).ToList();
        Orders = db.Orders.AsNoTracking().OrderBy(x => x.CreatedAt).ToList();
        Customers = db.Customers.AsNoTracking().ToList();
        Staff = db.Staff.AsNoTracking().ToList();
        TimeEntries = db.TimeEntries.AsNoTracking().OrderBy(x => x.In).ToList();
        Shifts = db.Shifts.AsNoTracking().OrderBy(x => x.OpenedAt).ToList();
        Expenses = db.Expenses.AsNoTracking().ToList();
        Reservations = db.Reservations.AsNoTracking().ToList();
        Coupons = db.Coupons.AsNoTracking().ToList();
    }

    void Notify() => Changed?.Invoke();

    /// <summary>Run a change under the lock, write it to the database, then refresh every screen.</summary>
    void Commit(Action<CafeDb> change)
    {
        lock (_gate)
        {
            using var db = _factory.CreateDbContext();
            change(db);
            db.SaveChanges();
        }
        Notify();
    }

    List<T> ListOf<T>() => ((object)(typeof(T).Name switch
    {
        nameof(Category) => (object)Categories, nameof(MenuItem) => Items, nameof(ModifierGroup) => Modifiers, nameof(Ingredient) => Ingredients,
        nameof(CafeTable) => Tables, nameof(Customer) => Customers, nameof(Data.Staff) => Staff, nameof(Expense) => Expenses,
        nameof(Reservation) => Reservations, nameof(Coupon) => Coupons, nameof(Order) => Orders,
        _ => throw new NotSupportedException(typeof(T).Name),
    }) as List<T>)!;

    static string IdOf(object o) => (string)o.GetType().GetProperty("Id")!.GetValue(o)!;

    /// <summary>Insert or update a row of a simple collection (menu, tables, customers, staff…).</summary>
    public void Upsert<T>(T row) where T : class
    {
        var list = ListOf<T>();
        var id = IdOf(row);
        Commit(db =>
        {
            var i = list.FindIndex(x => IdOf(x) == id);
            if (i >= 0) { list[i] = row; db.Update(row); }
            else { list.Add(row); db.Add(row); }
        });
    }

    public void Remove<T>(string id) where T : class
    {
        var list = ListOf<T>();
        var row = list.FirstOrDefault(x => IdOf(x) == id);
        if (row == null) return;
        Commit(db => { list.Remove(row); db.Remove(row); });
    }

    public void UpdateSettings(Action<Settings> change) => Commit(db => { change(Settings); db.Update(Settings); });

    /// <summary>Deep copy, so an edit form never changes shared data before "Save".</summary>
    public static T Clone<T>(T o) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(o))!;

    // ---------- inventory ----------
    public void AddStockMove(string ingredientId, double qty, StockMoveType type, string note = "", long cost = 0) => Commit(db =>
    {
        var ing = Ingredients.First(i => i.Id == ingredientId);
        if (type == StockMoveType.Purchase && cost > 0 && qty > 0)
        {
            // a purchase with a total price updates the average unit cost
            var prev = Math.Max(0, ing.Stock);
            ing.CostPerUnit = (long)Math.Round((prev * ing.CostPerUnit + cost) / (prev + qty));
        }
        ing.Stock += qty;
        var move = new StockMove { IngredientId = ingredientId, Qty = qty, Type = type, Note = note, Cost = cost };
        StockMoves.Insert(0, move);
        db.Update(ing); db.Add(move);
    });

    Dictionary<string, double> Usage(Order o)
    {
        var usage = new Dictionary<string, double>();
        foreach (var l in o.Lines)
            foreach (var r in Items.FirstOrDefault(i => i.Id == l.ItemId)?.Recipe ?? [])
                usage[r.IngredientId] = usage.GetValueOrDefault(r.IngredientId) + r.Qty * l.Qty;
        return usage;
    }

    // ---------- orders ----------
    public Order CreateOrder(Order o)
    {
        Commit(db =>
        {
            o.Number = Settings.NextNumber++;
            o.CreatedAt = DateTime.Now;
            Orders.Add(o);
            db.Add(o); db.Update(Settings);
        });
        return o;
    }

    public void UpdateOrder(Order o) => Commit(db =>
    {
        var i = Orders.FindIndex(x => x.Id == o.Id);
        if (i >= 0) Orders[i] = o;
        db.Update(o);
    });

    public void SetKitchen(string id, KitchenStatus k) => Commit(db => { var o = Orders.First(x => x.Id == id); o.Kitchen = k; db.Update(o); });

    /// <summary>Settle an order: take its recipe ingredients out of stock, add loyalty points, record credit (نسیه).</summary>
    public void PayOrder(string id, List<Payment> payments) => Commit(db =>
    {
        var o = Orders.First(x => x.Id == id);
        o.Payments = payments;
        var t = Calc.OrderTotals(o, Settings);
        o.Status = OrderStatus.Paid;
        o.PaidAt = DateTime.Now;
        o.Cogs = Calc.OrderCogs(o, Items, Ingredients);
        if (o.Kitchen == KitchenStatus.Ready) o.Kitchen = KitchenStatus.Served;
        db.Update(o);
        foreach (var (ingId, qty) in Usage(o))
        {
            var ing = Ingredients.FirstOrDefault(i => i.Id == ingId);
            if (ing == null) continue;
            ing.Stock -= qty; db.Update(ing);
            var m = new StockMove { IngredientId = ingId, Qty = -qty, Type = StockMoveType.Sale, Note = $"سفارش #{Fmt.Fa(o.Number)}" };
            StockMoves.Insert(0, m); db.Add(m);
        }
        var c = Customers.FirstOrDefault(x => x.Id == o.CustomerId);
        if (c != null)
        {
            c.Visits++; c.TotalSpent += t.Total;
            c.Balance += payments.Where(p => p.Method == PayMethod.Credit).Sum(p => p.Amount);
            c.Points = Math.Max(0, c.Points - o.PointsRedeemed + (int)(t.Total / Settings.PointsPerAmount));
            db.Update(c);
        }
        var cp = o.Discount == null ? null : Coupons.FirstOrDefault(x => x.Code == o.Discount.Label);
        if (cp != null) { cp.Uses++; db.Update(cp); }
    });

    /// <summary>Void an open order, or refund a paid one (stock and the customer's stats are put back).</summary>
    public void VoidOrder(string id, string reason) => Commit(db =>
    {
        var o = Orders.First(x => x.Id == id);
        if (o.Status == OrderStatus.Paid)
        {
            var t = Calc.OrderTotals(o, Settings);
            foreach (var (ingId, qty) in Usage(o))
            {
                var ing = Ingredients.FirstOrDefault(i => i.Id == ingId);
                if (ing == null) continue;
                ing.Stock += qty; db.Update(ing);
                var m = new StockMove { IngredientId = ingId, Qty = qty, Type = StockMoveType.Adjust, Note = $"مرجوعی #{Fmt.Fa(o.Number)}" };
                StockMoves.Insert(0, m); db.Add(m);
            }
            var c = Customers.FirstOrDefault(x => x.Id == o.CustomerId);
            if (c != null)
            {
                c.Visits = Math.Max(0, c.Visits - 1); c.TotalSpent = Math.Max(0, c.TotalSpent - t.Total);
                c.Balance -= o.Payments.Where(p => p.Method == PayMethod.Credit).Sum(p => p.Amount);
                c.Points = Math.Max(0, c.Points + o.PointsRedeemed - (int)(t.Total / Settings.PointsPerAmount));
                db.Update(c);
            }
        }
        o.Status = OrderStatus.Void;
        o.Note = string.Join(" | ", new[] { o.Note, $"ابطال: {reason}" }.Where(s => s != ""));
        db.Update(o);
    });

    public void MergeOrders(string targetId, string sourceId) => Commit(db =>
    {
        var t = Orders.First(x => x.Id == targetId);
        var s = Orders.First(x => x.Id == sourceId);
        t.Lines.AddRange(s.Lines.Select(Clone)); t.Payments.AddRange(s.Payments.Select(Clone));
        Orders.Remove(s);
        db.Update(t); db.Remove(s);
    });

    // ---------- customers / staff / cash ----------
    public void SettleBalance(string customerId, long amount) => Commit(db => { var c = Customers.First(x => x.Id == customerId); c.Balance -= amount; db.Update(c); });

    public void Clock(string staffId) => Commit(db =>
    {
        var open = TimeEntries.FirstOrDefault(t => t.StaffId == staffId && t.Out == null);
        if (open != null) { open.Out = DateTime.Now; db.Update(open); }
        else { var e = new TimeEntry { StaffId = staffId }; TimeEntries.Add(e); db.Add(e); }
    });

    public CashShift? OpenShift => Shifts.FirstOrDefault(s => s.ClosedAt == null);

    public void StartShift(long cash, string by) => Commit(db => { var s = new CashShift { OpenedBy = by, OpeningCash = cash }; Shifts.Add(s); db.Add(s); });

    public CashShift? CloseShift(long counted, string note, string by)
    {
        var open = OpenShift;
        if (open == null) return null;
        Commit(db =>
        {
            var cash = Orders.Where(o => o.Status == OrderStatus.Paid && o.PaidAt >= open.OpenedAt).SelectMany(o => o.Payments).Where(p => p.Method == PayMethod.Cash).Sum(p => p.Amount);
            open.ClosedAt = DateTime.Now; open.ClosedBy = by; open.CountedCash = counted; open.ExpectedCash = open.OpeningCash + cash; open.Note = note;
            db.Update(open);
        });
        return open;
    }

    // ---------- backup ----------
    record Backup(string App, int Version, DateTime ExportedAt, Settings Settings, List<Category> Categories, List<MenuItem> Items, List<ModifierGroup> Modifiers,
        List<Ingredient> Ingredients, List<StockMove> StockMoves, List<CafeTable> Tables, List<Order> Orders, List<Customer> Customers, List<Staff> Staff,
        List<TimeEntry> TimeEntries, List<CashShift> Shifts, List<Expense> Expenses, List<Reservation> Reservations, List<Coupon> Coupons);

    public string ExportJson() => JsonSerializer.Serialize(new Backup("dami-cafe", 2, DateTime.Now, Settings, Categories, Items, Modifiers, Ingredients, StockMoves,
        Tables, Orders, Customers, Staff, TimeEntries, Shifts, Expenses, Reservations, Coupons), new JsonSerializerOptions { WriteIndented = false });

    public bool ImportJson(string json)
    {
        Backup? b;
        try { b = JsonSerializer.Deserialize<Backup>(json); } catch { return false; }
        if (b?.App != "dami-cafe" || b.Items == null) return false;
        Replace(db =>
        {
            db.Settings.Add(b.Settings); db.Categories.AddRange(b.Categories); db.Items.AddRange(b.Items); db.Modifiers.AddRange(b.Modifiers);
            db.Ingredients.AddRange(b.Ingredients); db.StockMoves.AddRange(b.StockMoves); db.Tables.AddRange(b.Tables); db.Orders.AddRange(b.Orders);
            db.Customers.AddRange(b.Customers); db.Staff.AddRange(b.Staff); db.TimeEntries.AddRange(b.TimeEntries); db.Shifts.AddRange(b.Shifts);
            db.Expenses.AddRange(b.Expenses); db.Reservations.AddRange(b.Reservations); db.Coupons.AddRange(b.Coupons);
            db.SaveChanges();
        });
        return true;
    }

    public void ResetDemo() => Replace(Seed.Fill);

    /// <summary>Wipe the sample history (orders, expenses, shifts…) but keep the menu, stock, staff and customers.</summary>
    public void StartFresh() => Commit(db =>
    {
#if WIN7
        db.Orders.RemoveRange(db.Orders); db.StockMoves.RemoveRange(db.StockMoves); db.TimeEntries.RemoveRange(db.TimeEntries); db.Shifts.RemoveRange(db.Shifts);
        db.Expenses.RemoveRange(db.Expenses); db.Reservations.RemoveRange(db.Reservations);
#else
        db.Orders.ExecuteDelete(); db.StockMoves.ExecuteDelete(); db.TimeEntries.ExecuteDelete(); db.Shifts.ExecuteDelete();
        db.Expenses.ExecuteDelete(); db.Reservations.ExecuteDelete();
#endif
        Orders.Clear(); StockMoves.Clear(); TimeEntries.Clear(); Shifts.Clear(); Expenses.Clear(); Reservations.Clear();
        foreach (var c in Customers) { c.Points = 0; c.TotalSpent = 0; c.Visits = 0; c.Balance = 0; db.Update(c); }
        Settings.NextNumber = 1; db.Update(Settings);
    });

    void Replace(Action<CafeDb> fill)
    {
        lock (_gate)
        {
            using var db = _factory.CreateDbContext();
            db.Database.EnsureDeleted();
            db.Database.EnsureCreated();
            fill(db);
            Load();
            NeedsSetup = false;
        }
        Notify();
    }
}

public record CafeSetup(Settings Settings, List<Staff> Staff, List<CafeTable> Tables, bool StarterMenu);
