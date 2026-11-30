using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace QMarket.Desktop;

/// <summary>
/// قاعدة SQLite المحلية لوضع عدم الاتصال:
/// تحفظ فواتير نقطة البيع غير المتزامنة مع معرّف فريد (GUID) لمنع التكرار.
/// </summary>
public static class LocalDb
{
    private static string DbPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QMarket", "qmarket-local.db");

    private static string ConnectionString => $"Data Source={DbPath}";

    public static void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        using var con = new SqliteConnection(ConnectionString);
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS PendingInvoices (
                InvoiceGuid TEXT PRIMARY KEY,
                JsonPayload TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                Synced INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS AppState (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public static void SavePendingInvoice(string invoiceGuid, object payload)
    {
        using var con = new SqliteConnection(ConnectionString);
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO PendingInvoices (InvoiceGuid, JsonPayload, CreatedAt, Synced)
            VALUES ($guid, $json, $created, 0);
            """;
        cmd.Parameters.AddWithValue("$guid", invoiceGuid);
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(payload));
        cmd.Parameters.AddWithValue("$created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        cmd.ExecuteNonQuery();
    }

    public static List<PendingInvoice> GetUnsyncedInvoices()
    {
        var list = new List<PendingInvoice>();
        using var con = new SqliteConnection(ConnectionString);
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT InvoiceGuid, JsonPayload, CreatedAt, Synced FROM PendingInvoices WHERE Synced = 0 ORDER BY CreatedAt;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new PendingInvoice
            {
                InvoiceGuid = reader.GetString(0),
                JsonPayload = reader.GetString(1),
                CreatedAt = reader.GetString(2),
                Synced = reader.GetInt32(3)
            });
        }
        return list;
    }

    public static void MarkSynced(string invoiceGuid)
    {
        using var con = new SqliteConnection(ConnectionString);
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "UPDATE PendingInvoices SET Synced = 1 WHERE InvoiceGuid = $guid;";
        cmd.Parameters.AddWithValue("$guid", invoiceGuid);
        cmd.ExecuteNonQuery();
    }

    public static int UnsyncedCount()
    {
        using var con = new SqliteConnection(ConnectionString);
        con.Open();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM PendingInvoices WHERE Synced = 0;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
