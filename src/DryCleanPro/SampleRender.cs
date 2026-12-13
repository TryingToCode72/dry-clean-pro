using DryClean.Core;
using DryCleanPro.Printing;

namespace DryCleanPro;

/// <summary>
/// Test mode: "DryCleanPro.exe --render-sample <folder>" makes a sample week in a throw-away data folder and draws
/// the tags, week summary and period statement to PNG files instead of printing. The GitHub build runs this on
/// Windows so the Hebrew printouts can be checked without a printer.
/// </summary>
static class SampleRender
{
    public static void Run(string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        Environment.SetEnvironmentVariable("BESTCLEAN_DATA_DIR", Path.Combine(outDir, "data"));
        Environment.SetEnvironmentVariable("BESTCLEAN_RENDER_DIR", outDir);
        App.Init();
        var db = App.Db;
        db.SaveCustomer(new Customer { Id = 3, NameEn = "david levi", NameHe = "דוד לוי", Phone = "0521234567", Pay1 = "INFO-1", Pay2 = "INFO-2", Pay3 = "INFO-3" });
        db.SaveCustomer(new Customer { Id = 7, NameEn = "yosef katz", NameHe = "יוסף כץ", Phone = "0539876543", Pay1 = "A", Pay2 = "B", Pay3 = "C" });
        App.Reload();
        var g = App.Garments;
        long Id(string name) => g.First(x => x.Name == name).Id;
        var w = db.CreateWeek(new DateTime(2026, 11, 29), 15);
        w.HebrewDate = HebrewDates.Format(w.Date);
        void Row(Section sec, string name, string idPhone, params (string garment, int n)[] counts)
        {
            var r = new OrderRow { WeekId = w.Id, Section = sec, Position = w.Rows.Count(x => x.Section == sec), Name = name, IdPhone = idPhone };
            foreach (var (garment, n) in counts) r.Counts[Id(garment)] = n;
            db.SaveRow(r);
            w.Rows.Add(r);
        }
        Row(Section.Credit, "david levi", "3", ("Suits", 2), ("Jackets", 1), ("Shirts", 3));
        Row(Section.Credit, "yosef katz", "7", ("Shirts", 1), ("Tallit", 1));
        Row(Section.Cash, "ר' ישראלי", "0541112222", ("Pants", 2), ("Ties", 1));
        db.SaveWeek(w);
        w = db.GetWeek(w.Id);
        db.SavePeriod(new Period { Name = "Totals 15-15", FromWeek = 15, ToWeek = 15, Received = 100 });

        TagPrinter.Print(TagBuilder.Build(w, App.ColumnsFor(w), App.Customers, App.Currency), null);
        File.WriteAllText(Path.Combine(outDir, "tags.txt"), TagBuilder.ToText(TagBuilder.Build(w, App.ColumnsFor(w), App.Customers, App.Currency)));
        Reports.WeekSummary(w, null);
        Reports.PeriodStatement(db.Periods().First(), db.AllWeeks(), null);
    }
}
