using System.Runtime.InteropServices;
using DryCleanPro.UI;

namespace DryCleanPro;

static class Program
{
    /// <summary>Set by the main window when it must be built again (e.g. the colours changed), without asking for the PIN again.</summary>
    public static bool RebuildWindow;

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] == "--render-sample") { SampleRender.Run(args[1]); return; }
        if (args.Length == 2 && args[0] == "--render-icons") { SampleRender.Icons(args[1]); return; }
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => ShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

        // "--books Mayfair" opens another set of books in its own window, with its own data
        string books = null;
        int bi = Array.IndexOf(args, "--books");
        if (bi >= 0 && bi + 1 < args.Length) books = args[bi + 1];

        try
        {
            App.Init(books);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open the data file:\n\n" + ex.Message, "Best Clean", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Two windows on the same books would type over each other, so each set of books opens once.
        // Another set of books (another data folder) can be open at the same time.
        using var single = new Mutex(true, "Local\\BestCleanManager." + FolderKey(App.DataFolder), out bool first);
        if (!first)
        {
            if (!ShowOtherWindow(App.WindowTitle))
                MessageBox.Show($"{App.WindowTitle} is already open in another window.", "Best Clean", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Theme.ApplyPalette(App.Db.GetBool("colorblind"));
        if (!LockScreen.Run(null)) return;
        do
        {
            RebuildWindow = false;
            Application.Run(new MainForm());
            if (RebuildWindow) App.ResetEvents();
        } while (RebuildWindow);
        GC.KeepAlive(single);
    }

    static string FolderKey(string folder)
    {
        var full = Path.GetFullPath(folder).TrimEnd('\\', '/').ToLowerInvariant();
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(full));
        return Convert.ToHexString(hash, 0, 12);
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);

    /// <summary>Brings the window that already has these books to the front. False when it can't be found.</summary>
    static bool ShowOtherWindow(string title)
    {
        try
        {
            using var me = System.Diagnostics.Process.GetCurrentProcess();
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(me.ProcessName))
            {
                if (p.Id == me.Id || p.MainWindowHandle == IntPtr.Zero || p.MainWindowTitle != title) continue;
                if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9 /* SW_RESTORE */);
                SetForegroundWindow(p.MainWindowHandle);
                return true;
            }
        }
        catch { }
        return false;
    }

    static void ShowError(Exception ex)
    {
        if (ex == null) return;
        try
        {
            File.AppendAllText(Path.Combine(App.DataFolder ?? Path.GetTempPath(), "error.log"), $"[{DateTime.Now:u}] {ex}\n\n");
        }
        catch { }
        // Menus ask Windows to switch DPI mode for a moment. Some systems (older builds, Wine) refuse,
        // which is harmless: the menu still works. Log it, but do not interrupt the user.
        if (ex is System.ComponentModel.Win32Exception && (ex.StackTrace ?? "").Contains("DpiAwareness")) return;
        MessageBox.Show("Something went wrong:\n\n" + ex.Message + "\n\nYour data is saved. Details are in error.log in the data folder (Settings > Open data folder).",
            "Best Clean", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
