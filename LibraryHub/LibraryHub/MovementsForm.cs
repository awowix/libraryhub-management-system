using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace LibraryHub
{
    public class MovementsForm : UserControl
    {
        private readonly MovementRepository repository = new();
        private readonly TabControl tabs = new();

        private readonly TextBox readerSearch = new();
        private readonly TextBox bookSearch = new();
        private readonly TextBox returnSearch = new();
        private readonly TextBox journalSearch = new();

        private readonly Label readerInfo = new();
        private readonly Label bookInfo = new();
        private readonly Label readerStats = new();
        private readonly Label warning = new();
        private readonly Label issueDate = new();
        private readonly Label dueDate = new();
        private readonly Label returnInfo = new();
        private readonly Label returnDate = new();

        private readonly ComboBox shelves = new();
        private readonly ComboBox librarians = new();
        private readonly ComboBox fineLibrarians = new();
        private readonly ComboBox journalStatus = new();

        private readonly NumericUpDown days = new()
        {
            Minimum = 1,
            Maximum = 30,
            Value = 14
        };

        private readonly NumericUpDown fine = new()
        {
            Minimum = 0,
            Maximum = 922337203685477.58m,
            DecimalPlaces = 2,
            ThousandsSeparator = true
        };

        private readonly Button issueButton = new()
        {
            Text = "Оформить выдачу",
            AutoSize = true,
            Enabled = false
        };

        private readonly Button returnButton = new()
        {
            Text = "Подтвердить возврат",
            AutoSize = true,
            Enabled = false
        };

        private readonly DataGridView loans = CreateGrid();
        private readonly DataGridView journal = CreateGrid();

        private int readerId;
        private int bookId;
        private int movementId;
        private int borrowed;
        private int overdue;

        private DateTime serverDate;
        private string selectedBook = "";

        public MovementsForm()
        {
            Dock = DockStyle.Fill;
            tabs.Dock = DockStyle.Fill;
            Controls.Add(tabs);

            BuildIssuePage();
            BuildReturnPage();
            BuildJournalPage();

            tabs.SelectedIndexChanged += (s, e) => Run(() =>
            {
                if (tabs.SelectedIndex == 0)
                    RefreshIssueDate();

                if (tabs.SelectedIndex == 1)
                    RefreshReturnDate();

                if (tabs.SelectedIndex == 2)
                    LoadJournal();
            });

            Run(() =>
            {
                LoadLibrarians();
                ResetIssue();
                ResetReturn();
            });
        }

        // ВЫДАЧА КНИГ

        private void BuildIssuePage()
        {
            var layout = CreatePage("Выдача", 2);

            var readerPanel = CreateLayout();
            var bookPanel = CreateLayout();

            readerSearch.PlaceholderText =
                "ФИО, телефон или код читателя";

            bookSearch.PlaceholderText =
                "Название, автор или код книги";

            AddRow(readerPanel, readerSearch);
            BindSearch(readerSearch, repository.FindReaders, SelectReader);

            AddRow(readerPanel, readerInfo);
            AddRow(readerPanel, readerStats);
            AddRow(readerPanel, warning);

            AddRow(bookPanel, bookSearch);
            BindSearch(bookSearch, repository.FindBooks, SelectBook);

            AddRow(bookPanel, bookInfo);

            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            layout.Controls.Add(Group("Читатель", readerPanel), 0, row);
            layout.Controls.Add(Group("Книга", bookPanel), 1, row);

            var fields = CreateFields();

            shelves.DropDownStyle = ComboBoxStyle.DropDownList;

            AddField(fields, "Дата выдачи:", issueDate);
            AddField(fields, "Срок выдачи (дней):", days);
            AddField(fields, "Вернуть до:", dueDate);
            AddField(fields, "Стеллаж:", shelves);
            AddField(fields, "Библиотекарь:", librarians);

            AddRow(fields, Buttons(
                issueButton,
                CreateButton("Очистить", ResetIssue)), 2);

            AddRow(layout, Group("Оформление выдачи", fields), 2);

            var loanPanel = CreateLayout();

            AddRow(loanPanel, Buttons(
                CreateButton("Вернуть выбранную книгу", SelectLoan)));

            AddFillRow(loanPanel, loans);
            AddFillRow(layout, Group("Книги на руках", loanPanel), 2);

            days.ValueChanged += (s, e) => UpdateDueDate();
            shelves.SelectedIndexChanged += (s, e) => UpdateIssueButton();
            librarians.SelectedIndexChanged += (s, e) => UpdateIssueButton();

            issueButton.Click += (s, e) => Run(IssueBook);
        }

        private void SelectReader(DataRow row)
        {
            readerId = Convert.ToInt32(row["id"]);

            readerInfo.Text =
                $"{row["name"]}\n" +
                $"Код: {readerId}\n" +
                $"Телефон: {row["phone"]}";

            LoadReaderLoans();
        }

        private void SelectBook(DataRow row)
        {
            bookId = Convert.ToInt32(row["id"]);

            selectedBook =
                $"{row["name"]}\n" +
                $"Автор: {row["author"]}\n" +
                $"Код: {bookId}";

            LoadShelves();
        }

        private void LoadReaderLoans()
        {
            DataRow row = repository.GetReaderSummary(readerId).Rows[0];

            borrowed = Convert.ToInt32(row["на_руках"]);
            overdue = Convert.ToInt32(row["просрочено"]);

            readerStats.Text =
                $"На руках: {borrowed} из 5\n" +
                $"Просрочено: {overdue}";

            warning.Text = overdue > 0
                ? "Есть просроченные книги."
                : borrowed >= 5
                    ? "Достигнут лимит выдачи."
                    : "";

            LoadGrid(loans, repository.GetReaderLoans(readerId));

            HideColumn(loans, "Читатель");
            HideColumn(loans, "Дата возврата");

            UpdateIssueButton();
        }

        private void LoadShelves()
        {
            DataTable data = repository.GetAvailableShelves(bookId);

            BindCombo(shelves, data, "описание", "код_стеллажа");

            shelves.Enabled = data.Rows.Count > 0;

            int total = 0;

            foreach (DataRow row in data.Rows)
                total += Convert.ToInt32(row["доступное_кол_во"]);

            bookInfo.Text = selectedBook + $"\nДоступно: {total} экз.";

            UpdateIssueButton();
        }

        private void LoadLibrarians()
        {
            DataTable data = repository.GetLibrarians();

            BindCombo(librarians, data,
                "ФИО", "код_библиотекаря");

            BindCombo(fineLibrarians, data.Copy(),
                "ФИО", "код_библиотекаря");
        }

        private void RefreshIssueDate()
        {
            serverDate = repository.GetServerDate();
            issueDate.Text = serverDate.ToString("dd.MM.yyyy");

            UpdateDueDate();
        }

        private void UpdateDueDate()
        {
            dueDate.Text = serverDate.AddDays((int)days.Value)
                .ToString("dd.MM.yyyy");
        }

        private void UpdateIssueButton()
        {
            issueButton.Enabled =
                readerId > 0 &&
                bookId > 0 &&
                borrowed < 5 &&
                overdue == 0 &&
                shelves.SelectedValue is int &&
                librarians.SelectedValue is int;
        }

        private void IssueBook()
        {
            if (!issueButton.Enabled)
                return;

            RefreshIssueDate();

            repository.IssueBook(
                bookId,
                readerId,
                (int)librarians.SelectedValue,
                (int)shelves.SelectedValue,
                (int)days.Value);

            MessageBox.Show("Книга успешно выдана.");

            ResetBook();
            LoadReaderLoans();
        }

        private void ResetBook()
        {
            bookId = 0;
            selectedBook = "";

            bookSearch.Clear();
            bookInfo.Text = "Книга не выбрана";

            shelves.DataSource = null;
            shelves.Enabled = false;

            UpdateIssueButton();
        }

        private void ResetIssue()
        {
            readerId = 0;
            borrowed = 0;
            overdue = 0;

            readerSearch.Clear();
            readerInfo.Text = "Читатель не выбран";
            readerStats.Text = "";
            warning.Text = "";

            loans.DataSource = null;
            librarians.SelectedIndex = -1;

            days.Value = 14;

            ResetBook();
            RefreshIssueDate();
        }

        private void SelectLoan()
        {
            if (loans.SelectedRows.Count == 0)
            {
                MessageBox.Show("Выберите книгу в таблице.");
                return;
            }

            int id = Convert.ToInt32(
                loans.SelectedRows[0].Cells["Код выдачи"].Value);

            tabs.SelectedIndex = 1;
            SelectReturn(id);
        }

        // ВОЗВРАТ КНИГ

        private void BuildReturnPage()
        {
            var layout = CreatePage("Возврат");

            returnSearch.PlaceholderText =
                "Читатель, книга, автор или код выдачи";

            AddRow(layout, returnSearch);

            BindSearch(returnSearch,
                search => repository.FindReturns(search),
                row => SelectReturn(
                    Convert.ToInt32(row["Код выдачи"])));

            var details = CreateLayout();

            AddRow(details, returnInfo);
            AddRow(layout, Group("Информация о выдаче", details));

            var fields = CreateFields();

            AddField(fields, "Дата возврата:", returnDate);
            AddField(fields, "Сумма штрафа (₸):", fine);
            AddField(fields, "Библиотекарь штрафа:", fineLibrarians);

            AddRow(fields, new Label
            {
                Text = "Если штраф не начисляется, оставьте сумму 0.",
                AutoSize = true
            }, 2);

            AddRow(layout, Group("Оформление возврата", fields));

            AddRow(layout, Buttons(
                returnButton,
                CreateButton("Очистить", ResetReturn)));

            fine.ValueChanged += (s, e) => UpdateReturnButton();
            fine.TextChanged += (s, e) => UpdateReturnButton();

            fineLibrarians.SelectedIndexChanged +=
                (s, e) => UpdateReturnButton();

            returnButton.Click += (s, e) => Run(ReturnBook);
        }

        private void SelectReturn(int id)
        {
            ResetReturn();

            DataTable data = repository.FindReturns("", id);

            if (data.Rows.Count == 0)
            {
                MessageBox.Show("Активная выдача не найдена.");
                return;
            }

            DataRow row = data.Rows[0];

            returnInfo.Text =
                $"Код выдачи: {id}\n" +
                $"Читатель: {row["Читатель"]}\n" +
                $"Книга: {row["Книга"]}\n" +
                $"Библиотекарь выдачи: {row["Библиотекарь"]}\n" +
                $"Дата выдачи: {row["Дата выдачи"]:dd.MM.yyyy}\n" +
                $"Вернуть до: {row["Вернуть до"]:dd.MM.yyyy}\n" +
                $"Статус: {row["Статус"]}\n" +
                $"Дней просрочки: {row["Дней просрочки"]}\n" +
                $"Место хранения: {row["Место хранения"]}";

            if (row["Место хранения"] == DBNull.Value)
            {
                MessageBox.Show(
                    "Для выдачи не указано место хранения.");

                return;
            }

            movementId = id;

            RefreshReturnDate();
            UpdateReturnButton();
        }

        private void RefreshReturnDate()
        {
            returnDate.Text = repository.GetServerDate()
                .ToString("dd.MM.yyyy");
        }

        private bool TryGetFine(out decimal amount)
        {
            return decimal.TryParse(fine.Text, out amount)
                && amount >= fine.Minimum
                && amount <= fine.Maximum
                && decimal.Round(amount, 2) == amount;
        }

        private void UpdateReturnButton()
        {
            bool validAmount = TryGetFine(out decimal amount);
            bool hasFine = validAmount && amount > 0;

            fine.Enabled = movementId > 0;

            fineLibrarians.Enabled =
                movementId > 0 && hasFine;

            returnButton.Enabled =
                movementId > 0 &&
                validAmount &&
                (!hasFine || fineLibrarians.SelectedValue is int);
        }

        private void ReturnBook()
        {
            if (movementId == 0)
                return;

            if (!TryGetFine(out decimal amount))
            {
                MessageBox.Show("Введите корректную сумму штрафа.");
                return;
            }

            int librarianId = 0;

            if (amount > 0)
            {
                if (fineLibrarians.SelectedValue is not int id)
                {
                    MessageBox.Show("Выберите библиотекаря.");
                    return;
                }

                librarianId = id;
            }

            RefreshReturnDate();

            string message = amount > 0
                ? $"Подтвердить возврат и штраф {amount:N2} ₸?"
                : "Подтвердить возврат книги без штрафа?";

            if (MessageBox.Show(
                message,
                "Возврат",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            repository.ReturnBook(movementId, librarianId, amount);

            MessageBox.Show(amount > 0
                ? "Книга возвращена. Штраф начислен."
                : "Книга успешно возвращена.");

            ResetReturn();

            if (readerId > 0)
                LoadReaderLoans();

            if (bookId > 0)
                LoadShelves();
        }

        private void ResetReturn()
        {
            movementId = 0;

            returnSearch.Clear();
            returnInfo.Text = "Выдача не выбрана";

            fine.Value = 0;
            fine.Text = 0m.ToString("F2");

            fineLibrarians.SelectedIndex = -1;

            UpdateReturnButton();
            RefreshReturnDate();
        }

        // ЖУРНАЛ ОПЕРАЦИЙ

        private void BuildJournalPage()
        {
            var layout = CreatePage("Журнал операций");

            journalSearch.PlaceholderText =
                "Книга, читатель, библиотекарь или код выдачи";

            journalStatus.DropDownStyle = ComboBoxStyle.DropDownList;

            journalStatus.Items.AddRange(new object[]
            {
                "Все",
                "На руках",
                "Просрочена",
                "Возвращена"
            });

            journalStatus.SelectedIndex = 0;

            AddRow(layout, journalSearch);

            AddRow(layout, Buttons(
                new Label
                {
                    Text = "Статус:",
                    AutoSize = true,
                    Margin = new Padding(3, 7, 3, 3)
                },
                journalStatus,
                CreateButton("Обновить", LoadJournal)));

            AddFillRow(layout, journal);

            journalSearch.TextChanged +=
                (s, e) => Run(LoadJournal);

            journalStatus.SelectedIndexChanged +=
                (s, e) => Run(LoadJournal);
        }

        private void LoadJournal()
        {
            string status =
                journalStatus.SelectedItem?.ToString() ?? "Все";

            LoadGrid(journal,
                repository.SearchMovements(journalSearch.Text, status));
        }

        // ДИНАМИЧЕСКИЙ ПОИСК

        private void BindSearch(
            TextBox input,
            Func<string, DataTable> search,
            Action<DataRow> select)
        {
            var layout = (TableLayoutPanel)input.Parent;

            var results = new ListBox
            {
                DisplayMember = "display",
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                HorizontalScrollbar = true
            };

            int row = layout.RowCount++;
            var rowStyle = new RowStyle(SizeType.Absolute, 0);

            layout.RowStyles.Add(rowStyle);
            layout.Controls.Add(results, 0, row);

            results.Visible = false;

            var timer = new System.Windows.Forms.Timer
            {
                Interval = 250
            };

            void HideResults()
            {
                timer.Stop();
                results.Visible = false;
                rowStyle.Height = 0;
                layout.PerformLayout();
            }

            void SelectResult()
            {
                if (results.SelectedItem is not DataRowView item)
                    return;

                DataRow selected = item.Row;

                HideResults();
                input.Clear();

                Run(() => select(selected));
            }

            input.TextChanged += (s, e) =>
            {
                HideResults();

                if (!string.IsNullOrWhiteSpace(input.Text))
                    timer.Start();
            };

            timer.Tick += (s, e) =>
            {
                timer.Stop();

                Run(() =>
                {
                    DataTable data = search(input.Text.Trim());

                    results.DataSource = data;
                    results.SelectedIndex = -1;

                    if (data.Rows.Count == 0)
                        return;

                    rowStyle.Height =
                        Math.Min(data.Rows.Count, 5)
                        * results.ItemHeight + 8;

                    results.Visible = true;
                    layout.PerformLayout();
                });
            };

            results.MouseClick += (s, e) =>
            {
                int index = results.IndexFromPoint(e.Location);

                if (index >= 0)
                {
                    results.SelectedIndex = index;
                    SelectResult();
                }
            };

            input.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    HideResults();
                    e.SuppressKeyPress = true;
                    return;
                }

                if (!results.Visible)
                    return;

                switch (e.KeyCode)
                {
                    case Keys.Down:
                        results.SelectedIndex = Math.Min(
                            results.SelectedIndex + 1,
                            results.Items.Count - 1);
                        break;

                    case Keys.Up:
                        results.SelectedIndex = Math.Max(
                            results.SelectedIndex - 1, 0);
                        break;

                    case Keys.Enter:
                        SelectResult();
                        break;

                    default:
                        return;
                }

                e.SuppressKeyPress = true;
            };

            results.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    SelectResult();
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    HideResults();
                    input.Focus();
                    e.SuppressKeyPress = true;
                }
            };

            input.Disposed += (s, e) => timer.Dispose();
        }

        // ОБЩИЕ МЕТОДЫ ИНТЕРФЕЙСА

        private TableLayoutPanel CreatePage(
            string title, int columns = 1)
        {
            var page = new TabPage(title);
            var layout = CreateLayout(columns);

            layout.AutoScroll = true;

            page.Controls.Add(layout);
            tabs.TabPages.Add(page);

            return layout;
        }

        private static TableLayoutPanel CreateLayout(int columns = 1)
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = columns,
                RowCount = 0,
                Padding = new Padding(6),
                GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };

            for (int i = 0; i < columns; i++)
            {
                layout.ColumnStyles.Add(
                    new ColumnStyle(SizeType.Percent, 100f / columns));
            }

            return layout;
        }

        private static TableLayoutPanel CreateFields()
        {
            var layout = CreateLayout(2);

            layout.ColumnStyles.Clear();
            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.AutoSize));

            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            return layout;
        }

        private static GroupBox Group(string title, Control content)
        {
            var group = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                AutoSize = true
            };

            content.AutoSize = true;
            group.Controls.Add(content);

            return group;
        }

        private static void AddRow(
            TableLayoutPanel layout,
            Control control,
            int span = 1)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            if (control is Label label)
                label.AutoSize = true;

            control.Dock = DockStyle.Fill;

            layout.Controls.Add(control, 0, row);
            layout.SetColumnSpan(control, span);
        }

        private static void AddFillRow(
            TableLayoutPanel layout,
            Control control,
            int span = 1)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            control.Dock = DockStyle.Fill;
            control.MinimumSize = new Size(0, 160);

            layout.Controls.Add(control, 0, row);
            layout.SetColumnSpan(control, span);
        }

        private static void AddField(
            TableLayoutPanel layout,
            string title,
            Control control)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            var label = new Label
            {
                Text = title,
                AutoSize = true,
                Anchor = AnchorStyles.Left
            };

            control.Anchor = AnchorStyles.Left;

            if (control is NumericUpDown)
                control.Width = 160;

            else if (control is ComboBox)
            {
                control.Width = 350;
                control.Anchor =
                    AnchorStyles.Left | AnchorStyles.Right;

                control.MaximumSize = new Size(350, 0);
            }

            else if (control is Label value)
                value.AutoSize = true;

            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(control, 1, row);
        }

        private static FlowLayoutPanel Buttons(
            params Control[] controls)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                WrapContents = true
            };

            panel.Controls.AddRange(controls);

            return panel;
        }

        private static Button CreateButton(string text, Action action)
        {
            var button = new Button
            {
                Text = text,
                AutoSize = true
            };

            button.Click += (s, e) => Run(action);

            return button;
        }

        private static void BindCombo(
            ComboBox combo,
            DataTable data,
            string display,
            string value)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.DisplayMember = display;
            combo.ValueMember = value;
            combo.DataSource = data;
            combo.SelectedIndex = -1;
        }

        private static DataGridView CreateGrid()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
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
                column.MinimumWidth = 75;
                column.DefaultCellStyle.NullValue = "—";

                if (column.ValueType == typeof(DateTime))
                {
                    column.DefaultCellStyle.Format =
                        "dd.MM.yyyy";
                }

                if (column.Name == "Код выдачи")
                {
                    column.HeaderText = "№";
                    column.FillWeight = 45;
                }
            }

            grid.ClearSelection();
        }

        private static void HideColumn(
            DataGridView grid, string name)
        {
            if (grid.Columns.Contains(name))
                grid.Columns[name].Visible = false;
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