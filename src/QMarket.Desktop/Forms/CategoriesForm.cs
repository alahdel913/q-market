namespace QMarket.Desktop.Forms;

/// <summary>إدارة الفئات: إضافة، تعديل، حذف.</summary>
public class CategoriesForm : Form
{
    private readonly DataGridView _grid;
    private List<CategoryDto> _categories = new();

    public CategoriesForm()
    {
        Theme.Apply(this);
        Text = "إدارة الفئات";
        Size = new Size(640, 560);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(Theme.HeaderPanel("الفئات", Width));

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var addBtn = Theme.MakeButton("إضافة فئة", Theme.DarkGreen, 130, 40);
        addBtn.Click += async (_, _) => await AddAsync();
        var editBtn = Theme.MakeButton("تعديل", Theme.Green, 100, 40);
        editBtn.Click += async (_, _) => await EditAsync();
        var delBtn = Theme.MakeButton("حذف", Theme.Danger, 100, 40);
        delBtn.Click += async (_, _) => await DeleteAsync();
        toolbar.Controls.AddRange(new Control[] { addBtn, editBtn, delBtn });

        _grid = Theme.MakeGrid();
        _grid.Columns.Add("Id", "م");
        _grid.Columns.Add("Name", "اسم الفئة");
        _grid.Columns.Add("Count", "عدد المنتجات");
        _grid.Columns.Add("Active", "فعّالة");
        _grid.Columns["Id"]!.Visible = false;

        Controls.Add(_grid);
        Controls.Add(toolbar);
        _grid.BringToFront(); toolbar.BringToFront();

        Shown += async (_, _) => await LoadAsync();
    }

    private CategoryDto? Selected()
    {
        if (_grid.CurrentRow?.Cells["Id"].Value is not int id) return null;
        return _categories.FirstOrDefault(c => c.Id == id);
    }

    private async Task LoadAsync()
    {
        try
        {
            _categories = await ApiClient.GetAsync<List<CategoryDto>>("categories/all") ?? new();
            _grid.Rows.Clear();
            foreach (var c in _categories)
                _grid.Rows.Add(c.Id, c.Name, c.ProductCount, c.IsActive ? "نعم" : "لا");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task AddAsync()
    {
        var input = Microsoft.VisualBasic.Interaction.InputBox("اسم الفئة الجديدة:", "إضافة فئة", "");
        if (string.IsNullOrWhiteSpace(input)) return;
        try
        {
            await ApiClient.PostAsync<CategoryDto>("categories", new { name = input.Trim(), isActive = true });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task EditAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر فئة أولاً"); return; }
        var input = Microsoft.VisualBasic.Interaction.InputBox("اسم الفئة:", "تعديل فئة", c.Name);
        if (string.IsNullOrWhiteSpace(input)) return;
        try
        {
            await ApiClient.PutAsync<CategoryDto>($"categories/{c.Id}", new { name = input.Trim(), isActive = c.IsActive });
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task DeleteAsync()
    {
        var c = Selected();
        if (c is null) { MessageBox.Show(this, "اختر فئة أولاً"); return; }
        if (MessageBox.Show(this, $"حذف فئة \"{c.Name}\"؟", "تأكيد", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try
        {
            await ApiClient.DeleteAsync($"categories/{c.Id}");
            await LoadAsync();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
