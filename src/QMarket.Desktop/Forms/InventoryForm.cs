namespace QMarket.Desktop.Forms;

/// <summary>المخزون: عرض شامل، تنبيه النقص، تنبيه الانتهاء، المنتجات الراكدة.</summary>
public class InventoryForm : Form
{
    private readonly DataGridView _grid;
    private readonly TabControl _tabs;
    private readonly Button _suggestOfferBtn;
    private List<StagnantDto> _stagnant = new();

    public InventoryForm()
    {
        Theme.Apply(this);
        Text = "المخزون";
        Size = new Size(1050, 650);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إدارة المخزون والجرد", Width));

        _tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.BodyFont, RightToLeftLayout = false };
        _tabs.TabPages.Add("كل المنتجات");
        _tabs.TabPages.Add("تنبيه نقص المخزون");
        _tabs.TabPages.Add("تنبيه انتهاء الصلاحية");
        _tabs.TabPages.Add("منتجات راكدة");

        _grid = Theme.MakeGrid();
        _tabs.TabPages[0].Controls.Add(_grid);
        _tabs.SelectedIndexChanged += async (_, _) => await LoadAsync();

        // زر اقتراح عرض على منتج راكد (يظهر في تبويب الراكدة فقط)
        _suggestOfferBtn = Theme.MakeButton("💡 اقترح عرضاً على المنتج المحدد (خصم 10% + إشعار للزبائن)", Theme.Gold);
        _suggestOfferBtn.ForeColor = Theme.DarkGreen;
        _suggestOfferBtn.Dock = DockStyle.Bottom;
        _suggestOfferBtn.Height = 42;
        _suggestOfferBtn.Visible = false;
        _suggestOfferBtn.Click += async (_, _) => await SuggestOfferAsync();

        Controls.Add(_tabs);
        Controls.Add(_suggestOfferBtn);
        _suggestOfferBtn.BringToFront();
        _tabs.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            _suggestOfferBtn.Visible = false;
            switch (_tabs.SelectedIndex)
            {
                case 0: await LoadAll(); break;
                case 1: await LoadLowStock(); break;
                case 2: await LoadExpiring(); break;
                case 3: await LoadStagnant(); break;
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SetColumns(params string[] cols)
    {
        _grid.Columns.Clear();
        foreach (var c in cols) _grid.Columns.Add(c, c);
    }

    private async Task LoadAll()
    {
        SetColumns("الاسم", "الباركود", "الفئة", "سعر الشراء", "سعر البيع", "الكمية", "تاريخ الانتهاء");
        var products = await ApiClient.GetAsync<List<AdminProductDto>>("products") ?? new();
        _grid.Rows.Clear();
        foreach (var p in products)
            _grid.Rows.Add(p.Name, p.Barcode, p.CategoryName ?? "-", Theme.Money(p.PurchasePrice),
                Theme.Money(p.SalePrice), Theme.Money(p.Quantity), p.ExpiryDate?.ToString("yyyy-MM-dd") ?? "-");
    }

    private async Task LoadLowStock()
    {
        SetColumns("الاسم", "الباركود", "الكمية المتبقية");
        var items = await ApiClient.GetAsync<List<LowStockDto>>("inventory/low-stock") ?? new();
        _grid.Rows.Clear();
        foreach (var p in items) _grid.Rows.Add(p.Name, p.Barcode, Theme.Money(p.Quantity));
    }

    private async Task LoadExpiring()
    {
        // مستويات التنبيه من الـ API: 30 يوم (تنبيه مبكر) / 14 يوم (قريب) / 7 أيام (عاجل)
        SetColumns("الاسم", "الباركود", "تاريخ الانتهاء", "الكمية", "الأيام المتبقية", "مستوى التنبيه");
        var items = await ApiClient.GetAsync<List<ExpiringDto>>("inventory/expiring-soon") ?? new();
        _grid.Rows.Clear();
        foreach (var p in items)
        {
            var level = p.AlertLevel ?? (p.DaysLeft <= 7 ? "عاجل" : p.DaysLeft <= 14 ? "قريب" : "تنبيه مبكر");
            var row = _grid.Rows[_grid.Rows.Add(p.Name, p.Barcode, p.ExpiryDate.ToString("yyyy-MM-dd"),
                Theme.Money(p.Quantity), p.DaysLeft, level)];
            row.DefaultCellStyle.BackColor = level switch
            {
                "عاجل" => Color.FromArgb(248, 215, 218),
                "قريب" => Color.FromArgb(255, 236, 210),
                _ => Color.FromArgb(255, 249, 219),
            };
        }
    }

    private async Task LoadStagnant()
    {
        SetColumns("الاسم", "الباركود", "الكمية", "آخر بيع", "سعر البيع");
        _stagnant = await ApiClient.GetAsync<List<StagnantDto>>("inventory/stagnant") ?? new();
        _grid.Rows.Clear();
        foreach (var p in _stagnant)
            _grid.Rows.Add(p.Name, p.Barcode, Theme.Money(p.Quantity),
                p.LastSoldAt?.ToString("yyyy-MM-dd") ?? "لم يُبع أبداً", Theme.Money(p.SalePrice));
        _suggestOfferBtn.Visible = true;
    }

    /// <summary>اقتراح عرض على منتج راكد: خصم 10% لمدة أسبوع، ويصل إشعار تلقائي لكل الزبائن من الـ API.</summary>
    private async Task SuggestOfferAsync()
    {
        if (_grid.CurrentRow?.Index is not int idx || idx < 0 || idx >= _stagnant.Count)
        { MessageBox.Show(this, "اختر منتجاً من القائمة أولاً"); return; }
        var p = _stagnant[idx];
        var suggested = Math.Round(p.SalePrice * 0.9m, 2);
        var confirm = MessageBox.Show(this,
            $"إنشاء عرض على «{p.Name}»؟\nالسعر الحالي: {Theme.Money(p.SalePrice)}\nسعر العرض المقترح (خصم 10%): {Theme.Money(suggested)}\nلمدة 7 أيام، وسيصل إشعار تلقائي لكل الزبائن.",
            "اقتراح عرض", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;
        try
        {
            await ApiClient.PostAsync<OfferDto>("offers", new
            {
                productId = p.Id,
                oldPrice = p.SalePrice,
                newPrice = suggested,
                startDate = DateTime.Today,
                endDate = DateTime.Today.AddDays(7),
                imagePath = (string?)null,
                isActive = true
            });
            MessageBox.Show(this, "أُنشئ العرض وأُرسل إشعار تلقائي لكل الزبائن ✓", "تم",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
