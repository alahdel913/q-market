using System.Text.Json;

namespace QMarket.Desktop.Forms;

/// <summary>
/// نقطة البيع: بحث بالباركود/الاسم، سلة بأزرار + و -، دمج المكرر، طرق دفع،
/// تعمل بدون إنترنت عبر SQLite مع مزامنة تلقائية عند عودة الاتصال.
/// </summary>
public class PosForm : Form
{
    private class CartItem
    {
        public int ProductId;
        public string Name = "";
        public decimal Price;
        public decimal Quantity = 1;
        public decimal Total => Price * Quantity;
    }

    private readonly List<CartItem> _cart = new();
    private readonly DataGridView _cartGrid;
    private readonly DataGridView _resultsGrid;
    private readonly TextBox _search;
    private readonly ComboBox _customer;
    private readonly ComboBox _payment;
    private readonly TextBox _seller;
    private readonly NumericUpDown _discount;
    private readonly NumericUpDown _delivery;
    private readonly Label _subTotalLbl, _taxLbl, _totalLbl, _offlineLbl;
    private List<CustomerDto> _customers = new();
    private SettingsDto? _settings;
    private List<AdminProductDto> _searchResults = new();

    public PosForm()
    {
        Theme.Apply(this);
        Text = "نقطة البيع - كيو ماركت";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1000, 650);

