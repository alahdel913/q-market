namespace QMarket.Desktop;

/// <summary>
/// سجل تشخيص بسيط على القرص: لو ظهرت نافذة فارغة أو خلل رسم عند عميل،
/// يطلب منه ملف desktop-log.txt ونعرف بالضبط أين توقف البناء.
/// </summary>
public static class Diag
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QMarket", "desktop-log.txt");

    public static void Log(string message, Exception? ex = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}";
            if (ex is not null) line += $" | {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
            File.AppendAllText(LogPath, line + Environment.NewLine);
        }
        catch { /* السجل نفسه لا يجب أن يسقط التطبيق */ }
    }
}
