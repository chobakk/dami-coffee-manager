namespace CafeDami.Data;

public enum Role { Admin, Cashier, Barista, Waiter }
public enum Unit { G, Ml, Pcs }
public enum OrderType { DineIn, Takeaway, Delivery }
public enum KitchenStatus { New, Preparing, Ready, Served }
public enum OrderStatus { Open, Paid, Void }
public enum PayMethod { Cash, Card, Transfer, Credit }
public enum Station { Bar, Kitchen }
public enum StockMoveType { Purchase, Sale, Waste, Adjust }
public enum DiscountKind { Percent, Amount }
public enum ReservationStatus { Booked, Seated, Cancelled }

// All money values are whole Rials (long).

public class Category { public string Id { get; set; } = NewId.Make(); public string Name { get; set; } = ""; public string Emoji { get; set; } = "☕"; public string Color { get; set; } = "#9e4318"; public int Sort { get; set; } }

public class ModifierOption { public string Id { get; set; } = NewId.Make(); public string Name { get; set; } = ""; public long Price { get; set; } }
public class ModifierGroup
{
    public string Id { get; set; } = NewId.Make();
    public string Name { get; set; } = "";
    public bool Multi { get; set; }
    public bool Required { get; set; }
    public List<ModifierOption> Options { get; set; } = [];
}

public class RecipeLine { public string IngredientId { get; set; } = ""; public double Qty { get; set; } }

public class MenuItem
{
    public string Id { get; set; } = NewId.Make();
    public string Name { get; set; } = "";
    public string CategoryId { get; set; } = "";
    public long Price { get; set; }
    public string Emoji { get; set; } = "☕";
    public string Description { get; set; } = "";
    public bool Available { get; set; } = true;
    public bool Popular { get; set; }
    public Station Station { get; set; }
    public int Sort { get; set; }
    public List<RecipeLine> Recipe { get; set; } = [];
    public List<string> ModifierGroupIds { get; set; } = [];
}

public class Ingredient
{
    public string Id { get; set; } = NewId.Make();
    public string Name { get; set; } = "";
    public Unit Unit { get; set; }
    public double Stock { get; set; }
    public double MinStock { get; set; }
    public long CostPerUnit { get; set; }
    public string Supplier { get; set; } = "";
}

public class StockMove
{
    public string Id { get; set; } = NewId.Make();
    public string IngredientId { get; set; } = "";
    public double Qty { get; set; }
    public StockMoveType Type { get; set; }
    public string Note { get; set; } = "";
    public DateTime At { get; set; } = DateTime.Now;
    public long Cost { get; set; }
}

public class CafeTable { public string Id { get; set; } = NewId.Make(); public string Name { get; set; } = ""; public string Zone { get; set; } = ""; public int Seats { get; set; } = 2; public int Sort { get; set; } }

