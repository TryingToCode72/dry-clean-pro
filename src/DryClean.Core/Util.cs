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

/// <summary>
/// The app PIN and the card-info password are never stored, only a salted PBKDF2 hash ("pbkdf2$iterations$salt$hash").
/// Checking takes a moment on purpose, so guessing is slow.
/// </summary>
public static class Passwords
{
    const int Iterations = 60_000;

    public static string Hash(string secret)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Pbkdf2(Encoding.UTF8.GetBytes(secret ?? ""), salt, Iterations, 32);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string secret, string stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        var p = stored.Split('$');
        if (p.Length != 4 || p[0] != "pbkdf2" || !int.TryParse(p[1], out int it)) return false;
        try
        {
            var salt = Convert.FromBase64String(p[2]);
            var want = Convert.FromBase64String(p[3]);
            if (it < 1 || it > 10_000_000 || want.Length is < 16 or > 64) return false;
            var got = Pbkdf2(Encoding.UTF8.GetBytes(secret ?? ""), salt, it, want.Length);
            return CryptographicOperations.FixedTimeEquals(got, want);
        }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// PBKDF2-HMAC-SHA256. Uses the system's own when it has one; some systems (Wine, older Windows builds)
    /// lack it, so the same standard steps are done by hand with HMAC. Both give the same bytes.
    /// </summary>
    public static byte[] Pbkdf2(byte[] password, byte[] salt, int iterations, int length)
    {
        try { return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, length); }
        catch (CryptographicException) { return Pbkdf2Manual(password, salt, iterations, length); }
        catch (PlatformNotSupportedException) { return Pbkdf2Manual(password, salt, iterations, length); }
    }

    public static byte[] Pbkdf2Manual(byte[] password, byte[] salt, int iterations, int length)
    {
        using var hmac = new HMACSHA256(password);
        var result = new byte[length];
        var block = new byte[salt.Length + 4];
        Buffer.BlockCopy(salt, 0, block, 0, salt.Length);
        int done = 0;
        for (int i = 1; done < length; i++)
        {
            block[^4] = (byte)(i >> 24); block[^3] = (byte)(i >> 16); block[^2] = (byte)(i >> 8); block[^1] = (byte)i;
            var u = hmac.ComputeHash(block);
            var t = (byte[])u.Clone();
            for (int k = 1; k < iterations; k++)
            {
                u = hmac.ComputeHash(u);
                for (int j = 0; j < t.Length; j++) t[j] ^= u[j];
            }
            int n = Math.Min(t.Length, length - done);
            Buffer.BlockCopy(t, 0, result, done, n);
            done += n;
        }
        return result;
    }

    /// <summary>A PIN is 4 to 8 digits.</summary>
    public static bool ValidPin(string pin) => pin != null && pin.Length is >= 4 and <= 8 && pin.All(char.IsDigit);
}
