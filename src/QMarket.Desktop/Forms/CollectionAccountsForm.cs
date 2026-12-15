namespace QMarket.Desktop.Forms;

/// <summary>حسابات الاستلام (محافظ وحسابات بنكية) التي تظهر للزبون عند الدفع المسبق — إدارة من المدير فقط.</summary>
public class CollectionAccountsForm : Form
{
    private readonly DataGridView _grid;
    private List<CollectionAccountDto> _accounts = new();

    public CollectionAccountsForm()
    {
        Theme.Apply(this);
        Text = "حسابات الاستلام";
        Size = new Size(800, 540);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("حسابات الاستلام (محافظ / بنوك)", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة حساب", Theme.DarkGreen, 140, 40);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        var toggleBtn = Theme.MakeButton("تفعيل / إيقاف", Theme.Gold, 130, 40);
        toggleBtn.Click += async (_, _) => await ToggleAsync();
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn, toggleBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Kind", "النوع");
        _grid.Columns.Add("Name", "الاسم");
        _grid.Columns.Add("Number", "رقم الحساب");
        _grid.Columns.Add("AccountName", "اسم صاحب الحساب");
        _grid.Columns.Add("Active", "فعّال");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private CollectionAccountDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _accounts.FirstOrDefault(a => a.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            _accounts = await ApiClient.GetAsync<List<CollectionAccountDto>>("payments/collection-accounts/all") ?? new();
            _grid.Rows.Clear();
            foreach (var a in _accounts)
                _grid.Rows.Add(a.Id, a.Kind == "Wallet" ? "محفظة" : "حساب بنكي",
                    a.Name, a.AccountNumber, a.AccountName ?? "-", a.IsActive ? "نعم" : "لا");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task ToggleAsync()
    {
        var a = Selected();
        if (a is null) return;
        try
        {
            await ApiClient.PutAsync<CollectionAccountDto>($"payments/collection-accounts/{a.Id}", new
            {
                kind = a.Kind,
                name = a.Name,
                accountNumber = a.AccountNumber,
                accountName = a.AccountName,
                isActive = !a.IsActive
            });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(CollectionAccountDto? a)
    {
        using var dlg = new AccountEditDialog(a);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var body = new
            {
                kind = dlg.KindValue,
                name = dlg.NameValue,
                accountNumber = dlg.NumberValue,
                accountName = dlg.AccountNameValue,
                isActive = a?.IsActive ?? true
            };
            if (a is null)
                await ApiClient.PostAsync<CollectionAccountDto>("payments/collection-accounts", body);
            else
                await ApiClient.PutAsync<CollectionAccountDto>($"payments/collection-accounts/{a.Id}", body);
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>حوار إضافة/تعديل حساب استلام.</summary>
public class AccountEditDialog : Form
{
    public string KindValue => _kind.SelectedIndex == 0 ? "Wallet" : "Bank";
    public string NameValue => _name.Text.Trim();
    public string NumberValue => _number.Text.Trim();
    public string? AccountNameValue => string.IsNullOrWhiteSpace(_accountName.Text) ? null : _accountName.Text.Trim();

    private readonly ComboBox _kind;
    private readonly TextBox _name;
    private readonly TextBox _number;
    private readonly TextBox _accountName;

    public AccountEditDialog(CollectionAccountDto? a)
    {
        Theme.Apply(this);
        Text = a is null ? "إضافة حساب استلام" : "تعديل حساب استلام";
        Size = new Size(440, 380);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = false; // الانعكاس يسبب أعطال رسم العناصر الأصلية على بعض الأجهزة

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 5 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));

        _kind = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        _kind.Items.AddRange(new object[] { "محفظة إلكترونية", "حساب بنكي" });
        _kind.SelectedIndex = a?.Kind == "Bank" ? 1 : 0;
        _name = Theme.MakeInput("مثال: جيب / الكريمي / بنك التضامن");
        _name.Text = a?.Name ?? "";
        _number = Theme.MakeInput("رقم المحفظة أو الحساب");
        _number.Text = a?.AccountNumber ?? "";
        _accountName = Theme.MakeInput("اسم صاحب الحساب (اختياري)");
        _accountName.Text = a?.AccountName ?? "";

        panel.Controls.Add(Theme.MakeLabel("النوع", true), 0, 0); panel.Controls.Add(_kind, 1, 0);
        panel.Controls.Add(Theme.MakeLabel("الاسم", true), 0, 1); panel.Controls.Add(_name, 1, 1);
        panel.Controls.Add(Theme.MakeLabel("رقم الحساب", true), 0, 2); panel.Controls.Add(_number, 1, 2);
        panel.Controls.Add(Theme.MakeLabel("صاحب الحساب", true), 0, 3); panel.Controls.Add(_accountName, 1, 3);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = Theme.MakeButton("حفظ", Theme.DarkGreen, 110, 40);
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(NameValue) || string.IsNullOrWhiteSpace(NumberValue))
            { MessageBox.Show(this, "أكمل الاسم ورقم الحساب"); return; }
            DialogResult = DialogResult.OK;
        };
        var cancel = Theme.MakeButton("إلغاء", Theme.Danger, 110, 40);
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange(new Control[] { save, cancel });
        panel.Controls.Add(buttons, 0, 4);
        panel.SetColumnSpan(buttons, 2);

        Controls.Add(panel);
    }
}
