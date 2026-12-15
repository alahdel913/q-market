using System.Drawing.Printing;

namespace QMarket.Desktop.Forms;

/// <summary>طباعة ومعاينة فاتورة نقطة البيع بهوية كيو ماركت.</summary>
public static class InvoicePrinter
{
    public static void PrintWithPreview(IWin32Window owner, SaleDto sale, SettingsDto? settings)
    {
        var doc = BuildDocument(sale, settings);
        using var preview = new PrintPreviewDialog
        {
            Document = doc,
            Width = 900,
            Height = 700,
            StartPosition = FormStartPosition.CenterParent
        };
        preview.ShowDialog(owner);
    }

    public static void PrintDirect(SaleDto sale, SettingsDto? settings)
    {
        BuildDocument(sale, settings).Print();
    }

    private static PrintDocument BuildDocument(SaleDto sale, SettingsDto? settings)
    {
        var doc = new PrintDocument();
        doc.DocumentName = $"فاتورة {sale.InvoiceGuid.ToString()[..8]}";
        doc.PrintPage += (_, e) => DrawInvoice(e, sale, settings);
        return doc;
    }

    private static void DrawInvoice(PrintPageEventArgs e, SaleDto sale, SettingsDto? settings)
    {
        var g = e.Graphics!;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var sf = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.DirectionRightToLeft };
        var left = e.MarginBounds.Left;
        var width = e.MarginBounds.Width;
        float y = e.MarginBounds.Top;

        var storeName = settings?.StoreName ?? "كيو ماركت";
        var storeNameEn = settings?.StoreNameEn ?? "Q Market";

        // الشعار
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Resources", "logo.png");
        if (File.Exists(logoPath))
        {
            using var logo = Image.FromFile(logoPath);
            g.DrawImage(logo, left + width / 2 - 40, y, 80, 80);
            y += 88;
        }

        g.DrawString(storeName, new Font("Cairo", 20, FontStyle.Bold), new SolidBrush(Theme.DarkGreen), left + width / 2f, y, sf);
        y += 42;
        g.DrawString(storeNameEn, new Font("Cairo", 12, FontStyle.Regular), new SolidBrush(Theme.Gold), left + width / 2f, y, sf);
        y += 30;
        if (!string.IsNullOrEmpty(settings?.StoreAddress))
        {
            g.DrawString(settings.StoreAddress, Theme.SmallFont, Brushes.Black, left + width / 2f, y, sf);
            y += 22;
        }
        if (!string.IsNullOrEmpty(settings?.StorePhone))
        {
            g.DrawString("هاتف: " + settings.StorePhone, Theme.SmallFont, Brushes.Black, left + width / 2f, y, sf);
            y += 22;
        }
        g.DrawLine(new Pen(Theme.Gold, 2), left, y, left + width, y);
        y += 10;

        // بيانات الفاتورة
        var infoFont = Theme.SmallFont;
        void Info(string text)
        {
            g.DrawString(text, infoFont, Brushes.Black, left + width / 2f, y, sf);
            y += 20;
        }
        Info($"فاتورة رقم: {sale.Id}  ({sale.InvoiceGuid.ToString()[..8]})");
        Info($"التاريخ: {sale.SaleDate:yyyy-MM-dd HH:mm}");
        Info($"العميل: {sale.CustomerName ?? "عميل نقدي"} {(string.IsNullOrEmpty(sale.CustomerPhone) ? "" : "- " + sale.CustomerPhone)}");
        Info($"الكاشير: {sale.CashierName ?? "-"}  |  البائع: {sale.SellerName ?? "-"}");
        y += 6;
        g.DrawLine(Pens.Gray, left, y, left + width, y);
        y += 8;