public class LineModifier { public string Name { get; set; } = ""; public long Price { get; set; } }
public class OrderLine
{
    public string Id { get; set; } = NewId.Make();
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Emoji { get; set; } = "";
    public long UnitPrice { get; set; }
    public int Qty { get; set; } = 1;
    public List<LineModifier> Modifiers { get; set; } = [];
    public string Note { get; set; } = "";
    public Station Station { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public long Unit => UnitPrice + Modifiers.Sum(m => m.Price);
    [System.Text.Json.Serialization.JsonIgnore] public long Total => Unit * Qty;
    [System.Text.Json.Serialization.JsonIgnore] public string Key => $"{ItemId}|{Note}|{string.Join(",", Modifiers.Select(m => m.Name))}";
}

public class Discount { public DiscountKind Kind { get; set; } public long Value { get; set; } public string Label { get; set; } = ""; }
public class Payment { public PayMethod Method { get; set; } public long Amount { get; set; } }

public class Order
{
    public string Id { get; set; } = NewId.Make();
    public int Number { get; set; }
    public OrderType Type { get; set; }
    public string? TableId { get; set; }
    public string? CustomerId { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
    public Discount? Discount { get; set; }
    public int PointsRedeemed { get; set; }
    public OrderStatus Status { get; set; }
    public KitchenStatus Kitchen { get; set; }
    public List<Payment> Payments { get; set; } = [];
    public string? StaffId { get; set; }
    public string Note { get; set; } = "";
    public string Address { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PaidAt { get; set; }
    public long Cogs { get; set; }
}

public class Customer
{
    public string Id { get; set; } = NewId.Make();
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Birthday { get; set; } = "";
    public int Points { get; set; }
    public long TotalSpent { get; set; }
    public int Visits { get; set; }
    public long Balance { get; set; } // positive = customer owes the café (نسیه)
    public string Note { get; set; } = "";
    public bool SmsOff { get; set; } // customer asked for no SMS
    public int BirthdaySmsYear { get; set; } // Jalali year the last birthday SMS went out, so it is sent once a year
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Staff
{
    public string Id { get; set; } = NewId.Make();
    public string Name { get; set; } = "";
    public Role Role { get; set; }
    public string Pin { get; set; } = "";
    public long HourlyRate { get; set; }
    public bool Active { get; set; } = true;
    public string Color { get; set; } = "#9e4318";
    public string Phone { get; set; } = "";
}

public class TimeEntry { public string Id { get; set; } = NewId.Make(); public string StaffId { get; set; } = ""; public DateTime In { get; set; } = DateTime.Now; public DateTime? Out { get; set; } }

public class CashShift
{
    public string Id { get; set; } = NewId.Make();
    public string OpenedBy { get; set; } = "";
    public DateTime OpenedAt { get; set; } = DateTime.Now;
    public long OpeningCash { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string? ClosedBy { get; set; }
    public long? CountedCash { get; set; }
    public long? ExpectedCash { get; set; }
    public string Note { get; set; } = "";
}

public class Expense { public string Id { get; set; } = NewId.Make(); public string Title { get; set; } = ""; public string Category { get; set; } = ""; public long Amount { get; set; } public DateTime At { get; set; } = DateTime.Now; public string Note { get; set; } = ""; }

public class Reservation
{
    public string Id { get; set; } = NewId.Make();
    public string TableId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTime At { get; set; } = DateTime.Now;
    public int Guests { get; set; } = 2;
    public string Note { get; set; } = "";
    public ReservationStatus Status { get; set; }
}

public class Coupon { public string Id { get; set; } = NewId.Make(); public string Code { get; set; } = ""; public DiscountKind Kind { get; set; } public long Value { get; set; } public bool Active { get; set; } = true; public int Uses { get; set; } }

public class Settings
{
    public int Id { get; set; } = 1;
    public string CafeName { get; set; } = "کافه دمی";
    public string Slogan { get; set; } = "هر فنجان، یک لحظه‌ی آرام";
    public string Address { get; set; } = "تهران، خیابان ولیعصر، کوچه‌ی بهار، پلاک ۱۲";
    public string Phone { get; set; } = "۰۲۱-۸۸۰۰۰۰۰۰";
    public string Instagram { get; set; } = "dami.cafe";
    public string Wifi { get; set; } = "dami-guest / 12345678";
    // full café details (page «اطلاعات کافه»)
    public string OwnerName { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string Email { get; set; } = "";
    public string Website { get; set; } = "";
    public string Telegram { get; set; } = "";
    public string City { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string EconomicCode { get; set; } = "";   // کد اقتصادی
    public string NationalId { get; set; } = "";     // شناسه ملی
    public string OpenTime { get; set; } = "08:00";
    public string CloseTime { get; set; } = "23:00";
    public string ClosedDays { get; set; } = "";
    public string About { get; set; } = "";
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double TaxRate { get; set; } = 10;
    public double ServiceRate { get; set; }
    public bool ServiceDineInOnly { get; set; } = true;
    public long PointsPerAmount { get; set; } = 100_000; // 1 point per this many Rial spent
    public long PointValue { get; set; } = 5_000; // Rial value of 1 point when redeemed
    public string SmsProvider { get; set; } = ""; // "" = off, "kavenegar", "smsir"
    public string SmsApiKey { get; set; } = "";
    public string SmsSender { get; set; } = ""; // the panel's sender line number
    public bool SmsBirthdayAuto { get; set; }
    public string SmsBirthdayText { get; set; } = "{name} عزیز، تولدت مبارک! امروز مهمان {cafe} باشید، یک نوشیدنی هدیه ماست.";
    public string ReceiptFooter { get; set; } = "از انتخاب شما سپاسگزاریم ☕";
    public bool AutoPrint { get; set; } = true;       // print the kitchen ticket (and receipt) as soon as an order is placed
    public string ReceiptPrinter { get; set; } = "";  // "" = the Windows default printer
    public string KitchenPrinter { get; set; } = "";
    public bool Dark { get; set; }
    public long DailyTarget { get; set; } = 250_000_000;
    public int NextNumber { get; set; } = 1;
}

public static class NewId
{
    public static string Make() => Guid.NewGuid().ToString("N")[..12];
}
