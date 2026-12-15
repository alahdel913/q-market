namespace QMarket.Desktop.Forms;

/// <summary>
/// مراجعة إشعارات التحويل وتأكيد استلام الدفع — للموظف المخوّل (payments.verify).
/// الطلب لا يصبح مدفوعاً إلا بعد تأكيد الموظف هنا؛ صورة الإشعار دليل للمراجعة فقط.
/// </summary>
public class PaymentsReviewForm : Form
{
    private readonly DataGridView _grid;
    private List<OrderDto> _orders = new();

    public PaymentsReviewForm()
    {
        Theme.Apply(this);
        Text = "مراجعة المدفوعات";
        Size = new Size(980, 580);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("مراجعة المدفوعات — تحويلات بانتظار التأكيد", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var refreshBtn = Theme.MakeButton("تحديث", Theme.Green, 100, 40);
        refreshBtn.Click += async (_, _) => await LoadAsync();
        var receiptBtn = Theme.MakeButton("عرض الإشعار", Theme.DarkGreen, 130, 40);
        receiptBtn.Click += async (_, _) => await ShowReceiptAsync();
        var confirmBtn = Theme.MakeButton("تأكيد الاستلام ✓", Theme.Gold, 150, 40);
        confirmBtn.Click += async (_, _) => await SetStatusAsync("Verified");
        var rejectBtn = Theme.MakeButton("رفض الإشعار ✗", Theme.Danger, 140, 40);
        rejectBtn.Click += async (_, _) => await SetStatusAsync("Rejected");
        toolbar.Controls.AddRange(new Control[] { refreshBtn, receiptBtn, confirmBtn, rejectBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "رقم الطلب");
        _grid.Columns.Add("Date", "التاريخ");
        _grid.Columns.Add("Customer", "الزبون");
        _grid.Columns.Add("Phone", "الجوال");
        _grid.Columns.Add("Total", "المبلغ");
        _grid.Columns.Add("Channel", "القناة");
        _grid.Columns.Add("Receipt", "الإشعار");

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private OrderDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not long id) return null;
        return _orders.FirstOrDefault(o => o.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            var all = await ApiClient.GetAsync<List<OrderDto>>("orders") ?? new();
            // التحويلات المسبقة بانتظار مراجعة الموظف
            _orders = all.Where(o => o.PaymentStatus == "PendingVerification").ToList();
            _grid.Rows.Clear();
            foreach (var o in _orders)
                _grid.Rows.Add(o.Id, o.OrderDate.ToString("yyyy-MM-dd HH:mm"), o.CustomerName,
                    o.CustomerPhone, o.Total.ToString("N0"), o.PaymentChannel == "Transfer" ? "تحويل" : "كاش",
                    o.ReceiptImagePath is null ? "—" : "مرفق ✓");
            if (_orders.Count == 0)
                _grid.Rows.Add(0L, "", "لا توجد تحويلات بانتظار التأكيد", "", "", "", "");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task ShowReceiptAsync()
    {
        var o = Selected();
        if (o is null || o.Id == 0) return;
        if (o.ReceiptImagePath is null)
        { MessageBox.Show(this, "لا يوجد إشعار مرفق لهذا الطلب"); return; }
        try
        {
            Enabled = false;
            var bytes = await ApiClient.GetBytesAsync($"orders/{o.Id}/receipt/image");
            using var ms = new MemoryStream(bytes);
            var img = Image.FromStream(ms);
            var viewer = new Form
            {
                Text = $"إشعار الطلب #{o.Id} — {o.CustomerName} — {o.Total:N0} ريال",
                Size = new Size(Math.Min(img.Width + 40, 900), Math.Min(img.Height + 60, 700)),
                StartPosition = FormStartPosition.CenterParent,
                RightToLeft = RightToLeft.Yes
            };
            viewer.Controls.Add(new PictureBox { Dock = DockStyle.Fill, Image = img, SizeMode = PictureBoxSizeMode.Zoom });
            viewer.ShowDialog(this);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { Enabled = true; }
    }

    private async Task SetStatusAsync(string status)
    {
        var o = Selected();
        if (o is null || o.Id == 0) return;
        var note = "";
        if (status == "Rejected")
        {
            note = Microsoft.VisualBasic.Interaction.InputBox("سبب الرفض (يظهر للزبون):", "رفض الإشعار", "");
            if (string.IsNullOrWhiteSpace(note)) return;
        }
        else
        {
            var confirm = MessageBox.Show(this,
                $"تأكيد استلام مبلغ {o.Total:N0} ريال للطلب #{o.Id} من {o.CustomerName}؟\n\nتأكد فعلياً من وصول المبلغ إلى الحساب قبل التأكيد.",
                "تأكيد الاستلام", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }
        try
        {
            await ApiClient.PutAsync<OrderDto>($"orders/{o.Id}/payment-status",
                new { paymentStatus = status, note = string.IsNullOrWhiteSpace(note) ? null : note });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
