using CafeDami.Services;

namespace CafeDami.Data;

/// <summary>Demo data: a realistic menu, stock, staff, customers and 30 days of sales so every screen has something to show.</summary>
public static class Seed
{
    public static void Fill(CafeDb db)
    {
        var settings = new Settings();
        var (cats, mods, ings, items) = MenuData();
        var tables = new List<CafeTable>();
        for (int n = 1; n <= 6; n++) tables.Add(new() { Id = $"t-{n}", Name = $"میز {Fmt.Fa(n)}", Zone = "سالن", Seats = n % 3 == 0 ? 4 : 2, Sort = n });
        for (int n = 7; n <= 9; n++) tables.Add(new() { Id = $"t-{n}", Name = $"میز {Fmt.Fa(n)}", Zone = "تراس", Seats = 4, Sort = n });
        tables.Add(new() { Id = "t-10", Name = "VIP ۱", Zone = "VIP", Seats = 6, Sort = 10 });
        tables.Add(new() { Id = "t-11", Name = "VIP ۲", Zone = "VIP", Seats = 8, Sort = 11 });
        tables.Add(new() { Id = "t-12", Name = "بار ۱", Zone = "بار", Seats = 1, Sort = 12 });
        tables.Add(new() { Id = "t-13", Name = "بار ۲", Zone = "بار", Seats = 1, Sort = 13 });

        var staff = new List<Staff>
        {
            new() { Id = "s-admin", Name = "مدیر کافه", Role = Role.Admin, Pin = "1234", Color = "#9e4318" },
            new() { Id = "s-sara", Name = "سارا", Role = Role.Cashier, Pin = "1111", HourlyRate = 900_000, Color = "#0e7490", Phone = "09120000001" },
            new() { Id = "s-ali", Name = "علی", Role = Role.Barista, Pin = "2222", HourlyRate = 1_000_000, Color = "#15803d", Phone = "09120000002" },
            new() { Id = "s-nima", Name = "نیما", Role = Role.Waiter, Pin = "3333", HourlyRate = 800_000, Color = "#be185d", Phone = "09120000003" },
        };
        var customers = new (string, string)[] { ("مریم احمدی", "09121234567"), ("رضا کریمی", "09351112233"), ("نگار موسوی", "09199876543"), ("امیر حسینی", "09127778899"), ("لیلا رستمی", "09384445566"), ("پویا نادری", "09016667788") }
            .Select((c, i) => new Customer { Id = $"cu-{i + 1}", Name = c.Item1, Phone = c.Item2, Balance = i == 1 ? 3_200_000 : 0, Note = i == 0 ? "لاته با شیر جو دوسر، بدون شکر" : "", CreatedAt = DateTime.Now.AddDays(-100 + i * 9) }).ToList();
        var coupons = new List<Coupon>
        {
            new() { Code = "WELCOME", Kind = DiscountKind.Percent, Value = 15 },
            new() { Code = "STUDENT", Kind = DiscountKind.Percent, Value = 10 },
            new() { Code = "YALDA", Kind = DiscountKind.Amount, Value = 500_000 },
        };

        // 30 days of sales history (fixed seed so the demo looks the same every time)
        var r = new Random(42);
        var orders = new List<Order>();
        var expenses = new List<Expense>();
        int number = 1000;
        var today = DateTime.Today;
        var weights = items.Select(i => i.Popular ? 4.0 : 1.5).ToArray();
        double wsum = weights.Sum();
        MenuItem Pick() { var x = r.NextDouble() * wsum; for (int i = 0; i < items.Count; i++) { x -= weights[i]; if (x <= 0) return items[i]; } return items[0]; }
        string[] staffIds = ["s-sara", "s-ali", "s-nima", "s-sara"];
        for (int d = 30; d >= 0; d--)
        {
            var day = today.AddDays(-d);
            bool weekend = day.DayOfWeek is DayOfWeek.Thursday or DayOfWeek.Friday;
            int count = (int)Math.Round((weekend ? 48 : 30) + r.NextDouble() * 18 + (30 - d) * 0.4);
            for (int k = 0; k < count; k++)
            {
                var hp = r.NextDouble();
                int hour = hp < 0.15 ? 8 + r.Next(3) : hp < 0.4 ? 11 + r.Next(4) : 16 + r.Next(7);
                var at = day.AddHours(hour).AddMinutes(r.Next(60));
                if (at > DateTime.Now.AddMinutes(-30)) continue;
                var lines = new List<OrderLine>();
                int n = 1 + (int)(r.NextDouble() * 3.2);
                for (int j = 0; j < n; j++)
                {
                    var it = Pick();
                    var ex = lines.FirstOrDefault(l => l.ItemId == it.Id);
                    if (ex != null) ex.Qty++;
                    else lines.Add(new() { ItemId = it.Id, Name = it.Name, Emoji = it.Emoji, UnitPrice = it.Price, Station = it.Station });
                }
                var type = r.NextDouble() < 0.62 ? OrderType.DineIn : r.NextDouble() < 0.8 ? OrderType.Takeaway : OrderType.Delivery;
                var subtotal = lines.Sum(l => l.Total);
                var total = (long)Math.Round(subtotal * (1 + settings.TaxRate / 100));
                var pm = r.NextDouble();
                var method = pm < 0.68 ? PayMethod.Card : pm < 0.86 ? PayMethod.Transfer : pm < 0.97 ? PayMethod.Cash : PayMethod.Credit;
                var cust = r.NextDouble() < 0.35 ? customers[r.Next(customers.Count)] : null;
                if (cust != null) { cust.Visits++; cust.TotalSpent += total; cust.Points += (int)(total / settings.PointsPerAmount); }
                var o = new Order
                {
                    Id = $"h-{number}", Number = number++, Type = type, TableId = type == OrderType.DineIn ? $"t-{1 + r.Next(11)}" : null,
                    CustomerId = cust?.Id, Lines = lines, Status = OrderStatus.Paid, Kitchen = KitchenStatus.Served,
                    Payments = [new() { Method = method, Amount = total }], StaffId = staffIds[r.Next(staffIds.Length)], CreatedAt = at, PaidAt = at.AddMinutes(25),
                };
                o.Cogs = Calc.OrderCogs(o, items, ings);
                orders.Add(o);
            }
            if (d % 7 == 0) expenses.Add(new() { Title = "خرید دانه قهوه", Category = "مواد اولیه", Amount = 95_000_000, At = day.AddHours(12) });
            if (d % 3 == 0) expenses.Add(new() { Title = "شیر و لبنیات", Category = "مواد اولیه", Amount = 18_000_000 + r.Next(6_000_000), At = day.AddHours(12) });
            if (d == 25) expenses.Add(new() { Title = "اجاره ماهانه", Category = "اجاره", Amount = 450_000_000, At = day.AddHours(12) });
            if (d == 20) expenses.Add(new() { Title = "قبض برق و گاز", Category = "قبوض", Amount = 32_000_000, At = day.AddHours(12) });
            if (d == 10) expenses.Add(new() { Title = "سرویس دستگاه اسپرسو", Category = "تعمیرات", Amount = 45_000_000, At = day.AddHours(12) });
        }
        // two live orders so the floor and the bar screen are not empty on first open
        orders.Add(new() { Number = number++, Type = OrderType.DineIn, TableId = "t-2", Kitchen = KitchenStatus.Preparing, StaffId = "s-nima", CreatedAt = DateTime.Now.AddMinutes(-14), Lines =
            [new() { ItemId = "p-lat", Name = "لاته", Emoji = "🥛", UnitPrice = 1_450_000, Qty = 2, Modifiers = [new() { Name = "شیر جو دوسر", Price = 400_000 }] },
             new() { ItemId = "p-cake", Name = "کیک شکلاتی", Emoji = "🍰", UnitPrice = 1_600_000, Station = Station.Kitchen }] });
        orders.Add(new() { Number = number++, Type = OrderType.DineIn, TableId = "t-7", CustomerId = "cu-1", StaffId = "s-nima", CreatedAt = DateTime.Now.AddMinutes(-3), Lines =
            [new() { ItemId = "p-v60", Name = "دمی V60", Emoji = "🫖", UnitPrice = 1_750_000, Note = "دمای پایین‌تر" },
             new() { ItemId = "p-crois", Name = "کروسان کره‌ای", Emoji = "🥐", UnitPrice = 950_000, Qty = 2, Station = Station.Kitchen }] });
        settings.NextNumber = number;

        var res = new List<Reservation>
        {
            new() { TableId = "t-10", Name = "خانم صالحی", Phone = "09121231234", At = today.AddHours(19), Guests = 6, Note = "تولد؛ کیک با خودشان" },
            new() { TableId = "t-8", Name = "آقای رحیمی", Phone = "09351231234", At = today.AddDays(1).AddHours(17), Guests = 3 },
        };

        db.Settings.Add(settings);
        db.Categories.AddRange(cats); db.Modifiers.AddRange(mods); db.Ingredients.AddRange(ings); db.Items.AddRange(items);
        db.Tables.AddRange(tables); db.Staff.AddRange(staff); db.Customers.AddRange(customers); db.Coupons.AddRange(coupons);
        db.Orders.AddRange(orders); db.Expenses.AddRange(expenses); db.Reservations.AddRange(res);
        db.SaveChanges();
    }

