using System.Data;
using Microsoft.Data.SqlClient;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public partial class Form1 : Form
{
    private readonly DataGridView bookstable = grid();
    private readonly TextBox searchbox = new TextBox();
    private readonly BookRepository repository = new BookRepository();

    private readonly Panel contentpanel = new Panel();
    private readonly FlowLayoutPanel sidebarmenu = new FlowLayoutPanel();

    private Panel? bookspage;
    private Button? activemenubutton;

    public Form1()
    {
        InitializeComponent();
        Text = "LibraryHub — Система управления библиотекой";
        Size = new Size(1350, 750);
        MinimumSize = new Size(1050, 600);
        StartPosition = FormStartPosition.CenterScreen;
        createinterface();
        loadbooks();
    }

    private void createinterface()
    {
        TableLayoutPanel main = layout(2);
        main.ColumnStyles.Clear();
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.Controls.Add(createsidebar(), 0, 0);
        contentpanel.Dock = DockStyle.Fill;
        contentpanel.Padding = new Padding(25);
        main.Controls.Add(contentpanel, 1, 0);
        Controls.Add(main);
        createbookspage();
        showpage(new MovementsForm());
    }

    private Control createsidebar()
    {
        TableLayoutPanel panel = layout();
        panel.Padding = new Padding(15);
        Label title = label("LibraryHub");
        title.TextAlign = ContentAlignment.MiddleCenter;
        addrow(panel, title, SizeType.Absolute, 75);
        sidebarmenu.FlowDirection = FlowDirection.TopDown;
        sidebarmenu.WrapContents = false;
        sidebarmenu.AutoScroll = true;
        sidebarmenu.Margin = Padding.Empty;
        addrow(panel, sidebarmenu, SizeType.Percent, 100);
        addmenuheader("Библиотека");
        addmenubutton("Каталог книг", showbookspage);
        addmenubutton("Читатели", () => showpage(new ReadersForm()));
        addmenubutton("Книжный фонд", () => showpage(new StockForm()));
        setactivemenu(addmenubutton("Обслуживание", () => showpage(new MovementsForm())));
        addmenubutton("Штрафы", () => showpage(new FinesForm()));
        addmenuheader("Управление");
        addmenubutton("Отчёты", () => showpage(new ReportsForm()));
        Button profile = button("Мой профиль", openprofile);
        profile.Margin = new Padding(0, 15, 0, 0);
        addrow(panel, profile, SizeType.Absolute, 75);
        return panel;
    }

    private void openprofile(object? sender, EventArgs e)
    {
        setactivemenu(null);
        showplaceholderpage("Мой профиль");
    }

    private void addmenuheader(string text)
    {
        Label header = new Label();
        header.Text = text.ToUpper();
        header.Size = new Size(185, 30);
        header.TextAlign = ContentAlignment.BottomLeft;
        header.Margin = new Padding(12, 10, 0, 8);
        sidebarmenu.Controls.Add(header);
    }

    private Button addmenubutton(string text, Action openpage)
    {
        Button button = new Button();
        button.Text = text;
        button.Size = new Size(195, 43);
        button.Margin = new Padding(0, 0, 0, 7);
        button.TextAlign = ContentAlignment.MiddleLeft;
        button.Padding = new Padding(12, 0, 0, 0);
        button.Click += (sender, e) =>
        {
            setactivemenu(button);
            openpage();
        };
        sidebarmenu.Controls.Add(button);
        return button;
    }

    // при смене раздела освобождаем старую страницу, а каталог держим открытым
    private void showpage(Control page)
    {
        while (contentpanel.Controls.Count > 0)
        {
            Control oldpage = contentpanel.Controls[0];
            contentpanel.Controls.Remove(oldpage);
            if (oldpage != bookspage)
                oldpage.Dispose();
        }
        page.Dock = DockStyle.Fill;
        contentpanel.Controls.Add(page);
    }

    private void setactivemenu(Button? button)
    {
        if (activemenubutton != null)
            activemenubutton.NotifyDefault(false);
        activemenubutton = button;
        if (activemenubutton != null)
            activemenubutton.NotifyDefault(true);
    }

    private void createbookspage()
    {
        bookspage = new Panel { Dock = DockStyle.Fill };
        TableLayoutPanel page = layout();
        bookspage.Controls.Add(page);
        addrow(page, label("Каталог книг"));
        searchbox.Width = 300;
        searchbox.PlaceholderText = "Введите название...";
        searchbox.TextChanged += (sender, e) => loadbooks();
        addrow(page, bar(label("Поиск книги"), searchbox, button("Обновить", (sender, e) => loadbooks())));
        addrow(page, bar(button("+ Добавить книгу", addbook), button("Редактировать", editbook),
            button("Удалить", deletebook)));
        bookstable.AllowUserToResizeRows = false;
        addrow(page, bookstable, SizeType.Percent, 100);
        addrow(page, label("LibraryHub | Система управления библиотекой"));
    }

    private void showbookspage()
    {
        if (bookspage != null)
        {
            showpage(bookspage);
        }
    }

    private void showplaceholderpage(string section)
    {
        Panel page = new Panel();
        page.Dock = DockStyle.Fill;
        Label title = new Label();
        title.Text = section;
        title.Dock = DockStyle.Top;
        title.Height = 80;
        title.TextAlign = ContentAlignment.MiddleLeft;
        Label description = new Label();
        description.Text = $"Раздел «{section}» находится в разработке.";
        description.Dock = DockStyle.Top;
        description.Height = 55;
        page.Controls.Add(description);
        page.Controls.Add(title);
        showpage(page);
    }

    private void addbook(object? sender, EventArgs e)
    {
        using BookForm form = new BookForm();
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            loadbooks();
        }
    }

    private void editbook(object? sender, EventArgs e)
    {
        if (bookstable.SelectedRows.Count == 0)
        {
            MessageBox.Show("Сначала выберите книгу в таблице.", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        DataGridViewRow row = bookstable.SelectedRows[0];
        int bookid = Convert.ToInt32(row.Cells["Код книги"].Value);
        using BookForm form = new BookForm(bookid);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            loadbooks();
        }
    }

    private void deletebook(object? sender, EventArgs e)
    {
        if (bookstable.SelectedRows.Count == 0)
        {
            MessageBox.Show("Сначала выберите книгу в таблице.", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }
        DataGridViewRow row = bookstable.SelectedRows[0];
        int bookid = Convert.ToInt32(row.Cells["Код книги"].Value);
        string bookname = row.Cells["Название книги"].Value?.ToString() ?? "";
        DialogResult result = MessageBox.Show($"Вы действительно хотите удалить книгу «{bookname}»?",
            "Подтверждение удаления",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
            return;
        try
        {
            int affectedrows = repository.deletebook(bookid);
            if (affectedrows == 0)
            {
                MessageBox.Show("Книга не найдена. Возможно, она уже удалена.", "LibraryHub",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                loadbooks();
                return;
            }
            MessageBox.Show("Книга успешно удалена!", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            loadbooks();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            MessageBox.Show("Нельзя удалить книгу, поскольку она связана " + "с другими записями библиотеки.",
                "Удаление невозможно",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка удаления книги:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    // при вводе текста сразу обновляем результаты поиска
    private void loadbooks()
    {
        try
        {
            DataTable table = repository.getbooks(searchbox.Text);
            bookstable.DataSource = table;
            bookstable.ClearSelection();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка загрузки книг:\n" + ex.Message, "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
