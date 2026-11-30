namespace QMarket.Desktop.Forms;

/// <summary>المستخدمون والصلاحيات (مدير فقط).</summary>
public class UsersForm : Form
{
    private readonly DataGridView _grid;
    private List<UserDto> _users = new();

    public UsersForm()
    {
        Theme.Apply(this);
        Text = "المستخدمون والصلاحيات";
        Size = new Size(850, 560);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("المستخدمون والصلاحيات", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة مستخدم", Theme.DarkGreen, 150, 40);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Name", "الاسم");
        _grid.Columns.Add("Phone", "الجوال");
        _grid.Columns.Add("Role", "الدور");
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
                _grid.Rows.Add(u.Id, u.FullName, u.Phone, u.RoleAr, u.IsActive ? "نعم" : "لا");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(UserDto? u)
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("الاسم الكامل:", "مستخدم", u?.FullName ?? "");
        if (string.IsNullOrWhiteSpace(name)) return;
        var phone = Microsoft.VisualBasic.Interaction.InputBox("رقم الجوال:", "مستخدم", u?.Phone ?? "");
        if (string.IsNullOrWhiteSpace(phone)) return;
        var roleText = Microsoft.VisualBasic.Interaction.InputBox("الدور (Admin مدير / Cashier كاشير / Delivery موصل):", "مستخدم", u?.Role ?? "Cashier");
        if (roleText is not ("Admin" or "Cashier" or "Delivery")) { MessageBox.Show(this, "الدور غير صالح"); return; }
        var password = Microsoft.VisualBasic.Interaction.InputBox(
            u is null ? "كلمة المرور:" : "كلمة مرور جديدة (اتركها فارغة لعدم التغيير):", "مستخدم", "");
        if (u is null && string.IsNullOrWhiteSpace(password)) { MessageBox.Show(this, "كلمة المرور مطلوبة"); return; }
        try
        {
            if (u is null)
                await ApiClient.PostAsync<UserDto>("users", new { fullName = name.Trim(), phone = phone.Trim(), password, role = roleText });
            else
                await ApiClient.PutAsync<UserDto>($"users/{u.Id}", new { fullName = name.Trim(), phone = phone.Trim(), role = roleText, newPassword = string.IsNullOrWhiteSpace(password) ? null : password, isActive = u.IsActive });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
