namespace QMarket.Desktop.Forms;

/// <summary>تسجيل الدخول: مدير أو كاشير، بصلاحيات لكل دور.</summary>
public class LoginForm : Form
{
    private readonly TextBox _username;
    private readonly TextBox _password;
    private readonly Label _status;

    public LoginForm()
    {
        Diag.Log("LoginForm ctor start");
        Theme.Apply(this);
        Text = "كيو ماركت Q Market - تسجيل الدخول";
        Size = new Size(460, 600);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = new Size(460, 600);

        try { LocalDb.Initialize(); }
        catch (Exception ex) { Diag.Log("LocalDb.Initialize failed", ex); }

        // تخطيط قياسي 100%: جدول بثلاث خانات (50% | بطاقة ثابتة | 50%) وبداخله عمود مكدّس.
        // لا إحداثيات يدوية، لا SetChildIndex، لا Anchor حسابية — يعمل على كل ويندوز وDPI.
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.White,
            ColumnCount = 3,
            RowCount = 1,
            RightToLeft = RightToLeft.No // اتجاه الأعمدة لا يهم (متماثلة) ونتجنب أي انعكاس
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360f));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 10,
            BackColor = Theme.White,
            RightToLeft = RightToLeft.Yes,
            Padding = new Padding(0, 10, 0, 10)
        };
        for (var i = 0; i < 9; i++) card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // مباعد سفلي يدفع المحتوى للأعلى

        var logoBox = new PictureBox
        {
            Size = new Size(140, 140),
            SizeMode = PictureBoxSizeMode.Zoom,
            Anchor = AnchorStyles.None
        };
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "logo.png");
        try { if (File.Exists(logoPath)) logoBox.Image = Image.FromFile(logoPath); }
        catch (Exception ex) { Diag.Log("logo load failed", ex); }

        var title = Theme.MakeLabel("كيو ماركت Q Market", true);
        title.Font = Theme.TitleFont;
        title.ForeColor = Theme.DarkGreen;
        title.Anchor = AnchorStyles.None;
        title.TextAlign = ContentAlignment.MiddleCenter;

        var subtitle = Theme.MakeLabel("نظام إدارة السوبر ماركت");
        subtitle.Anchor = AnchorStyles.None;
        subtitle.TextAlign = ContentAlignment.MiddleCenter;

        var userLbl = Theme.MakeLabel("اسم المستخدم", true);
        userLbl.Dock = DockStyle.Fill;
        userLbl.AutoSize = false;
        userLbl.Height = 26;
        userLbl.TextAlign = ContentAlignment.MiddleRight;

        _username = Theme.MakeInput();
        _username.Width = 320;
        _username.Height = 34;
        _username.Anchor = AnchorStyles.None;
        _username.BackColor = Color.White;
        _username.ForeColor = Theme.TextDark;

        var passLbl = Theme.MakeLabel("كلمة المرور", true);
        passLbl.Dock = DockStyle.Fill;
        passLbl.AutoSize = false;
        passLbl.Height = 26;
        passLbl.TextAlign = ContentAlignment.MiddleRight;

        _password = Theme.MakeInput();
        _password.Width = 320;
        _password.Height = 34;
        _password.Anchor = AnchorStyles.None;
        _password.BackColor = Color.White;
        _password.ForeColor = Theme.TextDark;
        _password.UseSystemPasswordChar = true;

        var loginBtn = Theme.MakeButton("دخول", Theme.DarkGreen);
        loginBtn.Width = 320;
        loginBtn.Height = 48;
        loginBtn.Anchor = AnchorStyles.None;
        loginBtn.Margin = new Padding(3, 12, 3, 3);
        loginBtn.Click += async (_, _) => await LoginAsync();

        _status = new Label
        {
            ForeColor = Theme.Danger,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.SmallFont,
            BackColor = Theme.White,
            Dock = DockStyle.Fill,
            AutoSize = false,
            Height = 30
        };

        card.Controls.Add(logoBox, 0, 0);
        card.Controls.Add(title, 0, 1);
        card.Controls.Add(subtitle, 0, 2);
        card.Controls.Add(userLbl, 0, 3);
        card.Controls.Add(_username, 0, 4);
        card.Controls.Add(passLbl, 0, 5);
        card.Controls.Add(_password, 0, 6);
        card.Controls.Add(loginBtn, 0, 7);
        card.Controls.Add(_status, 0, 8);
        // الصف 9 يبقى فارغا كمباعد (Percent 100)

        root.Controls.Add(card, 1, 0);
        Controls.Add(root);
        AcceptButton = loginBtn;
        Diag.Log("LoginForm ctor done");
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            Diag.Log($"LoginForm shown: OS={Environment.OSVersion}, DPI={DeviceDpi}, " +
                     $"ClientSize={ClientSize.Width}x{ClientSize.Height}, " +
                     $"userBox={_username.Bounds}, passBox={_password.Bounds}, " +
                     $"mirrored={((CreateParams.ExStyle & 0x400000) != 0)}");
        }
        catch { /* تشخيص فقط */ }
    }

    private async Task LoginAsync()
    {
        _status.Text = "";
        if (string.IsNullOrWhiteSpace(_username.Text) || string.IsNullOrWhiteSpace(_password.Text))
        {
            _status.Text = "أدخل اسم المستخدم وكلمة المرور";
            return;
        }
        try
        {
            Enabled = false;
            var res = await ApiClient.PostAsync<LoginResponse>("auth/login",
                new { username = _username.Text.Trim(), password = _password.Text });
            if (res is null) { _status.Text = "استجابة غير صالحة"; return; }
            if (res.Role == "Customer") { _status.Text = "هذا التطبيق للمدير والكاشير فقط"; return; }

            Session.Token = res.Token;
            Session.FullName = res.FullName;
            Session.Role = res.Role;
            Session.UserId = res.UserId;
            Session.SetPermissions(res.Permissions);

            var main = new MainForm();
            main.FormClosed += (_, _) => Close();
            main.Show();
            Hide();
        }
        catch (Exception ex)
        {
            Diag.Log("LoginAsync failed", ex);
            _status.Text = ex.Message;
        }
        finally
        {
            Enabled = true;
        }
    }
}
