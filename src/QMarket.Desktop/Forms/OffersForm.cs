namespace QMarket.Desktop.Forms;

/// <summary>إدارة العروض: منتج، سعر قديم وجديد، تاريخ بداية ونهاية، صورة.</summary>
public class OffersForm : Form
{
    private readonly DataGridView _grid;
    private List<OfferDto> _offers = new();

    public OffersForm()
    {
        Theme.Apply(this);
        Text = "إدارة العروض";
        Size = new Size(1000, 620);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("إدارة العروض", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة عرض", Theme.DarkGreen, 130, 40);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        var delBtn = Theme.MakeButton("حذف", Theme.Danger, 100, 40);
        delBtn.Click += async (_, _) => await DeleteAsync();
        var imgBtn = Theme.MakeButton("صورة العرض", Theme.Gold, 130, 40);
        imgBtn.Click += async (_, _) => await UploadImageAsync();
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn, delBtn, imgBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Product", "المنتج");
        _grid.Columns.Add("Old", "السعر القديم");
        _grid.Columns.Add("New", "سعر العرض");
        _grid.Columns.Add("Start", "البداية");
        _grid.Columns.Add("End", "النهاية");
        _grid.Columns.Add("Active", "فعّال");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private OfferDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _offers.FirstOrDefault(o => o.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            _offers = await ApiClient.GetAsync<List<OfferDto>>("offers?all=true") ?? new();
            _grid.Rows.Clear();
            foreach (var o in _offers)
                _grid.Rows.Add(o.Id, o.ProductName, Theme.Money(o.OldPrice), Theme.Money(o.NewPrice),
                    o.StartDate.ToString("yyyy-MM-dd"), o.EndDate.ToString("yyyy-MM-dd"), o.IsActive ? "نعم" : "لا");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(OfferDto? o)
    {
        var dlg = new OfferEditForm(o);
        if (dlg.ShowDialog(this) == DialogResult.OK) await LoadAsync();
    }

    private async Task DeleteAsync()
    {
        var o = Selected();
        if (o is null) { MessageBox.Show(this, "اختر عرضاً أولاً"); return; }
        if (MessageBox.Show(this, $"حذف عرض \"{o.ProductName}\"؟", "تأكيد", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try { await ApiClient.DeleteAsync($"offers/{o.Id}"); await LoadAsync(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task UploadImageAsync()
    {
        var o = Selected();
        if (o is null) { MessageBox.Show(this, "اختر عرضاً أولاً"); return; }
        using var ofd = new OpenFileDialog { Filter = "صور|*.jpg;*.jpeg;*.png;*.webp" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            await ApiClient.UploadFileAsync($"offers/{o.Id}/image", ofd.FileName);
            MessageBox.Show(this, "رفعت صورة العرض", "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

/// <summary>نموذج إضافة/تعديل عرض.</summary>
public class OfferEditForm : Form
{
    private readonly OfferDto? _existing;
    private readonly ComboBox _product;
    private readonly NumericUpDown _oldPrice, _newPrice;
    private readonly DateTimePicker _start, _end;
    private List<AdminProductDto> _products = new();

    public OfferEditForm(OfferDto? existing)
    {
        _existing = existing;
        Theme.Apply(this);
        Text = existing is null ? "إضافة عرض" : "تعديل عرض";
        Size = new Size(440, 480);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 6 };
        for (int i = 0; i < 5; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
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

        _product = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont, DisplayMember = "Name", ValueMember = "Id" };
        _oldPrice = new NumericUpDown { Maximum = 1_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _newPrice = new NumericUpDown { Maximum = 1_000_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _start = new DateTimePicker { Font = Theme.BodyFont, Format = DateTimePickerFormat.Short };
        _end = new DateTimePicker { Font = Theme.BodyFont, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(7) };

        panel.Controls.Add(Field("المنتج", _product), 0, 0);
        panel.Controls.Add(Field("السعر القديم", _oldPrice), 0, 1);
        panel.Controls.Add(Field("سعر العرض الجديد", _newPrice), 0, 2);
        panel.Controls.Add(Field("تاريخ البداية", _start), 0, 3);
        panel.Controls.Add(Field("تاريخ النهاية", _end), 0, 4);

        var saveBtn = Theme.MakeButton("حفظ", Theme.DarkGreen);
        saveBtn.Dock = DockStyle.Bottom;
        saveBtn.Height = 50;
        saveBtn.Click += async (_, _) => await SaveAsync();
        panel.Controls.Add(saveBtn, 0, 5);
        Controls.Add(panel);

        Shown += async (_, _) =>
        {
            _products = await ApiClient.GetAsync<List<AdminProductDto>>("products") ?? new();
            _product.DataSource = _products;
            if (_existing is not null)
            {
                _product.SelectedValue = _existing.ProductId;
                _oldPrice.Value = _existing.OldPrice;
                _newPrice.Value = _existing.NewPrice;
                _start.Value = _existing.StartDate;
                _end.Value = _existing.EndDate;
            }
            else if (_product.SelectedItem is AdminProductDto p)
            {
                _oldPrice.Value = p.SalePrice;
            }
        };
        _product.SelectedIndexChanged += (_, _) =>
        {
            if (_existing is null && _product.SelectedItem is AdminProductDto p) _oldPrice.Value = p.SalePrice;
        };
    }

    private async Task SaveAsync()
    {
        if (_product.SelectedItem is not AdminProductDto p) { MessageBox.Show(this, "اختر منتجاً"); return; }
        var body = new
        {
            productId = p.Id,
            oldPrice = _oldPrice.Value,
            newPrice = _newPrice.Value,
            startDate = _start.Value.Date,
            endDate = _end.Value.Date,
            imagePath = _existing?.ImagePath,
            isActive = true
        };
        try
        {
            if (_existing is null)
                await ApiClient.PostAsync<OfferDto>("offers", body);
            else
                await ApiClient.PutAsync<OfferDto>($"offers/{_existing.Id}", body);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
