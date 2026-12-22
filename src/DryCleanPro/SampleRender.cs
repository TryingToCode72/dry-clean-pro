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

        var tags = TagBuilder.Build(w, App.ColumnsFor(w), App.Customers, App.Currency);
        var marker = tags.LastOrDefault(t => t.IsResponsibleMarker);
        marker?.Summary.AddRange(TagBuilder.SummaryLines(w, Calc.Summarize(w, App.GarmentsFor(w), App.Db.GetBool("include_responsible")), App.Currency));
        TagPrinter.Print(tags, null);
        // a big run too: 31 tags on A4 go 16 + 15, all the same size
        var orders = tags.Where(t => !t.IsResponsibleMarker).ToList();
        var many = Enumerable.Range(0, 30).Select(i => orders[i % orders.Count]).ToList();
        if (marker != null) many.Add(marker);
        foreach (var f in Directory.GetFiles(outDir, "Tags-*.png")) File.Move(f, f.Replace("Tags-", "Tags (week 15)-"), true);
        TagPrinter.Print(many, null);
        foreach (var f in Directory.GetFiles(outDir, "Tags-*.png")) File.Move(f, f.Replace("Tags-", "Tags (31 tags)-"), true);
        File.WriteAllText(Path.Combine(outDir, "tags.txt"), TagBuilder.ToText(TagBuilder.Build(w, App.ColumnsFor(w), App.Customers, App.Currency)));
        Reports.WeekSummary(w, null);
        Reports.PeriodStatement(db.Periods().First(), db.AllWeeks(), null);
    }

    /// <summary>"--render-icons <folder>": every UI icon at 16/18/20/24/48 px (light and dark) plus the logo at each size, as icons.png.</summary>
    public static void Icons(string outDir)
    {
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        var names = UI.Icons.Names;
        int[] sizes = { 16, 18, 20, 24, 48 };
        int cell = 64, rowH = 76, left = 90;
        int w = left + sizes.Length * cell * 2 + 20, h = 60 + names.Length * rowH / 2 + 300;
        using var bmp = new Bitmap(w, h);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var dark = new SolidBrush(UI.Theme.Sidebar);
        g.FillRectangle(dark, left + sizes.Length * cell, 0, sizes.Length * cell + 20, h - 300);
        var f = new Font("Segoe UI", 8f);
        for (int i = 0; i < names.Length; i++)
        {
            int y = 40 + i * rowH / 2;
            TextRenderer.DrawText(g, names[i], f, new Point(6, y + 10), UI.Theme.Muted);
            for (int k = 0; k < sizes.Length; k++)
            {
                int s = sizes[k];
                UI.Icons.Draw(g, names[i], new RectangleF(left + k * cell + (cell - s) / 2, y + (38 - Math.Min(s, 38)) / 2, Math.Min(s, 38), Math.Min(s, 38)), UI.Theme.Accent, 1.8f);
                UI.Icons.Draw(g, names[i], new RectangleF(left + (sizes.Length + k) * cell + 10 + (cell - s) / 2, y + (38 - Math.Min(s, 38)) / 2, Math.Min(s, 38), Math.Min(s, 38)), UI.Theme.SidebarText, 1.8f);
            }
        }
        int x = 10, ly = h - 280;
        foreach (int s in new[] { 16, 20, 24, 32, 44, 64, 128, 256 })
        {
            UI.Brand.DrawMark(g, new RectangleF(x, ly + (256 - s) / 2f, s, s));
            x += s + 14;
        }
        bmp.Save(Path.Combine(outDir, "icons.png"), System.Drawing.Imaging.ImageFormat.Png);
    }
}
