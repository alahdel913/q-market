namespace QMarket.Desktop.Forms;

/// <summary>المستخدمون والصلاحيات (مدير فقط): اسم مستخدم + كلمة مرور + صلاحيات تفصيلية لكل موظف.</summary>
public class UsersForm : Form
{
    private readonly DataGridView _grid;
    private List<UserDto> _users = new();

    public UsersForm()
    {
        Theme.Apply(this);
        Text = "المستخدمون والصلاحيات";
        Size = new Size(900, 560);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("المستخدمون والصلاحيات", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة مستخدم", Theme.DarkGreen, 150, 40);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        var toggleBtn = Theme.MakeButton("تفعيل / إيقاف", Theme.Gold, 130, 40);
        toggleBtn.Click += async (_, _) => await ToggleActiveAsync();
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn, toggleBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Name", "الاسم");
        _grid.Columns.Add("Username", "اسم المستخدم");
        _grid.Columns.Add("Phone", "الجوال");
        _grid.Columns.Add("Role", "الدور");
        _grid.Columns.Add("Perms", "عدد الصلاحيات");
        _grid.Columns.Add("Active", "فعّال");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private UserDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _users.FirstOrDefault(u => u.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            _users = await ApiClient.GetAsync<List<UserDto>>("users") ?? new();
            _grid.Rows.Clear();
            foreach (var u in _users)
                _grid.Rows.Add(u.Id, u.FullName, u.Username, u.Phone, u.RoleAr,
                    u.Role == "Admin" ? "الكل" : u.Permissions.Count.ToString(),
                    u.IsActive ? "نعم" : "لا");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task ToggleActiveAsync()
    {
        var u = Selected();
        if (u is null) return;
        try
        {
            await ApiClient.PutAsync<UserDto>($"users/{u.Id}", new
            {
                fullName = u.FullName,
                phone = u.Phone,
                username = u.Username,
                role = u.Role,
                newPassword = (string?)null,
                isActive = !u.IsActive,
                permissions = u.Permissions
            });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(UserDto? u)
    {
        using var dlg = new UserEditDialog(u);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (u is null)
                await ApiClient.PostAsync<UserDto>("users", new
                {
                    fullName = dlg.FullNameValue,
                    phone = dlg.PhoneValue,
                    username = dlg.UsernameValue,
                    password = dlg.PasswordValue,
                    role = dlg.RoleValue,
                    permissions = dlg.PermissionsValue
                });
            else
                await ApiClient.PutAsync<UserDto>($"users/{u.Id}", new
                {
                    fullName = dlg.FullNameValue,
                    phone = dlg.PhoneValue,
                    username = dlg.UsernameValue,
                    role = dlg.RoleValue,
                    newPassword = string.IsNullOrWhiteSpace(dlg.PasswordValue) ? null : dlg.PasswordValue,
                    isActive = dlg.IsActiveValue,
                    permissions = dlg.PermissionsValue
                });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>حوار إضافة/تعديل مستخدم مع قائمة صلاحيات قابلة للتحديد.</summary>
public class UserEditDialog : Form
{
    public string FullNameValue => _name.Text.Trim();
    public string PhoneValue => _phone.Text.Trim();
    public string UsernameValue => _username.Text.Trim();
    public string PasswordValue => _password.Text;
    public string RoleValue => _role.SelectedItem?.ToString() ?? "Cashier";
    public bool IsActiveValue => _active.Checked;
    public List<string> PermissionsValue =>
        _permKeys.Where((k, i) => _perms.GetItemChecked(i)).ToList();

    private readonly TextBox _name;
    private readonly TextBox _phone;
    private readonly TextBox _username;
    private readonly TextBox _password;
    private readonly ComboBox _role;
    private readonly CheckBox _active;
    private readonly CheckedListBox _perms;
    private readonly List<string> _permKeys = new();

    // نفس قوالب الخادم: تُملأ مسبقاً عند اختيار الدور ويمكن تعديلها يدوياً
    private static readonly Dictionary<string, string[]> RolePresets = new()
    {
        ["Admin"] = new[] { "pos.sell","pos.print","pos.discount","products.view","products.manage","prices.purchase","categories.manage","customers.manage","customers.pay","returns.manage","purchases.manage","suppliers.manage","expenses.manage","inventory.manage","offers.manage","reports.view","reports.profits","orders.manage","delivery.manage","settings.manage","users.manage","notifications.send","payments.verify" },
        ["Cashier"] = new[] { "pos.sell", "pos.print", "products.view", "customers.manage" },
        ["Delivery"] = new[] { "delivery.manage" }
    };

    private static readonly Dictionary<string, string> Labels = new()
    {
        ["pos.sell"] = "البيع في نقطة البيع",
        ["pos.print"] = "طباعة الفواتير",
        ["pos.discount"] = "منح خصومات",
        ["products.view"] = "عرض المنتجات وأسعار البيع",
        ["products.manage"] = "إضافة وتعديل المنتجات",
        ["prices.purchase"] = "رؤية سعر الشراء والتكاليف",
        ["categories.manage"] = "إدارة الفئات",
        ["customers.manage"] = "إدارة العملاء",
        ["customers.pay"] = "تسجيل سداد العملاء",
        ["returns.manage"] = "المرتجعات",
        ["purchases.manage"] = "المشتريات",
        ["suppliers.manage"] = "الموردون",
        ["expenses.manage"] = "المصروفات",
        ["inventory.manage"] = "الجرد والمخزون",
        ["offers.manage"] = "العروض",
        ["reports.view"] = "التقارير",
        ["reports.profits"] = "تقرير الأرباح",
        ["orders.manage"] = "إدارة الطلبات",
        ["delivery.manage"] = "شاشة التوصيل",
        ["settings.manage"] = "الإعدادات",
        ["users.manage"] = "إدارة المستخدمين",
        ["notifications.send"] = "إرسال الإشعارات",
        ["payments.verify"] = "تأكيد استلام الدفع"
    };

    public UserEditDialog(UserDto? u)
    {
        Theme.Apply(this);
        Text = u is null ? "إضافة مستخدم" : $"تعديل: {u.FullName}";
        Size = new Size(480, 640);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = false; // الانعكاس يسبب أعطال رسم العناصر الأصلية على بعض الأجهزة

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = 9 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

        _name = Theme.MakeInput("الاسم الكامل"); _name.Text = u?.FullName ?? "";
        _phone = Theme.MakeInput("07xxxxxxxx"); _phone.Text = u?.Phone ?? "";
        _username = Theme.MakeInput("اسم المستخدم للدخول"); _username.Text = u?.Username ?? "";
        _password = Theme.MakeInput(u is null ? "كلمة المرور" : "كلمة مرور جديدة (اختياري)");
        _password.UseSystemPasswordChar = true;
        _role = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont };
        _role.Items.AddRange(new object[] { "Cashier", "Delivery", "Admin" });
        _role.SelectedItem = u?.Role ?? "Cashier";
        _active = new CheckBox { Text = "حساب فعّال", Checked = u?.IsActive ?? true, Font = Theme.BodyFont, Dock = DockStyle.Fill };

        _perms = new CheckedListBox { Dock = DockStyle.Fill, Font = Theme.BodyFont, CheckOnClick = true };

        panel.Controls.Add(Theme.MakeLabel("الاسم", true), 0, 0); panel.Controls.Add(_name, 1, 0);
        panel.Controls.Add(Theme.MakeLabel("الجوال", true), 0, 1); panel.Controls.Add(_phone, 1, 1);
        panel.Controls.Add(Theme.MakeLabel("اسم المستخدم", true), 0, 2); panel.Controls.Add(_username, 1, 2);
        panel.Controls.Add(Theme.MakeLabel("كلمة المرور", true), 0, 3); panel.Controls.Add(_password, 1, 3);
        panel.Controls.Add(Theme.MakeLabel("الدور", true), 0, 4); panel.Controls.Add(_role, 1, 4);
        panel.Controls.Add(new Label(), 0, 5); panel.Controls.Add(_active, 1, 5);
        panel.Controls.Add(Theme.MakeLabel("الصلاحيات", true), 0, 6);
        panel.SetRowSpan(_perms, 1);
        panel.Controls.Add(_perms, 0, 7);
        panel.SetColumnSpan(_perms, 2);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var save = Theme.MakeButton("حفظ", Theme.DarkGreen, 110, 40);
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(FullNameValue) || string.IsNullOrWhiteSpace(PhoneValue)
                || UsernameValue.Trim().Length < 3)
            { MessageBox.Show(this, "أكمل الاسم والجوال واسم المستخدم (3 أحرف على الأقل)"); return; }
            if (u is null && string.IsNullOrWhiteSpace(PasswordValue))
            { MessageBox.Show(this, "كلمة المرور مطلوبة"); return; }
            DialogResult = DialogResult.OK;
        };
        var cancel = Theme.MakeButton("إلغاء", Theme.Danger, 110, 40);
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        buttons.Controls.AddRange(new Control[] { save, cancel });
        panel.Controls.Add(buttons, 0, 8);
        panel.SetColumnSpan(buttons, 2);

        Controls.Add(panel);

        _role.SelectedIndexChanged += (_, _) => ApplyPreset();
        Shown += async (_, _) =>
        {
            await LoadCatalogAsync();
            if (u is not null) SetChecked(u.Permissions);
            else ApplyPreset();
        };
    }

    private async Task LoadCatalogAsync()
    {
        try
        {
            var catalog = await ApiClient.GetAsync<List<string>>("users/permissions-catalog") ?? new();
            _permKeys.Clear();
            _perms.Items.Clear();
            foreach (var key in catalog)
            {
                _permKeys.Add(key);
                _perms.Items.Add(Labels.TryGetValue(key, out var lbl) ? lbl : key);
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SetChecked(IEnumerable<string> keys)
    {
        var set = new HashSet<string>(keys);
        for (int i = 0; i < _permKeys.Count; i++)
            _perms.SetItemChecked(i, set.Contains(_permKeys[i]));
    }

    private void ApplyPreset()
    {
        if (RolePresets.TryGetValue(RoleValue, out var preset)) SetChecked(preset);
    }
}
