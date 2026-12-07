using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace LibraryHub
{
    public class ReportsForm : UserControl
    {
        private readonly ReportRepository repository = new ReportRepository();

        private ComboBox reporttype = new ComboBox();
        private ComboBox librarian = new ComboBox();
        private ComboBox shelf = new ComboBox();

        private DateTimePicker datefrom = new DateTimePicker();
        private DateTimePicker dateto = new DateTimePicker();

        private NumericUpDown year = new NumericUpDown();

        private Label fromlabel = new Label();
        private Label tolabel = new Label();
        private Label librarianlabel = new Label();
        private Label shelflabel = new Label();
        private Label yearlabel = new Label();
        private Label resultlabel = new Label();

        private DataGridView reporttable = new DataGridView();

        private Button generatebutton = new Button();
        private Button resetbutton = new Button();
        private Button excelbutton = new Button();
        private Button pdfbutton = new Button();

        private string reporttitle = "";
        private string reportparameters = "";
        public ReportsForm()
        {
            Dock = DockStyle.Fill;

            createlayout();
            loadfilters();
            resetfilters();
        }

        // создание интерфейса
        private void createlayout()
        {
            TableLayoutPanel layout = new TableLayoutPanel();

            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(15);
            layout.ColumnCount = 1;
            layout.RowCount = 5;

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));

            Controls.Add(layout);

            Label title = new Label();
            title.Text = "Отчёты";
            title.Font = new Font("Segoe UI", 18, FontStyle.Bold);
            title.Dock = DockStyle.Fill;

            layout.Controls.Add(title, 0, 0);

            // параметры отчёта
            FlowLayoutPanel filters = new FlowLayoutPanel();

            filters.Dock = DockStyle.Fill;
            filters.AutoSize = true;
            filters.WrapContents = true;

            layout.Controls.Add(filters, 0, 1);

            Label reportlabel = new Label();

            reporttype.DropDownStyle = ComboBoxStyle.DropDownList;
            reporttype.Width = 250;

            reporttype.Items.AddRange(new object[]
            {
                "Движение книг",
                "Просроченные выдачи",
                "Финансовый отчёт",
                "Состояние книжного фонда",
                "Активность читателей",
                "Читатели по году рождения"
            });

            addfield(filters, reportlabel, "Вид отчёта", reporttype);

            datefrom.Format = DateTimePickerFormat.Short;
            dateto.Format = DateTimePickerFormat.Short;

            datefrom.Width = 120;
            dateto.Width = 120;

            addfield(filters, fromlabel, "Дата начала", datefrom);
            addfield(filters, tolabel, "Дата окончания", dateto);

            librarian.DropDownStyle = ComboBoxStyle.DropDownList;
            librarian.Width = 230;

            addfield(filters, librarianlabel, "Библиотекарь", librarian);

            shelf.DropDownStyle = ComboBoxStyle.DropDownList;
            shelf.Width = 150;

            addfield(filters, shelflabel, "Стеллаж", shelf);

            year.Minimum = 1900;
            year.Maximum = DateTime.Today.Year;
            year.Width = 100;

            addfield(filters, yearlabel, "Год рождения", year);

            // кнопки
            FlowLayoutPanel buttons = new FlowLayoutPanel();

            buttons.Dock = DockStyle.Fill;

            generatebutton.Text = "Сформировать";
            generatebutton.Size = new Size(150, 32);

            resetbutton.Text = "Сбросить";
            resetbutton.Size = new Size(100, 32);

            buttons.Controls.Add(generatebutton);
            buttons.Controls.Add(resetbutton);
            excelbutton.Text = "Экспорт в Excel";
            excelbutton.Size = new Size(145, 32);
            excelbutton.Enabled = false;

            pdfbutton.Text = "Экспорт в PDF";
            pdfbutton.Size = new Size(145, 32);
            pdfbutton.Enabled = false;

            buttons.Controls.Add(excelbutton);
            buttons.Controls.Add(pdfbutton);

            layout.Controls.Add(buttons, 0, 2);

            // таблица отчёта
            reporttable.Dock = DockStyle.Fill;
            reporttable.ReadOnly = true;
            reporttable.AllowUserToAddRows = false;
            reporttable.AllowUserToDeleteRows = false;
            reporttable.RowHeadersVisible = false;
            reporttable.MultiSelect = false;

            reporttable.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;

            reporttable.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            reporttable.BackgroundColor = Color.White;

            layout.Controls.Add(reporttable, 0, 3);

            resultlabel.Dock = DockStyle.Fill;
            resultlabel.TextAlign = ContentAlignment.MiddleLeft;
            resultlabel.Text = "Сформируйте отчёт";

            layout.Controls.Add(resultlabel, 0, 4);

            // события

            reporttype.SelectedIndexChanged += (s, e) => updatefilters();

            generatebutton.Click += (s, e) => generatereport();

            resetbutton.Click += (s, e) => resetfilters();

            datefrom.ValueChanged += (s, e) => clearreport();
            dateto.ValueChanged += (s, e) => clearreport();

            librarian.SelectedIndexChanged += (s, e) => clearreport();
            shelf.SelectedIndexChanged += (s, e) => clearreport();

            year.ValueChanged += (s, e) => clearreport();
            excelbutton.Click += (s, e) => exportreport(true);

            pdfbutton.Click += (s, e) => exportreport(false);
        }

        // добавление поля с подписью
        private void addfield(FlowLayoutPanel filters, Label label,
            string text, Control control)
        {
            FlowLayoutPanel field = new FlowLayoutPanel();

            field.FlowDirection = FlowDirection.TopDown;
            field.WrapContents = false;
            field.AutoSize = true;
            field.Margin = new Padding(0, 0, 15, 10);

            label.Text = text;
            label.AutoSize = true;

            field.Controls.Add(label);
            field.Controls.Add(control);

            filters.Controls.Add(field);
        }

        // загрузка библиотекарей и стеллажей
        private void loadfilters()
        {
            try
            {
                DataTable librarians = repository.getlibrarians();

                DataRow all = librarians.NewRow();

                all["код_библиотекаря"] = 0;
                all["ФИО"] = "Все библиотекари";

                librarians.Rows.InsertAt(all, 0);

                librarian.DisplayMember = "ФИО";
                librarian.ValueMember = "код_библиотекаря";
                librarian.DataSource = librarians;

                DataTable shelves = repository.getshelves();

                DataRow allshelves = shelves.NewRow();

                allshelves["код_стеллажа"] = 0;
                allshelves["наименование"] = "Все стеллажи";

                shelves.Rows.InsertAt(allshelves, 0);

                shelf.DisplayMember = "наименование";
                shelf.ValueMember = "код_стеллажа";
                shelf.DataSource = shelves;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Ошибка загрузки данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        // отображение нужных параметров
        private void updatefilters()
        {
            int index = reporttype.SelectedIndex;

            bool period = index == 0 || index == 2 || index == 4;
            bool staff = index == 0 || index == 2;

            datefrom.Parent!.Visible = period;
            dateto.Parent!.Visible = period;

            librarian.Parent!.Visible = staff;
            shelf.Parent!.Visible = index == 3;
            year.Parent!.Visible = index == 5;

            clearreport();
        }

        // формирование отчёта
        private void generatereport()
        {
            clearreport();

            int index = reporttype.SelectedIndex;

            if (index == 0 || index == 2 || index == 4)
            {
                if (datefrom.Value.Date > dateto.Value.Date)
                {
                    MessageBox.Show(
                        "Дата начала не может быть позже даты окончания.");

                    return;
                }
            }

            try
            {
                DataTable table;

                int librarianid = 0;
                int shelfid = 0;

                if (librarian.SelectedValue is int)
                {
                    librarianid = (int)librarian.SelectedValue;
                }

                if (shelf.SelectedValue is int)
                {
                    shelfid = (int)shelf.SelectedValue;
                }

                switch (index)
                {
                    case 0:
                        table = repository.getmovements(
                            datefrom.Value,
                            dateto.Value,
                            librarianid);
                        break;

                    case 1:
                        table = repository.getoverdue();
                        break;

                    case 2:
                        table = repository.getfines(
                            datefrom.Value,
                            dateto.Value,
                            librarianid);
                        break;

                    case 3:
                        table = repository.getstock(shelfid);
                        break;

                    case 4:
                        table = repository.getreaderactivity(
                            datefrom.Value,
                            dateto.Value);
                        break;

                    case 5:
                        table = repository.getreadersbyyear(
                            (int)year.Value);
                        break;

                    default:
                        return;
                }

                reporttable.DataSource = table;
                reporttitle = reporttype.Text;
                reportparameters = getparameters();

                excelbutton.Enabled = table.Rows.Count > 0;
                pdfbutton.Enabled = table.Rows.Count > 0;

                // формат отображения дат и денежных сумм
                foreach (DataGridViewColumn column in reporttable.Columns)
                {
                    if (column.ValueType == typeof(DateTime))
                    {
                        column.DefaultCellStyle.Format = "dd.MM.yyyy";
                    }

                    if (column.ValueType == typeof(decimal))
                    {
                        column.DefaultCellStyle.Format = "N2";
                    }
                }

                resultlabel.Text =
                    "Количество записей: " + table.Rows.Count;

                if (table.Rows.Count == 0)
                {
                    resultlabel.Text = "Данные не найдены";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Ошибка формирования отчёта",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        // очистка таблицы
        private void clearreport()
        {
            reporttable.DataSource = null;

            resultlabel.Text = "Сформируйте отчёт";

            excelbutton.Enabled = false;
            pdfbutton.Enabled = false;

            reporttitle = "";
            reportparameters = "";
        }

        // Параметры сформированного отчёта
        private string getparameters()
        {
            string period =
                $"Период: {datefrom.Value:dd.MM.yyyy} — " +
                $"{dateto.Value:dd.MM.yyyy}";

            switch (reporttype.SelectedIndex)
            {
                case 0:
                case 2:
                    return period +
                        $"; Библиотекарь: {librarian.Text}";

                case 1:
                    return "Текущие просроченные выдачи";

                case 3:
                    return $"Стеллаж: {shelf.Text}";

                case 4:
                    return period;

                case 5:
                    return $"Год рождения: {year.Value}";

                default:
                    return "";
            }
        }

        // Сохранение сформированного отчёта
        private void exportreport(bool excel)
        {
            if (reporttable.DataSource is not DataTable table ||
                table.Rows.Count == 0)
            {
                MessageBox.Show(
                    "Сначала сформируйте отчёт.");

                return;
            }

            using SaveFileDialog dialog = new SaveFileDialog();

            dialog.Title = "Сохранение отчёта";

            dialog.Filter = excel
                ? "Excel (*.xlsx)|*.xlsx"
                : "PDF (*.pdf)|*.pdf";

            dialog.DefaultExt = excel ? "xlsx" : "pdf";
            dialog.AddExtension = true;
            dialog.OverwritePrompt = true;

            dialog.FileName =
                $"{reporttitle}_{DateTime.Now:yyyy-MM-dd}";

            if (dialog.ShowDialog() != DialogResult.OK)
                return;

            try
            {
                if (excel)
                {
                    ReportExporter.ExportExcel(
                        table,
                        reporttitle,
                        reportparameters,
                        dialog.FileName);
                }
                else
                {
                    ReportExporter.ExportPdf(
                        table,
                        reporttitle,
                        reportparameters,
                        dialog.FileName);
                }

                MessageBox.Show(
                    "Отчёт успешно сохранён.",
                    "Экспорт",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Ошибка экспорта",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        // сброс параметров
        private void resetfilters()
        {
            reporttype.SelectedIndex = 0;

            datefrom.Value = new DateTime(
                DateTime.Today.Year,
                DateTime.Today.Month,
                1);

            dateto.Value = DateTime.Today;

            if (librarian.Items.Count > 0)
            {
                librarian.SelectedIndex = 0;
            }

            if (shelf.Items.Count > 0)
            {
                shelf.SelectedIndex = 0;
            }

            year.Value = 2000;

            updatefilters();
        }
    }
}