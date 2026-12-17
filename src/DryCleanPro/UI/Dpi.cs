namespace DryCleanPro.UI;

/// <summary>
/// Sharp on high-DPI screens. The app is "system DPI aware": Windows no longer stretches it as a blurry bitmap
/// at 125 % / 150 % / 200 %, so the app scales its own sizes instead. Every pixel size in the code is written for a
/// 100 % (96 DPI) screen and goes through S(), which multiplies it by the screen's scale. Fonts are in points, so
/// they already scale by themselves; sizes measured from text (TextRenderer.MeasureText) are already real pixels.
/// </summary>
public static class Dpi
{
    /// <summary>1.0 at 100 %, 1.25 at 125 %, 1.5 at 150 %, 2.0 at 200 %.</summary>
    public static readonly float Scale = Detect();

    static float Detect()
    {
        // for testing a high-DPI layout on a normal screen: BESTCLEAN_SCALE=1.5
        if (float.TryParse(Environment.GetEnvironmentVariable("BESTCLEAN_SCALE"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var forced) && forced >= 1 && forced <= 4) return forced;
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return Math.Clamp(g.DpiX / 96f, 1f, 4f);
        }
        catch { return 1f; }
    }

    public static int S(int v) => (int)Math.Round(v * Scale);
    public static float S(float v) => v * Scale;
    public static Padding Pad(int all) => new(S(all));
    public static Padding Pad(int l, int t, int r, int b) => new(S(l), S(t), S(r), S(b));
    public static Point Pt(int x, int y) => new(S(x), S(y));
    public static Size Sz(int w, int h) => new(S(w), S(h));
    public static Rectangle Rc(int x, int y, int w, int h) => new(S(x), S(y), S(w), S(h));
    public static RectangleF RcF(float x, float y, float w, float h) => new(S(x), S(y), S(w), S(h));
}
