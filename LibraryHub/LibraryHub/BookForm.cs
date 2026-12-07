using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public partial class BookForm : Form
{
    private readonly TextBox namebox = new TextBox();
    private readonly TextBox yearbox = new TextBox();
    private readonly ComboBox publisherbox = new ComboBox();
    private readonly ComboBox categorybox = new ComboBox();

    private readonly int? bookid;

    private readonly BookRepository repository = new BookRepository();

    public BookForm() : this(null)
    {
    }

    public BookForm(int? selectedbookid)
    {
        InitializeComponent();
        bookid = selectedbookid;
        Text = bookid.HasValue
            ? "LibraryHub — Редактировать книгу"
            : "LibraryHub — Добавить книгу";
        Size = new Size(520, 540);
        MinimumSize = new Size(520, 540);
        MaximumSize = new Size(520, 540);
        StartPosition = FormStartPosition.CenterParent;
        createinterface();
        loadlist(publisherbox, repository.getpublishers, "код_издательства", "Ошибка загрузки издательств:");
        loadlist(categorybox, repository.getcategories, "раздел_классификатора", "Ошибка загрузки классификатора:");
        if (bookid.HasValue)
        {
            loadbookdetails();
        }
    }

    private void createinterface()
    {
        TableLayoutPanel panel = layout();
        panel.Padding = new Padding(30, 24, 30, 24);
        Controls.Add(panel);
        addrow(panel, label(bookid.HasValue ? "Редактирование книги" : "Новая книга"));
        publisherbox.DropDownStyle = ComboBoxStyle.DropDownList;
        categorybox.DropDownStyle = ComboBoxStyle.DropDownList;
        addrow(panel, label("Название книги"));
        addrow(panel, namebox);
        addrow(panel, label("Год издания"));
        addrow(panel, yearbox);
        addrow(panel, label("Издательство"));
        addrow(panel, publisherbox);
        addrow(panel, label("Раздел классификатора"));
        addrow(panel, categorybox);
        Button save = button("Сохранить", savebook);
        Button cancel = button("Отмена");
        cancel.DialogResult = DialogResult.Cancel;
        addrow(panel, bar(save, cancel));
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void loadlist(ComboBox combo, Func<DataTable> load, string key, string error)
    {
        try
        {
            bindcombo(combo, load(), "наименование", key);
        }
        catch (Exception ex)
        {
            MessageBox.Show(error + "\n" + ex.Message);
        }
    }

    // при редактировании заполняем поля данными книги
    private void loadbookdetails()
    {
        try
        {
            DataTable details = repository.getbookdetails(bookid!.Value);
            if (details.Rows.Count == 0)
            {
                MessageBox.Show("Книга не найдена.", "LibraryHub",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DataRow book = details.Rows[0];
            namebox.Text = book["наименование"].ToString();
            yearbox.Text = book["год_издания"] == DBNull.Value
                    ? ""
                    : book["год_издания"].ToString();
            publisherbox.SelectedValue = book["код_издательства"];
            categorybox.SelectedValue = book["раздел_классификатора"];
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка загрузки книги:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    // проверяем поля и выбираем добавление или редактирование по коду книги
    private void savebook(object? sender, EventArgs e)
    {
        string name = namebox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Введите название книги.");
            return;
        }
        if (name.Length > 150)
        {
            MessageBox.Show("Название не должно превышать 150 символов.");
            return;
        }
        if (publisherbox.SelectedValue == null || categorybox.SelectedValue == null)
        {
            MessageBox.Show("Выберите издательство и раздел.");
            return;
        }
        int? year = null;
        if (!string.IsNullOrWhiteSpace(yearbox.Text))
        {
            if (!int.TryParse(yearbox.Text, out int value) || value < 1 || value > DateTime.Now.Year + 1)
            {
                MessageBox.Show("Укажите корректный год издания.");
                return;
            }
            year = value;
        }
        try
        {
            int affectedrows = repository.savebook(bookid, name, year,
                Convert.ToInt32(publisherbox.SelectedValue), categorybox.SelectedValue.ToString()!);
            if (affectedrows == 0)
            {
                MessageBox.Show("Запись не найдена. Изменения не сохранены.", "LibraryHub",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show(bookid.HasValue
                    ? "Книга успешно обновлена!"
                    : "Книга успешно добавлена!",
                "LibraryHub",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка сохранения книги:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
