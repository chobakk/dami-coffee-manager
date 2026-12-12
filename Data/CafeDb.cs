using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CafeDami.Data;

public class CafeDb(DbContextOptions<CafeDb> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<MenuItem> Items => Set<MenuItem>();
    public DbSet<ModifierGroup> Modifiers => Set<ModifierGroup>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();
    public DbSet<CafeTable> Tables => Set<CafeTable>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<CashShift> Shifts => Set<CashShift>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Settings> Settings => Set<Settings>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Nested lists (order lines, payments, recipes, options) are stored as JSON text columns.
        // A value converter (not EF "owned" types) keeps updates simple for objects that live in memory.
        b.Entity<ModifierGroup>().Property(g => g.Options).HasConversion(Json<List<ModifierOption>>());
        b.Entity<MenuItem>().Property(i => i.Recipe).HasConversion(Json<List<RecipeLine>>());
        b.Entity<MenuItem>().Property(i => i.ModifierGroupIds).HasConversion(Json<List<string>>());
        b.Entity<Order>(o =>
        {
            o.Property(x => x.Lines).HasConversion(Json<List<OrderLine>>());
            o.Property(x => x.Payments).HasConversion(Json<List<Payment>>());
            o.Property(x => x.Discount).HasConversion(Json<Discount?>());
            o.HasIndex(x => x.CreatedAt);
            o.HasIndex(x => x.Status);
        });
        b.Entity<StockMove>().HasIndex(x => x.At);
        b.Entity<Settings>().Property(x => x.Id).ValueGeneratedNever();
    }

    static readonly JsonSerializerOptions JsonOpts = new() { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    static ValueConverter<T, string> Json<T>() => new(v => JsonSerializer.Serialize(v, JsonOpts), v => JsonSerializer.Deserialize<T>(v, JsonOpts)!);
}
