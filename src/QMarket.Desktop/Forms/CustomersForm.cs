namespace QMarket.Desktop.Forms;

/// <summary>العملاء: إضافة/تعديل/حذف/بحث، سداد، كشف حساب، تذكير واتساب.</summary>
public class CustomersForm : Form
{
    private readonly DataGridView _grid;
    private readonly TextBox _search;
    private readonly Label _totalDebt;
    private List<CustomerDto> _customers = new();

    public CustomersForm()
    {
        Theme.Apply(this);
        Text = "العملاء";
        Size = new Size(1100, 680);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إدارة العملاء", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), WrapContents = false, AutoScroll = true };
        _search = Theme.MakeInput("بحث بالاسم أو الجوال", 220);
        _search.TextChanged += async (_, _) => await LoadAsync();
        var addBtn = Theme.MakeButton("إضافة", Theme.DarkGreen, 100, 42);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 42);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        var delBtn = Theme.MakeButton("حذف", Theme.Danger, 100, 42);
        delBtn.Click += async (_, _) => await DeleteAsync();
        var payBtn = Theme.MakeButton("سداد", Theme.Gold, 100, 42);
        payBtn.Click += async (_, _) => await PayAsync();
        var stmtBtn = Theme.MakeButton("كشف حساب", Theme.Green, 120, 42);
        stmtBtn.Click += async (_, _) => await StatementAsync();
        var waBtn = Theme.MakeButton("تذكير واتساب", Theme.DarkGreen, 140, 42);
        waBtn.Click += (_, _) => WhatsAppReminder();
        var waPdfBtn = Theme.MakeButton("كشف PDF واتساب", Theme.Green, 150, 42);
        waPdfBtn.Click += async (_, _) => await WhatsAppStatementAsync();
        toolbar.Controls.AddRange(new Control[] { _search, addBtn, editBtn, delBtn, payBtn, stmtBtn, waBtn, waPdfBtn });

