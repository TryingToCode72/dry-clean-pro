using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DryClean.Core;

/// <summary>
/// Encrypts payment fields with Windows DPAPI (tied to the Windows user account), so the database file
/// alone does not reveal them. On other systems (tests) values are stored as-is.
/// </summary>
public static class Secret
{
    const string Prefix = "dpapi:";
    static readonly byte[] Entropy = Encoding.UTF8.GetBytes("BestCleanManager.v1");

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        if (!OperatingSystem.IsWindows()) return plain;
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser);
        return Prefix + Convert.ToBase64String(bytes);
    }

    public static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix)) return stored ?? "";
        if (!OperatingSystem.IsWindows()) return "";
        try
        {
            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(stored[Prefix.Length..]), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (CryptographicException)
        {
            return "(locked: saved under another Windows user)";
        }
    }
}

public static class HebrewDates
{
    static readonly CultureInfo He = CreateCulture();

    static CultureInfo CreateCulture()
    {
        var c = (CultureInfo)CultureInfo.GetCultureInfo("he-IL").Clone();
        c.DateTimeFormat.Calendar = new HebrewCalendar();
        return c;
    }

    /// <summary>Hebrew date like the sheet's second date cell, e.g. "יום ראשון כ"ט כסלו תשפ"ז".</summary>
    public static string Format(DateTime d)
    {
        try
        {
            var s = d.ToString("dddd dd MMMM yyyy", He);
            return s.Replace('"', '״').Replace('\'', '׳');
        }
        catch
        {
            return "";
        }
    }
}

public static class Parse
{
    /// <summary>Reads a money cell like "‎₪ 1,234.50", "70", "-5" or "" (= null).</summary>
    public static decimal? Money(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var clean = new string(s.Where(ch => char.IsDigit(ch) || ch == '.' || ch == '-' || ch == ',').ToArray()).Replace(",", "");
        if (clean.Length == 0) return null;
        return decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    public static int Int(string s)
    {
        var m = Money(s);
        return m.HasValue ? (int)Math.Round(m.Value) : 0;
    }

    /// <summary>Splits one CSV line, honouring quotes ("" inside quotes is a quote).</summary>
    public static List<string> CsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') q = false;
                else sb.Append(c);
            }
            else if (c == '"') q = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    public static string CsvCell(string v)
    {
        v ??= "";
        return v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
}
