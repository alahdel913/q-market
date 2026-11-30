namespace QMarket.Desktop.Forms;

/// <summary>تسجيل الدخول: مدير أو كاشير، بصلاحيات لكل دور.</summary>
public class LoginForm : Form
{
    private readonly TextBox _phone;
    private readonly TextBox _password;
    private readonly Label _status;

    public LoginForm()
    {
        Theme.Apply(this);
        Text = "كيو ماركت Q Market - تسجيل الدخول";
        Size = new Size(460, 560);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        LocalDb.Initialize();

        var logoBox = new PictureBox
        {
            Size = new Size(140, 140),
            SizeMode = PictureBoxSizeMode.Zoom,
            Dock = DockStyle.Top,
            Height = 170
        };
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "logo.png");
        if (File.Exists(logoPath)) logoBox.Image = Image.FromFile(logoPath);

        var title = Theme.MakeLabel("كيو ماركت Q Market", true);
        title.Font = Theme.TitleFont;
        title.ForeColor = Theme.DarkGreen;
        title.Dock = DockStyle.Top;
        title.Height = 44;
        title.TextAlign = ContentAlignment.MiddleCenter;

        var subtitle = Theme.MakeLabel("نظام إدارة السوبر ماركت");
        subtitle.Dock = DockStyle.Top;
        subtitle.Height = 32;
        subtitle.TextAlign = ContentAlignment.MiddleCenter;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(50, 16, 50, 30),
            ColumnCount = 1,
            RowCount = 6
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        _phone = Theme.MakeInput("رقم الجوال");
        _phone.Dock = DockStyle.Fill;
        _password = Theme.MakeInput("كلمة المرور");
        _password.Dock = DockStyle.Fill;
        _password.UseSystemPasswordChar = true;

        var loginBtn = Theme.MakeButton("دخول", Theme.DarkGreen);
        loginBtn.Dock = DockStyle.Fill;
        loginBtn.Click += async (_, _) => await LoginAsync();

        _status = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Theme.Danger,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.SmallFont
        };

        panel.Controls.Add(Theme.MakeLabel("رقم الجوال", true), 0, 0);
        panel.Controls.Add(_phone, 0, 1);
        panel.Controls.Add(Theme.MakeLabel("كلمة المرور", true), 0, 2);
        panel.Controls.Add(_password, 0, 3);
        panel.Controls.Add(loginBtn, 0, 4);
        panel.Controls.Add(_status, 0, 5);

        Controls.Add(panel);
        Controls.Add(subtitle);
        Controls.Add(title);
        Controls.Add(logoBox);
        logoBox.BringToFront();
        // ترتيب الإرساء: الأخير يظهر أعلى
        Controls.SetChildIndex(logoBox, 0);
        Controls.SetChildIndex(title, 1);
        Controls.SetChildIndex(subtitle, 2);
        Controls.SetChildIndex(panel, 3);

        AcceptButton = loginBtn;
    }

    private async Task LoginAsync()
    {
        _status.Text = "";
        if (string.IsNullOrWhiteSpace(_phone.Text) || string.IsNullOrWhiteSpace(_password.Text))
        {
            _status.Text = "أدخل رقم الجوال وكلمة المرور";
            return;
        }
        try
        {
            Enabled = false;
            var res = await ApiClient.PostAsync<LoginResponse>("auth/login",
                new { phone = _phone.Text.Trim(), password = _password.Text });
            if (res is null) { _status.Text = "استجابة غير صالحة"; return; }
            if (res.Role == "Customer") { _status.Text = "هذا التطبيق للمدير والكاشير فقط"; return; }

            Session.Token = res.Token;
            Session.FullName = res.FullName;
            Session.Role = res.Role;
            Session.UserId = res.UserId;

            var main = new MainForm();
            main.FormClosed += (_, _) => Close();
            main.Show();
            Hide();
        }
        catch (Exception ex)
        {
            _status.Text = ex.Message;
        }
        finally
        {
            Enabled = true;
        }
    }
}
