namespace QMarket.Desktop.Forms;

/// <summary>الإعدادات: تُحفظ في قاعدة البيانات عبر الـ API وتنعكس تلقائياً في الموقع والتطبيق والفواتير.</summary>
public class SettingsForm : Form
{
    private readonly TextBox _storeName, _storeNameEn, _phone, _address, _whatsapp;
    private readonly NumericUpDown _deliveryPrice, _taxRate;
    private readonly TextBox _lat, _lng;

    public SettingsForm()
    {
        Theme.Apply(this);
        Text = "الإعدادات";
        Size = new Size(520, 720);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;

        Controls.Add(Theme.HeaderPanel("إعدادات السوبر", Width));

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 11 };
        for (int i = 0; i < 10; i++) panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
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

        _storeName = Theme.MakeInput();
        _storeNameEn = Theme.MakeInput();
        _phone = Theme.MakeInput();
        _address = Theme.MakeInput();
        _whatsapp = Theme.MakeInput();
        _deliveryPrice = new NumericUpDown { Maximum = 100_000, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center, Value = 150 };
        _taxRate = new NumericUpDown { Maximum = 100, DecimalPlaces = 2, Font = Theme.BodyFont, TextAlign = HorizontalAlignment.Center };
        _lat = Theme.MakeInput("مثال: 13.5795");
        _lng = Theme.MakeInput("مثال: 44.0209");

        panel.Controls.Add(Field("اسم السوبر", _storeName), 0, 0);
        panel.Controls.Add(Field("الاسم الإنجليزي", _storeNameEn), 0, 1);
        panel.Controls.Add(Field("هاتف السوبر", _phone), 0, 2);
        panel.Controls.Add(Field("عنوان السوبر", _address), 0, 3);
        panel.Controls.Add(Field("رقم واتساب السوبر", _whatsapp), 0, 4);
        panel.Controls.Add(Field("سعر كيلو التوصيل (ريال)", _deliveryPrice), 0, 5);
        panel.Controls.Add(Field("نسبة الضريبة %", _taxRate), 0, 6);
        panel.Controls.Add(Field("خط عرض السوبر (Latitude من OpenStreetMap)", _lat), 0, 7);
        panel.Controls.Add(Field("خط طول السوبر (Longitude)", _lng), 0, 8);

        var note = Theme.MakeLabel("أي تعديل يُحفظ في قاعدة البيانات عبر الـ API وينعكس تلقائياً في الموقع والتطبيق والفواتير.");
        note.Dock = DockStyle.Fill;
        panel.Controls.Add(note, 0, 9);

        var saveBtn = Theme.MakeButton("حفظ الإعدادات", Theme.DarkGreen);
        saveBtn.Dock = DockStyle.Bottom;
        saveBtn.Height = 52;
        saveBtn.Click += async (_, _) => await SaveAsync();
        panel.Controls.Add(saveBtn, 0, 10);
        Controls.Add(panel);
        panel.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var s = await ApiClient.GetAsync<SettingsDto>("settings");
            if (s is null) return;
            _storeName.Text = s.StoreName;
            _storeNameEn.Text = s.StoreNameEn ?? "";
            _phone.Text = s.StorePhone ?? "";
            _address.Text = s.StoreAddress ?? "";
            _whatsapp.Text = s.WhatsAppNumber ?? "";
            _deliveryPrice.Value = s.DeliveryPricePerKm;
            _taxRate.Value = s.TaxRate;
            _lat.Text = s.StoreLatitude?.ToString() ?? "";
            _lng.Text = s.StoreLongitude?.ToString() ?? "";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task SaveAsync()
    {
        double? lat = double.TryParse(_lat.Text, out var la) ? la : null;
        double? lng = double.TryParse(_lng.Text, out var lo) ? lo : null;
        try
        {
            await ApiClient.PutAsync<SettingsDto>("settings", new
            {
                storeName = _storeName.Text.Trim(),
                storeNameEn = string.IsNullOrWhiteSpace(_storeNameEn.Text) ? null : _storeNameEn.Text.Trim(),
                storePhone = string.IsNullOrWhiteSpace(_phone.Text) ? null : _phone.Text.Trim(),
                storeAddress = string.IsNullOrWhiteSpace(_address.Text) ? null : _address.Text.Trim(),
                logoPath = (string?)null,
                whatsAppNumber = string.IsNullOrWhiteSpace(_whatsapp.Text) ? null : _whatsapp.Text.Trim(),
                deliveryPricePerKm = _deliveryPrice.Value,
                storeLatitude = lat,
                storeLongitude = lng,
                taxRate = _taxRate.Value
            });
            MessageBox.Show(this, "حُفظت الإعدادات وستنعكس تلقائياً في الموقع والتطبيق والفواتير.", "تم",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
