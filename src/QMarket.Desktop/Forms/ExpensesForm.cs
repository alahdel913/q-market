namespace QMarket.Desktop.Forms;

/// <summary>المصروفات: إضافة، تعديل، حذف.</summary>
public class ExpensesForm : Form
{
    private readonly DataGridView _grid;
    private List<ExpenseDto> _expenses = new();

    public ExpensesForm()
    {
        Theme.Apply(this);
        Text = "المصروفات";
        Size = new Size(850, 600);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("المصروفات", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة مصروف", Theme.DarkGreen, 140, 40);
        addBtn.Click += async (_, _) => await EditAsync(null);
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync(Selected());
        var delBtn = Theme.MakeButton("حذف", Theme.Danger, 100, 40);
        delBtn.Click += async (_, _) => await DeleteAsync();
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn, delBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Title", "البيان");
        _grid.Columns.Add("Amount", "المبلغ");
        _grid.Columns.Add("Date", "التاريخ");
        _grid.Columns.Add("Notes", "ملاحظات");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private ExpenseDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not long id) return null;
        return _expenses.FirstOrDefault(e => e.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            _expenses = await ApiClient.GetAsync<List<ExpenseDto>>("expenses") ?? new();
            _grid.Rows.Clear();
            foreach (var e in _expenses)
                _grid.Rows.Add(e.Id, e.Title, Theme.Money(e.Amount), e.ExpenseDate.ToString("yyyy-MM-dd"), e.Notes ?? "");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync(ExpenseDto? e)
    {
        var title = Microsoft.VisualBasic.Interaction.InputBox("بيان المصروف:", "مصروف", e?.Title ?? "");
        if (string.IsNullOrWhiteSpace(title)) return;
        var amountText = Microsoft.VisualBasic.Interaction.InputBox("المبلغ (ريال):", "مصروف", e?.Amount.ToString("0.##") ?? "");
        if (!decimal.TryParse(amountText, out var amount) || amount < 0) { MessageBox.Show(this, "مبلغ غير صالح"); return; }
        try
        {
            var body = new { title = title.Trim(), amount, expenseDate = e?.ExpenseDate ?? DateTime.Now, notes = e?.Notes };
            if (e is null) await ApiClient.PostAsync<ExpenseDto>("expenses", body);
            else await ApiClient.PutAsync<ExpenseDto>($"expenses/{e.Id}", body);
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task DeleteAsync()
    {
        var e = Selected();
        if (e is null) { MessageBox.Show(this, "اختر مصروفاً أولاً"); return; }
        if (MessageBox.Show(this, $"حذف \"{e.Title}\"؟", "تأكيد", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try { await ApiClient.DeleteAsync($"expenses/{e.Id}"); await LoadAsync(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
