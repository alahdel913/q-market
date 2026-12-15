namespace QMarket.Desktop.Forms;

/// <summary>المشتريات والموردون: فواتير شراء، إدارة الموردين، سداد، كشف حساب.</summary>
public class PurchasesForm : Form
{
    private readonly TabControl _tabs;
    private readonly DataGridView _purchasesGrid, _suppliersGrid;
    private readonly Label _totalSuppliersDebt;
    private List<PurchaseDto> _purchases = new();
    private List<SupplierDto> _suppliers = new();

    public PurchasesForm()
    {
        Theme.Apply(this);
        Text = "المشتريات والموردون";
        Size = new Size(1150, 700);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("المشتريات والموردون", Width));

        _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont, RightToLeftLayout = false };
        _tabs.TabPages.Add("فواتير الشراء");
        _tabs.TabPages.Add("الموردون");

        // ---- تبويب فواتير الشراء ----
        var purchasesTab = _tabs.TabPages[0];
        var purchasesToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addPurchaseBtn = Theme.MakeButton("إضافة فاتورة شراء", Theme.DarkGreen, 170, 40);
        addPurchaseBtn.Click += async (_, _) => { new PurchaseEditForm().ShowDialog(this); await LoadPurchasesAsync(); };
        purchasesToolbar.Controls.Add(addPurchaseBtn);
        _purchasesGrid = Theme.MakeGrid();
        _purchasesGrid.Columns.Add("Id", "رقم");
        _purchasesGrid.Columns.Add("Supplier", "المورد");
        _purchasesGrid.Columns.Add("Date", "التاريخ");
        _purchasesGrid.Columns.Add("Items", "عدد الأصناف");
        _purchasesGrid.Columns.Add("Total", "الإجمالي");
        _purchasesGrid.Columns.Add("Method", "طريقة الدفع");
        purchasesTab.Controls.Add(_purchasesGrid);
        purchasesTab.Controls.Add(purchasesToolbar);
        _purchasesGrid.BringToFront(); purchasesToolbar.BringToFront();

        // ---- تبويب الموردون ----
        var suppliersTab = _tabs.TabPages[1];
        var suppliersToolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة مورد", Theme.DarkGreen, 130, 40);
        addBtn.Click += async (_, _) => await EditSupplierAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditSupplierAsync(SelectedSupplier());
        var payBtn = Theme.MakeButton("سداد المورد", Theme.Gold, 130, 40);
        payBtn.Click += async (_, _) => await PaySupplierAsync();
        var stmtBtn = Theme.MakeButton("كشف حساب", Theme.Green, 120, 40);
        stmtBtn.Click += async (_, _) => await StatementAsync();
        suppliersToolbar.Controls.AddRange(new Control[] { addBtn, editBtn, payBtn, stmtBtn });

        _totalSuppliersDebt = new Label
        {
            Dock = DockStyle.Bottom, Height = 44, BackColor = Theme.DarkGreen,
            ForeColor = Theme.Gold, Font = new Font("Cairo", 13f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };

        _suppliersGrid = Theme.MakeGrid();
        _suppliersGrid.Columns.Add("Id", "م");
        _suppliersGrid.Columns.Add("Name", "الاسم");
        _suppliersGrid.Columns.Add("Phone", "الجوال");
        _suppliersGrid.Columns.Add("Address", "العنوان");
        _suppliersGrid.Columns.Add("Balance", "المستحق له");
        _suppliersGrid.Columns["Id"]!.Visible = false;

        suppliersTab.Controls.Add(_suppliersGrid);
        suppliersTab.Controls.Add(suppliersToolbar);
        suppliersTab.Controls.Add(_totalSuppliersDebt);
        _suppliersGrid.BringToFront(); suppliersToolbar.BringToFront(); _totalSuppliersDebt.BringToFront();

        Controls.Add(_tabs);
        _tabs.BringToFront();

        Shown += async (_, _) => { await LoadPurchasesAsync(); await LoadSuppliersAsync(); };
        _tabs.SelectedIndexChanged += async (_, _) =>
        {
            if (_tabs.SelectedIndex == 0) await LoadPurchasesAsync(); else await LoadSuppliersAsync();
        };
    }

    private SupplierDto? SelectedSupplier()
    {
        if (_suppliersGrid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _suppliers.FirstOrDefault(s => s.Id == id);
    }

    private async Task LoadPurchasesAsync()
    {
        try
        {
            _purchases = await ApiClient.GetAsync<List<PurchaseDto>>("purchases") ?? new();
            _purchasesGrid.Rows.Clear();
            foreach (var p in _purchases)
                _purchasesGrid.Rows.Add(p.Id, p.SupplierName, p.PurchaseDate.ToString("yyyy-MM-dd HH:mm"),
                    p.Details.Count, Theme.Money(p.Total),
                    p.PaymentMethod == "Credit" ? "آجل" : p.PaymentMethod == "Transfer" ? "تحويل" : "كاش");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadSuppliersAsync()
    {
        try
        {
            _suppliers = await ApiClient.GetAsync<List<SupplierDto>>("suppliers") ?? new();
            _suppliersGrid.Rows.Clear();
            foreach (var s in _suppliers)
                _suppliersGrid.Rows.Add(s.Id, s.Name, s.Phone ?? "-", s.Address ?? "-", Theme.Money(s.Balance));
            _totalSuppliersDebt.Text = $"إجمالي المبالغ المستحقة لكل الموردين: {Theme.Money(_suppliers.Where(s => s.Balance > 0).Sum(s => s.Balance))} ريال";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditSupplierAsync(SupplierDto? s)
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("اسم المورد:", s is null ? "إضافة مورد" : "تعديل مورد", s?.Name ?? "");
        if (string.IsNullOrWhiteSpace(name)) return;
        var phone = Microsoft.VisualBasic.Interaction.InputBox("رقم الجوال:", "مورد", s?.Phone ?? "");
        var address = Microsoft.VisualBasic.Interaction.InputBox("العنوان:", "مورد", s?.Address ?? "");
        try
        {
            var body = new { name = name.Trim(), phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(), address = string.IsNullOrWhiteSpace(address) ? null : address.Trim(), isActive = s?.IsActive ?? true };
            if (s is null) await ApiClient.PostAsync<SupplierDto>("suppliers", body);
            else await ApiClient.PutAsync<SupplierDto>($"suppliers/{s.Id}", body);
            await LoadSuppliersAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task PaySupplierAsync()
    {
        var s = SelectedSupplier();
        if (s is null) { MessageBox.Show(this, "اختر مورداً أولاً"); return; }
        var dlg = new PaymentForm($"سداد المورد: {s.Name}", s.Balance);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            await ApiClient.PostAsync<object>($"suppliers/{s.Id}/pay", new { amount = dlg.Amount, paymentMethod = dlg.Method, notes = (string?)null });
            await LoadSuppliersAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task StatementAsync()
    {
        var s = SelectedSupplier();
        if (s is null) { MessageBox.Show(this, "اختر مورداً أولاً"); return; }
        try
        {
            var stmt = await ApiClient.GetAsync<StatementResponse>($"suppliers/{s.Id}/statement");
            if (stmt is not null) new StatementForm(stmt, "المورد").ShowDialog(this);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>فاتورة شراء جديدة: مورد + أصناف + أسعار شراء.</summary>
public class PurchaseEditForm : Form
{
    private class Item { public int ProductId; public string Name = ""; public decimal Price; public decimal Qty = 1; }

    private readonly ComboBox _supplier;
    private readonly ComboBox _product;
    private readonly NumericUpDown _price, _qty;
    private readonly DataGridView _grid;
    private readonly ComboBox _method;
    private readonly Label _totalLbl;
    private readonly List<Item> _items = new();
    private List<SupplierDto> _suppliers = new();
    private List<AdminProductDto> _products = new();

    public PurchaseEditForm()
    {
        Theme.Apply(this);
        Text = "فاتورة شراء جديدة";
        Size = new Size(950, 640);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إضافة فاتورة شراء", Width));

        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 120, ColumnCount = 3, RowCount = 2, Padding = new Padding(12) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        _supplier = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont, DisplayMember = "Name", ValueMember = "Id" };
        _product = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont, DisplayMember = "Name", ValueMember = "Id" };
        _price = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 1_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _qty = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 1_000_000, DecimalPlaces = 3, Minimum = 0.001m, Value = 1, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        var addItemBtn = Theme.MakeButton("إضافة صنف", Theme.Green, 130, 38);
        addItemBtn.Click += (_, _) => AddItem();
        _method = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        _method.Items.AddRange(new object[] { "كاش", "تحويل", "آجل" });
        _method.SelectedIndex = 0;

        top.Controls.Add(Theme.MakeLabel("المورد", true), 2, 0);
        top.Controls.Add(_supplier, 2, 1);
        var itemPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        itemPanel.Controls.AddRange(new Control[] { _product, _price, _qty, addItemBtn });
        _product.Width = 220; _price.Width = 110; _qty.Width = 100;
        top.Controls.Add(itemPanel, 0, 1);
        top.SetColumnSpan(itemPanel, 2);
        top.Controls.Add(Theme.MakeLabel("طريقة الدفع", true), 1, 0);
        top.Controls.Add(_method, 0, 0);

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("ProductId", "م");
        _grid.Columns.Add("Name", "المنتج");
        _grid.Columns.Add("Price", "سعر الشراء");
        _grid.Columns.Add("Qty", "الكمية");
        _grid.Columns.Add("Total", "الإجمالي");
        _grid.Columns["ProductId"]!.Visible = false;

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var saveBtn = Theme.MakeButton("حفظ الفاتورة", Theme.DarkGreen, 160, 44);
        saveBtn.Click += async (_, _) => await SaveAsync();
        _totalLbl = Theme.MakeLabel("الإجمالي: 0 ريال", true);
        _totalLbl.Font = new Font("Cairo", 14f, FontStyle.Bold);
        _totalLbl.ForeColor = Theme.DarkGreen;
        _totalLbl.TextAlign = ContentAlignment.MiddleCenter;
        _totalLbl.Width = 240;
        bottom.Controls.Add(saveBtn);
        bottom.Controls.Add(_totalLbl);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(bottom);

        Shown += async (_, _) =>
        {
            _suppliers = await ApiClient.GetAsync<List<SupplierDto>>("suppliers") ?? new();
            _supplier.DataSource = _suppliers;
            _products = await ApiClient.GetAsync<List<AdminProductDto>>("products") ?? new();
            _product.DataSource = _products;
        };
    }

    private void AddItem()
    {
        if (_product.SelectedItem is not AdminProductDto p) return;
        var existing = _items.FirstOrDefault(i => i.ProductId == p.Id);
        if (existing is not null) existing.Qty += _qty.Value;
        else _items.Add(new Item { ProductId = p.Id, Name = p.Name, Price = _price.Value, Qty = _qty.Value });
        RefreshGrid();
    }

    private void RefreshGrid()
    {
        _grid.Rows.Clear();
        foreach (var i in _items)
            _grid.Rows.Add(i.ProductId, i.Name, Theme.Money(i.Price), Theme.Money(i.Qty), Theme.Money(i.Price * i.Qty));
        _totalLbl.Text = $"الإجمالي: {Theme.Money(_items.Sum(i => i.Price * i.Qty))} ريال";
    }

    private async Task SaveAsync()
    {
        if (_supplier.SelectedItem is not SupplierDto supplier) { MessageBox.Show(this, "اختر مورداً"); return; }
        if (_items.Count == 0) { MessageBox.Show(this, "أضف صنفاً واحداً على الأقل"); return; }
        try
        {
            await ApiClient.PostAsync<object>("purchases", new
            {
                supplierId = supplier.Id,
                items = _items.Select(i => new { productId = i.ProductId, quantity = i.Qty, unitPrice = i.Price }).ToList(),
                paymentMethod = _method.SelectedIndex switch { 1 => "Transfer", 2 => "Credit", _ => "Cash" },
                notes = (string?)null
            });
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
