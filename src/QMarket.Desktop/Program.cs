namespace QMarket.Desktop;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Diag.Log($"App start: OS={Environment.OSVersion}, 64bit={Environment.Is64BitOperatingSystem}");
        try
        {
            Application.Run(new Forms.LoginForm());
        }
        catch (Exception ex)
        {
            Diag.Log("Application.Run failed", ex);
            MessageBox.Show($"تعذر تشغيل التطبيق:\n{ex.Message}",
                "كيو ماركت", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
