using System.Data;
using System.Globalization;
using static LibraryHub.LibraryUi;
using Timer = System.Windows.Forms.Timer;

namespace LibraryHub;

public partial class FinesForm : UserControl
{
    private const decimal maxamount = 1_000_000m;
    private const int pagesize = 50;
    private const string searchhint = "Введите ФИО, телефон или код читателя";
    private const string overduetitle = "Просроченные выдачи читателя";
    private const string historytitle = "История штрафов читателя";

    private readonly FineRepository repository = new();
    private readonly TabControl tabs = new();
    private readonly TextBox readersearch = new() { Width = 450, PlaceholderText = "ФИО, телефон или код читателя" };
    private readonly TextBox amountbox = new() { PlaceholderText = "0,00" };
    private readonly ComboBox librarians = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DataGridView readergrid = finegrid();
    private readonly DataGridView overduegrid = finegrid();
    private readonly DataGridView historygrid = finegrid();
    private readonly Label readerinfo = label("");
    private readonly Label overduecaption = label(overduetitle);
    private readonly Label historycaption = label(historytitle);
    private readonly Label finedate = label("");
    private readonly Button addbutton = button("Начислить штраф");
    private readonly Timer readertimer = new() { Interval = 250 };
    private int readerid;
    private string readername = "";

    private readonly TextBox journalsearch = new() { PlaceholderText = "ФИО, телефон или код" };
    private readonly ComboBox journallibrarians = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker datefrom = datepicker();
    private readonly DateTimePicker dateto = datepicker();
    private readonly DataGridView journalgrid = finegrid();
    private readonly Label journalcount = label("");
    private readonly Label journaltotal = label("");
    private readonly Label pagelabel = label("Страница 1 из 1");
    private readonly Button previousbutton = new() { Text = "Назад", AutoSize = true, Enabled = false };
    private readonly Button nextbutton = new() { Text = "Далее", AutoSize = true, Enabled = false };
    private readonly Timer journaltimer = new() { Interval = 250 };
    private long currentpage = 1;
    private long totalpages = 1;
    private bool changingfilters;

