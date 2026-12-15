using System.Text.Json;

namespace QMarket.Desktop.Forms;

/// <summary>
/// الفواتير المحلية غير المتزامنة: مراجعة المدير على الجهاز نفسه.
/// إعادة المحاولة ترفع الفاتورة كما هي بمعرّفها الأصلي؛ الإبطال (مدير فقط) يخرجها من الطابور
/// مع حفظها بمعرّفها وسبب ووقت ومن أبطلها — بلا تعديل للفاتورة وبلا تجاوز للصلاحيات.
/// </summary>
public class PendingInvoicesForm : Form
{
    private readonly DataGridView _grid;
    private readonly DataGridView _voidedGrid;
    private List<PendingInvoice> _pending = new();

    public PendingInvoicesForm()
    {
        Theme.Apply(this);
        Text = "الفواتير المعلقة (عدم الاتصال)";
        Size = new Size(950, 620);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("الفواتير المعلقة — مراجعة وتسوية", Width));

        var tabs = new TabControl { Dock = DockStyle.Fill, RightToLeftLayout = false };
        var pendingPage = new TabPage("المعلقة");
        var voidedPage = new TabPage("المُبطلة (سجل)");

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var refreshBtn = Theme.MakeButton("تحديث", Theme.Green, 100, 40);
        refreshBtn.Click += (_, _) => LoadAll();
        var retryBtn = Theme.MakeButton("إعادة المزامنة الآن", Theme.DarkGreen, 160, 40);
        retryBtn.Click += async (_, _) => await RetryAsync();
        var voidBtn = Theme.MakeButton("إبطال (مدير)", Theme.Danger, 120, 40);
        voidBtn.Click += (_, _) => VoidSelected();
        if (!Session.IsAdmin) voidBtn.Enabled = false;
        toolbar.Controls.AddRange(new Control[] { refreshBtn, retryBtn, voidBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Guid", "المعرف");
        _grid.Columns.Add("Created", "أُنشئت");
        _grid.Columns.Add("Items", "الأصناف");
        _grid.Columns.Add("Discount", "الخصم");
        _grid.Columns.Add("Source", "المصدر");
        _grid.Columns["Guid"]!.Width = 260;

        pendingPage.Controls.Add(_grid);
        pendingPage.Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        _voidedGrid = Theme.MakeGrid();
        _voidedGrid.Columns.Add("Guid", "المعرف");
        _voidedGrid.Columns.Add("Created", "أُنشئت");
        _voidedGrid.Columns.Add("VoidedAt", "أُبطلت");
        _voidedGrid.Columns.Add("VoidedBy", "بواسطة");
        _voidedGrid.Columns.Add("Reason", "السبب");
        _voidedGrid.Columns["Guid"]!.Width = 260;
        voidedPage.Controls.Add(_voidedGrid);

        tabs.TabPages.Add(pendingPage);
        tabs.TabPages.Add(voidedPage);
        Controls.Add(tabs);
        tabs.BringToFront();

        Shown += (_, _) => LoadAll();
    }

    private static (int items, decimal discount, string source) Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var items = root.TryGetProperty("items", out var it) && it.ValueKind == JsonValueKind.Array ? it.GetArrayLength() : 0;
            var discount = root.TryGetProperty("discount", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDecimal() : 0;
            var source = root.TryGetProperty("source", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() ?? "" : "";
            return (items, discount, source);
        }
        catch { return (0, 0, ""); }
    }

    private void LoadAll()
    {
        _pending = LocalDb.GetUnsyncedInvoices();
        _grid.Rows.Clear();
        foreach (var p in _pending)
        {
            var (items, discount, source) = Parse(p.JsonPayload);
            _grid.Rows.Add(p.InvoiceGuid, p.CreatedAt, items, discount.ToString("N0"), source);
        }
        _voidedGrid.Rows.Clear();
        foreach (var v in LocalDb.GetVoidedInvoices())
            _voidedGrid.Rows.Add(v.InvoiceGuid, v.CreatedAt, v.VoidedAt, v.VoidedBy, v.VoidedReason);
    }

    private PendingInvoice? Selected()
    {
        if (_grid.CurrentRow?.Cells["Guid"].Value is not string guid) return null;
        return _pending.FirstOrDefault(p => p.InvoiceGuid == guid);
    }

    private async Task RetryAsync()
    {
        var p = Selected();
        if (p is null) return;
        try
        {
            Enabled = false;
            var payload = JsonSerializer.Deserialize<JsonElement>(p.JsonPayload);
            // تُرفع كما هي؛ الخادم يفحص الصلاحيات الحالية ويرفض المكرر تلقائياً
            await ApiClient.PostAsync<SaleDto>("sales", payload);
            LocalDb.MarkSynced(p.InvoiceGuid);
            LoadAll();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"لم تُزامَن وبقيت معلقة:\n{ex.Message}", "فشل المزامنة", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Enabled = true; }
    }

    private void VoidSelected()
    {
        var p = Selected();
        if (p is null) return;
        var reason = Microsoft.VisualBasic.Interaction.InputBox(
            $"إبطال الفاتورة {p.InvoiceGuid}؟\nلن تُرفع للخادم وستبقى في سجل المُبطلة على هذا الجهاز.\n\nسبب الإبطال:",
            "إبطال فاتورة معلقة", "");
        if (string.IsNullOrWhiteSpace(reason)) return;
        LocalDb.MarkVoided(p.InvoiceGuid, reason.Trim(), Session.FullName);
        LoadAll();
    }
}