        Controls.Add(Theme.HeaderPanel("نقطة البيع POS", Width));

        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(12)
        };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));

        // ---- الجانب الأيمن: البحث والنتائج ----
        var rightPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rightPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        _search = Theme.MakeInput("ابحث بالباركود أو اسم المنتج ثم Enter");
        _search.Dock = DockStyle.Fill;
        _search.Font = new Font("Cairo", 14f);
        _search.KeyDown += SearchKeyDown;

        _resultsGrid = Theme.MakeGrid();
        _resultsGrid.Columns.Add("Id", "م");
        _resultsGrid.Columns.Add("Name", "المنتج");
        _resultsGrid.Columns.Add("Barcode", "الباركود");
        _resultsGrid.Columns.Add("Price", "السعر");
        _resultsGrid.Columns.Add("Qty", "المتوفر");
        _resultsGrid.Columns["Id"]!.Visible = false;
        _resultsGrid.CellDoubleClick += (_, _) => AddSelectedResult();
        _resultsGrid.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { AddSelectedResult(); e.Handled = true; } };

        var hint = Theme.MakeLabel("انقر مرتين أو Enter لإضافة المنتج إلى السلة");
        hint.Dock = DockStyle.Fill;
        hint.TextAlign = ContentAlignment.MiddleCenter;

        rightPanel.Controls.Add(_search, 0, 0);
        rightPanel.Controls.Add(_resultsGrid, 0, 1);
        rightPanel.Controls.Add(hint, 0, 2);

        // ---- الجانب الأيسر: السلة والدفع ----
        var leftPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 200));
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));

        _cartGrid = Theme.MakeGrid();
        _cartGrid.Columns.Add("ProductId", "م");
        _cartGrid.Columns.Add("Name", "المنتج");
        _cartGrid.Columns.Add("Price", "السعر");
        _cartGrid.Columns.Add("Qty", "الكمية");
        _cartGrid.Columns.Add("Total", "الإجمالي");
        var plusCol = new DataGridViewButtonColumn { Name = "Plus", Text = "+", UseColumnTextForButtonValue = true, HeaderText = "+" };
        var minusCol = new DataGridViewButtonColumn { Name = "Minus", Text = "-", UseColumnTextForButtonValue = true, HeaderText = "-" };
        var delCol = new DataGridViewButtonColumn { Name = "Del", Text = "حذف", UseColumnTextForButtonValue = true, HeaderText = "" };
        _cartGrid.Columns.Add(plusCol);
        _cartGrid.Columns.Add(minusCol);
        _cartGrid.Columns.Add(delCol);
        _cartGrid.Columns["ProductId"]!.Visible = false;
        _cartGrid.CellContentClick += CartButtonClick;

        var totalsPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4, BackColor = Theme.LightGreen, Padding = new Padding(8) };
        for (int i = 0; i < 4; i++) totalsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        for (int i = 0; i < 4; i++) totalsPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 25));

        totalsPanel.Controls.Add(Theme.MakeLabel("العميل", true), 3, 0);
        _customer = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        totalsPanel.Controls.Add(_customer, 2, 0);

        totalsPanel.Controls.Add(Theme.MakeLabel("طريقة الدفع", true), 1, 0);
        _payment = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        _payment.Items.AddRange(new object[] { "كاش", "تحويل", "بطاقة", "آجل" });
        _payment.SelectedIndex = 0;
        totalsPanel.Controls.Add(_payment, 0, 0);

        totalsPanel.Controls.Add(Theme.MakeLabel("اسم البائع", true), 3, 1);
        _seller = Theme.MakeInput();
        _seller.Dock = DockStyle.Fill;
        _seller.Text = Session.FullName;
        totalsPanel.Controls.Add(_seller, 2, 1);

        totalsPanel.Controls.Add(Theme.MakeLabel("الخصم", true), 1, 1);
        _discount = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 1_000_000, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        // الخصم يتطلب صلاحية pos.discount من المدير (الخادم يرفض أيضاً)
        if (!Session.Has("pos.discount")) { _discount.Enabled = false; _discount.Value = 0; }
        _discount.ValueChanged += (_, _) => Recalc();
        totalsPanel.Controls.Add(_discount, 0, 1);

        totalsPanel.Controls.Add(Theme.MakeLabel("سعر التوصيل", true), 3, 2);
        _delivery = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 1_000_000, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _delivery.ValueChanged += (_, _) => Recalc();
        totalsPanel.Controls.Add(_delivery, 2, 2);

        _subTotalLbl = Theme.MakeLabel("الإجمالي الفرعي: 0", true);
        _taxLbl = Theme.MakeLabel("الضريبة: 0", true);
        _totalLbl = Theme.MakeLabel("الإجمالي: 0 ريال", true);
        _totalLbl.ForeColor = Theme.DarkGreen;
        _totalLbl.Font = new Font("Cairo", 16f, FontStyle.Bold);
        totalsPanel.Controls.Add(_subTotalLbl, 3, 3);
        totalsPanel.Controls.Add(_taxLbl, 2, 3);
        totalsPanel.Controls.Add(_totalLbl, 0, 3);
        totalsPanel.SetColumnSpan(_totalLbl, 2);

        var buttonsPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var saveBtn = Theme.MakeButton("حفظ الفاتورة", Theme.DarkGreen, 200, 54);
        saveBtn.Click += async (_, _) => await SaveInvoiceAsync(print: false);
        var savePrintBtn = Theme.MakeButton("حفظ وطباعة", Theme.Gold, 200, 54);
        savePrintBtn.Click += async (_, _) => await SaveInvoiceAsync(print: true);
        var clearBtn = Theme.MakeButton("سلة جديدة", Theme.Danger, 140, 54);
        clearBtn.Click += (_, _) => { _cart.Clear(); RefreshCart(); };
        buttonsPanel.Controls.Add(saveBtn);
        buttonsPanel.Controls.Add(savePrintBtn);
        buttonsPanel.Controls.Add(clearBtn);

        _offlineLbl = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            BackColor = Theme.LightGold,
            ForeColor = Theme.Danger,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.HeaderFont,
            Visible = false,
            Text = "وضع عدم الاتصال: ستحفظ الفواتير محلياً وتُزامَن تلقائياً"
        };

        leftPanel.Controls.Add(_cartGrid, 0, 0);
        leftPanel.Controls.Add(totalsPanel, 0, 1);
        leftPanel.Controls.Add(buttonsPanel, 0, 2);

        main.Controls.Add(rightPanel, 0, 0);
        main.Controls.Add(leftPanel, 0, 1);
        Controls.Add(main);
        Controls.Add(_offlineLbl);
        main.BringToFront();

        Shown += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            _settings = await ApiClient.GetAsync<SettingsDto>("settings");
            _customers = await ApiClient.GetAsync<List<CustomerDto>>("customers") ?? new();
            _customer.DataSource = _customers;
            _customer.DisplayMember = "Name";
            _customer.ValueMember = "Id";
            var cash = _customers.FirstOrDefault(c => c.Phone == "0000000000");
            if (cash is not null) _customer.SelectedValue = cash.Id;
            _offlineLbl.Visible = !await ApiClient.IsOnlineAsync();
            var timer = new System.Windows.Forms.Timer { Interval = 10000 };
            timer.Tick += async (_, _) => _offlineLbl.Visible = !await ApiClient.IsOnlineAsync();
            timer.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "تعذر تحميل البيانات: " + ex.Message, "تنبيه",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        _search.Focus();
    }

    private async void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.Handled = e.SuppressKeyPress = true;
        var q = _search.Text.Trim();
        if (q.Length == 0) return;
        try
        {
            // أولاً بالباركود (إضافة مباشرة عند التطابق التام)
            var byBarcode = await ApiClient.GetAsync<AdminProductDto>($"products/barcode/{Uri.EscapeDataString(q)}");
            if (byBarcode is not null)
            {
                AddToCart(byBarcode);
                _search.SelectAll();
                return;
            }
        }
        catch { /* غير موجود بالباركود: نكمل بالبحث بالاسم */ }

        try
        {
            _searchResults = await ApiClient.GetAsync<List<AdminProductDto>>($"products/search?q={Uri.EscapeDataString(q)}") ?? new();
            _resultsGrid.Rows.Clear();
            foreach (var p in _searchResults)
                _resultsGrid.Rows.Add(p.Id, p.Name, p.Barcode, Theme.Money(p.SalePrice), Theme.Money(p.Quantity));
            if (_searchResults.Count == 1)
            {
                AddToCart(_searchResults[0]);
                _search.SelectAll();
            }
            else if (_searchResults.Count == 0)
            {
                MessageBox.Show(this, "لا توجد نتائج", "بحث", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطأ في البحث", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddSelectedResult()
    {
        if (_resultsGrid.CurrentRow?.Cells["Id"]?.Value is not int id) return;
        var p = _searchResults.FirstOrDefault(x => x.Id == id);
        if (p is not null) AddToCart(p);
    }

    private void AddToCart(AdminProductDto p)
    {
        // دمج المنتج المكرر
        var existing = _cart.FirstOrDefault(c => c.ProductId == p.Id);
        if (existing is not null) existing.Quantity++;
        else _cart.Add(new CartItem { ProductId = p.Id, Name = p.Name, Price = p.SalePrice, Quantity = 1 });
        RefreshCart();
    }

    private void CartButtonClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _cartGrid.Rows[e.RowIndex].Cells["ProductId"].Value is not int id) return;
        var item = _cart.FirstOrDefault(c => c.ProductId == id);
        if (item is null) return;
        var col = _cartGrid.Columns[e.ColumnIndex].Name;
        if (col == "Plus") item.Quantity++;
        else if (col == "Minus") { item.Quantity--; if (item.Quantity <= 0) _cart.Remove(item); }
        else if (col == "Del") _cart.Remove(item);
        RefreshCart();
    }

    private void RefreshCart()
    {
        _cartGrid.Rows.Clear();
        foreach (var c in _cart)
            _cartGrid.Rows.Add(c.ProductId, c.Name, Theme.Money(c.Price), Theme.Money(c.Quantity), Theme.Money(c.Total));
        Recalc();
    }

    private void Recalc()
    {
        var sub = _cart.Sum(c => c.Total);
        var taxRate = _settings?.TaxRate ?? 15m;
        var tax = Math.Round(sub * taxRate / 100m, 2);
        var total = Math.Max(0, sub + tax - _discount.Value + _delivery.Value);
        _subTotalLbl.Text = $"الإجمالي الفرعي: {Theme.Money(sub)}";
        _taxLbl.Text = $"الضريبة ({Theme.Money(taxRate)}%): {Theme.Money(tax)}";
        _totalLbl.Text = $"الإجمالي: {Theme.Money(total)} ريال";
    }

    private string PaymentMethodEn => _payment.SelectedIndex switch
    {
        0 => "Cash",
        1 => "Transfer",
        2 => "Card",
        _ => "Credit"
    };

    private async Task SaveInvoiceAsync(bool print)
    {
        if (_cart.Count == 0)
        {
            MessageBox.Show(this, "السلة فارغة", "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var invoiceGuid = Guid.NewGuid();
        var payload = new
        {
            invoiceGuid,
            customerId = (int?)_customer.SelectedValue,
            sellerName = string.IsNullOrWhiteSpace(_seller.Text) ? null : _seller.Text.Trim(),
            items = _cart.Select(c => new { productId = c.ProductId, quantity = c.Quantity, unitPrice = (decimal?)null }).ToList(),
            paymentMethod = PaymentMethodEn,
            discount = _discount.Value,
            deliveryPrice = _delivery.Value,
            source = "POS"
        };

        SaleDto? sale = null;
        var offline = false;
        try
        {
            sale = await ApiClient.PostAsync<SaleDto>("sales", payload);
        }
        catch (HttpRequestException)
        {
            offline = true;
        }
        catch (TaskCanceledException)
        {
            offline = true;
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "رفض الخادم", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (offline)
        {
            // حفظ محلي: سترفعها خدمة المزامنة فور عودة الاتصال، والمعرف الفريد يمنع التكرار
            LocalDb.SavePendingInvoice(invoiceGuid.ToString(), payload);
            var sub = _cart.Sum(c => c.Total);
            var taxRate = _settings?.TaxRate ?? 15m;
            var tax = Math.Round(sub * taxRate / 100m, 2);
            sale = new SaleDto(0, invoiceGuid, (int?)_customer.SelectedValue, _customer.Text, null,
                Session.FullName, _seller.Text, DateTime.Now, sub, tax, _discount.Value, _delivery.Value,
                Math.Max(0, sub + tax - _discount.Value + _delivery.Value), _payment.Text, "POS-Offline",
                _cart.Select(c => new SaleDetailDto(0, c.ProductId, c.Name, c.Price, c.Quantity, c.Total)).ToList());
            MessageBox.Show(this, "حفظت الفاتورة محلياً وستُزامَن تلقائياً عند عودة الاتصال.",
                "وضع عدم الاتصال", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        if (print && sale is not null)
            InvoicePrinter.PrintWithPreview(this, sale, _settings);

        _cart.Clear();
        RefreshCart();
        _search.Focus();
    }
}
