namespace QMarket.Desktop.Forms;

/// <summary>المرتجعات: إرجاع من فاتورة بيع يعيد المخزون ويخصم من التقارير والأرباح.</summary>
public class ReturnsForm : Form
{
    private readonly TextBox _invoiceId;
    private readonly DataGridView _grid;
    private SaleDto? _sale;

    public ReturnsForm()
    {
        Theme.Apply(this);
        Text = "المرتجعات";
        Size = new Size(900, 620);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إرجاع منتجات من فاتورة", Width));

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        _invoiceId = Theme.MakeInput("رقم الفاتورة", 180);
        var loadBtn = Theme.MakeButton("تحميل الفاتورة", Theme.DarkGreen, 150, 40);
        loadBtn.Click += async (_, _) => await LoadInvoiceAsync();
        var returnBtn = Theme.MakeButton("تنفيذ الإرجاع", Theme.Danger, 150, 40);
        returnBtn.Click += async (_, _) => await ProcessReturnAsync();
        top.Controls.AddRange(new Control[] { _invoiceId, loadBtn, returnBtn });

        _grid = Theme.MakeGrid();
        _grid.ReadOnly = false;
        _grid.Columns.Add("ProductId", "م");
        _grid.Columns.Add("Name", "المنتج");
        _grid.Columns.Add("Price", "السعر");
        var soldCol = new DataGridViewTextBoxColumn { Name = "Sold", HeaderText = "الكمية المباعة", ReadOnly = true };
        var retCol = new DataGridViewTextBoxColumn { Name = "Ret", HeaderText = "كمية الإرجاع", ReadOnly = false };
        _grid.Columns.Add(soldCol);
        _grid.Columns.Add(retCol);
        _grid.Columns["ProductId"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(top);
        _grid.BringToFront(); top.BringToFront();
    }

    private async Task LoadInvoiceAsync()
    {
        if (!long.TryParse(_invoiceId.Text.Trim(), out var id))
        { MessageBox.Show(this, "أدخل رقم فاتورة صحيح"); return; }
        try
        {
            _sale = await ApiClient.GetAsync<SaleDto>($"sales/{id}");
            if (_sale is null) { MessageBox.Show(this, "الفاتورة غير موجودة"); return; }
            _grid.Rows.Clear();
            foreach (var d in _sale.Details)
                _grid.Rows.Add(d.ProductId, d.ProductName, Theme.Money(d.UnitPrice), Theme.Money(d.Quantity), "0");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task ProcessReturnAsync()
    {
        if (_sale is null) { MessageBox.Show(this, "حمّل الفاتورة أولاً"); return; }
        var items = new List<object>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Cells["ProductId"].Value is not int pid) continue;
            var retText = row.Cells["Ret"].Value?.ToString() ?? "0";
            if (decimal.TryParse(retText, out var qty) && qty > 0)
                items.Add(new { productId = pid, quantity = qty });
        }
        if (items.Count == 0) { MessageBox.Show(this, "حدد كمية إرجاع واحدة على الأقل"); return; }
        try
        {
            await ApiClient.PostAsync<object>("returns", new { saleId = _sale.Id, items, reason = (string?)null });
            MessageBox.Show(this, "تم الإرجاع: عاد المخزون وسيظهر كمرتجع في تقرير المبيعات وتنخصم أرباحه.",
                "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _grid.Rows.Clear();
            _sale = null;
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
