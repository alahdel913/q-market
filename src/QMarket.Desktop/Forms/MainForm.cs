namespace QMarket.Desktop.Forms;

/// <summary>الرئيسية: لوحة تحكم ببطاقات تفاعلية + قائمة تنقل جانبية.</summary>
public class MainForm : Form
{
    private readonly Panel _content;
    private readonly SyncService _sync;
    private readonly Label _syncStatus;

    public MainForm()
    {
        Theme.Apply(this);
        Text = "كيو ماركت Q Market - لوحة التحكم";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1100, 700);

        _sync = new SyncService();

        // شريط علوي
        var top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.DarkGreen };
        var title = new Label
        {
            Text = "كيو ماركت Q Market",
            Font = Theme.TitleFont,
            ForeColor = Theme.Gold,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        var userLbl = new Label
        {
            Text = $"{Session.FullName} ({Session.RoleAr})",
            Font = Theme.BodyFont,
            ForeColor = Theme.White,
            AutoSize = true,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 0, 12, 0)
        };
        top.Controls.Add(title);
        top.Controls.Add(userLbl);

        // قائمة جانبية
        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 220,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.Green,
            Padding = new Padding(10),
            AutoScroll = true
        };

        // منطقة المحتوى
        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.White, Padding = new Padding(16) };

        // شريط حالة المزامنة
        _syncStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            BackColor = Theme.LightGold,
            ForeColor = Theme.TextDark,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.SmallFont,
            Text = "جارٍ فحص الاتصال..."
        };

        Controls.Add(_content);
        Controls.Add(nav);
        Controls.Add(top);
        Controls.Add(_syncStatus);

        // القوائم تُعرض حسب صلاحيات الموظف الممنوحة من المدير (والخادم يتحقق منها أيضاً)
        AddNav(nav, "الرئيسية", () => ShowDashboard(), Theme.Gold);
        if (Session.Has("pos.sell")) AddNav(nav, "نقطة البيع POS", () => ShowForm(new PosForm()));
        if (Session.Has("pos.sell")) AddNav(nav, "الفواتير المعلقة", () => ShowForm(new PendingInvoicesForm()));
        if (Session.Has("products.view")) AddNav(nav, "المنتجات والفئات", () => ShowForm(new ProductsForm()));
        if (Session.Has("inventory.manage")) AddNav(nav, "المخزون", () => ShowForm(new InventoryForm()));
        if (Session.Has("purchases.manage")) AddNav(nav, "المشتريات والموردون", () => ShowForm(new PurchasesForm()));
        if (Session.Has("customers.manage")) AddNav(nav, "العملاء", () => ShowForm(new CustomersForm()));
        if (Session.Has("returns.manage")) AddNav(nav, "المرتجعات", () => ShowForm(new ReturnsForm()));
        if (Session.Has("expenses.manage")) AddNav(nav, "المصروفات", () => ShowForm(new ExpensesForm()));
        if (Session.Has("reports.view")) AddNav(nav, "التقارير", () => ShowForm(new ReportsForm()));
        if (Session.Has("offers.manage")) AddNav(nav, "إدارة العروض", () => ShowForm(new OffersForm()));
        if (Session.Has("users.manage")) AddNav(nav, "المستخدمون والصلاحيات", () => ShowForm(new UsersForm()));
        if (Session.Has("payments.verify")) AddNav(nav, "مراجعة المدفوعات", () => ShowForm(new PaymentsReviewForm()), Theme.Gold);
        if (Session.IsAdmin) AddNav(nav, "حسابات الاستلام", () => ShowForm(new CollectionAccountsForm()));
        if (Session.Has("settings.manage")) AddNav(nav, "الإعدادات", () => ShowForm(new SettingsForm()));
        AddNav(nav, "تسجيل الخروج", Logout, Theme.Danger);

        _sync.StatusChanged += msg =>
        {
            if (InvokeRequired) BeginInvoke(() => _syncStatus.Text = msg);
            else _syncStatus.Text = msg;
        };
        _sync.Start();

        Shown += async (_, _) =>
        {
            ShowDashboard();
            await _sync.SyncNowAsync();
        };
        FormClosing += (_, _) => _sync.Dispose();
    }

    private void AddNav(FlowLayoutPanel nav, string text, Action action, Color? color = null)
    {
        var btn = Theme.MakeButton(text, color ?? Theme.DarkGreen, 200, 48);
        btn.Margin = new Padding(0, 4, 0, 4);
        btn.Click += (_, _) => action();
        nav.Controls.Add(btn);
    }

    private void ShowForm(Form form)
    {
        form.ShowDialog(this);
        form.Dispose();
        ShowDashboard();
    }

    private void Logout()
    {
        Session.Clear();
        var login = new LoginForm();
        login.FormClosed += (_, _) => Close();
        login.Show();
        Hide();
    }

    /// <summary>لوحة البطاقات: كل بطاقة تفتح تقريرها عند الضغط.</summary>
    public void ShowDashboard()
    {
        _content.Controls.Clear();
        var grid = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            AutoScroll = true,
            Padding = new Padding(8)
        };
        _content.Controls.Add(grid);

        var loading = Theme.MakeLabel("جارٍ تحميل البيانات...", true);
        loading.TextAlign = ContentAlignment.MiddleCenter;
        loading.Dock = DockStyle.Fill;
        grid.Controls.Add(loading);

        _ = LoadCardsAsync(grid, loading);
    }

    private async Task LoadCardsAsync(FlowLayoutPanel grid, Label loading)
    {
        try
        {
            var todayFrom = DateTime.Today;
            var q = $"from={todayFrom:yyyy-MM-dd}&to={todayFrom:yyyy-MM-dd}";

            var sales = await ApiClient.GetAsync<List<SaleDto>>($"sales?{q}") ?? new();
            var profits = await ApiClient.GetAsync<ProfitReport>($"reports/profits?{q}");
            var lowStock = await ApiClient.GetAsync<List<LowStockDto>>("inventory/low-stock") ?? new();
            var expiring = await ApiClient.GetAsync<List<ExpiringDto>>("inventory/expiring-soon") ?? new();
            var stagnant = await ApiClient.GetAsync<List<StagnantDto>>("inventory/stagnant") ?? new();
            var customers = await ApiClient.GetAsync<List<CustomerDto>>("customers") ?? new();
            var suppliers = await ApiClient.GetAsync<List<SupplierDto>>("suppliers") ?? new();

            grid.Controls.Remove(loading);

            AddCard(grid, "مبيعات اليوم", Theme.Money(sales.Sum(s => s.Total)) + " ريال", Theme.Green,
                () => OpenReport("sales"));
            AddCard(grid, "عدد الفواتير اليوم", sales.Count.ToString(), Theme.Green,
                () => OpenReport("sales"));
            AddCard(grid, "أرباح اليوم", Theme.Money(profits?.NetProfit ?? 0) + " ريال", Theme.Gold,
                () => OpenReport("profits"));
            AddCard(grid, "تنبيهات المخزون", lowStock.Count.ToString(), lowStock.Count > 0 ? Theme.Danger : Theme.Green,
                () => new InventoryForm().ShowDialog(this));
            AddCard(grid, "ديون العملاء", Theme.Money(customers.Where(c => c.Balance > 0).Sum(c => c.Balance)) + " ريال", Theme.DarkGreen,
                () => new CustomersForm().ShowDialog(this));
            AddCard(grid, "ديون الموردين", Theme.Money(suppliers.Where(s => s.Balance > 0).Sum(s => s.Balance)) + " ريال", Theme.DarkGreen,
                () => new PurchasesForm().ShowDialog(this));
            AddCard(grid, "تنبيهات انتهاء الصلاحية", expiring.Count.ToString(), expiring.Count > 0 ? Theme.Danger : Theme.Green,
                () => new InventoryForm().ShowDialog(this));
            AddCard(grid, "منتجات راكدة", stagnant.Count.ToString(), stagnant.Count > 0 ? Theme.Gold : Theme.Green,
                () => new InventoryForm().ShowDialog(this));
        }
        catch (Exception ex)
        {
            loading.Text = "تعذر تحميل البيانات: " + ex.Message;
        }
    }

    private void AddCard(FlowLayoutPanel grid, string title, string value, Color color, Action onClick)
    {
        var card = new Panel
        {
            Size = new Size(250, 130),
            BackColor = Theme.White,
            Margin = new Padding(10),
            Cursor = Cursors.Hand,
            BorderStyle = BorderStyle.FixedSingle
        };
        var strip = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = color };
        var titleLbl = new Label
        {
            Text = title,
            Font = Theme.HeaderFont,
            ForeColor = Theme.TextDark,
            Dock = DockStyle.Top,
            Height = 44,
            TextAlign = ContentAlignment.MiddleCenter
        };
        var valueLbl = new Label
        {
            Text = value,
            Font = new Font("Cairo", 18f, FontStyle.Bold),
            ForeColor = color,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter
        };
        card.Controls.Add(valueLbl);
        card.Controls.Add(titleLbl);
        card.Controls.Add(strip);
        void Click(object? s, EventArgs e) => onClick();
        card.Click += Click;
        valueLbl.Click += Click;
        titleLbl.Click += Click;
        grid.Controls.Add(card);
    }

    private void OpenReport(string kind)
    {
        var form = new ReportsForm(kind);
        form.ShowDialog(this);
    }
}
