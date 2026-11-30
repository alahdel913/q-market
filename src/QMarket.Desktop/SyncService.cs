using System.Text.Json;

namespace QMarket.Desktop;

/// <summary>
/// خدمة خلفية: ترفع الفواتير المحلية غير المتزامنة إلى الـ API فور عودة الاتصال.
/// المنع من التكرار مضمون بمعرّف الفاتورة الفريد (GUID) في قاعدة البيانات المركزية.
/// </summary>
public class SyncService : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer;
    private bool _syncing;

    public event Action<string>? StatusChanged;

    public SyncService()
    {
        _timer = new System.Windows.Forms.Timer { Interval = 15_000 };
        _timer.Tick += async (_, _) => await SyncNowAsync();
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    public async Task SyncNowAsync()
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            var pending = LocalDb.GetUnsyncedInvoices();
            if (pending.Count == 0)
            {
                StatusChanged?.Invoke("متصل - لا توجد فواتير معلقة");
                return;
            }
            if (!await ApiClient.IsOnlineAsync())
            {
                StatusChanged?.Invoke($"بدون اتصال - {pending.Count} فاتورة معلقة");
                return;
            }

            var synced = 0;
            foreach (var invoice in pending)
            {
                try
                {
                    var payload = JsonSerializer.Deserialize<JsonElement>(invoice.JsonPayload);
                    await ApiClient.PostAsync<SaleDto>("sales", payload);
                    LocalDb.MarkSynced(invoice.InvoiceGuid);
                    synced++;
                }
                catch (Exception ex)
                {
                    // فشل فاتورة واحدة لا يوقف البقية؛ السيرفر يرفض المكرر تلقائياً
                    if (ex.Message.Contains("موجودة") || ex.Message.Contains("مكرر"))
                        LocalDb.MarkSynced(invoice.InvoiceGuid);
                }
            }
            var remaining = LocalDb.UnsyncedCount();
            StatusChanged?.Invoke(remaining == 0
                ? $"متصل - تمت مزامنة {synced} فاتورة"
                : $"متصل - بقي {remaining} فاتورة معلقة");
        }
        finally
        {
            _syncing = false;
        }
    }

    public void Dispose() => _timer.Dispose();
}
