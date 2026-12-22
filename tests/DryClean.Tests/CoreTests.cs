using DryClean.Core;
using Xunit;

namespace DryClean.Tests;

public class CoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "dc-tests-" + Guid.NewGuid().ToString("N"));
    readonly Db _db;
    readonly List<Garment> _g;

    public CoreTests()
    {
        Directory.CreateDirectory(_dir);
        _db = new Db(Path.Combine(_dir, "t.db"));
        _g = _db.Garments();
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { }
    }

    long G(string name) => _g.First(x => x.Name == name).Id;

    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    [Fact]
    public void DefaultPricesMatchTheSheet()
    {
        Assert.Equal(new[] { "Suits", "Jackets", "Shirts", "Pants", "Ties" }, _g.Where(x => x.IsMain).Select(x => x.Name));
        Assert.Equal(new decimal[] { 70, 45, 18, 32, 23 }, _g.Where(x => x.IsMain).Select(x => x.PriceCredit));
        Assert.Equal(new decimal[] { 70, 45, 18, 32, 23 }, _g.Where(x => x.IsMain).Select(x => x.PriceCash));
    }

    [Fact]
    public void WeekCsvImportsAndTotalsMatchTheSheet()
    {
        // Same numbers as the shop's week CSV, names replaced.
        var res = SheetImport.Read(Fixture("week.csv"), _g, 22);
        var w = Assert.Single(res.Weeks);
        Assert.Equal(new DateTime(2026, 11, 29), w.Date);
        Assert.Equal(9, w.Rows.Count(r => r.Section == Section.Credit));
        Assert.Equal(4, w.Rows.Count(r => r.Section == Section.Cash));
        var resp = Assert.Single(w.Rows, r => r.Section == Section.Responsible);
        Assert.Equal(1, resp.Count(G("Suits")));
        Assert.Contains("owe 10", resp.Notes);

        var s = Calc.Summarize(w, _g, includeResponsible: false);
        Assert.Equal(518m, s.Credit.Price);
        Assert.Equal(166m, s.Cash.Price);
        Assert.Equal(684m, s.Total);
        Assert.Equal(6, s.All.Count(G("Suits")));
        Assert.Equal(2, s.All.Count(G("Jackets")));
        Assert.Equal(0, s.All.Count(G("Shirts")));
        Assert.Equal(4, s.All.Count(G("Pants")));
        Assert.Equal(2, s.All.Count(G("Ties")));
        Assert.Equal(420m, s.All.MultiplierFor(G("Suits")));
        Assert.Equal(128m, s.All.MultiplierFor(G("Pants")));
        Assert.Equal(684m, s.All.MultiplierSum);
        Assert.Equal(0m, s.Discrepancy);
        Assert.Equal(150.48m, s.OurCut);
        Assert.All(w.Rows, r => Assert.Null(r.PriceOverride)); // every typed price equals the calculated one
    }

    [Fact]
    public void ResponsibleLineIsLeftOutOfTotalsUnlessTurnedOn()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        Assert.Equal(684m, Calc.Summarize(w, _g, false).Total);
        Assert.Equal(754m, Calc.Summarize(w, _g, true).Total);
    }

    [Fact]
    public void HandTypedPriceShowsAsDiscrepancy()
    {
        var w = new Week { CutPercent = 22 };
        var r = new OrderRow { Section = Section.Credit, Name = "a", IdPhone = "5" };
        r.Counts[G("Suits")] = 1;
        r.PriceOverride = 125; // suit + tallit typed into the price, like the real sheets
        w.Rows.Add(r);
        w.JustifiedDiscrepancy = 55;
        var s = Calc.Summarize(w, _g, false);
        Assert.Equal(125m, s.Total);
        Assert.Equal(70m, s.All.MultiplierSum);
        Assert.Equal(55m, s.Discrepancy);
        Assert.Equal(0m, s.Unexplained);
        Assert.True(Calc.HasManualPrice(r, _g));
    }

    [Fact]
    public void ExtraGarmentColumnsArePricedAndCountedAsOtherServices()
    {
        var w = new Week { CutPercent = 22 };
        var r = new OrderRow { Section = Section.Cash, Name = "b" };
        r.Counts[G("Suits")] = 1;
        r.Counts[G("Tallit")] = 1;
        w.Rows.Add(r);
        var s = Calc.Summarize(w, _g, false);
        Assert.Equal(125m, s.Total);
        Assert.Equal(55m, s.All.OtherServices);
        Assert.Equal(0m, s.Discrepancy);
    }

    [Fact]
    public void TagsMatchV3Format()
    {
        _db.SaveCustomer(new Customer { Id = 19, NameEn = "Test One", NameHe = "טסט אחד", Phone = "0501234567", Pay1 = "1111", Pay2 = "12/30", Pay3 = "999" });
        _db.SaveCustomer(new Customer { Id = 20, NameEn = "Short Phone", NameHe = "טלפון קצר", Phone = "123" });
        var w = new Week();
        var a = new OrderRow { Section = Section.Credit, Position = 0, Name = "test one", IdPhone = "19" };
        a.Counts[G("Suits")] = 1; a.Counts[G("Shirts")] = 3; a.Counts[G("Ties")] = 2;
        var b = new OrderRow { Section = Section.Credit, Position = 1, Name = "short", IdPhone = "20" };
        b.Counts[G("Jackets")] = 1;
        var c = new OrderRow { Section = Section.Cash, Position = 0, Name = "מזומן אחד", IdPhone = "0529999999" };
        c.Counts[G("Pants")] = 2;
        var empty = new OrderRow { Section = Section.Cash, Position = 1 };
        w.Rows.AddRange(new[] { c, b, a, empty });

        var text = TagBuilder.ToText(TagBuilder.Build(w, _g, _db.Customers()));
        var expected =
            "טסט אחד\n0501234567\n\nחליפה 1\nחולצות 3\nעניבות 2\nסה״כ: ₪170\n1111\n12/30       999\n\n\n" +
            "טלפון קצר\n\nג׳קט 1\nסה״כ: ₪45\n\n       \n\n\n" +
            "מזומן אחד\n0529999999\n\nמכנסיים 2\nסה״כ: ₪64\nמזומן\n\n\n" +
            "\nאחראי\n\n";
        Assert.Equal(expected, text);
    }

    [Fact]
    public void ChecksFlagWrongIdAndMissingCustomer()
    {
        _db.SaveCustomer(new Customer { Id = 19, NameEn = "chaim cornel", NameHe = "חיים" });
        var w = new Week();
        var ok = new OrderRow { Section = Section.Credit, Position = 0, Name = "Chaim Cornell", IdPhone = "19" };
        ok.Counts[G("Suits")] = 1;
        var wrong = new OrderRow { Section = Section.Credit, Position = 1, Name = "moshe other", IdPhone = "19" };
        wrong.Counts[G("Suits")] = 1;
        var missing = new OrderRow { Section = Section.Credit, Position = 2, Name = "nobody", IdPhone = "77" };
        missing.Counts[G("Suits")] = 1;
        var noId = new OrderRow { Section = Section.Credit, Position = 3, Name = "no id" };
        noId.Counts[G("Suits")] = 1;
        w.Rows.AddRange(new[] { ok, wrong, missing, noId });
        var p = TagBuilder.Check(w, _g, _db.Customers());
        Assert.Equal(3, p.Count);
        Assert.Contains(p, x => x.Contains("line 2") && x.Contains("belongs to"));
        Assert.Contains(p, x => x.Contains("line 3") && x.Contains("not in the customer list"));
        Assert.Contains(p, x => x.Contains("line 4") && x.Contains("no customer ID") && x.Contains("no customer 1"));
    }

    [Fact]
    public void WeeksRowsAndCustomersRoundTripThroughTheDatabase()
    {
        var w = _db.CreateWeek(new DateTime(2026, 12, 13));
        Assert.Equal(1, w.Number);
        var resp = Assert.Single(w.Rows);
        Assert.Equal(Section.Responsible, resp.Section);

        var r = new OrderRow { WeekId = w.Id, Section = Section.Credit, Position = 0, Name = "x", IdPhone = "19", PriceOverride = 99.5m, Notes = "n" };
        r.Counts[G("Pants")] = 2;
        _db.SaveRow(r);
        var back = _db.GetWeek(w.Id);
        var rb = Assert.Single(back.Rows, x => x.Section == Section.Credit);
        Assert.Equal(2, rb.Count(G("Pants")));
        Assert.Equal(99.5m, rb.PriceOverride);
        Assert.Equal(2, _db.NextWeekNumber());

        _db.SaveCustomer(new Customer { Id = 5, NameEn = "e", Pay1 = "secret" });
        _db.SaveCustomer(new Customer { Id = 6, NameEn = "e2", Pay1 = "secret" }, oldId: 5);
        var cs = _db.Customers();
        Assert.False(cs.ContainsKey(5));
        Assert.Equal("secret", cs[6].Pay1);
    }

    [Fact]
    public void ExportedWorkbookReimportsWithSameTotals()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        w.Number = 15;
        _db.SaveWholeWeek(w);
        _db.SavePeriod(new Period { Name = "Totals 15-16", FromWeek = 15, ToWeek = 16, Received = 150 });
        var path = Path.Combine(_dir, "out.xlsx");
        SheetExport.ExportWorkbook(_db, path);

        var db2 = new Db(Path.Combine(_dir, "t2.db"));
        var res = SheetImport.Read(path, db2.Garments(), 22);
        var w2 = Assert.Single(res.Weeks);
        Assert.Equal(15, w2.Number);
        var s = Calc.Summarize(w2, db2.Garments(), false);
        Assert.Equal(684m, s.Total);
        var p = Assert.Single(res.Periods);
        Assert.Equal(150m, p.Received);
    }

    [Fact]
    public void TypedPricesWithNotesSurviveTheWorkbookAndAreFoundOnImport()
    {
        var w = _db.CreateWeek(new DateTime(2026, 12, 6), 16, withResponsibleLine: false);
        var r = new OrderRow { WeekId = w.Id, Section = Section.Credit, Position = 0, Name = "sample", IdPhone = "3", Notes = "tallis", PriceOverride = 125 };
        r.Counts[G("Suits")] = 1;
        _db.SaveRow(r);
        var path = Path.Combine(Environment.GetEnvironmentVariable("NOTEFIX_SAMPLE_DIR") ?? _dir, "notefix.xlsx");
        SheetExport.ExportWorkbook(_db, path);

        var res = SheetImport.Read(path, _g, 22);
        var fix = Assert.Single(NoteFixes.Find(res.Weeks, _ => _g));
        Assert.Equal(1, fix.Add[G("Tallit")]);
        Assert.True(fix.AddsUp);
    }

    [Fact]
    public void WorkbookCarriesCustomersAndPricesAndNoWeeklyCut()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        var phoneRow = new OrderRow { Section = Section.Cash, Position = 50, Name = "zero phone", IdPhone = "0521112222" };
        phoneRow.Counts[G("Shirts")] = 1;
        w.Rows.Add(phoneRow);
        _db.SaveWholeWeek(w);
        _db.SaveCustomer(new Customer { Id = 2, NameEn = "dan", NameHe = "דן", Phone = "0501", Pay1 = "a", Pay2 = "b", Pay3 = "c" });
        _db.SaveCustomer(new Customer { Id = 5, NameEn = "eli", Phone = "0505" });
        var gs = _db.Garments(); gs.First(x => x.Name == "Ties").PriceCredit = 25; _db.SaveGarments(gs);
        var path = Path.Combine(_dir, "all.xlsx");
        SheetExport.ExportWorkbook(_db, path);

        using (var wb = new ClosedXML.Excel.XLWorkbook(path))
        {
            Assert.Contains(wb.Worksheets, x => x.Name == "Personal Info Main");
            var weekSheet = wb.Worksheets.First(x => x.Name != "Prices" && x.Name != "Personal Info Main");
            Assert.DoesNotContain(weekSheet.CellsUsed(), c => c.GetString() == "Our cut");
        }

        var db2 = new Db(Path.Combine(_dir, "t3.db"));
        var res = SheetImport.Read(path, db2.Garments(), 22);
        Assert.Equal(2, res.Customers.Count);
        Assert.Contains(res.Weeks[0].Rows, r => r.Name == "zero phone" && r.IdPhone == "0521112222");   // leading 0 kept
        Assert.Equal("c", res.Customers.First(c => c.Id == 2).Pay3);
        SheetImport.SaveInto(db2, res, false, out int customers, out int prices);
        Assert.Equal(2, customers);
        Assert.Equal(1, prices);
        Assert.Equal(25m, db2.Garments().First(x => x.Name == "Ties").PriceCredit);
        Assert.Equal("דן", db2.Customers()[2].NameHe);
        Assert.Equal("eli", db2.Customers()[5].NameEn);
    }

    [Fact]
    public void ImportReplacesABlankWeekWithTheSameDate()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        var blank = _db.CreateWeek(w.Date);              // what a new install starts with
        var res = SheetImport.Read(Fixture("week.csv"), _g, 22);
        var (weeks, _, skipped) = SheetImport.SaveInto(_db, res);
        Assert.Equal(1, weeks);
        Assert.Empty(skipped);
        Assert.Single(_db.WeekList());
        Assert.DoesNotContain(_db.WeekList(), x => x.Id == blank.Id);
        // a week with orders is never replaced
        var again = SheetImport.SaveInto(_db, SheetImport.Read(Fixture("week.csv"), _g, 22));
        Assert.Equal(0, again.weeks);
        Assert.Single(again.skipped);
    }

    [Fact]
    public void ReplaceWeekRowsRestoresASnapshot()
    {
        var w = _db.CreateWeek(new DateTime(2026, 12, 13));
        var r = new OrderRow { WeekId = w.Id, Section = Section.Cash, Position = 3, Name = "z", IdPhone = "050" };
        r.Counts[G("Shirts")] = 4;
        _db.ReplaceWeekRows(w.Id, new[] { r });
        var back = _db.GetWeek(w.Id);
        var only = Assert.Single(back.Rows);
        Assert.Equal(4, only.Count(G("Shirts")));
        Assert.Equal(3, only.Position);
    }

    [Fact]
    public void ResponsibleTagCarriesTheWeekSummaryWithoutOurCut()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        var s = Calc.Summarize(w, _g, false);
        var lines = TagBuilder.SummaryLines(w, s);
        Assert.Contains(lines, l => l.StartsWith("סה״כ: ₪684.00"));
        Assert.All(lines, l => Assert.DoesNotContain("Total", l));
        Assert.DoesNotContain(lines, l => l.Contains("150.48"));
    }

    [Fact]
    public void WeekCsvExportReimports()
    {
        var w = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        var csv = SheetExport.WeekCsv(w, _g, false);
        var path = Path.Combine(_dir, "again.csv");
        File.WriteAllText(path, csv);
        var w2 = SheetImport.Read(path, _g, 22).Weeks[0];
        Assert.Equal(Calc.Summarize(w, _g, false).Total, Calc.Summarize(w2, _g, false).Total);
        Assert.Equal(w.Rows.Count, w2.Rows.Count);
        // workers see the weekly sheet, so "Our cut" stays off it (partners see it in Books / Totals)
        Assert.DoesNotContain("Our cut", csv);
        Assert.DoesNotContain("150.48", csv);
    }

    [Fact]
    public void ParsesMoneyCells()
    {
        Assert.Equal(70m, Parse.Money("‎₪ 70.00"));
        Assert.Equal(1234.5m, Parse.Money("₪ 1,234.50"));
        Assert.Null(Parse.Money(""));
        Assert.Equal(-5m, Parse.Money("-5"));
    }

    [Fact]
    public void HebrewDateIsHebrewCalendar()
    {
        var s = HebrewDates.Format(new DateTime(2026, 11, 29));
        Assert.StartsWith("יום ראשון", s);
        Assert.Contains("כסלו", s);
    }

    [Fact]
    public void ManualPbkdf2MatchesTheSystemOne()
    {
        var pw = System.Text.Encoding.UTF8.GetBytes("1234");
        var salt = new byte[16]; for (int i = 0; i < 16; i++) salt[i] = (byte)(i * 7);
        var sys = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(pw, salt, 1000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        Assert.Equal(sys, Passwords.Pbkdf2Manual(pw, salt, 1000, 32));
        Assert.Equal(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(pw, salt, 3, System.Security.Cryptography.HashAlgorithmName.SHA256, 48), Passwords.Pbkdf2Manual(pw, salt, 3, 48));
    }

    [Fact]
    public void PinAndPasswordAreStoredAsSaltedHashes()
    {
        var a = Passwords.Hash("1234");
        var b = Passwords.Hash("1234");
        Assert.NotEqual(a, b);                       // salted
        Assert.DoesNotContain("1234", a);
        Assert.True(Passwords.Verify("1234", a));
        Assert.False(Passwords.Verify("1235", a));
        Assert.False(Passwords.Verify("1234", ""));
        Assert.False(Passwords.Verify("1234", "garbage"));
        Assert.True(Passwords.ValidPin("0042"));
        Assert.False(Passwords.ValidPin("123"));
        Assert.False(Passwords.ValidPin("12a4"));
    }

    [Fact]
    public void ExportCanLeaveOutWeeksPricesAndCardInfo()
    {
        var w1 = SheetImport.Read(Fixture("week.csv"), _g, 22).Weeks[0];
        _db.SaveWholeWeek(w1);
        var w2 = _db.CreateWeek(w1.Date.AddDays(7));
        _db.SaveCustomer(new Customer { Id = 1, NameEn = "dan", Phone = "0501", Pay1 = "card", Pay2 = "exp", Pay3 = "cvv" });
        var path = Path.Combine(_dir, "some.xlsx");
        SheetExport.ExportWorkbook(_db, path, new SheetExport.WorkbookOptions { WeekIds = new HashSet<long> { w2.Id }, Prices = false, CardInfo = false });
        using (var wb = new ClosedXML.Excel.XLWorkbook(path))
        {
            Assert.DoesNotContain(wb.Worksheets, x => x.Name == "Prices");
            Assert.Single(wb.Worksheets, x => x.Name.StartsWith("Week"));
            var info = wb.Worksheet("Personal Info Main");
            Assert.Equal("dan", info.Cell(1, 1).GetString());
            Assert.Equal("", info.Cell(1, 2).GetString());
        }
        // importing that file over the app keeps the card info that is already there
        var res = SheetImport.Read(path, _g, 22);
        SheetImport.SaveInto(_db, res, true, out _, out _);
        Assert.Equal("card", _db.Customers()[1].Pay1);
    }

    [Fact]
    public void CustomerLookupFindsByNameAndWordStarts()
    {
        var list = new[]
        {
            new Customer { Id = 1, NameEn = "David Cohen", NameHe = "דוד כהן" },
            new Customer { Id = 2, NameEn = "Dan Levi" },
            new Customer { Id = 3, NameEn = "Moshe Cohen" },
        };
        Assert.Equal(1, Assert.Single(CustomerLookup.Exact("david  COHEN", list)).Id);
        Assert.Equal(1, Assert.Single(CustomerLookup.Exact("דוד כהן", list)).Id);
        Assert.Empty(CustomerLookup.Exact("Cohen", list));
        Assert.Equal(new long[] { 1, 3 }, CustomerLookup.Candidates("cohen", list).Select(c => c.Id));
        Assert.Equal(new long[] { 1 }, CustomerLookup.Candidates("dav coh", list).Select(c => c.Id));
        Assert.Equal(new long[] { 1, 2 }, CustomerLookup.Candidates("da", list).Select(c => c.Id));
        Assert.Empty(CustomerLookup.Candidates("d", list));     // one letter is too little to guess from
        Assert.Empty(CustomerLookup.Candidates("zzz", list));
    }

    [Fact]
    public void CreditTagsPrintSlashForYAndBlankIdUsesCustomerOne()
    {
        _db.SaveCustomer(new Customer { Id = 1, NameEn = "walk in", NameHe = "לקוח", Pay1 = "1234 5678", Pay2 = "05y28", Pay3 = "123" });
        _db.SaveCustomer(new Customer { Id = 4, NameEn = "dan", NameHe = "דן", Pay1 = "yes", Pay2 = "12 Y 27", Pay3 = "" });
        var w = new Week();
        var blank = new OrderRow { Section = Section.Credit, Position = 0, Name = "someone" };
        blank.Counts[G("Suits")] = 1;
        var dan = new OrderRow { Section = Section.Credit, Position = 1, Name = "dan", IdPhone = "4" };
        dan.Counts[G("Shirts")] = 2;
        w.Rows.AddRange(new[] { blank, dan });
        var tags = TagBuilder.Build(w, _g, _db.Customers());
        Assert.Equal("לקוח", tags[0].Name);
        Assert.Equal(new[] { "1234 5678", "05/28       123" }, tags[0].Payment);
        Assert.Equal(new[] { "yes", "12/27       " }, tags[1].Payment);   // only a y between numbers changes
        Assert.Contains(TagBuilder.Check(w, _g, _db.Customers()), x => x.Contains("prints with customer 1"));
    }

    [Fact]
    public void DatedPriceChangeKeepsOldWeeksAtTheirPrices()
    {
        var suits = G("Suits");
        var old = _db.CreateWeek(new DateTime(2026, 11, 1));
        var r1 = new OrderRow { WeekId = old.Id, Section = Section.Cash, Name = "a" }; r1.Counts[suits] = 2; _db.SaveRow(r1);
        var later = _db.CreateWeek(new DateTime(2026, 12, 20));
        var r2 = new OrderRow { WeekId = later.Id, Section = Section.Cash, Name = "b" }; r2.Counts[suits] = 2; _db.SaveRow(r2);

        var book = _db.PriceBook();
        book.ChangeFrom(suits, new DateTime(2026, 12, 13), 75, 80);
        book.SyncListPrices(new DateTime(2026, 12, 19));
        _db.SaveGarments(book.Garments);
        _db.SavePriceChanges(book.Changes);

        book = _db.PriceBook();
        Assert.Equal(140, Calc.Summarize(_db.GetWeek(old.Id), book.At(old.Date), false).Total);     // 2 × 70, as before
        Assert.Equal(160, Calc.Summarize(_db.GetWeek(later.Id), book.At(later.Date), false).Total); // 2 × 80 cash
        Assert.Equal(75, _db.Garments().First(g => g.Id == suits).PriceCredit);                     // the list shows today's price

        // the same price for every week collapses the history again
        book.ChangeAll(suits, 70, 70);
        Assert.Empty(book.For(suits));
        Assert.Equal(70, book.At(later.Date).First(g => g.Id == suits).PriceCash);
    }

    [Fact]
    public void SettingsAreCachedButWrittenThrough()
    {
        long v = _db.Version;
        _db.Set("blank_cash_rows", "5");
        Assert.True(_db.Version > v);
        Assert.Equal(5, new Db(_db.Path).GetInt("blank_cash_rows"));   // really in the file
        Assert.Equal(5, _db.GetInt("blank_cash_rows"));
    }

    [Fact]
    public void AllWeeksLoadsEveryRowInOneGo()
    {
        var a = _db.CreateWeek(new DateTime(2026, 10, 4));
        var r = new OrderRow { WeekId = a.Id, Section = Section.Credit, Name = "x", IdPhone = "3" }; r.Counts[G("Pants")] = 3; _db.SaveRow(r);
        var b = _db.CreateWeek(new DateTime(2026, 10, 11));
        var all = _db.AllWeeks();
        Assert.Equal(new[] { a.Id, b.Id }, all.Select(w => w.Id));
        Assert.Equal(3, all[0].Rows.First(x => x.Section == Section.Credit).Count(G("Pants")));
        Assert.Equal(1, all[1].Rows.First(x => x.Section == Section.Responsible).Count(G("Suits")));
    }

    OrderRow Line(Section s, string name, decimal price, string notes, params (string g, int n)[] counts)
    {
        var r = new OrderRow { Section = s, Name = name, PriceOverride = price, Notes = notes };
        foreach (var (g, n) in counts) r.Counts[G(g)] = n;
        return r;
    }

    [Fact]
    public void NotesExplainTheGapAndTheFixIsOnlyAppliedWhenAsked()
    {
        var w = new Week { JustifiedDiscrepancy = 135 };
        var tallis = Line(Section.Credit, "a", 125, "tallis", ("Suits", 1));
        var glued = Line(Section.Credit, "b", 57, "also וציצית", ("Pants", 1));
        var two = Line(Section.Cash, "c", 70, "2 sweaters");
        var stain = Line(Section.Credit, "d", 163, "stain on bottom of tie", ("Suits", 2), ("Ties", 1));   // adds up already
        var odd = Line(Section.Credit, "e", 100, "tallit", ("Suits", 1));                                  // 30 short, not 55
        var none = Line(Section.Credit, "f", 80, "paid later", ("Suits", 1));                              // nothing named
        w.Rows.AddRange(new[] { tallis, glued, two, stain, odd, none });
        var fixes = NoteFixes.Find(new[] { w }, _ => _g);
        Assert.Equal(new[] { "a", "b", "e", "c" }, fixes.Select(f => f.Row.Name));   // Credit lines first, then Cash
        Assert.Equal(1, fixes[0].Add[G("Tallit")]);
        Assert.Equal(1, fixes[1].Add[G("Tzitzit")]);
        Assert.Equal(2, fixes[3].Add[G("Sweater")]);
        Assert.True(fixes[0].AddsUp && fixes[1].AddsUp && fixes[3].AddsUp);
        Assert.False(fixes[2].AddsUp);
        Assert.Equal(0, tallis.Count(G("Tallit")));   // nothing changes until applied

        NoteFixes.Apply(fixes[0]);
        Assert.Equal(1, tallis.Count(G("Tallit")));
        Assert.Null(tallis.PriceOverride);
        Assert.Equal(125, Calc.Price(tallis, _g));
        Assert.Equal(80, w.JustifiedDiscrepancy);
    }

    [Fact]
    public void TagsSplitEvenlyOverTheFewestPages()
    {
        Assert.Equal(new[] { 30 }, TagPages.Split(30));
        Assert.Equal(new[] { 16, 15 }, TagPages.Split(31));
        Assert.Equal(new[] { 30, 30 }, TagPages.Split(60));
        Assert.Equal(new[] { 21, 20, 20 }, TagPages.Split(61));
        Assert.Equal(new[] { 1 }, TagPages.Split(1));
        Assert.Empty(TagPages.Split(0));
    }

    [Fact]
    public void HebrewNotesAreToldApart()
    {
        Assert.True(Hebrew.IsMostlyHebrew("לא לגהץ חזק על הצוורון"));
        Assert.True(Hebrew.IsMostlyHebrew("טלית"));
        Assert.False(Hebrew.IsMostlyHebrew("also ציצית please"));
        Assert.False(Hebrew.IsMostlyHebrew("stains"));
        Assert.False(Hebrew.IsMostlyHebrew(""));
    }

    [Fact]
    public void CardFlagsStayUntilPaidAndFollowAnIdChange()
    {
        _db.SaveCustomer(new Customer { Id = 7, NameEn = "x" });
        var f = new CardFlag { CustomerId = 7, WeekNumber = 12, Amount = 70, Note = "declined" };
        _db.SaveCardFlag(f);
        Assert.True(Assert.Single(_db.CardFlags()).Open);
        _db.SaveCustomer(new Customer { Id = 8, NameEn = "x" }, oldId: 7);
        Assert.Equal(8, _db.CardFlags()[0].CustomerId);
        f.CustomerId = 8; f.PaidOn = new DateTime(2026, 12, 20);
        _db.SaveCardFlag(f);
        var back = Assert.Single(_db.CardFlags());
        Assert.False(back.Open);
        Assert.Equal(70, back.Amount);
        _db.DeleteCustomer(8);
        Assert.Empty(_db.CardFlags());
    }
}
