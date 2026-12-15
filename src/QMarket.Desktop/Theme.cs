namespace QMarket.Desktop;

/// <summary>الهوية البصرية الموحدة: أخضر غامق فخم + ذهبي + أبيض، خط Cairo، RTL.</summary>
public static class Theme
{
    public static readonly Color DarkGreen = Color.FromArgb(11, 61, 46);
    public static readonly Color Green = Color.FromArgb(20, 83, 61);
    public static readonly Color LightGreen = Color.FromArgb(234, 244, 239);
    public static readonly Color Gold = Color.FromArgb(201, 162, 39);
    public static readonly Color LightGold = Color.FromArgb(247, 240, 217);
    public static readonly Color White = Color.White;
    public static readonly Color TextDark = Color.FromArgb(30, 41, 36);
    public static readonly Color Danger = Color.FromArgb(176, 58, 46);

    public static Font TitleFont => new("Cairo", 16f, FontStyle.Bold);
    public static Font HeaderFont => new("Cairo", 12f, FontStyle.Bold);
    public static Font BodyFont => new("Cairo", 11f, FontStyle.Regular);
    public static Font SmallFont => new("Cairo", 9.5f, FontStyle.Regular);

    public static void Apply(Form form)
    {
        form.RightToLeft = RightToLeft.Yes;
        // لا نفعّل RightToLeftLayout (الانعكاس/WS_EX_LAYOUTRTL): معروف بأعطال رسم العناصر الأصلية
        // (TextBox/Button) على بعض تعاريف ويندوز 10 وإعدادات DPI، فتظهر التسميات فقط ولا تُرسم الحقول.
        form.RightToLeftLayout = false;
        form.BackColor = White;
        form.Font = BodyFont;
        form.ForeColor = TextDark;
        var ico = Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico");
        if (File.Exists(ico)) form.Icon = new Icon(ico);
    }

    public static Button MakeButton(string text, Color back, int width = 160, int height = 46)
    {
        return new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Cairo", 11f, FontStyle.Bold),
            Size = new Size(width, height),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            TextAlign = ContentAlignment.MiddleCenter
        };
    }

    public static Panel HeaderPanel(string title, int width)
    {
        var p = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = DarkGreen };
        var lbl = new Label
        {
            Text = title,
            Font = TitleFont,
            ForeColor = Gold,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        p.Controls.Add(lbl);
        return p;
    }

    public static DataGridView MakeGrid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            RightToLeft = RightToLeft.Yes,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            BackgroundColor = White,
            BorderStyle = BorderStyle.None,
            RowHeadersVisible = false,
            Font = BodyFont,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = DarkGreen,
                ForeColor = White,
                Font = HeaderFont,
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                Padding = new Padding(4)
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleCenter,
                Padding = new Padding(4),
                SelectionBackColor = LightGold,
                SelectionForeColor = TextDark
            },
            AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = LightGreen },
            RowTemplate = { Height = 36 },
            ColumnHeadersHeight = 44,
            EnableHeadersVisualStyles = false
        };
        return g;
    }

    public static TextBox MakeInput(string placeholder = "", int width = 240)
    {
        var t = new TextBox
        {
            Font = BodyFont,
            Width = width,
            RightToLeft = RightToLeft.Yes,
            BorderStyle = BorderStyle.FixedSingle
        };
        // لا نرسل EM_SETCUEBANNER إلا عند وجود نص فعلي (توافق أعلى مع ويندوز القديم)
        if (!string.IsNullOrEmpty(placeholder)) t.PlaceholderText = placeholder;
        return t;
    }

    public static Label MakeLabel(string text, bool bold = false)
    {
        return new Label
        {
            Text = text,
            Font = bold ? HeaderFont : BodyFont,
            ForeColor = TextDark,
            AutoSize = true,
            RightToLeft = RightToLeft.Yes
        };
    }

    public static string Money(decimal value) => value.ToString("0.##");
}