        // ترويسة الجدول — كل خلية تُقاس ثم ترسم منتهية عند حد عمودها الأيمن (يثبت الموضع على كل الطابعات)
        var headerFont = new Font("Cairo", 10, FontStyle.Bold);
        float[] colX = { left + width, left + width * 0.62f, left + width * 0.42f, left + width * 0.24f, left };
        string[] headers = { "المنتج", "السعر", "الكمية", "الإجمالي" };
        var cellFmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap };
        void Cell(string text, Font f, Brush b, float rightEdge, float top)
        {
            // هامش أمان 3% ضد أي فرق قياس/رسم، وصغّر الخط إن كان النص أعرض من المساحة كلها (ورق 58mm)
            var tw = g.MeasureString(text, f, int.MaxValue, cellFmt).Width;
            if (tw > width)
            {
                f = new Font(f.FontFamily, Math.Max(7f, f.Size * width / tw * 0.92f), f.Style);
                tw = g.MeasureString(text, f, int.MaxValue, cellFmt).Width;
            }
            g.DrawString(text, f, b, rightEdge - tw * 1.03f - 2f, top, cellFmt);
        }
        for (int i = 0; i < headers.Length; i++)
            Cell(headers[i], headerFont, new SolidBrush(Theme.DarkGreen), colX[i], y);
        y += 26;
        g.DrawLine(Pens.Gray, left, y, left + width, y);
        y += 6;

        foreach (var d in sale.Details)
        {
            string[] cells = { d.ProductName, Theme.Money(d.UnitPrice), Theme.Money(d.Quantity), Theme.Money(d.Total) };
            for (int i = 0; i < cells.Length; i++)
                Cell(cells[i], infoFont, Brushes.Black, colX[i], y);
            y += 22;
        }

        y += 6;
        g.DrawLine(Pens.Gray, left, y, left + width, y);
        y += 8;

        void TotalLine(string label, string value, bool bold = false)
        {
            var f = bold ? new Font("Cairo", 13, FontStyle.Bold) : infoFont;
            var brush = bold ? new SolidBrush(Theme.DarkGreen) : Brushes.Black;
            var text = $"{label}: {value}";
            var tw = g.MeasureString(text, f, int.MaxValue, cellFmt).Width;
            if (tw > width) // ورق حراري ضيق: صغّر الخط حتى يسع السطر كاملاً
            {
                f = new Font(f.FontFamily, Math.Max(8f, f.Size * width / tw * 0.92f), f.Style);
            }
            Cell(text, f, brush, left + width, y);
            y += bold ? 30 : 22;
        }

        TotalLine("الإجمالي الفرعي", Theme.Money(sale.SubTotal) + " ريال");
        TotalLine("الضريبة", Theme.Money(sale.TaxAmount) + " ريال");
        if (sale.Discount > 0) TotalLine("الخصم", Theme.Money(sale.Discount) + " ريال");
        if (sale.DeliveryPrice > 0) TotalLine("سعر التوصيل", Theme.Money(sale.DeliveryPrice) + " ريال");
        TotalLine("الإجمالي النهائي", Theme.Money(sale.Total) + " ريال", bold: true);
        TotalLine("طريقة الدفع", sale.PaymentMethod switch
        {
            "Cash" or "كاش" => "كاش",
            "Transfer" or "تحويل" => "تحويل",
            "Card" or "بطاقة" => "بطاقة",
            "Credit" or "آجل" => "آجل",
            var other => other
        });

        y += 14;
        // سطر الشكر: صغّر الخط إن كان أعرض من المساحة المتاحة (مهم للطابعات الحرارية الضيقة)
        var thanksText = "شكراً لتسوقكم من " + storeName;
        var thanksFont = Theme.HeaderFont;
        var thanksSize = g.MeasureString(thanksText, thanksFont, new SizeF(width, 100), sf);
        if (thanksSize.Width > width)
            thanksFont = new Font(thanksFont.FontFamily, Math.Max(7f, thanksFont.Size * width / thanksSize.Width * 0.92f), thanksFont.Style);
        g.DrawString(thanksText, thanksFont, new SolidBrush(Theme.Gold), new RectangleF(left, y, width, 30), sf);
    }
}