        _totalDebt = new Label
        {
            Dock = DockStyle.Bottom, Height = 44, BackColor = Theme.DarkGreen,
            ForeColor = Theme.Gold, Font = new Font("Cairo", 13f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Name", "الاسم");
        _grid.Columns.Add("Phone", "الجوال");
        _grid.Columns.Add("Address", "العنوان");
        _grid.Columns.Add("Balance", "الرصيد المستحق");
        _grid.Columns.Add("Active", "فعّال");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        Controls.Add(_totalDebt);
        _grid.BringToFront(); toolbar.BringToFront(); _totalDebt.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private CustomerDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _customers.FirstOrDefault(c => c.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            var q = string.IsNullOrWhiteSpace(_search.Text) ? "" : $"?q={Uri.EscapeDataString(_search.Text.Trim())}";
            _customers = await ApiClient.GetAsync<List<CustomerDto>>("customers" + q) ?? new();
            _grid.Rows.Clear();
            foreach (var c in _customers)
                _grid.Rows.Add(c.Id, c.Name, c.Phone, c.Address ?? "-", Theme.Money(c.Balance), c.IsActive ? "نعم" : "لا");
            _totalDebt.Text = $"إجمالي ديون كل العملاء: {Theme.Money(_customers.Where(c => c.Balance > 0).Sum(c => c.Balance))} ريال";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(CustomerDto? c)
    {
        var dlg = new CustomerEditForm(c);
        if (dlg.ShowDialog(this) == DialogResult.OK) await LoadAsync();
    }

    private async Task DeleteAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر عميلاً أولاً"); return; }
        if (MessageBox.Show(this, $"حذف العميل \"{c.Name}\"؟", "تأكيد", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try { await ApiClient.DeleteAsync($"customers/{c.Id}"); await LoadAsync(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task PayAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر عميلاً أولاً"); return; }
        var dlg = new PaymentForm($"سداد العميل: {c.Name}", c.Balance);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            await ApiClient.PostAsync<object>($"customers/{c.Id}/pay",
                new { amount = dlg.Amount, paymentMethod = dlg.Method, notes = (string?)null });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task StatementAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر عميلاً أولاً"); return; }
        try
        {
            var stmt = await ApiClient.GetAsync<StatementResponse>($"customers/{c.Id}/statement");
            if (stmt is not null) new StatementForm(stmt, "العميل").ShowDialog(this);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void WhatsAppReminder()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر عميلاً أولاً"); return; }
        var message = $"السلام عليكم، عليك مبلغ {Theme.Money(c.Balance)} ريال لدى كيو ماركت Q Market، نرجو السداد، شكراً لك";
        var url = $"https://wa.me/{c.Phone}?text={Uri.EscapeDataString(message)}";
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }

    private async Task WhatsAppStatementAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر عميلاً أولاً"); return; }
        try
        {
            var stmt = await ApiClient.GetAsync<StatementResponse>($"customers/{c.Id}/statement");
            if (stmt is null) return;
            new StatementForm(stmt, "العميل").ShowDialog(this);
            var url = $"https://wa.me/{c.Phone}";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            MessageBox.Show(this, "احفظ كشف الحساب PDF من زر \"تصدير PDF\" ثم أرفقه في محادثة الواتساب المفتوحة.",
                "إرسال كشف الحساب", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>نموذج إضافة/تعديل عميل.</summary>
public class CustomerEditForm : Form
{
    private readonly CustomerDto? _existing;
    private readonly TextBox _name, _phone, _address;
    private readonly CheckBox _active;

    public CustomerEditForm(CustomerDto? existing)
    {
        _existing = existing;
        Theme.Apply(this);
        Text = existing is null ? "إضافة عميل" : "تعديل عميل";
        Size = new Size(440, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 5 };
        for (int i = 0; i < 4; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Control Field(string label, Control input)
        {
            var host = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
            host.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            host.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            host.Controls.Add(Theme.MakeLabel(label, true), 0, 0);
            input.Dock = DockStyle.Fill;
            host.Controls.Add(input, 0, 1);
            return host;
        }

        _name = Theme.MakeInput();
        _phone = Theme.MakeInput();
        _address = Theme.MakeInput();
        _active = new CheckBox { Text = "عميل فعّال", Font = Theme.BodyFont, AutoSize = true, Checked = true };

        panel.Controls.Add(Field("الاسم", _name), 0, 0);
        panel.Controls.Add(Field("رقم الجوال", _phone), 0, 1);
        panel.Controls.Add(Field("العنوان", _address), 0, 2);
        panel.Controls.Add(_active, 0, 3);

        var saveBtn = Theme.MakeButton("حفظ", Theme.DarkGreen);
        saveBtn.Dock = DockStyle.Bottom;
        saveBtn.Height = 50;
        saveBtn.Click += async (_, _) => await SaveAsync();
        panel.Controls.Add(saveBtn, 0, 4);
        Controls.Add(panel);

        if (_existing is not null)
        {
            _name.Text = _existing.Name;
            _phone.Text = _existing.Phone;
            _address.Text = _existing.Address ?? "";
            _active.Checked = _existing.IsActive;
        }
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_phone.Text))
        { MessageBox.Show(this, "الاسم ورقم الجوال مطلوبان"); return; }
        var body = new
        {
            name = _name.Text.Trim(), phone = _phone.Text.Trim(),
            address = string.IsNullOrWhiteSpace(_address.Text) ? null : _address.Text.Trim(),
            latitude = (double?)null, longitude = (double?)null, isActive = _active.Checked
        };
        try
        {
            if (_existing is null)
                await ApiClient.PostAsync<CustomerDto>("customers", body);
            else
                await ApiClient.PutAsync<CustomerDto>($"customers/{_existing.Id}", body);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>نموذج تسجيل سداد (مبلغ + طريقة السداد).</summary>
public class PaymentForm : Form
{
    public decimal Amount => _amount.Value;
    public string Method => _method.SelectedIndex switch { 1 => "Transfer", 2 => "Card", _ => "Cash" };

    private readonly NumericUpDown _amount;
    private readonly ComboBox _method;

    public PaymentForm(string title, decimal suggested)
    {
        Theme.Apply(this);
        Text = title;
        Size = new Size(400, 330);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 5 };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _amount = new NumericUpDown { Dock = DockStyle.Fill, Maximum = 100_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center, Value = Math.Max(0, suggested) };
        _method = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        _method.Items.AddRange(new object[] { "كاش", "تحويل", "بطاقة" });
        _method.SelectedIndex = 0;

        var saveBtn = Theme.MakeButton("تسجيل السداد", Theme.DarkGreen);
        saveBtn.Dock = DockStyle.Bottom;
        saveBtn.Height = 48;
        saveBtn.Click += (_, _) =>
        {
            if (_amount.Value <= 0) { MessageBox.Show(this, "المبلغ يجب أن يكون أكبر من صفر"); return; }
            DialogResult = DialogResult.OK;
            Close();
        };

        panel.Controls.Add(Theme.MakeLabel("المبلغ (ريال)", true), 0, 0);
        panel.Controls.Add(_amount, 0, 1);
        panel.Controls.Add(Theme.MakeLabel("طريقة السداد", true), 0, 2);
        panel.Controls.Add(_method, 0, 3);
        panel.Controls.Add(saveBtn, 0, 4);
        Controls.Add(panel);
    }
}
