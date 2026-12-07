
using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public class ReadersForm : UserControl
{
    private readonly ReaderRepository repository = new ReaderRepository();

    private readonly DataGridView readerstable = grid();

    private readonly TextBox searchbox = new TextBox();
    private readonly Label readercountlabel = new Label();
    public ReadersForm()
    {
        Dock = DockStyle.Fill;
        createinterface();
        loadreaders();
    }

    private void createinterface()
    {
        TableLayoutPanel page = layout();
        addrow(page, label("Читатели"));
        searchbox.Width = 300;
        searchbox.PlaceholderText = "ФИО или телефон...";
        searchbox.TextChanged += (sender, e) => loadreaders();
        addrow(page, bar(label("Поиск читателя"), searchbox, button("Обновить", (sender, e) => loadreaders())));
        addrow(page, bar(button("+ Добавить читателя", addreader), button("Редактировать", editreader),
            button("Удалить", deletereader)));
        readerstable.AllowUserToResizeRows = false;
        readerstable.CellDoubleClick += showreaderdetails;
        addrow(page, readerstable, SizeType.Percent, 100);
        readercountlabel.AutoSize = true;
        Panel footer = new Panel { Height = 30 };
        Label title = label("LibraryHub | Управление читателями");
        title.Dock = DockStyle.Left;
        readercountlabel.Dock = DockStyle.Right;
        footer.Controls.Add(title);
        footer.Controls.Add(readercountlabel);
        addrow(page, footer, SizeType.Absolute, 30);
        Controls.Add(page);
    }

    private void loadreaders()
    {
        try
        {
            DataTable table = repository.getreaders(searchbox.Text);
            readerstable.DataSource = table;
            string[] hiddencolumns =
            {
                "Адрес",
                "Дата рождения",
                "Пол",
                "Место работы/учёбы",
                "Профессия"
            };
            foreach (string columnname in hiddencolumns)
            {
                if (readerstable.Columns.Contains(columnname))
                {
                    readerstable.Columns[columnname]!.Visible = false;
                }
            }
            if (readerstable.Columns.Contains("Код"))
            {
                readerstable.Columns["Код"]!.FillWeight = 15;
            }
            if (readerstable.Columns.Contains("ФИО"))
            {
                readerstable.Columns["ФИО"]!.FillWeight = 55;
            }
            if (readerstable.Columns.Contains("Телефон"))
            {
                readerstable.Columns["Телефон"]!.FillWeight = 30;
            }
            readerstable.ClearSelection();
            readercountlabel.Text = $"Найдено читателей: {table.Rows.Count}";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка загрузки читателей:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    // добавление нового читателя
    private void addreader(object? sender, EventArgs e)
    {
        using ReaderForm form = new ReaderForm();
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            loadreaders();
        }
    }

    // редактирование выбранного читателя
    private void editreader(object? sender, EventArgs e)
    {
        openselectedreader();
    }

    // открытие карточки выбранного читателя
    private void openselectedreader()
    {
        if (readerstable.CurrentRow == null || readerstable.CurrentRow.IsNewRow)
        {
            MessageBox.Show("Сначала выберите читателя в таблице.", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        int id = Convert.ToInt32(readerstable.CurrentRow.Cells["Код"].Value);
        openreader(id, false);
    }

    private void showreaderdetails(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;
        int id = Convert.ToInt32(readerstable.Rows[e.RowIndex].Cells["Код"].Value);
        openreader(id, true);
    }

    // из карточки тоже можно перейти к редактированию
    private void openreader(int id, bool viewonly)
    {
        using ReaderForm form = new ReaderForm(id, viewonly);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            loadreaders();
        }
    }

    private void deletereader(object? sender, EventArgs e)
    {
        if (readerstable.CurrentRow == null || readerstable.CurrentRow.IsNewRow)
        {
            MessageBox.Show("Сначала выберите читателя.", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        int id = Convert.ToInt32(readerstable.CurrentRow.Cells["Код"].Value);
        string name = readerstable.CurrentRow
            .Cells["ФИО"].Value?.ToString() ?? "";
        DialogResult answer = MessageBox.Show($"Удалить читателя «{name}»?\n\n" +
            "Это действие нельзя отменить.",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes)
            return;
        try
        {
            int deleted = repository.deletereader(id);
            if (deleted > 0)
            {
                MessageBox.Show("Читатель успешно удалён.", "LibraryHub", MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("Удаление невозможно.\n\n" + "Читатель не найден либо у него есть " +
                    "история выдачи книг или штрафы.\n\n" + "Для сохранения истории библиотеки " +
                    "такие записи не удаляются.",
                    "LibraryHub",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            loadreaders();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось удалить читателя:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

}
