using DryCleanPro.UI;

namespace DryCleanPro;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length == 2 && args[0] == "--render-sample") { SampleRender.Run(args[1]); return; }
        if (args.Length == 2 && args[0] == "--render-icons") { SampleRender.Icons(args[1]); return; }
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => ShowError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

        try
        {
            App.Init();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open the data file:\n\n" + ex.Message, "Best Clean", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (!LockScreen.Run(null)) return;
        Application.Run(new MainForm());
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