    /// <summary>A ready starter menu (categories, options, ingredients with stock, items with recipes) for a new café.</summary>
    public static (List<Category>, List<ModifierGroup>, List<Ingredient>, List<MenuItem>) MenuData()
    {
        var cats = new List<Category>
        {
            new() { Id = "c-hot", Name = "قهوه گرم", Emoji = "☕", Color = "#9e4318", Sort = 1 },
            new() { Id = "c-cold", Name = "قهوه سرد", Emoji = "🧊", Color = "#0e7490", Sort = 2 },
            new() { Id = "c-tea", Name = "چای و دمنوش", Emoji = "🍵", Color = "#15803d", Sort = 3 },
            new() { Id = "c-special", Name = "نوشیدنی ویژه", Emoji = "🥤", Color = "#be185d", Sort = 4 },
            new() { Id = "c-cake", Name = "کیک و دسر", Emoji = "🍰", Color = "#a16207", Sort = 5 },
            new() { Id = "c-food", Name = "صبحانه و غذا", Emoji = "🥪", Color = "#4d7c0f", Sort = 6 },
        };
        ModifierOption O(string id, string n, long p) => new() { Id = id, Name = n, Price = p };
        var mods = new List<ModifierGroup>
        {
            new() { Id = "m-size", Name = "اندازه", Required = true, Options = [O("o-s", "کوچک", 0), O("o-m", "متوسط", 250_000), O("o-l", "بزرگ", 450_000)] },
            new() { Id = "m-milk", Name = "نوع شیر", Options = [O("o-reg", "شیر معمولی", 0), O("o-oat", "شیر جو دوسر", 400_000), O("o-almond", "شیر بادام", 450_000), O("o-lf", "کم‌چرب", 0)] },
            new() { Id = "m-extra", Name = "افزودنی", Multi = true, Options = [O("o-shot", "شات اضافه", 350_000), O("o-car", "سیروپ کارامل", 200_000), O("o-van", "سیروپ وانیل", 200_000), O("o-hz", "سیروپ فندق", 200_000), O("o-cream", "خامه", 250_000)] },
            new() { Id = "m-sugar", Name = "شکر", Options = [O("o-ns", "بدون شکر", 0), O("o-ls", "کم‌شیرین", 0), O("o-fs", "شیرین", 0)] },
        };
        Ingredient I(string id, string n, Unit u, double st, double min, long cost, string sup) => new() { Id = id, Name = n, Unit = u, Stock = st, MinStock = min, CostPerUnit = cost, Supplier = sup };
        var ings = new List<Ingredient>
        {
            I("i-bean", "دانه قهوه اسپرسو", Unit.G, 4200, 1500, 22_000, "رُست‌خانه نیک"),
            I("i-bean2", "دانه قهوه دمی (سینگل اوریجین)", Unit.G, 900, 1000, 34_000, "رُست‌خانه نیک"),
            I("i-milk", "شیر", Unit.Ml, 18000, 8000, 450, "لبنیات پگاه"),
            I("i-oat", "شیر جو دوسر", Unit.Ml, 3000, 2000, 1_600, "واردات سبز"),
            I("i-choc", "پودر شکلات", Unit.G, 1800, 800, 9_000, "شیرین‌سرا"),
            I("i-car", "سیروپ کارامل", Unit.Ml, 650, 500, 4_200, "شیرین‌سرا"),
            I("i-van", "سیروپ وانیل", Unit.Ml, 1200, 500, 4_200, "شیرین‌سرا"),
            I("i-tea", "چای سیاه", Unit.G, 1500, 500, 11_000, "چای لاهیجان"),
            I("i-herb", "دمنوش گیاهی", Unit.G, 700, 300, 16_000, "عطاری سپید"),
            I("i-matcha", "پودر ماچا", Unit.G, 140, 200, 90_000, "واردات سبز"),
            I("i-ice", "یخ", Unit.G, 20000, 5000, 40, "یخ‌سازی محلی"),
            I("i-cream", "خامه", Unit.Ml, 2500, 1000, 2_600, "لبنیات پگاه"),
            I("i-icecream", "بستنی وانیلی", Unit.G, 3000, 1500, 3_500, "بستنی میهن"),
            I("i-cake", "کیک شکلاتی (برش)", Unit.Pcs, 14, 6, 700_000, "قنادی آفتاب"),
            I("i-cheese", "چیزکیک (برش)", Unit.Pcs, 4, 6, 950_000, "قنادی آفتاب"),
            I("i-crois", "کروسان", Unit.Pcs, 20, 8, 450_000, "نان‌آوران"),
            I("i-bread", "نان باگت", Unit.Pcs, 15, 6, 250_000, "نان‌آوران"),
            I("i-egg", "تخم‌مرغ", Unit.Pcs, 60, 24, 90_000, "بازار"),
            I("i-chs", "پنیر چدار", Unit.G, 2000, 800, 13_000, "لبنیات پگاه"),
            I("i-cup", "لیوان کاغذی", Unit.Pcs, 400, 150, 45_000, "بسته‌بندی آریا"),
            I("i-lemon", "لیمو و میوه تازه", Unit.G, 3000, 1000, 1_800, "میوه‌فروشی"),
        };
        int sort = 0;
        MenuItem It(string id, string n, string cat, long price, string emoji, string desc, (string, double)[] recipe, string[] modIds, bool popular = false, Station st = Station.Bar) => new()
        {
            Id = id, Name = n, CategoryId = cat, Price = price, Emoji = emoji, Description = desc, Popular = popular, Station = st, Sort = ++sort,
            Recipe = recipe.Select(r => new RecipeLine { IngredientId = r.Item1, Qty = r.Item2 }).ToList(), ModifierGroupIds = [.. modIds],
        };
        string[] cm = ["m-size", "m-milk", "m-extra", "m-sugar"];
        var items = new List<MenuItem>
        {
            It("p-esp", "اسپرسو", "c-hot", 950_000, "☕", "دو شات اسپرسو با کرمای طلایی", [("i-bean", 18)], ["m-extra", "m-sugar"], true),
            It("p-amer", "آمریکانو", "c-hot", 1_050_000, "☕", "اسپرسو با آب داغ", [("i-bean", 18)], ["m-size", "m-extra", "m-sugar"]),
            It("p-lat", "لاته", "c-hot", 1_450_000, "🥛", "اسپرسو با شیر بخارداده و فوم نرم", [("i-bean", 18), ("i-milk", 220)], cm, true),
            It("p-cap", "کاپوچینو", "c-hot", 1_400_000, "☕", "نسبت برابر اسپرسو، شیر و فوم", [("i-bean", 18), ("i-milk", 160)], cm, true),
            It("p-moc", "موکا", "c-hot", 1_600_000, "🍫", "اسپرسو، شکلات و شیر", [("i-bean", 18), ("i-milk", 180), ("i-choc", 20)], cm),
            It("p-carm", "کارامل ماکیاتو", "c-hot", 1_650_000, "🍯", "لاته وانیلی با سس کارامل", [("i-bean", 18), ("i-milk", 200), ("i-car", 20), ("i-van", 10)], cm),
            It("p-flat", "فلت وایت", "c-hot", 1_500_000, "☕", "دابل ریسترتو با شیر مخملی", [("i-bean", 20), ("i-milk", 130)], ["m-milk", "m-sugar"]),
            It("p-v60", "دمی V60", "c-hot", 1_750_000, "🫖", "دمی دستی با دانه سینگل اوریجین", [("i-bean2", 18)], ["m-sugar"]),
            It("p-icelat", "آیس لاته", "c-cold", 1_550_000, "🧊", "لاته سرد روی یخ", [("i-bean", 18), ("i-milk", 200), ("i-ice", 150)], cm, true),
            It("p-iceam", "آیس آمریکانو", "c-cold", 1_150_000, "🧊", "اسپرسو، آب خنک و یخ", [("i-bean", 18), ("i-ice", 150)], ["m-size", "m-extra", "m-sugar"]),
            It("p-cold", "کلد برو", "c-cold", 1_650_000, "🫙", "۱۸ ساعت دم سرد", [("i-bean2", 25), ("i-ice", 120)], ["m-size", "m-sugar"]),
            It("p-aff", "آفوگاتو", "c-cold", 1_500_000, "🍨", "بستنی وانیلی با شات اسپرسو", [("i-bean", 18), ("i-icecream", 100)], []),
            It("p-frap", "فراپوچینو کارامل", "c-cold", 1_850_000, "🥤", "یخ‌زده با کارامل و خامه", [("i-bean", 18), ("i-milk", 150), ("i-ice", 200), ("i-car", 25), ("i-cream", 30)], ["m-size", "m-milk"]),
            It("p-tea", "چای سیاه", "c-tea", 600_000, "🫖", "قوری چای تازه‌دم", [("i-tea", 8)], ["m-sugar"]),
            It("p-herb", "دمنوش آرامش", "c-tea", 900_000, "🌼", "بابونه، گل‌گاوزبان و لیمو", [("i-herb", 10)], ["m-sugar"]),
            It("p-matcha", "ماچا لاته", "c-tea", 1_750_000, "🍵", "ماچای ژاپنی با شیر", [("i-matcha", 4), ("i-milk", 220)], ["m-size", "m-milk", "m-sugar"]),
            It("p-hc", "هات چاکلت", "c-special", 1_400_000, "🍫", "شکلات داغ غلیظ با خامه", [("i-choc", 35), ("i-milk", 220), ("i-cream", 20)], ["m-size", "m-milk"]),
            It("p-lemon", "لیموناد نعنا", "c-special", 1_100_000, "🍋", "لیموی تازه، نعنا و سودا", [("i-lemon", 120), ("i-ice", 150)], ["m-size"]),
            It("p-shake", "شیک شکلات", "c-special", 1_900_000, "🥤", "بستنی، شکلات و شیر", [("i-icecream", 150), ("i-choc", 20), ("i-milk", 120)], []),
            It("p-cake", "کیک شکلاتی", "c-cake", 1_600_000, "🍰", "برش کیک خیس شکلاتی", [("i-cake", 1)], [], true, Station.Kitchen),
            It("p-chz", "چیزکیک نیویورکی", "c-cake", 1_950_000, "🍰", "با سس توت‌فرنگی", [("i-cheese", 1)], [], false, Station.Kitchen),
            It("p-crois", "کروسان کره‌ای", "c-cake", 950_000, "🥐", "کروسان تازه‌ی فرانسوی", [("i-crois", 1)], [], false, Station.Kitchen),
            It("p-omlet", "املت فرانسوی", "c-food", 2_100_000, "🍳", "سه تخم‌مرغ، پنیر و نان", [("i-egg", 3), ("i-chs", 30), ("i-bread", 1)], [], false, Station.Kitchen),
            It("p-sand", "ساندویچ پنیر گریل", "c-food", 2_300_000, "🥪", "باگت، پنیر چدار و سبزیجات", [("i-bread", 1), ("i-chs", 60)], [], false, Station.Kitchen),
        };
        return (cats, mods, ings, items);
    }
}
