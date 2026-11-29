using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace LibraryHub
{
    public partial class StockForm : UserControl
    {
        private readonly StockRepository repository = new();

        private readonly TabControl tabs = new();

        private readonly TextBox searchBox = new()
        {
            PlaceholderText = "Название, автор или код книги"
        };

        private readonly ComboBox shelfFilter = new();

        private readonly DataGridView booksTable = CreateGrid();
        private readonly DataGridView stockTable = CreateGrid();

        private readonly DataGridView shelvesTable = CreateGrid();
        private readonly DataGridView shelfBooksTable = CreateGrid();

        private readonly Label detailsTitle = new()
        {
            Text = "Выберите книгу",
            AutoSize = true
        };

        private readonly Label consistencyLabel = new()
        {
            AutoSize = true
        };

        private readonly Label shelfTitle = new()
        {
            Text = "Выберите место хранения",
            AutoSize = true
        };

        private readonly Button receiveButton = new()
        {
            Text = "Поступление",
            AutoSize = true
        };

        private readonly Button writeOffButton = new()
        {
            Text = "Списание",
            AutoSize = true
        };

        private readonly Button transferButton = new()
        {
            Text = "Перемещение",
            AutoSize = true
        };

        private readonly System.Windows.Forms.Timer searchTimer = new()
        {
            Interval = 250
        };

        private bool loading;
        private bool stockConsistent;

        public StockForm()
        {
            Dock = DockStyle.Fill;

            var layout = CreateLayout();

            Controls.Add(layout);

            AddRow(layout, new Label
            {
                Text = "Книжный фонд",
                AutoSize = true,
                Font = new Font("Segoe UI", 18, FontStyle.Bold)
            });

            tabs.Dock = DockStyle.Fill;

            AddFillRow(layout, tabs);

            BuildStockPage();
            BuildShelvesPage();

            searchTimer.Tick += (s, e) =>
            {
                searchTimer.Stop();
                Run(LoadBooks);
            };

            tabs.SelectedIndexChanged +=
                (s, e) => Run(RefreshData);

            Disposed += (s, e) => searchTimer.Dispose();

            Run(RefreshData);
        }

        private void BuildStockPage()
        {
            var page = new TabPage("Учёт фонда");
            var layout = CreateLayout();

            page.Controls.Add(layout);
            tabs.TabPages.Add(page);

            var filters = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1
            };

            filters.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 65));

            filters.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 35));

            searchBox.Dock = DockStyle.Fill;

            shelfFilter.Dock = DockStyle.Fill;
            shelfFilter.DropDownStyle =
                ComboBoxStyle.DropDownList;

            filters.Controls.Add(searchBox, 0, 0);
            filters.Controls.Add(shelfFilter, 1, 0);

            AddRow(layout, filters);

            AddRow(layout, Buttons(
                receiveButton,
                writeOffButton,
                transferButton,
                CreateButton("Обновить", RefreshData)));

            AddRow(layout, new Label
            {
                Text = "Общий список книг",
                AutoSize = true
            });

            AddFillRow(layout, booksTable, 55);

            AddRow(layout, detailsTitle);

            AddFillRow(layout, stockTable, 45);

            AddRow(layout, consistencyLabel);

            searchBox.TextChanged += (s, e) =>
            {
                searchTimer.Stop();
                searchTimer.Start();
            };

            shelfFilter.SelectedIndexChanged += (s, e) =>
            {
                if (!loading)
                    Run(LoadBooks);
            };

            booksTable.SelectionChanged += (s, e) =>
            {
                if (!loading)
                    Run(LoadBookDetails);
            };

            stockTable.SelectionChanged += (s, e) =>
            {
                if (!loading)
                    UpdateButtons();
            };

            receiveButton.Click += (s, e) =>
                Run(() => OpenOperation(StockOperation.Receive));

            writeOffButton.Click += (s, e) =>
                Run(() => OpenOperation(StockOperation.WriteOff));

            transferButton.Click += (s, e) =>
                Run(() => OpenOperation(StockOperation.Transfer));

            UpdateButtons();
        }

        private void BuildShelvesPage()
        {
            var page = new TabPage("Места хранения");
            var layout = CreateLayout();

            page.Controls.Add(layout);
            tabs.TabPages.Add(page);

            AddRow(layout, Buttons(
                CreateButton("Обновить", RefreshData)));

            AddRow(layout, new Label
            {
                Text = "Список мест хранения",
                AutoSize = true
            });

            AddFillRow(layout, shelvesTable, 40);

            AddRow(layout, shelfTitle);

            AddFillRow(layout, shelfBooksTable, 60);

            shelvesTable.SelectionChanged += (s, e) =>
            {
                if (!loading)
                    Run(LoadShelfDetails);
            };
        }

        public void RefreshData()
        {
            searchTimer.Stop();

            int oldFilter = shelfFilter.SelectedValue is int id
                ? id : 0;

            int oldShelf = SelectedId(
                shelvesTable, "Код стеллажа");

            loading = true;

            try
            {
                DataTable shelves = repository.GetShelves();

                DataTable filterData = shelves.Copy();

                DataRow all = filterData.NewRow();

                all["Код стеллажа"] = 0;
                all["Стеллаж"] = "Все стеллажи";

                filterData.Rows.InsertAt(all, 0);

                shelfFilter.DisplayMember = "Стеллаж";
                shelfFilter.ValueMember = "Код стеллажа";
                shelfFilter.DataSource = filterData;

                shelfFilter.SelectedValue = oldFilter;

                if (shelfFilter.SelectedIndex < 0)
                    shelfFilter.SelectedIndex = 0;

                LoadGrid(shelvesTable, shelves);

                SelectRow(
                    shelvesTable, "Код стеллажа", oldShelf);
            }
            finally
            {
                loading = false;
            }

            LoadBooks();
            LoadShelfDetails();
        }

        private void LoadBooks()
        {
            int oldBook = SelectedId(booksTable, "Код книги");

            int shelfId = shelfFilter.SelectedValue is int id
                ? id : 0;

            DataTable data = repository.GetBooks(
                searchBox.Text, shelfId);

            loading = true;

            try
            {
                LoadGrid(booksTable, data);

                SelectRow(booksTable, "Код книги", oldBook);
            }
            finally
            {
                loading = false;
            }

            LoadBookDetails();
        }

        private void LoadBookDetails()
        {
            int bookId = SelectedId(
                booksTable, "Код книги");

            int oldShelf = SelectedId(
                stockTable, "Код стеллажа");

            stockConsistent = false;

            if (bookId == 0)
            {
                stockTable.DataSource = null;
                detailsTitle.Text = "Выберите книгу";
                consistencyLabel.Text = "";

                UpdateButtons();
                return;
            }

            string bookName = SelectedText(
                booksTable, "Название книги");

            detailsTitle.Text =
                "Распределение экземпляров: " + bookName;

            DataTable data = repository.GetBookStock(bookId);

            loading = true;

            try
            {
                LoadGrid(stockTable, data);

                SelectRow(
                    stockTable, "Код стеллажа", oldShelf);
            }
            finally
            {
                loading = false;
            }

            int unassigned = repository.GetUnassignedLoans(bookId);

            stockConsistent =
                unassigned == 0 &&
                SelectedText(booksTable, "Учёт") == "Согласовано";

            foreach (DataRow row in data.Rows)
            {
                if (row["Учёт"].ToString() != "Согласовано")
                    stockConsistent = false;
            }

            if (unassigned > 0)
            {
                consistencyLabel.Text =
                    $"Активных выдач без стеллажа: {unassigned}. " +
                    "Списание и перемещение недоступны.";
            }
            else if (!stockConsistent)
            {
                consistencyLabel.Text =
                    "Обнаружено расхождение остатков " +
                    "с активными выдачами.";
            }
            else
            {
                consistencyLabel.Text =
                    "Остатки согласованы с активными выдачами.";
            }

            UpdateButtons();
        }

        private void LoadShelfDetails()
        {
            int shelfId = SelectedId(
                shelvesTable, "Код стеллажа");

            if (shelfId == 0)
            {
                shelfTitle.Text = "Выберите место хранения";
                shelfBooksTable.DataSource = null;
                return;
            }

            shelfTitle.Text =
                "Книги на стеллаже: " +
                SelectedText(shelvesTable, "Стеллаж");

            LoadGrid(
                shelfBooksTable,
                repository.GetShelfBooks(shelfId));
        }

        private void OpenOperation(StockOperation operation)
        {
            int bookId = SelectedId(
                booksTable, "Код книги");

            if (bookId == 0)
            {
                MessageBox.Show("Выберите книгу.");
                return;
            }

            string bookName = SelectedText(
                booksTable, "Название книги");

            int shelfId = SelectedId(
                stockTable, "Код стеллажа");

            using var form = new StockOperationForm(
                operation, bookId, bookName, shelfId);

            if (form.ShowDialog(this) == DialogResult.OK)
            {
                RefreshData();

                MessageBox.Show(
                    "Операция успешно выполнена.",
                    "LibraryHub",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private void UpdateButtons()
        {
            bool bookSelected =
                SelectedId(booksTable, "Код книги") > 0;

            bool hasAvailable = false;

            if (stockTable.DataSource is DataTable data)
            {
                foreach (DataRow row in data.Rows)
                {
                    if (Convert.ToInt32(row["Доступно"]) > 0)
                    {
                        hasAvailable = true;
                        break;
                    }
                }
            }

            receiveButton.Enabled = bookSelected;

            writeOffButton.Enabled =
                bookSelected && hasAvailable && stockConsistent;

            transferButton.Enabled =
                bookSelected && hasAvailable && stockConsistent;
        }

        private static int SelectedId(
            DataGridView grid, string column)
        {
            if (grid.SelectedRows.Count == 0 ||
                !grid.Columns.Contains(column))
            {
                return 0;
            }

            return Convert.ToInt32(
                grid.SelectedRows[0].Cells[column].Value);
        }

        private static string SelectedText(
            DataGridView grid, string column)
        {
            if (grid.SelectedRows.Count == 0 ||
                !grid.Columns.Contains(column))
            {
                return "";
            }

            return grid.SelectedRows[0]
                .Cells[column].Value?.ToString() ?? "";
        }

        private static void SelectRow(
            DataGridView grid,
            string column,
            int id)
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

        private static DataGridView CreateGrid()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                MultiSelect = false,

                SelectionMode =
                    DataGridViewSelectionMode.FullRowSelect,

                AutoSizeColumnsMode =
                    DataGridViewAutoSizeColumnsMode.Fill
            };
        }

        private static void LoadGrid(
            DataGridView grid, DataTable data)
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

                if (column.Name == "Код книги" ||
                    column.Name == "Код стеллажа")
                {
                    column.FillWeight = 60;
                }
            }

            grid.ClearSelection();
        }

        private static TableLayoutPanel CreateLayout()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 0,
                Padding = new Padding(6),
                GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };

            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            return layout;
        }

        private static void AddRow(
            TableLayoutPanel layout,
            Control control)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            control.Dock = DockStyle.Fill;

            layout.Controls.Add(control, 0, row);
        }

        private static void AddFillRow(
            TableLayoutPanel layout,
            Control control,
            float percent = 100)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.Percent, percent));

            control.Dock = DockStyle.Fill;

            layout.Controls.Add(control, 0, row);
        }

        private static FlowLayoutPanel Buttons(
            params Control[] controls)
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true
            };

            panel.Controls.AddRange(controls);

            return panel;
        }

        private static Button CreateButton(
            string text, Action action)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true
            };

            button.Click += (s, e) => Run(action);

            return button;
        }

        private static void Run(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "LibraryHub",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
    }
}