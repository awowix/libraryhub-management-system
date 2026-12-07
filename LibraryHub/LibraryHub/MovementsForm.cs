using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public class MovementsForm : UserControl
{
    private readonly MovementRepository repository = new();
    private readonly TabControl tabs = new();

    private readonly TextBox readersearch = new();
    private readonly TextBox booksearch = new();
    private readonly TextBox returnsearch = new();
    private readonly TextBox journalsearch = new();

    private readonly Label readerinfo = new();
    private readonly Label bookinfo = new();
    private readonly Label readerstats = new();
    private readonly Label warning = new();
    private readonly Label issuedate = new();
    private readonly Label duedate = new();
    private readonly Label returninfo = new();
    private readonly Label returndate = new();

    private readonly ComboBox shelves = new();
    private readonly ComboBox librarians = new();
    private readonly ComboBox finelibrarians = new();
    private readonly ComboBox journalstatus = new();

    private readonly NumericUpDown days = new() { Minimum = 1, Maximum = 30, Value = 14 };

    private readonly NumericUpDown fine = new()
    {
        Minimum = 0,
        Maximum = 922337203685477.58m,
        DecimalPlaces = 2,
        ThousandsSeparator = true
    };

    private readonly Button issuebutton = new() { Text = "Оформить выдачу", AutoSize = true, Enabled = false };

    private readonly Button returnbutton = new() { Text = "Подтвердить возврат", AutoSize = true, Enabled = false };

    private readonly DataGridView loans = grid();
    private readonly DataGridView journal = grid();
    private int readerid;
    private int bookid;
    private int movementid;
    private int borrowed;
    private int overdue;
    private DateTime serverdate;
    private string selectedbook = "";

    public MovementsForm()
    {
        Dock = DockStyle.Fill;
        tabs.Dock = DockStyle.Fill;
        Controls.Add(tabs);
        buildissuepage();
        buildreturnpage();
        buildjournalpage();
        tabs.SelectedIndexChanged += tabchanged;
        runmovement(loadinitialdata);
    }

    private void tabchanged(object? sender, EventArgs e)
    {
        runmovement(loadtab);
    }

    private void loadtab()
    {
        switch (tabs.SelectedIndex)
        {
            case 0:
                refreshissuedate();
                break;
            case 1:
                refreshreturndate();
                break;
            case 2:
                loadjournal();
                break;
        }
    }

    private void loadinitialdata()
    {
        loadlibrarians();
        resetissue();
        resetreturn();
    }
    // выдача книг

    private void buildissuepage()
    {
        TableLayoutPanel layout = createpage("Выдача", 2);
        TableLayoutPanel readerpanel = LibraryUi.layout();
        TableLayoutPanel bookpanel = LibraryUi.layout();
        readersearch.PlaceholderText = "ФИО, телефон или код читателя";
        booksearch.PlaceholderText = "Название, автор или код книги";
        addrow(readerpanel, readersearch);
        bindsearch(readerpanel, readersearch, repository.findreaders, selectreader);
        addrow(readerpanel, readerinfo);
        addrow(readerpanel, readerstats);
        addrow(readerpanel, warning);
        addrow(bookpanel, booksearch);
        bindsearch(bookpanel, booksearch, repository.findbooks, selectbook);
        addrow(bookpanel, bookinfo);
        int row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(group("Читатель", readerpanel), 0, row);
        layout.Controls.Add(group("Книга", bookpanel), 1, row);
        TableLayoutPanel fields = createfields();
        shelves.DropDownStyle = ComboBoxStyle.DropDownList;
        addfield(fields, "Дата выдачи:", issuedate);
        addfield(fields, "Срок выдачи (дней):", days);
        addfield(fields, "Вернуть до:", duedate);
        addfield(fields, "Стеллаж:", shelves);
        addfield(fields, "Библиотекарь:", librarians);
        addrow(fields, bar(issuebutton, createbutton("Очистить", resetissue)), span: 2);
        addrow(layout, group("Оформление выдачи", fields), span: 2);
        TableLayoutPanel loanpanel = LibraryUi.layout();
        addrow(loanpanel, bar(createbutton("Вернуть выбранную книгу", selectloan)));
        addfillrow(loanpanel, loans);
        addfillrow(layout, group("Книги на руках", loanpanel), 2);
        days.ValueChanged += (s, e) => updateduedate();
        shelves.SelectedIndexChanged += (s, e) => updateissuebutton();
        librarians.SelectedIndexChanged += (s, e) => updateissuebutton();
        issuebutton.Click += (s, e) => runmovement(issuebook);
    }

    private void selectreader(DataRow row)
    {
        readerid = Convert.ToInt32(row["id"]);
        readerinfo.Text = $"{row["name"]}\n" + $"Код: {readerid}\n" + $"Телефон: {row["phone"]}";
        loadreaderloans();
    }

    private void selectbook(DataRow row)
    {
        bookid = Convert.ToInt32(row["id"]);
        selectedbook = $"{row["name"]}\n" + $"Автор: {row["author"]}\n" + $"Код: {bookid}";
        loadshelves();
    }

    private void loadreaderloans()
    {
        DataRow row = repository.getreadersummary(readerid).Rows[0];
        borrowed = Convert.ToInt32(row["на_руках"]);
        overdue = Convert.ToInt32(row["просрочено"]);
        readerstats.Text = $"На руках: {borrowed} из 5\n" + $"Просрочено: {overdue}";
        warning.Text = overdue > 0
            ? "Есть просроченные книги."
            : borrowed >= 5
                ? "Достигнут лимит выдачи."
                : "";
        loadgrid(loans, repository.getreaderloans(readerid));
        hidecolumn(loans, "Читатель");
        hidecolumn(loans, "Дата возврата");
        updateissuebutton();
    }

    private void loadshelves()
    {
        DataTable data = repository.getavailableshelves(bookid);
        bindcombo(shelves, data, "описание", "код_стеллажа");
        shelves.Enabled = data.Rows.Count > 0;
        int total = 0;
        foreach (DataRow row in data.Rows)
            total += Convert.ToInt32(row["доступное_кол_во"]);
        bookinfo.Text = selectedbook + $"\nДоступно: {total} экз.";
        updateissuebutton();
    }

    private void loadlibrarians()
    {
        DataTable data = Database.getlibrarians();
        librarians.DropDownStyle = ComboBoxStyle.DropDownList;
        finelibrarians.DropDownStyle = ComboBoxStyle.DropDownList;
        bindcombo(librarians, data, "ФИО", "код_библиотекаря");
        bindcombo(finelibrarians, data.Copy(), "ФИО", "код_библиотекаря");
    }

    private void refreshissuedate()
    {
        serverdate = Database.getserverdate();
        issuedate.Text = serverdate.ToString("dd.MM.yyyy");
        updateduedate();
    }

    private void updateduedate()
    {
        duedate.Text = serverdate.AddDays((int)days.Value)
            .ToString("dd.MM.yyyy");
    }

    private void updateissuebutton()
    {
        issuebutton.Enabled = readerid > 0 && bookid > 0 && borrowed < 5 && overdue == 0 &&
            shelves.SelectedValue is int && librarians.SelectedValue is int;
    }

    // проверяем выбраны ли библиотекарь и стеллаж перед выдачей
    private void issuebook()
    {
        if (!issuebutton.Enabled)
            return;
        if (librarians.SelectedValue is not int librarianid || shelves.SelectedValue is not int shelfid)
            return;
        refreshissuedate();
        repository.issuebook(bookid, readerid, librarianid, shelfid, (int)days.Value);
        MessageBox.Show("Книга успешно выдана.");
        resetbook();
        loadreaderloans();
    }

    private void resetbook()
    {
        bookid = 0;
        selectedbook = "";
        booksearch.Clear();
        bookinfo.Text = "Книга не выбрана";
        shelves.DataSource = null;
        shelves.Enabled = false;
        updateissuebutton();
    }

    private void resetissue()
    {
        readerid = 0;
        borrowed = 0;
        overdue = 0;
        readersearch.Clear();
        readerinfo.Text = "Читатель не выбран";
        readerstats.Text = "";
        warning.Text = "";
        loans.DataSource = null;
        librarians.SelectedIndex = -1;
        days.Value = 14;
        resetbook();
        refreshissuedate();
    }

    private void selectloan()
    {
        if (loans.SelectedRows.Count == 0)
        {
            MessageBox.Show("Выберите книгу в таблице.");
            return;
        }
        int id = Convert.ToInt32(loans.SelectedRows[0].Cells["Код выдачи"].Value);
        tabs.SelectedIndex = 1;
        selectreturn(id);
    }

    // возврат книг

    private void buildreturnpage()
    {
        TableLayoutPanel layout = createpage("Возврат");
        returnsearch.PlaceholderText = "Читатель, книга, автор или код выдачи";
        addrow(layout, returnsearch);
        bindsearch(layout, returnsearch, text => repository.findreturns(text),
            row => selectreturn(Convert.ToInt32(row["Код выдачи"])));
        TableLayoutPanel details = LibraryUi.layout();
        addrow(details, returninfo);
        addrow(layout, group("Информация о выдаче", details));
        TableLayoutPanel fields = createfields();
        addfield(fields, "Дата возврата:", returndate);
        addfield(fields, "Сумма штрафа (₸):", fine);
        addfield(fields, "Библиотекарь штрафа:", finelibrarians);
        addrow(fields, label("Если штраф не начисляется, оставьте сумму 0."), span: 2);
        addrow(layout, group("Оформление возврата", fields));
        addrow(layout, bar(returnbutton, createbutton("Очистить", resetreturn)));
        fine.ValueChanged += (s, e) => updatereturnbutton();
        fine.TextChanged += (s, e) => updatereturnbutton();
        finelibrarians.SelectedIndexChanged += (s, e) => updatereturnbutton();
        returnbutton.Click += (s, e) => runmovement(returnbook);
    }

    private void selectreturn(int id)
    {
        resetreturn();
        DataTable data = repository.findreturns("", id);
        if (data.Rows.Count == 0)
        {
            MessageBox.Show("Активная выдача не найдена.");
            return;
        }
        DataRow row = data.Rows[0];
        returninfo.Text = $"Код выдачи: {id}\n" + $"Читатель: {row["Читатель"]}\n" +
            $"Книга: {row["Книга"]}\n" + $"Библиотекарь выдачи: {row["Библиотекарь"]}\n" +
            $"Дата выдачи: {row["Дата выдачи"]:dd.MM.yyyy}\n" +
            $"Вернуть до: {row["Вернуть до"]:dd.MM.yyyy}\n" + $"Статус: {row["Статус"]}\n" +
            $"Дней просрочки: {row["Дней просрочки"]}\n" + $"Место хранения: {row["Место хранения"]}";
        if (row["Место хранения"] == DBNull.Value)
        {
            MessageBox.Show("Для выдачи не указано место хранения.");
            return;
        }
        movementid = id;
        refreshreturndate();
        updatereturnbutton();
    }

    private void refreshreturndate()
    {
        returndate.Text = Database.getserverdate()
            .ToString("dd.MM.yyyy");
    }

    private bool trygetfine(out decimal amount)
    {
        return decimal.TryParse(fine.Text, out amount) && amount >= fine.Minimum
            && amount <= fine.Maximum && decimal.Round(amount, 2) == amount;
    }

    private void updatereturnbutton()
    {
        bool validamount = trygetfine(out decimal amount);
        bool hasfine = validamount && amount > 0;
        fine.Enabled = movementid > 0;
        finelibrarians.Enabled = movementid > 0 && hasfine;
        returnbutton.Enabled = movementid > 0 && validamount &&
            (!hasfine || finelibrarians.SelectedValue is int);
    }

    private void returnbook()
    {
        if (movementid == 0)
            return;
        if (!trygetfine(out decimal amount))
        {
            MessageBox.Show("Введите корректную сумму штрафа.");
            return;
        }
        int librarianid = 0;
        if (amount > 0)
        {
            if (finelibrarians.SelectedValue is not int id)
            {
                MessageBox.Show("Выберите библиотекаря.");
                return;
            }
            librarianid = id;
        }
        refreshreturndate();
        string message = amount > 0
            ? $"Подтвердить возврат и штраф {amount:N2} ₸?"
            : "Подтвердить возврат книги без штрафа?";
        if (MessageBox.Show(message, "Возврат", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }
        repository.returnbook(movementid, librarianid, amount);
        MessageBox.Show(amount > 0
            ? "Книга возвращена. Штраф начислен."
            : "Книга успешно возвращена.");
        resetreturn();
        if (readerid > 0)
            loadreaderloans();
        if (bookid > 0)
            loadshelves();
    }

    private void resetreturn()
    {
        movementid = 0;
        returnsearch.Clear();
        returninfo.Text = "Выдача не выбрана";
        fine.Value = 0;
        fine.Text = 0m.ToString("F2");
        finelibrarians.SelectedIndex = -1;
        updatereturnbutton();
        refreshreturndate();
    }

    // журнал операций

    private void buildjournalpage()
    {
        TableLayoutPanel layout = createpage("Журнал операций");
        journalsearch.PlaceholderText = "Книга, читатель, библиотекарь или код выдачи";
        journalstatus.DropDownStyle = ComboBoxStyle.DropDownList;
        journalstatus.Items.AddRange(new object[]
        {
            "Все",
            "На руках",
            "Просрочена",
            "Возвращена"
        });
        journalstatus.SelectedIndex = 0;
        addrow(layout, journalsearch);
        addrow(layout, bar(new Label
            {
                Text = "Статус:",
                AutoSize = true,
                Margin = new Padding(3, 7, 3, 3)
            },
            journalstatus,
            createbutton("Обновить", loadjournal)));
        addfillrow(layout, journal);
        journalsearch.TextChanged += (s, e) => runmovement(loadjournal);
        journalstatus.SelectedIndexChanged += (s, e) => runmovement(loadjournal);
    }

    private void loadjournal()
    {
        string status = journalstatus.SelectedItem?.ToString() ?? "Все";
        loadgrid(journal, repository.searchmovements(journalsearch.Text, status));
    }

    // динамический поиск

    // даем закончить ввод и только потом ищем совпадения
    private void bindsearch(TableLayoutPanel panel, TextBox input,
        Func<string, DataTable> search, Action<DataRow> select)
    {
        ListBox results = new ListBox
        {
            DisplayMember = "display",
            IntegralHeight = false,
            HorizontalScrollbar = true,
            Visible = false
        };
        addrow(panel, results, SizeType.Absolute);
        RowStyle row = panel.RowStyles[panel.RowCount - 1];
        System.Windows.Forms.Timer timer = new() { Interval = 250 };
        void hide()
        {
            timer.Stop();
            results.Visible = false;
            row.Height = 0;
            panel.PerformLayout();
        }
        void choose()
        {
            if (results.SelectedItem is not DataRowView item)
                return;
            DataRow selected = item.Row;
            hide();
            input.Clear();
            runmovement(() => select(selected));
        }
        void changed(object? sender, EventArgs e)
        {
            hide();
            if (!string.IsNullOrWhiteSpace(input.Text))
                timer.Start();
        }
        void show()
        {
            DataTable data = search(input.Text.Trim());
            results.DataSource = data;
            results.SelectedIndex = -1;
            if (data.Rows.Count == 0)
                return;
            row.Height = Math.Min(data.Rows.Count, 5) * results.ItemHeight + 8;
            results.Visible = true;
            panel.PerformLayout();
        }
        void tick(object? sender, EventArgs e)
        {
            timer.Stop();
            runmovement(show);
        }

        // стрелки меняют выбор, enter выбирает строку, escape закрывает список
        void keydown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                hide();
                if (sender == results)
                    input.Focus();
            }
            else if (!results.Visible)
                return;
            else if (e.KeyCode == Keys.Enter)
                choose();
            else if (sender == input && e.KeyCode == Keys.Down)
                results.SelectedIndex = Math.Min(results.SelectedIndex + 1, results.Items.Count - 1);
            else if (sender == input && e.KeyCode == Keys.Up)
                results.SelectedIndex = Math.Max(results.SelectedIndex - 1, 0);
            else
                return;
            e.SuppressKeyPress = true;
        }
        void clicked(object? sender, MouseEventArgs e)
        {
            int index = results.IndexFromPoint(e.Location);
            if (index < 0)
                return;
            results.SelectedIndex = index;
            choose();
        }
        input.TextChanged += changed;
        input.KeyDown += keydown;
        results.KeyDown += keydown;
        results.MouseClick += clicked;
        timer.Tick += tick;
        input.Disposed += (sender, e) => timer.Dispose();
    }

    // общие методы интерфейса

    private TableLayoutPanel createpage(string title, int columns = 1)
    {
        TabPage page = new TabPage(title);
        TableLayoutPanel layout = LibraryUi.layout(columns);
        layout.Padding = new Padding(6);
        layout.AutoScroll = true;
        page.Controls.Add(layout);
        tabs.TabPages.Add(page);
        return layout;
    }

    private static TableLayoutPanel createfields()
    {
        TableLayoutPanel layout = LibraryUi.layout(2);
        layout.ColumnStyles.Clear();
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return layout;
    }

    private static GroupBox group(string title, Control content)
    {
        GroupBox box = new GroupBox { Text = title, Dock = DockStyle.Fill, AutoSize = true };
        content.AutoSize = true;
        box.Controls.Add(content);
        return box;
    }

    private static void addfillrow(TableLayoutPanel panel, Control control, int span = 1)
    {
        control.MinimumSize = new Size(0, 160);
        addrow(panel, control, SizeType.Percent, 100, span);
    }

    private static void addfield(TableLayoutPanel panel, string title, Control control)
    {
        control.Anchor = AnchorStyles.Left;
        if (control is NumericUpDown)
            control.Width = 160;
        else if (control is ComboBox)
        {
            control.Width = 350;
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            control.MaximumSize = new Size(350, 0);
        }
        else if (control is Label value)
            value.AutoSize = true;
        addpair(panel, title, control);
    }

    private static Button createbutton(string text, Action action)
    {
        return button(text, (sender, e) => runmovement(action));
    }

    private static DataGridView grid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
    }

    private static void loadgrid(DataGridView grid, DataTable data)
    {
        grid.DataSource = data;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.MinimumWidth = 75;
            column.DefaultCellStyle.NullValue = "—";
            if (column.ValueType == typeof(DateTime))
            {
                column.DefaultCellStyle.Format = "dd.MM.yyyy";
            }
            if (column.Name == "Код выдачи")
            {
                column.HeaderText = "№";
                column.FillWeight = 45;
            }
        }
        grid.ClearSelection();
    }

    private static void hidecolumn(DataGridView grid, string name)
    {
        if (grid.Columns.Contains(name))
            grid.Columns[name].Visible = false;
    }

    private static void runmovement(Action action)
    {
        run(action, title: "LibraryHub");
    }
}