    public FinesForm()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        buildpages();
        readersearch.TextChanged += readertextchanged;
        readersearch.KeyDown += readersearchkeydown;
        readergrid.CellClick += (sender, e) =>
        {
            if (e.RowIndex >= 0)
                pickreader(readergrid.Rows[e.RowIndex]);
        };
        readergrid.KeyDown += readergridkeydown;
        readertimer.Tick += (sender, e) => run(searchreaders, MessageBoxIcon.Error);
        amountbox.TextChanged += (sender, e) => updateaddbutton();
        librarians.SelectedIndexChanged += (sender, e) => updateaddbutton();
        addbutton.Click += (sender, e) => run(addfine, MessageBoxIcon.Error);
        journalsearch.TextChanged += filterschanged;
        journallibrarians.SelectedIndexChanged += filterschanged;
        datefrom.ValueChanged += filterschanged;
        dateto.ValueChanged += filterschanged;
        journalsearch.KeyDown += journalkeydown;
        journaltimer.Tick += (sender, e) => run(loadjournal, MessageBoxIcon.Error);
        previousbutton.Click += (sender, e) => run(() => turnpage(-1), MessageBoxIcon.Error);
        nextbutton.Click += (sender, e) => run(() => turnpage(1), MessageBoxIcon.Error);
        tabs.SelectedIndexChanged += (sender, e) => run(tabchanged, MessageBoxIcon.Error);
        Disposed += disposetimers;
        run(initialize, MessageBoxIcon.Error);
    }

    private void buildpages()
    {
        TableLayoutPanel main = layout();
        addrow(main, label("Штрафы"));
        addrow(main, tabs, SizeType.Percent, 100);
        Controls.Add(main);
        TableLayoutPanel addpage = tab(tabs, "Начисление штрафа", 8);
        addrow(addpage, label("Поиск читателя"));
        addrow(addpage, bar(readersearch));
        addrow(addpage, readergrid, SizeType.Absolute, 104);
        addrow(addpage, readerinfo);
        Button clear = button("Очистить", (sender, e) => run(clearaddpage, MessageBoxIcon.Error));
        addrow(addpage, bar(field("Дата начисления", finedate), field("Сумма, ₸", amountbox, 130),
            field("Библиотекарь", librarians, 260), field(" ", addbutton), field(" ", clear)));
        addrow(addpage, overduecaption);
        addrow(addpage, overduegrid, SizeType.Percent, 55);
        addrow(addpage, historycaption);
        addrow(addpage, historygrid, SizeType.Percent, 45);

        TableLayoutPanel journal = tab(tabs, "Журнал штрафов", 8);
        addrow(journal, bar(field("Поиск читателя", journalsearch, 280), field("Библиотекарь", journallibrarians, 240),
            field("Дата с", datefrom, 150), field("Дата по", dateto, 150)));
        addrow(journal, bar(button("Применить", (sender, e) => run(applyfilters, MessageBoxIcon.Error)),
            button("Сбросить", (sender, e) => run(resetjournal, MessageBoxIcon.Error)),
            button("Обновить", (sender, e) => run(loadjournal, MessageBoxIcon.Error))));
        addrow(journal, journalgrid, SizeType.Percent, 100);
        addrow(journal, bar(previousbutton, pagelabel, nextbutton));
        TableLayoutPanel summary = layout(2);
        summary.ColumnStyles.Clear();
        summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        summary.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        summary.Controls.Add(journalcount, 0, 0);
        summary.Controls.Add(journaltotal, 1, 0);
        addrow(journal, summary);
    }

    private void initialize()
    {
        changingfilters = true;
        try
        {
            DataTable data = Database.getlibrarians();
            bindcombo(librarians, data, "ФИО", "код_библиотекаря");
            DataTable withall = data.Copy();
            addall(withall, "код_библиотекаря", "ФИО", "Все библиотекари");
            bindcombo(journallibrarians, withall, "ФИО", "код_библиотекаря");
            clearaddpage();
            resetfilters(true);
        }
        finally
        {
            changingfilters = false;
        }
    }

    // новый поиск снимает выбор читателя и очищает поля начисления
    private void readertextchanged(object? sender, EventArgs e)
    {
        readertimer.Stop();
        clearreader();
        clearamount();
        setgriddata(readergrid, null, searchhint);
        if (!string.IsNullOrWhiteSpace(readersearch.Text))
            readertimer.Start();
    }

    private void readersearchkeydown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            if (readertimer.Enabled)
                run(searchreaders, MessageBoxIcon.Error);
        }
        else if (e.KeyCode == Keys.Down && readergrid.Rows.Count > 0)
        {
            e.SuppressKeyPress = true;
            readergrid.Focus();
            readergrid.CurrentCell = readergrid.Rows[0].Cells[0];
            readergrid.Rows[0].Selected = true;
        }
    }

    private void readergridkeydown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && readergrid.CurrentRow?.DataBoundItem is DataRowView)
        {
            e.SuppressKeyPress = true;
            pickreader(readergrid.CurrentRow);
        }
    }

    private void pickreader(DataGridViewRow row)
    {
        if (row.DataBoundItem is DataRowView item)
            run(() => selectreader(item.Row), MessageBoxIcon.Error);
    }

    private void searchreaders()
    {
        readertimer.Stop();
        string text = readersearch.Text.Trim();
        clearreader();
        if (text.Length == 0)
        {
            setgriddata(readergrid, null, searchhint);
            return;
        }
        DataTable found = repository.findreaders(text).DefaultView.ToTable(false, "код_читателя", "ФИО", "телефон");
        found.Columns[0].ColumnName = "Код";
        found.Columns[1].ColumnName = "Читатель";
        found.Columns[2].ColumnName = "Телефон";
        setgriddata(readergrid, found, "Читатели не найдены.");
        readerinfo.Text = found.Rows.Count == 0 ? "Читатели не найдены"
            : $"Показано читателей: {found.Rows.Count}. Выберите нужного в списке.";
    }

    private void selectreader(DataRow row)
    {
        readertimer.Stop();
        int selectedid = Convert.ToInt32(row["Код"]);
        if (readerid != selectedid)
            clearamount();
        readerid = selectedid;
        readername = Convert.ToString(row["Читатель"]) ?? "";
        string phone = Convert.ToString(row["Телефон"]) ?? "";
        if (string.IsNullOrWhiteSpace(phone))
            phone = "не указан";
        readerinfo.Text = $"Читатель: {readername}   |   Код: {readerid}   |   Телефон: {phone}";
        addbutton.Enabled = false;
        loadreaderdata();
        updateaddbutton();
    }

    private void clearreader()
    {
        readerid = 0;
        readername = "";
        addbutton.Enabled = false;
        readerinfo.Text = "Читатель не выбран";
        overduecaption.Text = overduetitle;
        historycaption.Text = historytitle;
        setgriddata(overduegrid, null, "Выберите читателя для просмотра просрочек");
        setgriddata(historygrid, null, "Выберите читателя для просмотра истории штрафов");
    }

    // показываем и активные просрочки, и возвраты с опозданием
    private void loadreaderdata()
    {
        DataTable overdue = repository.getoverdueloans(readerid);
        setgriddata(overduegrid, overdue, "Просроченных выдач нет. "
            + "Штраф можно начислить и без просрочки (например, за потерю или повреждение книги).");
        overduecaption.Text = overdue.Rows.Count == 0 ? overduetitle : $"{overduetitle}: {overdue.Rows.Count}";
        DataTable history = repository.getreaderfines(readerid);
        setgriddata(historygrid, history, "Начислений нет");
        decimal total = 0m;
        foreach (DataRow row in history.Rows)
        {
            if (!row.IsNull("Сумма, ₸"))
                total += (decimal)row["Сумма, ₸"];
        }
        historycaption.Text = history.Rows.Count == 0 ? historytitle
            : $"{historytitle}: начислений {history.Rows.Count}, всего {total:N2} ₸";
    }

    private void addfine()
    {
        if (readerid <= 0)
            return;
        if (!tryparseamount(out decimal amount))
        {
            warn($"Введите сумму штрафа: число больше 0, не более {maxamount:N0}, не больше двух знаков после запятой.",
                amountbox);
            return;
        }
        if (librarians.SelectedValue is not int librarianid || librarianid <= 0)
        {
            warn("Выберите ответственного библиотекаря.", librarians);
            return;
        }
        refreshdate();
        string message = $"Читатель: {readername} (код {readerid})\nСумма: {amount:N2} ₸\n"
            + $"Библиотекарь: {librarians.Text}\nДата начисления: {finedate.Text}\n\n"
            + "Перед подтверждением проверьте историю штрафов читателя.\nПодтвердить начисление?";
        if (MessageBox.Show(message, "Подтверждение", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        repository.addfine(readerid, librarianid, amount);
        clearamount();
        loadreaderdata();
        updateaddbutton();
        MessageBox.Show("Штраф начислен.", "Штрафы", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private bool tryparseamount(out decimal amount)
    {
        string text = amountbox.Text.Replace(" ", "").Replace("\u00A0", "").Replace(',', '.');
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)
            && amount > 0 && amount <= maxamount && Math.Round(amount, 2) == amount;
    }

    private void updateaddbutton()
    {
        addbutton.Enabled = readerid > 0 && librarians.SelectedValue is int id && id > 0 && tryparseamount(out _);
    }

    private void clearamount()
    {
        amountbox.Clear();
        librarians.SelectedIndex = -1;
    }

    private void clearaddpage()
    {
        if (readersearch.Text.Length == 0)
            readertextchanged(readersearch, EventArgs.Empty);
        else
            readersearch.Clear();
        refreshdate();
    }

    private void refreshdate()
    {
        finedate.Text = Database.getserverdate().ToString("dd.MM.yyyy");
    }

    private void filterschanged(object? sender, EventArgs e)
    {
        if (changingfilters || tabs.SelectedIndex != 1)
            return;
        currentpage = 1;
        enablepages(false, false);
        journaltimer.Stop();
        journaltimer.Start();
    }

    private void journalkeydown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            run(applyfilters, MessageBoxIcon.Error);
        }
    }

    private void applyfilters()
    {
        currentpage = 1;
        loadjournal();
    }

    private void turnpage(int step)
    {
        long page = currentpage + step;
        if (page < 1 || page > totalpages)
            return;
        currentpage = page;
        loadjournal();
    }

    // сумму и количество считаем по всему журналу, а загружаем одну страницу
    private void loadjournal()
    {
        journaltimer.Stop();
        enablepages(false, false);
        DateTime? from = datefrom.Checked ? datefrom.Value.Date : null;
        DateTime? to = dateto.Checked ? dateto.Value.Date : null;
        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            currentpage = 1;
            totalpages = 1;
            setgriddata(journalgrid, null, "Проверьте период: начальная дата позже конечной");
            journalcount.Text = "Период указан неверно";
            journaltotal.Text = "";
            pagelabel.Text = "Страница —";
            return;
        }

        int librarianid = journallibrarians.SelectedValue is int id ? id : 0;
        string search = journalsearch.Text.Trim();
        (long count, decimal total) summary = repository.getfinessummary(search, from, to, librarianid);
        totalpages = summary.count / pagesize;
        if (summary.count % pagesize != 0)
            totalpages++;
        totalpages = Math.Max(1, totalpages);
        currentpage = Math.Clamp(currentpage, 1, totalpages);
        DataTable data = repository.getfinespage(search, from, to, librarianid, currentpage, pagesize);
        setgriddata(journalgrid, data, "По заданным условиям начислений нет");

        long first = data.Rows.Count == 0 ? 0 : (currentpage - 1) * pagesize + 1;
        long last = data.Rows.Count == 0 ? 0 : first + data.Rows.Count - 1;
        journalcount.Text = summary.count == 0 ? "Количество записей: 0"
            : $"Записи {first:N0}–{last:N0} из {summary.count:N0}";
        journaltotal.Text = $"Начислено: {summary.total:N2} ₸";
        pagelabel.Text = $"Страница {currentpage:N0} из {totalpages:N0}";
        enablepages(currentpage > 1, currentpage < totalpages);
    }

    private void enablepages(bool previous, bool next)
    {
        previousbutton.Enabled = previous;
        nextbutton.Enabled = next;
    }

    private void resetjournal()
    {
        resetfilters(false);
        loadjournal();
    }

    private void resetfilters(bool currentmonth)
    {
        bool previous = changingfilters;
        changingfilters = true;
        journaltimer.Stop();
        try
        {
            journalsearch.Clear();
            journallibrarians.SelectedIndex = journallibrarians.Items.Count > 0 ? 0 : -1;
            DateTime today = Database.getserverdate();
            datefrom.Value = new DateTime(today.Year, today.Month, 1);
            dateto.Value = today;
            datefrom.Checked = currentmonth;
            dateto.Checked = currentmonth;
            currentpage = 1;
            totalpages = 1;
        }
        finally
        {
            changingfilters = previous;
        }
    }

    private void tabchanged()
    {
        if (tabs.SelectedIndex == 1)
        {
            readertimer.Stop();
            loadjournal();
            return;
        }
        journaltimer.Stop();
        refreshdate();
        if (readerid > 0)
        {
            loadreaderdata();
            updateaddbutton();
        }
        else if (!string.IsNullOrWhiteSpace(readersearch.Text))
            searchreaders();
    }

    private void disposetimers(object? sender, EventArgs e)
    {
        readertimer.Dispose();
        journaltimer.Dispose();
    }

    private static DateTimePicker datepicker()
    {
        return new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy",
            ShowCheckBox = true, Checked = false };
    }

    private static void warn(string message, Control control)
    {
        MessageBox.Show(message, "Штрафы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        control.Focus();
    }

    private static DataGridView finegrid()
    {
        DataGridView result = grid();
        result.AllowUserToResizeRows = false;
        result.BackgroundColor = SystemColors.Window;
        Label hint = label("");
        hint.AutoSize = false;
        hint.Dock = DockStyle.Fill;
        hint.TextAlign = ContentAlignment.MiddleCenter;
        hint.BackColor = SystemColors.Window;
        hint.ForeColor = SystemColors.GrayText;
        result.Controls.Add(hint);
        result.Tag = hint;
        result.DataBindingComplete += formatgrid;
        return result;
    }

    private static void setgriddata(DataGridView grid, DataTable? data, string message)
    {
        grid.DataSource = data;
        grid.ClearSelection();
        if (grid.Tag is Label hint)
        {
            hint.Text = message;
            hint.Visible = data == null || data.Rows.Count == 0;
            if (hint.Visible)
                hint.BringToFront();
        }
    }

    private static void formatgrid(object? sender, DataGridViewBindingCompleteEventArgs e)
    {
        if (sender is not DataGridView grid)
            return;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.FillWeight = column.Name switch
            {
                "Код" or "Код читателя" => 45,
                "Код выдачи" => 60,
                "Срок, дней" => 65,
                "Дней просрочки" => 85,
                "Статус" => 80,
                "Читатель" => 180,
                "Библиотекарь" => 160,
                "Книга" => 220,
                _ => 100
            };
            if (column.Name == "Дата начисления")
                column.HeaderText = "Дата";
            else if (column.Name == "Код читателя")
                column.HeaderText = "Код";
            formatcolumn(column);
            if (column.ValueType == typeof(DateTime))
                column.DefaultCellStyle.NullValue = "—";
            else if (column.ValueType == typeof(decimal))
                column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
    }
}
