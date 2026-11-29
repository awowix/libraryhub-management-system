using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace LibraryHub
{
    public partial class FinesForm : UserControl
    {
        private const decimal MaxAmount = 1_000_000m;
        private const int PageSize = 50;

        private const string SearchHint =
            "Введите ФИО, телефон или код читателя";

        private static readonly Dictionary<string, float>
            ColumnWeights = new()
            {
                ["Код"] = 45,
                ["Код читателя"] = 45,
                ["Код выдачи"] = 60,
                ["Срок, дней"] = 65,
                ["Дней просрочки"] = 85,
                ["Статус"] = 80,
                ["Телефон"] = 100,
                ["Читатель"] = 180,
                ["Библиотекарь"] = 160,
                ["Книга"] = 220
            };

        private readonly FineRepository repository = new();
        private readonly TabControl tabs = new();

        // Начисление штрафа

        private readonly TextBox readerSearch = new();
        private readonly Timer readerTimer = new()
        {
            Interval = 250
        };

        private readonly DataGridView readerGrid = CreateGrid();
        private readonly DataGridView overdueGrid = CreateGrid();
        private readonly DataGridView historyGrid = CreateGrid();

        private readonly Label readerInfo = new()
        {
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 4)
        };

        private readonly Label overdueCaption =
            BoldLabel("Просроченные выдачи читателя");

        private readonly Label historyCaption =
            BoldLabel("История штрафов читателя");

        private readonly Label fineDate = new()
        {
            AutoSize = true
        };

        private readonly TextBox amountBox = new();
        private readonly ComboBox librarians = new();

        private readonly Button addButton =
            CreateButton("Начислить штраф");

        // Журнал штрафов

        private readonly TextBox journalSearch = new();
        private readonly ComboBox journalLibrarians = new();

        private readonly DateTimePicker dateFrom = new();
        private readonly DateTimePicker dateTo = new();

        private readonly DataGridView journalGrid = CreateGrid();

        private readonly Timer journalTimer = new()
        {
            Interval = 250
        };

        private readonly Label journalCount = new()
        {
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 2)
        };

        private readonly Label journalTotal = BoldLabel("");

        private readonly Label pageLabel = new()
        {
            AutoSize = true,
            Margin = new Padding(4, 7, 12, 0)
        };

        private readonly Button previousButton =
            CreateButton("Назад");

        private readonly Button nextButton =
            CreateButton("Далее");

        private long currentPage = 1;
        private long totalPages = 1;

        private bool changingFilters;

        // Выбранный читатель

        private int readerId;
        private string readerName = "";

        public FinesForm()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);

            var title = new Label
            {
                Text = "Штрафы",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            tabs.TabPages.Add(BuildAddPage());
            tabs.TabPages.Add(BuildJournalPage());

            tabs.SelectedIndexChanged +=
                (s, e) => Run(OnTabChanged);

            var layout = CreateLayout();

            AddRow(layout, title);
            AddRow(layout, tabs, SizeType.Percent, 100);

            Controls.Add(layout);

            Disposed += (s, e) =>
            {
                readerTimer.Dispose();
                journalTimer.Dispose();
            };

            Run(() =>
            {
                changingFilters = true;

                try
                {
                    LoadLibrarians();
                    ClearAddPage();
                    ResetJournalFilters(true);
                }
                finally
                {
                    changingFilters = false;
                }
            });
        }

        // ==========================================
        // Интерфейс начисления штрафа
        // ==========================================

        private TabPage BuildAddPage()
        {
            var page = new TabPage("Начисление штрафа")
            {
                Padding = new Padding(8)
            };

            var layout = CreateLayout();

            readerSearch.PlaceholderText =
                "ФИО, телефон или код читателя";

            readerSearch.Width = 450;
            readerSearch.Margin = new Padding(0, 3, 8, 0);

            readerTimer.Tick += (s, e) =>
            {
                readerTimer.Stop();
                Run(SearchReaders);
            };

            readerSearch.TextChanged += (s, e) =>
            {
                readerTimer.Stop();

                ClearReader();

                amountBox.Clear();
                librarians.SelectedIndex = -1;

                SetGridData(readerGrid, null, SearchHint);

                if (!string.IsNullOrWhiteSpace(readerSearch.Text))
                    readerTimer.Start();
            };

            readerSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;

                    if (readerTimer.Enabled)
                    {
                        readerTimer.Stop();
                        Run(SearchReaders);
                    }
                }
                else if (e.KeyCode == Keys.Down &&
                         readerGrid.Rows.Count > 0)
                {
                    e.SuppressKeyPress = true;

                    readerGrid.Focus();
                    readerGrid.CurrentCell =
                        readerGrid.Rows[0].Cells[0];

                    readerGrid.Rows[0].Selected = true;
                }
            };

            readerGrid.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 &&
                    readerGrid.Rows[e.RowIndex].DataBoundItem
                        is DataRowView row)
                {
                    Run(() => SelectReader(row.Row));
                }
            };

            readerGrid.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter &&
                    readerGrid.CurrentRow?.DataBoundItem
                        is DataRowView row)
                {
                    e.SuppressKeyPress = true;
                    Run(() => SelectReader(row.Row));
                }
            };

            var line = new Label
            {
                BorderStyle = BorderStyle.Fixed3D,
                AutoSize = false,
                Height = 2,
                Margin = new Padding(0, 4, 0, 6)
            };

            amountBox.PlaceholderText = "0,00";

            librarians.DropDownStyle =
                ComboBoxStyle.DropDownList;

            amountBox.TextChanged +=
                (s, e) => UpdateAddButton();

            librarians.SelectedIndexChanged +=
                (s, e) => UpdateAddButton();

            var dateField = Field(
                "Дата начисления", fineDate);

            fineDate.Margin = new Padding(0, 6, 0, 0);

            addButton.Click += (s, e) => Run(AddFine);

            var clearButton = CreateButton("Очистить");

            clearButton.Click +=
                (s, e) => Run(ClearAddPage);

            var fineRow = CreateFlow(
                dateField,
                Field("Сумма, ₸", amountBox, 130),
                Field("Библиотекарь", librarians, 260),
                Field(" ", addButton),
                Field(" ", clearButton));

            AddRow(layout, BoldLabel("Поиск читателя"));
            AddRow(layout, CreateFlow(readerSearch));

            AddRow(layout, readerGrid,
                SizeType.Absolute, 104);

            AddRow(layout, readerInfo);
            AddRow(layout, line);
            AddRow(layout, fineRow);

            AddRow(layout, overdueCaption);

            AddRow(layout, overdueGrid,
                SizeType.Percent, 55);

            AddRow(layout, historyCaption);

            AddRow(layout, historyGrid,
                SizeType.Percent, 45);

            page.Controls.Add(layout);

            return page;
        }

        // ==========================================
        // Интерфейс журнала штрафов
        // ==========================================

        private TabPage BuildJournalPage()
        {
            var page = new TabPage("Журнал штрафов")
            {
                Padding = new Padding(8)
            };

            var layout = CreateLayout();

            journalSearch.PlaceholderText =
                "ФИО, телефон или код";

            journalLibrarians.DropDownStyle =
                ComboBoxStyle.DropDownList;

            SetupDatePicker(dateFrom);
            SetupDatePicker(dateTo);

            // Динамический поиск и фильтрация

            journalTimer.Tick += (s, e) =>
            {
                journalTimer.Stop();
                Run(LoadJournal);
            };

            journalSearch.TextChanged +=
                (s, e) => ScheduleJournalSearch();

            journalLibrarians.SelectedIndexChanged +=
                (s, e) => ScheduleJournalSearch();

            dateFrom.ValueChanged +=
                (s, e) => ScheduleJournalSearch();

            dateTo.ValueChanged +=
                (s, e) => ScheduleJournalSearch();

            journalSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    Run(ApplyJournalFilters);
                }
            };

            var filters = CreateFlow(
                Field("Поиск читателя", journalSearch, 280),
                Field("Библиотекарь", journalLibrarians, 240),
                Field("Дата с", dateFrom, 150),
                Field("Дата по", dateTo, 150));

            var applyButton = CreateButton("Применить");

            applyButton.Click +=
                (s, e) => Run(ApplyJournalFilters);

            var resetButton = CreateButton("Сбросить");

            resetButton.Click += (s, e) => Run(() =>
            {
                ResetJournalFilters(false);
                LoadJournal();
            });

            var refreshButton = CreateButton("Обновить");

            refreshButton.Click +=
                (s, e) => Run(LoadJournal);

            var buttons = CreateFlow(
                applyButton,
                resetButton,
                refreshButton);

            // Постраничная навигация

            previousButton.Enabled = false;
            nextButton.Enabled = false;

            previousButton.Click += (s, e) => Run(() =>
            {
                if (currentPage > 1)
                {
                    currentPage--;
                    LoadJournal();
                }
            });

            nextButton.Click += (s, e) => Run(() =>
            {
                if (currentPage < totalPages)
                {
                    currentPage++;
                    LoadJournal();
                }
            });

            pageLabel.Text = "Страница 1 из 1";

            var navigation = CreateFlow(
                previousButton,
                pageLabel,
                nextButton);

            // Итоги по всей выборке

            var summary = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                Margin = Padding.Empty
            };

            summary.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            summary.ColumnStyles.Add(
                new ColumnStyle(SizeType.AutoSize));

            summary.Controls.Add(journalCount, 0, 0);
            summary.Controls.Add(journalTotal, 1, 0);

            AddRow(layout, filters);
            AddRow(layout, buttons);

            AddRow(layout, journalGrid,
                SizeType.Percent, 100);

            AddRow(layout, navigation);
            AddRow(layout, summary);

            page.Controls.Add(layout);

            return page;
        }

        // ==========================================
        // Поиск и выбор читателя
        // ==========================================

        private void SearchReaders()
        {
            readerTimer.Stop();

            string text = readerSearch.Text.Trim();

            ClearReader();

            if (text.Length == 0)
            {
                SetGridData(readerGrid, null, SearchHint);
                return;
            }

            DataTable found = repository.FindReaders(text)
                .DefaultView.ToTable(
                    false,
                    "код_читателя",
                    "ФИО",
                    "телефон");

            found.Columns[0].ColumnName = "Код";
            found.Columns[1].ColumnName = "Читатель";
            found.Columns[2].ColumnName = "Телефон";

            SetGridData(
                readerGrid,
                found,
                "Читатели не найдены.");

            readerInfo.Text = found.Rows.Count == 0
                ? "Читатели не найдены"
                : $"Показано читателей: {found.Rows.Count}. " +
                  "Выберите нужного в списке.";
        }

        private void SelectReader(DataRow row)
        {
            readerTimer.Stop();

            int selectedId = Convert.ToInt32(row["Код"]);

            if (readerId != selectedId)
            {
                amountBox.Clear();
                librarians.SelectedIndex = -1;
            }

            readerId = selectedId;

            readerName =
                Convert.ToString(row["Читатель"]) ?? "";

            string phone =
                Convert.ToString(row["Телефон"]) ?? "";

            if (string.IsNullOrWhiteSpace(phone))
                phone = "не указан";

            readerInfo.Font = overdueCaption.Font;

            readerInfo.Text =
                $"Читатель: {readerName}   |   " +
                $"Код: {readerId}   |   " +
                $"Телефон: {phone}";

            addButton.Enabled = false;

            LoadReaderData();
            UpdateAddButton();
        }

        private void ClearReader()
        {
            readerId = 0;
            readerName = "";

            addButton.Enabled = false;

            readerInfo.Font = DefaultFont;
            readerInfo.Text = "Читатель не выбран";

            overdueCaption.Text =
                "Просроченные выдачи читателя";

            SetGridData(
                overdueGrid,
                null,
                "Выберите читателя для просмотра просрочек");

            historyCaption.Text =
                "История штрафов читателя";

            SetGridData(
                historyGrid,
                null,
                "Выберите читателя для просмотра истории штрафов");
        }

        private void LoadReaderData()
        {
            DataTable overdue =
                repository.GetOverdueLoans(readerId);

            SetGridData(
                overdueGrid,
                overdue,
                "Просроченных выдач нет. " +
                "Штраф можно начислить и без просрочки " +
                "(например, за потерю или повреждение книги).");

            overdueCaption.Text = overdue.Rows.Count == 0
                ? "Просроченные выдачи читателя"
                : $"Просроченные выдачи читателя: " +
                  $"{overdue.Rows.Count}";

            DataTable history =
                repository.GetReaderFines(readerId);

            SetGridData(
                historyGrid,
                history,
                "Начислений нет");

            historyCaption.Text = history.Rows.Count == 0
                ? "История штрафов читателя"
                : $"История штрафов читателя: " +
                  $"начислений {history.Rows.Count}, " +
                  $"всего {GetTotal(history):N2} ₸";
        }

        // ==========================================
        // Начисление штрафа
        // ==========================================

        private void UpdateAddButton()
        {
            addButton.Enabled =
                readerId > 0 &&
                librarians.SelectedValue is int id &&
                id > 0 &&
                TryParseAmount(out _);
        }

        private void AddFine()
        {
            if (readerId <= 0)
                return;

            if (!TryParseAmount(out decimal amount))
            {
                Warn(
                    "Введите сумму штрафа: число больше 0, " +
                    $"не более {MaxAmount:N0}, " +
                    "не больше двух знаков после запятой.",
                    amountBox);

                return;
            }

            if (librarians.SelectedValue is not int librarianId ||
                librarianId <= 0)
            {
                Warn(
                    "Выберите ответственного библиотекаря.",
                    librarians);

                return;
            }

            RefreshDate();

            DialogResult answer = MessageBox.Show(
                $"Читатель: {readerName} (код {readerId})\n" +
                $"Сумма: {amount:N2} ₸\n" +
                $"Библиотекарь: {librarians.Text}\n" +
                $"Дата начисления: {fineDate.Text}\n\n" +
                "Перед подтверждением проверьте " +
                "историю штрафов читателя.\n" +
                "Подтвердить начисление?",
                "Подтверждение",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (answer != DialogResult.Yes)
                return;

            repository.AddFine(
                readerId,
                librarianId,
                amount);

            amountBox.Clear();
            librarians.SelectedIndex = -1;

            LoadReaderData();
            UpdateAddButton();

            MessageBox.Show(
                "Штраф начислен.",
                "Штрафы",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private bool TryParseAmount(out decimal amount)
        {
            string text = amountBox.Text
                .Replace(" ", "")
                .Replace("\u00A0", "")
                .Replace(',', '.');

            return decimal.TryParse(
                    text,
                    NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out amount)
                && amount > 0
                && amount <= MaxAmount
                && Math.Round(amount, 2) == amount;
        }

        private void ClearAddPage()
        {
            readerTimer.Stop();

            readerSearch.Clear();

            SetGridData(readerGrid, null, SearchHint);

            ClearReader();

            amountBox.Clear();
            librarians.SelectedIndex = -1;

            RefreshDate();
        }

        private void RefreshDate()
        {
            fineDate.Text = repository.GetServerDate()
                .ToString("dd.MM.yyyy");
        }

        // ==========================================
        // Поиск и пагинация журнала
        // ==========================================

        private void ScheduleJournalSearch()
        {
            if (changingFilters || tabs.SelectedIndex != 1)
                return;

            currentPage = 1;

            previousButton.Enabled = false;
            nextButton.Enabled = false;

            journalTimer.Stop();
            journalTimer.Start();
        }

        private void ApplyJournalFilters()
        {
            journalTimer.Stop();
            currentPage = 1;

            LoadJournal();
        }

        private void LoadJournal()
        {
            journalTimer.Stop();

            previousButton.Enabled = false;
            nextButton.Enabled = false;

            DateTime? from = dateFrom.Checked
                ? dateFrom.Value.Date
                : null;

            DateTime? to = dateTo.Checked
                ? dateTo.Value.Date
                : null;

            if (from.HasValue &&
                to.HasValue &&
                from.Value > to.Value)
            {
                currentPage = 1;
                totalPages = 1;

                SetGridData(
                    journalGrid,
                    null,
                    "Проверьте период: " +
                    "начальная дата позже конечной");

                journalCount.Text = "Период указан неверно";
                journalTotal.Text = "";
                pageLabel.Text = "Страница —";

                return;
            }

            int librarianId =
                journalLibrarians.SelectedValue is int id
                    ? id
                    : 0;

            string search = journalSearch.Text.Trim();

            // Количество и сумма по всей выборке

            var summary = repository.GetFinesSummary(
                search,
                from,
                to,
                librarianId);

            long totalCount = summary.Count;
            decimal totalAmount = summary.Total;

            // Количество страниц

            totalPages = Math.Max(
                1L,
                totalCount / PageSize +
                (totalCount % PageSize == 0 ? 0 : 1));

            currentPage = Math.Clamp(
                currentPage, 1L, totalPages);

            // Загружаем только текущую страницу

            DataTable data = repository.GetFinesPage(
                search,
                from,
                to,
                librarianId,
                currentPage,
                PageSize);

            SetGridData(
                journalGrid,
                data,
                "По заданным условиям начислений нет");

            // Диапазон отображаемых записей

            long first = data.Rows.Count == 0
                ? 0
                : (currentPage - 1) * PageSize + 1;

            long last = data.Rows.Count == 0
                ? 0
                : first + data.Rows.Count - 1;

            journalCount.Text = totalCount == 0
                ? "Количество записей: 0"
                : $"Записи {first:N0}–{last:N0} " +
                  $"из {totalCount:N0}";

            journalTotal.Text =
                $"Начислено: {totalAmount:N2} ₸";

            pageLabel.Text =
                $"Страница {currentPage:N0} из {totalPages:N0}";

            previousButton.Enabled = currentPage > 1;
            nextButton.Enabled = currentPage < totalPages;
        }

        private void ResetJournalFilters(bool currentMonth)
        {
            bool previousState = changingFilters;
            changingFilters = true;

            journalTimer.Stop();

            try
            {
                journalSearch.Clear();

                journalLibrarians.SelectedIndex =
                    journalLibrarians.Items.Count > 0
                        ? 0
                        : -1;

                DateTime today = repository.GetServerDate();

                dateFrom.Value =
                    new DateTime(today.Year, today.Month, 1);

                dateTo.Value = today;

                dateFrom.Checked = currentMonth;
                dateTo.Checked = currentMonth;

                currentPage = 1;
                totalPages = 1;
            }
            finally
            {
                changingFilters = previousState;
            }
        }

        // ==========================================
        // Общие методы
        // ==========================================

        private void OnTabChanged()
        {
            if (tabs.SelectedIndex == 1)
            {
                readerTimer.Stop();
                LoadJournal();
            }
            else
            {
                journalTimer.Stop();

                RefreshDate();

                if (readerId > 0)
                {
                    LoadReaderData();
                    UpdateAddButton();
                }
                else if (!string.IsNullOrWhiteSpace(
                    readerSearch.Text))
                {
                    SearchReaders();
                }
            }
        }

        private void LoadLibrarians()
        {
            DataTable data = repository.GetLibrarians();

            BindLibrarians(librarians, data);

            DataTable withAll = data.Copy();

            DataRow all = withAll.NewRow();

            all["код_библиотекаря"] = 0;
            all["ФИО"] = "Все библиотекари";

            withAll.Rows.InsertAt(all, 0);

            BindLibrarians(journalLibrarians, withAll);
        }

        private static void BindLibrarians(
            ComboBox combo,
            DataTable data)
        {
            combo.DisplayMember = "ФИО";
            combo.ValueMember = "код_библиотекаря";
            combo.DataSource = data;
            combo.SelectedIndex = -1;
        }

        private static decimal GetTotal(DataTable data)
        {
            return data.AsEnumerable()
                .Sum(row =>
                    row.Field<decimal?>("Сумма, ₸") ?? 0m);
        }

        private static void Warn(
            string text,
            Control control)
        {
            MessageBox.Show(
                text,
                "Штрафы",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            control.Focus();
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
                    "Ошибка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        // ==========================================
        // Элементы интерфейса
        // ==========================================

        private static TableLayoutPanel CreateLayout()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                Margin = Padding.Empty
            };

            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            return layout;
        }

        private static void AddRow(
            TableLayoutPanel layout,
            Control control,
            SizeType type = SizeType.AutoSize,
            float size = 0)
        {
            control.Dock = DockStyle.Fill;

            layout.RowStyles.Add(
                new RowStyle(type, size));

            layout.RowCount = layout.RowStyles.Count;

            layout.Controls.Add(
                control,
                0,
                layout.RowCount - 1);
        }

        private static FlowLayoutPanel CreateFlow(
            params Control[] controls)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 2, 0, 2)
            };

            panel.Controls.AddRange(controls);

            return panel;
        }

        private static FlowLayoutPanel Field(
            string title,
            Control control,
            int width = 0)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 16, 0)
            };

            if (width > 0)
                control.Width = width;

            control.Margin = new Padding(0, 3, 0, 0);

            panel.Controls.Add(new Label
            {
                Text = title,
                AutoSize = true,
                Margin = Padding.Empty
            });

            panel.Controls.Add(control);

            return panel;
        }

        private static Label BoldLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = new Font(DefaultFont, FontStyle.Bold),
                Margin = new Padding(0, 6, 0, 3)
            };
        }

        private static Button CreateButton(string text)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                MinimumSize = new Size(100, 28),
                Margin = new Padding(0, 0, 8, 0),
                UseVisualStyleBackColor = true
            };
        }

        private static void SetupDatePicker(
            DateTimePicker picker)
        {
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "dd.MM.yyyy";
            picker.ShowCheckBox = true;
            picker.Checked = false;
        }

        private static DataGridView CreateGrid()
        {
            var grid = new DataGridView
            {
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                RowHeadersVisible = false,

                SelectionMode =
                    DataGridViewSelectionMode.FullRowSelect,

                AutoSizeColumnsMode =
                    DataGridViewAutoSizeColumnsMode.Fill,

                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 2, 0, 2)
            };

            grid.RowTemplate.Height = 24;

            grid.DataBindingComplete +=
                (s, e) => FormatGrid(grid);

            var hint = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.GrayText
            };

            grid.Controls.Add(hint);
            grid.Tag = hint;

            return grid;
        }

        private static void SetGridData(
            DataGridView grid,
            DataTable? data,
            string emptyText)
        {
            grid.DataSource = data;
            grid.ClearSelection();

            if (grid.Tag is Label hint)
            {
                hint.Text = emptyText;

                hint.Visible =
                    data == null || data.Rows.Count == 0;

                if (hint.Visible)
                    hint.BringToFront();
            }
        }

        private static void FormatGrid(DataGridView grid)
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                column.FillWeight =
                    ColumnWeights.GetValueOrDefault(
                        column.Name, 100f);

                // Сортировка журнала выполняется в SQL,
                // а не внутри одной страницы.

                column.SortMode =
                    DataGridViewColumnSortMode.NotSortable;

                if (column.Name == "Дата начисления")
                    column.HeaderText = "Дата";

                else if (column.Name == "Код читателя")
                    column.HeaderText = "Код";

                if (column.ValueType == typeof(DateTime))
                {
                    column.DefaultCellStyle.Format =
                        "dd.MM.yyyy";

                    column.DefaultCellStyle.NullValue = "—";
                }
                else if (column.ValueType == typeof(decimal))
                {
                    column.DefaultCellStyle.Format = "N2";

                    column.DefaultCellStyle.Alignment =
                        DataGridViewContentAlignment.MiddleRight;
                }
            }
        }
    }
}