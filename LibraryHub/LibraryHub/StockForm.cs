using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public partial class StockForm : UserControl
{
    private readonly StockRepository repository = new();

    private readonly TabControl tabs = new();

    private readonly TextBox searchbox = new()
    {
        PlaceholderText = "Название, автор или код книги"
    };

    private readonly ComboBox shelffilter = new();

    private readonly DataGridView bookstable = grid();
    private readonly DataGridView stocktable = grid();

    private readonly DataGridView shelvestable = grid();
    private readonly DataGridView shelfbookstable = grid();

    private readonly Label detailstitle = label("Выберите книгу");

    private readonly Label consistencylabel = label("");

    private readonly Label shelftitle = label("Выберите место хранения");

    private readonly Button receivebutton = button("Поступление");

    private readonly Button writeoffbutton = button("Списание");

    private readonly Button transferbutton = button("Перемещение");

    private readonly System.Windows.Forms.Timer searchtimer = new()
    {
        Interval = 250
    };

    private bool loading;
    private bool stockconsistent;

    public StockForm()
    {
        Dock = DockStyle.Fill;
        TableLayoutPanel layout = LibraryUi.layout();
        layout.Padding = new Padding(6);
        Controls.Add(layout);
        addrow(layout, label("Книжный фонд"));
        tabs.Dock = DockStyle.Fill;
        addrow(layout, tabs, SizeType.Percent, 100);
        buildstockpage();
        buildshelvespage();
        searchtimer.Tick += searchtick;
        tabs.SelectedIndexChanged += (s, e) => runstock(refreshdata);
        Disposed += (s, e) => searchtimer.Dispose();
        runstock(refreshdata);
    }

    private void buildstockpage()
    {
        TableLayoutPanel layout = tab(tabs, "Учёт фонда");
        layout.Padding = new Padding(6);
        TableLayoutPanel filters = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1
        };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        searchbox.Dock = DockStyle.Fill;
        shelffilter.Dock = DockStyle.Fill;
        shelffilter.DropDownStyle = ComboBoxStyle.DropDownList;
        filters.Controls.Add(searchbox, 0, 0);
        filters.Controls.Add(shelffilter, 1, 0);
        addrow(layout, filters);
        addrow(layout, bar(receivebutton, writeoffbutton, transferbutton,
            button("Обновить", (sender, e) => runstock(refreshdata))));
        addrow(layout, label("Общий список книг"));
        addrow(layout, bookstable, SizeType.Percent, 55);
        addrow(layout, detailstitle);
        addrow(layout, stocktable, SizeType.Percent, 45);
        addrow(layout, consistencylabel);
        searchbox.TextChanged += searchtextchanged;
        shelffilter.SelectedIndexChanged += shelffilterchanged;
        bookstable.SelectionChanged += bookselectionchanged;
        stocktable.SelectionChanged += stockselectionchanged;
        receivebutton.Click += (s, e) =>
            runstock(() => openoperation(StockOperation.receive));
        writeoffbutton.Click += (s, e) =>
            runstock(() => openoperation(StockOperation.writeoff));
        transferbutton.Click += (s, e) =>
            runstock(() => openoperation(StockOperation.transfer));
        updatebuttons();
    }

    private void buildshelvespage()
    {
        TableLayoutPanel layout = tab(tabs, "Места хранения");
        layout.Padding = new Padding(6);
        addrow(layout, bar(button("Обновить", (sender, e) => runstock(refreshdata))));
        addrow(layout, label("Список мест хранения"));
        addrow(layout, shelvestable, SizeType.Percent, 40);
        addrow(layout, shelftitle);
        addrow(layout, shelfbookstable, SizeType.Percent, 60);
        shelvestable.SelectionChanged += shelfselectionchanged;
    }

    private void searchtick(object? sender, EventArgs e)
    {
        searchtimer.Stop();
        runstock(loadbooks);
    }

    private void searchtextchanged(object? sender, EventArgs e)
    {
        searchtimer.Stop();
        searchtimer.Start();
    }

    private void shelffilterchanged(object? sender, EventArgs e)
    {
        if (!loading)
            runstock(loadbooks);
    }

    private void bookselectionchanged(object? sender, EventArgs e)
    {
        if (!loading)
            runstock(loadbookdetails);
    }

    private void stockselectionchanged(object? sender, EventArgs e)
    {
        if (!loading)
            updatebuttons();
    }

    private void shelfselectionchanged(object? sender, EventArgs e)
    {
        if (!loading)
            runstock(loadshelfdetails);
    }

    public void refreshdata()
    {
        searchtimer.Stop();
        int oldfilter = shelffilter.SelectedValue is int id
            ? id : 0;
        int oldshelf = selectedid(shelvestable, "Код стеллажа");
        loading = true;
        try
        {
            DataTable shelves = repository.getshelves();
            DataTable filterdata = shelves.Copy();
            addall(filterdata, "Код стеллажа", "Стеллаж", "Все стеллажи");
            shelffilter.DisplayMember = "Стеллаж";
            shelffilter.ValueMember = "Код стеллажа";
            shelffilter.DataSource = filterdata;
            shelffilter.SelectedValue = oldfilter;
            if (shelffilter.SelectedIndex < 0)
                shelffilter.SelectedIndex = 0;
            loadgrid(shelvestable, shelves);
            selectrow(shelvestable, "Код стеллажа", oldshelf);
        }
        finally
        {
            loading = false;
        }
        loadbooks();
        loadshelfdetails();
    }

    // после поиска сохраняем выбранную книгу, если она есть в списке
    private void loadbooks()
    {
        int oldbook = selectedid(bookstable, "Код книги");
        int shelfid = shelffilter.SelectedValue is int id
            ? id : 0;
        DataTable data = repository.getbooks(searchbox.Text, shelfid);
        restoregrid(bookstable, data, "Код книги", oldbook);
        loadbookdetails();
    }

    private void loadbookdetails()
    {
        int bookid = selectedid(bookstable, "Код книги");
        int oldshelf = selectedid(stocktable, "Код стеллажа");
        stockconsistent = false;
        if (bookid == 0)
        {
            stocktable.DataSource = null;
            detailstitle.Text = "Выберите книгу";
            consistencylabel.Text = "";
            updatebuttons();
            return;
        }
        string bookname = selectedtext(bookstable, "Название книги");
        detailstitle.Text = "Распределение экземпляров: " + bookname;
        DataTable data = repository.getbookstock(bookid);
        restoregrid(stocktable, data, "Код стеллажа", oldshelf);
        int unassigned = repository.getunassignedloans(bookid);
        stockconsistent = unassigned == 0 && selectedtext(bookstable, "Учёт") == "Согласовано";
        foreach (DataRow row in data.Rows)
        {
            if (row["Учёт"].ToString() != "Согласовано")
                stockconsistent = false;
        }
        if (unassigned > 0)
        {
            consistencylabel.Text = $"Активных выдач без стеллажа: {unassigned}. " +
                "Списание и перемещение недоступны.";
        }
        else if (!stockconsistent)
        {
            consistencylabel.Text = "Обнаружено расхождение остатков " + "с активными выдачами.";
        }
        else
        {
            consistencylabel.Text = "Остатки согласованы с активными выдачами.";
        }
        updatebuttons();
    }

    private void loadshelfdetails()
    {
        int shelfid = selectedid(shelvestable, "Код стеллажа");
        if (shelfid == 0)
        {
            shelftitle.Text = "Выберите место хранения";
            shelfbookstable.DataSource = null;
            return;
        }
        shelftitle.Text = "Книги на стеллаже: " + selectedtext(shelvestable, "Стеллаж");
        loadgrid(shelfbookstable, repository.getshelfbooks(shelfid));
    }

    private void openoperation(StockOperation operation)
    {
        int bookid = selectedid(bookstable, "Код книги");
        if (bookid == 0)
        {
            MessageBox.Show("Выберите книгу.");
            return;
        }
        string bookname = selectedtext(bookstable, "Название книги");
        int shelfid = selectedid(stocktable, "Код стеллажа");
        using StockOperationForm form = new StockOperationForm(operation, bookid, bookname, shelfid);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            refreshdata();
            MessageBox.Show("Операция успешно выполнена.", "LibraryHub", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    // списывать и перемещать можно только доступные экземпляры
    private void updatebuttons()
    {
        bool bookselected = selectedid(bookstable, "Код книги") > 0;
        bool hasavailable = false;
        if (stocktable.DataSource is DataTable data)
        {
            foreach (DataRow row in data.Rows)
            {
                if (Convert.ToInt32(row["Доступно"]) > 0)
                {
                    hasavailable = true;
                    break;
                }
            }
        }
        receivebutton.Enabled = bookselected;
        writeoffbutton.Enabled = bookselected && hasavailable && stockconsistent;
        transferbutton.Enabled = bookselected && hasavailable && stockconsistent;
    }

    private static int selectedid(DataGridView grid, string column)
    {
        return Convert.ToInt32(selectedvalue(grid, column));
    }

    private static string selectedtext(DataGridView grid, string column)
    {
        return Convert.ToString(selectedvalue(grid, column)) ?? "";
    }

    private static object? selectedvalue(DataGridView grid, string column)
    {
        if (grid.SelectedRows.Count == 0 || !grid.Columns.Contains(column))
            return null;
        return grid.SelectedRows[0].Cells[column].Value;
    }

    private static void selectrow(DataGridView grid, string column, int id)
    {
        grid.ClearSelection();
        if (id == 0 || !grid.Columns.Contains(column))
            return;
        foreach (DataGridViewRow row in grid.Rows)
        {
            if (Convert.ToInt32(row.Cells[column].Value) == id)
            {
                grid.CurrentCell = row.Cells[column];
                row.Selected = true;
                break;
            }
        }
    }

    // во время привязки таблицы не запускаем обработчики смены строки
    private void restoregrid(DataGridView grid, DataTable data, string key, int id)
    {
        loading = true;
        try
        {
            loadgrid(grid, data);
            selectrow(grid, key, id);
        }
        finally
        {
            loading = false;
        }
    }

    private static void loadgrid(DataGridView grid, DataTable data)
    {
        grid.DataSource = data;
        foreach (DataGridViewColumn column in grid.Columns)
        {
            column.MinimumWidth = 65;
            column.DefaultCellStyle.NullValue = "—";
            if (column.Name == "Залог")
            {
                column.HeaderText = "Залог, ₸";
                column.DefaultCellStyle.Format = "N2";
            }
            if (column.Name == "Название книги")
                column.FillWeight = 200;
            if (column.Name == "Код книги" || column.Name == "Код стеллажа")
            {
                column.FillWeight = 60;
            }
        }
        grid.ClearSelection();
    }

    private static void runstock(Action action)
    {
        run(action, title: "LibraryHub");
    }
}
