namespace QMarket.Desktop.Forms;

/// <summary>إدارة المنتجات والفئات: إضافة، تعديل، حذف، بحث، رفع صورة.</summary>
public class ProductsForm : Form
{
    private readonly DataGridView _grid;
    private readonly TextBox _search;
    private List<AdminProductDto> _products = new();

    public ProductsForm()
    {
        Theme.Apply(this);
        Text = "المنتجات والفئات";
        Size = new Size(1100, 700);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إدارة المنتجات والفئات", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        _search = Theme.MakeInput("بحث بالاسم أو الباركود", 260);
        _search.TextChanged += async (_, _) => await LoadAsync();
        var addBtn = Theme.MakeButton("إضافة منتج", Theme.DarkGreen, 140, 42);
        addBtn.Click += async (_, _) => await EditProductAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 110, 42);
        editBtn.Click += async (_, _) => await EditProductAsync(Selected());
        var delBtn = Theme.MakeButton("حذف", Theme.Danger, 110, 42);
        delBtn.Click += async (_, _) => await DeleteAsync();
        var catsBtn = Theme.MakeButton("إدارة الفئات", Theme.Gold, 140, 42);
        catsBtn.Click += (_, _) => new CategoriesForm().ShowDialog(this);
        var imgBtn = Theme.MakeButton("رفع صورة", Theme.Green, 120, 42);
        imgBtn.Click += async (_, _) => await UploadImageAsync();
        toolbar.Controls.AddRange(new Control[] { _search, addBtn, editBtn, delBtn, imgBtn, catsBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Name", "الاسم");
        _grid.Columns.Add("Barcode", "الباركود");
        _grid.Columns.Add("Category", "الفئة");
        _grid.Columns.Add("Purchase", "سعر الشراء");
        _grid.Columns.Add("Sale", "سعر البيع");
        _grid.Columns.Add("Qty", "الكمية");
        _grid.Columns.Add("Expiry", "تاريخ الانتهاء");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront();
        toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private AdminProductDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _products.FirstOrDefault(p => p.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            var q = string.IsNullOrWhiteSpace(_search.Text) ? "" : $"?q={Uri.EscapeDataString(_search.Text.Trim())}";
            _products = await ApiClient.GetAsync<List<AdminProductDto>>("products" + q) ?? new();
            _grid.Rows.Clear();
            foreach (var p in _products)
                _grid.Rows.Add(p.Id, p.Name, p.Barcode, p.CategoryName ?? "-",
                    Theme.Money(p.PurchasePrice), Theme.Money(p.SalePrice), Theme.Money(p.Quantity),
                    p.ExpiryDate?.ToString("yyyy-MM-dd") ?? "-");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task EditProductAsync(AdminProductDto? product)
    {
        var dlg = new ProductEditForm(product);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            await LoadAsync();
    }

    private async Task DeleteAsync()
    {
        var p = Selected();
        if (p is null) { MessageBox.Show(this, "اختر منتجاً أولاً"); return; }
        if (MessageBox.Show(this, $"حذف المنتج \"{p.Name}\"؟", "تأكيد",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            await ApiClient.DeleteAsync($"products/{p.Id}");
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task UploadImageAsync()
    {
        var p = Selected();
        if (p is null) { MessageBox.Show(this, "اختر منتجاً أولاً"); return; }
        using var ofd = new OpenFileDialog { Filter = "صور|*.jpg;*.jpeg;*.png;*.webp" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            await ApiClient.UploadFileAsync($"products/{p.Id}/image", ofd.FileName);
            MessageBox.Show(this, "رفعت الصورة وحفظت (لا تظهر في الجدول حفاظاً على سرعة البرنامج).", "تم",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>نموذج إضافة/تعديل منتج بكل الحقول المطلوبة.</summary>
public class ProductEditForm : Form
{
    private readonly AdminProductDto? _existing;
    private readonly TextBox _name, _barcode;
    private readonly ComboBox _category;
    private readonly NumericUpDown _purchase, _sale, _qty;
    private readonly DateTimePicker _expiry;
    private readonly CheckBox _hasExpiry, _active;
    private List<CategoryDto> _categories = new();

    public ProductEditForm(AdminProductDto? existing)
    {
        _existing = existing;
        Theme.Apply(this);
        Text = existing is null ? "إضافة منتج" : "تعديل منتج";
        Size = new Size(480, 640);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 10 };
        for (int i = 0; i < 9; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Control Field(string label, Control input)
        {
            var host = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
            host.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            host.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            host.Controls.Add(Theme.MakeLabel(label, true), 0, 0);
            input.Dock = DockStyle.Fill;
            host.Controls.Add(input, 0, 1);
            return host;
        }

        _name = Theme.MakeInput();
        _barcode = Theme.MakeInput();
        _category = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont, DisplayMember = "Name", ValueMember = "Id" };
        _purchase = new NumericUpDown { Maximum = 1_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _sale = new NumericUpDown { Maximum = 1_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _qty = new NumericUpDown { Maximum = 1_000_000, DecimalPlaces = 3, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _hasExpiry = new CheckBox { Text = "له تاريخ انتهاء", Font = Theme.BodyFont, AutoSize = true };
        _expiry = new DateTimePicker { Font = Theme.BodyFont, Format = DateTimePickerFormat.Short, Enabled = false };
        _hasExpiry.CheckedChanged += (_, _) => _expiry.Enabled = _hasExpiry.Checked;
        _active = new CheckBox { Text = "منتج فعّال", Font = Theme.BodyFont, AutoSize = true, Checked = true };

        panel.Controls.Add(Field("اسم المنتج", _name), 0, 0);
        panel.Controls.Add(Field("الباركود", _barcode), 0, 1);
        panel.Controls.Add(Field("الفئة", _category), 0, 2);
        panel.Controls.Add(Field("سعر الشراء", _purchase), 0, 3);
        panel.Controls.Add(Field("سعر البيع", _sale), 0, 4);
        panel.Controls.Add(Field("الكمية", _qty), 0, 5);
        panel.Controls.Add(_hasExpiry, 0, 6);
        panel.Controls.Add(Field("تاريخ الانتهاء", _expiry), 0, 7);
        panel.Controls.Add(_active, 0, 8);

        var saveBtn = Theme.MakeButton("حفظ", Theme.DarkGreen);
        saveBtn.Dock = DockStyle.Bottom;
        saveBtn.Height = 52;
        saveBtn.Click += async (_, _) => await SaveAsync();
        panel.Controls.Add(saveBtn, 0, 9);

        Controls.Add(panel);

        Shown += async (_, _) =>
        {
            _categories = await ApiClient.GetAsync<List<CategoryDto>>("categories/all") ?? new();
            _category.DataSource = _categories;
            if (_existing is not null)
            {
                _name.Text = _existing.Name;
                _barcode.Text = _existing.Barcode;
                if (_existing.CategoryId.HasValue) _category.SelectedValue = _existing.CategoryId.Value;
                _purchase.Value = _existing.PurchasePrice;
                _sale.Value = _existing.SalePrice;
                _qty.Value = _existing.Quantity;
                if (_existing.ExpiryDate.HasValue)
                {
                    _hasExpiry.Checked = true;
                    _expiry.Value = _existing.ExpiryDate.Value;
                }
                _active.Checked = _existing.IsActive;
            }
        };
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_barcode.Text))
        {
            MessageBox.Show(this, "الاسم والباركود مطلوبان"); return;
        }
        var body = new
        {
            name = _name.Text.Trim(),
            barcode = _barcode.Text.Trim(),
            categoryId = _category.SelectedValue as int?,
            purchasePrice = _purchase.Value,
            salePrice = _sale.Value,
            quantity = _qty.Value,
            expiryDate = _hasExpiry.Checked ? _expiry.Value.Date : (DateTime?)null,
            isActive = _active.Checked
        };
        try
        {
            if (_existing is null)
                await ApiClient.PostAsync<AdminProductDto>("products", body);
            else
                await ApiClient.PutAsync<AdminProductDto>($"products/{_existing.Id}", body);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
