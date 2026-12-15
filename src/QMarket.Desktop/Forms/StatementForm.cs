using System.Drawing.Printing;

namespace QMarket.Desktop.Forms;

/// <summary>كشف حساب (عميل أو مورد) مع طباعة وتصدير PDF.</summary>
public class StatementForm : Form
{
    private readonly StatementResponse _statement;
    private readonly string _partyLabel;

    public StatementForm(StatementResponse statement, string partyLabel)
    {
        _statement = statement;
        _partyLabel = partyLabel;

        Theme.Apply(this);
        Text = $"كشف حساب {_partyLabel}: {statement.Name}";
        Size = new Size(950, 650);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel($"كشف حساب {_partyLabel}", Width));

        var info = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 10, 12, 4) };
        info.Controls.Add(Theme.MakeLabel($"الاسم: {statement.Name}", true));
        info.Controls.Add(Theme.MakeLabel($"   الهاتف: {statement.Phone ?? "-"}", true));
        info.Controls.Add(Theme.MakeLabel($"   عدد الحركات: {statement.Lines.Count}", true));

        var totals = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12), BackColor = Theme.LightGold };
        totals.Controls.Add(Theme.MakeLabel($"إجمالي الحركات: {Theme.Money(statement.TotalDebit)} ريال", true));
        totals.Controls.Add(Theme.MakeLabel($"   إجمالي السداد: {Theme.Money(statement.TotalCredit)} ريال", true));
        var bal = Theme.MakeLabel($"   المتبقي: {Theme.Money(statement.Balance)} ريال", true);
        bal.ForeColor = statement.Balance > 0 ? Theme.Danger : Theme.Green;
        bal.Font = new Font("Cairo", 13f, FontStyle.Bold);
        totals.Controls.Add(bal);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8, 4, 8, 4) };
        var printBtn = Theme.MakeButton("طباعة / معاينة", Theme.DarkGreen, 150, 38);
        printBtn.Click += (_, _) => Print(preview: true);
        var pdfBtn = Theme.MakeButton("تصدير PDF", Theme.Gold, 130, 38);
        pdfBtn.Click += (_, _) => Print(preview: false);
        toolbar.Controls.AddRange(new Control[] { printBtn, pdfBtn });

        var grid = Theme.MakeGrid();
        grid.Columns.Add("Date", "التاريخ");
        grid.Columns.Add("Type", "النوع");
        grid.Columns.Add("Desc", "البيان");
        grid.Columns.Add("Debit", "عليه (مدين)");
        grid.Columns.Add("Credit", "له (دائن)");
        foreach (var l in statement.Lines)
            grid.Rows.Add(l.Date.ToString("yyyy-MM-dd HH:mm"), l.Type, l.Description,
                l.Debit > 0 ? Theme.Money(l.Debit) : "-", l.Credit > 0 ? Theme.Money(l.Credit) : "-");

        Controls.Add(grid);
        Controls.Add(toolbar);
        Controls.Add(info);
        Controls.Add(totals);
    }

    private void Print(bool preview)
    {
        var doc = new PrintDocument();
        doc.PrintPage += (_, e) =>
        {
            var g = e.Graphics!;
            var sf = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.DirectionRightToLeft };
            float y = e.MarginBounds.Top;
            var width = e.MarginBounds.Width;
            var left = e.MarginBounds.Left;
            g.DrawString($"كشف حساب {_partyLabel}", new Font("Cairo", 18, FontStyle.Bold), new SolidBrush(Theme.DarkGreen), left + width / 2f, y, sf);
            y += 40;
            g.DrawString($"{_statement.Name} - {_statement.Phone ?? ""}", Theme.HeaderFont, Brushes.Black, left + width / 2f, y, sf);
            y += 40;
            var sfR = new StringFormat { Alignment = StringAlignment.Near, FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap };
            void Line(string text, Font f)
            {
                var tw = g.MeasureString(text, f, int.MaxValue, sfR).Width;
                g.DrawString(text, f, Brushes.Black, left + width - tw * 1.03f - 2f, y, sfR);
            }
            Line("التاريخ | النوع | البيان | مدين | دائن", Theme.HeaderFont);
            y += 28;
            foreach (var l in _statement.Lines)
            {
                if (y > e.MarginBounds.Bottom - 100) { e.HasMorePages = true; return; }
                Line($"{l.Date:yyyy-MM-dd} | {l.Type} | {l.Description} | {Theme.Money(l.Debit)} | {Theme.Money(l.Credit)}", Theme.SmallFont);
                y += 22;
            }
            y += 16;
            g.DrawString($"إجمالي الحركات: {Theme.Money(_statement.TotalDebit)}  |  إجمالي السداد: {Theme.Money(_statement.TotalCredit)}  |  المتبقي: {Theme.Money(_statement.Balance)}",
                Theme.HeaderFont, new SolidBrush(Theme.DarkGreen), left + width / 2f, y, sf);
        };

        if (preview)
        {
            using var dlg = new PrintPreviewDialog { Document = doc, Width = 900, Height = 700 };
            dlg.ShowDialog(this);
        }
        else
        {
            // التصدير إلى PDF عبر طابعة Microsoft Print to PDF المدمجة في ويندوز
            using var sfd = new SaveFileDialog
            {
                Filter = "PDF|*.pdf",
                FileName = $"كشف-حساب-{_statement.Name}-{DateTime.Now:yyyyMMdd}.pdf"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            doc.PrinterSettings.PrinterName = "Microsoft Print to PDF";
            doc.PrinterSettings.PrintToFile = true;
            doc.PrinterSettings.PrintFileName = sfd.FileName;
            doc.Print();
            MessageBox.Show(this, "حُفظ ملف PDF في: " + sfd.FileName, "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
