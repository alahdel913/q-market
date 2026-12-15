using System.Drawing.Printing;
using System.Text;

namespace QMarket.Desktop.Forms;

/// <summary>التقارير: مبيعات، مشتريات، مصروفات، أرباح، أفضل/أسوأ 10، مع PDF وExcel وطباعة.</summary>
public class ReportsForm : Form
{
    private readonly ComboBox _type;
    private readonly DateTimePicker _from, _to;
    private readonly DataGridView _grid;
    private readonly Label _totalLbl;
    private string _currentTitle = "";

    public ReportsForm(string initialKind = "sales")
    {
        Theme.Apply(this);
        Text = "التقارير";
        Size = new Size(1000, 660);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("التقارير", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), WrapContents = false };
        _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.BodyFont, Width = 200 };
        _type.Items.AddRange(new object[] { "مبيعات", "مشتريات", "مصروفات", "أرباح", "أفضل 10 منتجات", "أسوأ 10 منتجات" });
        _type.SelectedIndex = initialKind switch
        {
            "purchases" => 1, "expenses" => 2, "profits" => 3,
            "top" => 4, "worst" => 5, _ => 0
        };
        _from = new DateTimePicker { Font = Theme.BodyFont, Format = DateTimePickerFormat.Short, Value = DateTime.Today.AddDays(-30), Width = 140 };
        _to = new DateTimePicker { Font = Theme.BodyFont, Format = DateTimePickerFormat.Short, Width = 140 };
        var runBtn = Theme.MakeButton("عرض", Theme.DarkGreen, 100, 40);
        runBtn.Click += async (_, _) => await LoadAsync();
        var excelBtn = Theme.MakeButton("تصدير Excel", Theme.Green, 130, 40);
        excelBtn.Click += (_, _) => ExportExcel();
        var pdfBtn = Theme.MakeButton("PDF / طباعة", Theme.Gold, 140, 40);
        pdfBtn.Click += (_, _) => PrintPreview();
        toolbar.Controls.AddRange(new Control[]
        {
            _type,
            Labeled(_from, "من"), Labeled(_to, "إلى"),
            runBtn, excelBtn, pdfBtn
        });

        _grid = Theme.MakeGrid();
        _totalLbl = new Label
        {
            Dock = DockStyle.Bottom, Height = 46, BackColor = Theme.DarkGreen,
            ForeColor = Theme.Gold, Font = new Font("Cairo", 14f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };

        Controls.Add(_grid);
        Controls.Add(toolbar);
        Controls.Add(_totalLbl);
        _grid.BringToFront(); toolbar.BringToFront(); _totalLbl.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private static Control Labeled(Control input, string label)
    {
        var host = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false };
        var lbl = Theme.MakeLabel(label, true);
        lbl.TextAlign = ContentAlignment.MiddleCenter;
        lbl.Margin = new Padding(6, 8, 2, 0);
        host.Controls.Add(lbl);
        host.Controls.Add(input);
        return host;
    }

    private async Task LoadAsync()
    {
        var q = $"from={_from.Value:yyyy-MM-dd}&to={_to.Value:yyyy-MM-dd}";
        try
        {
            switch (_type.SelectedIndex)
            {
                case 0: await LoadSimpleReport($"reports/sales?{q}", "تقرير المبيعات (صافي بعد المرتجعات)"); break;
                case 1: await LoadSimpleReport($"reports/purchases?{q}", "تقرير المشتريات"); break;
                case 2: await LoadSimpleReport($"reports/expenses?{q}", "تقرير المصروفات"); break;
                case 3: await LoadProfits(q); break;
                case 4: await LoadPerformance($"reports/top-products?{q}", "أفضل 10 منتجات مبيعاً"); break;
                case 5: await LoadPerformance($"reports/worst-products?{q}", "أسوأ 10 منتجات مبيعاً"); break;
            }
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void SetColumns(params string[] cols)
    {
        _grid.Columns.Clear();
        foreach (var c in cols) _grid.Columns.Add(c, c);
    }

    private async Task LoadSimpleReport(string path, string title)
    {
        var report = await ApiClient.GetAsync<ReportResponse>(path);
        if (report is null) return;
        _currentTitle = report.Title;
        SetColumns("الفترة", "عدد الحركات", "المبلغ (ريال)");
        _grid.Rows.Clear();
        foreach (var r in report.Rows)
            _grid.Rows.Add(r.Label, r.Count, Theme.Money(r.Amount));
        _totalLbl.Text = $"{report.Title}  -  الإجمالي: {Theme.Money(report.Total)} ريال  -  عدد الحركات: {report.Rows.Sum(r => r.Count)}";
    }

    private async Task LoadProfits(string q)
    {
        var p = await ApiClient.GetAsync<ProfitReport>($"reports/profits?{q}");
        if (p is null) return;
        _currentTitle = "تقرير الأرباح";
        SetColumns("البند", "المبلغ (ريال)");
        _grid.Rows.Clear();
        _grid.Rows.Add("إجمالي المبيعات", Theme.Money(p.SalesTotal));
        _grid.Rows.Add("(-) المرتجعات", Theme.Money(p.ReturnsTotal));
        _grid.Rows.Add("(-) تكلفة البضاعة المباعة", Theme.Money(p.CostOfGoods));
        _grid.Rows.Add("= مجمل الربح", Theme.Money(p.GrossProfit));
        _grid.Rows.Add("(-) المصروفات", Theme.Money(p.ExpensesTotal));
        _grid.Rows.Add("= صافي الربح", Theme.Money(p.NetProfit));
        _totalLbl.Text = $"صافي الربح: {Theme.Money(p.NetProfit)} ريال";
    }

    private async Task LoadPerformance(string path, string title)
    {
        var rows = await ApiClient.GetAsync<List<ProductPerformanceRow>>(path) ?? new();
        _currentTitle = title;
        SetColumns("المنتج", "الكمية المباعة", "الإيراد (ريال)");
        _grid.Rows.Clear();
        foreach (var r in rows)
            _grid.Rows.Add(r.Name, Theme.Money(r.QuantitySold), Theme.Money(r.Revenue));
        _totalLbl.Text = $"{title}  -  الإجمالي: {Theme.Money(rows.Sum(r => r.Revenue))} ريال";
    }

    private void ExportExcel()
    {
        using var sfd = new SaveFileDialog { Filter = "Excel CSV|*.csv", FileName = $"{_currentTitle}-{DateTime.Now:yyyyMMdd}.csv" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", _grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)));
        foreach (DataGridViewRow row in _grid.Rows)
            sb.AppendLine(string.Join(",", row.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString()?.Replace(",", "،"))));
        File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        MessageBox.Show(this, "حُفظ الملف ويفتح مباشرة في Excel: " + sfd.FileName, "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void PrintPreview()
    {
        var doc = new PrintDocument();
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            var sf = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.DirectionRightToLeft };
            float y = e.MarginBounds.Top;
            g.DrawString(_currentTitle, new Font("Cairo", 18, FontStyle.Bold), new SolidBrush(Theme.DarkGreen), e.MarginBounds.Left + e.MarginBounds.Width / 2f, y, sf);
            y += 44;
            g.DrawString($"من {_from.Value:yyyy-MM-dd} إلى {_to.Value:yyyy-MM-dd}", Theme.BodyFont, Brushes.Black, e.MarginBounds.Left + e.MarginBounds.Width / 2f, y, sf);
            y += 34;
            var sfR = new StringFormat { Alignment = StringAlignment.Near, FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap };
            void Line(string text, Font f)
            {
                var tw = g.MeasureString(text, f, int.MaxValue, sfR).Width;
                g.DrawString(text, f, Brushes.Black, e.MarginBounds.Right - tw * 1.03f - 2f, y, sfR);
            }
            Line(string.Join("  |  ", _grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText)), Theme.HeaderFont);
            y += 30;
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (y > e.MarginBounds.Bottom - 80) { e.HasMorePages = true; return; }
                Line(string.Join("  |  ", row.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString())), Theme.BodyFont);
                y += 26;
            }
            y += 12;
            g.DrawString(_totalLbl.Text, Theme.HeaderFont, new SolidBrush(Theme.Gold), e.MarginBounds.Left + e.MarginBounds.Width / 2f, y, sf);
        };
        using var dlg = new PrintPreviewDialog { Document = doc, Width = 900, Height = 700 };
        dlg.ShowDialog(this);
    }
}
