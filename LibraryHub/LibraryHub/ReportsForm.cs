using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public class ReportsForm : UserControl
{
    private readonly ReportRepository repository = new ReportRepository();

    private readonly ComboBox reporttype = new ComboBox();
    private readonly ComboBox librarian = new ComboBox();
    private readonly ComboBox shelf = new ComboBox();

    private readonly DateTimePicker datefrom = new DateTimePicker();
    private readonly DateTimePicker dateto = new DateTimePicker();

    private readonly NumericUpDown year = new NumericUpDown();

    private readonly Label resultlabel = new Label();

    private readonly DataGridView reporttable = grid();

    private readonly Button excelbutton = new Button();
    private readonly Button pdfbutton = new Button();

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
        TableLayoutPanel page = layout();
        page.Padding = new Padding(15);
        Controls.Add(page);
        addrow(page, label("Отчёты"));
        reporttype.DropDownStyle = ComboBoxStyle.DropDownList;
        reporttype.Items.AddRange(new object[]
        {
            "Движение книг", "Просроченные выдачи", "Финансовый отчёт",
            "Состояние книжного фонда", "Активность читателей", "Читатели по году рождения"
        });
        datefrom.Format = DateTimePickerFormat.Short;
        dateto.Format = DateTimePickerFormat.Short;
        librarian.DropDownStyle = ComboBoxStyle.DropDownList;
        shelf.DropDownStyle = ComboBoxStyle.DropDownList;
        year.Minimum = 1900;
        year.Maximum = DateTime.Today.Year;
        addrow(page, bar(field("Вид отчёта", reporttype, 250), field("Дата начала", datefrom, 120),
            field("Дата окончания", dateto, 120), field("Библиотекарь", librarian, 230),
            field("Стеллаж", shelf, 150), field("Год рождения", year, 100)));
        excelbutton.Text = "Экспорт в Excel";
        excelbutton.AutoSize = true;
        pdfbutton.Text = "Экспорт в PDF";
        pdfbutton.AutoSize = true;
        addrow(page, bar(button("Сформировать", (sender, e) => generatereport()),
            button("Сбросить", (sender, e) => resetfilters()), excelbutton, pdfbutton));
        addrow(page, reporttable, SizeType.Percent, 100);
        resultlabel.AutoSize = true;
        addrow(page, resultlabel);
        clearreport();
        reporttype.SelectedIndexChanged += (sender, e) => updatefilters();
        datefrom.ValueChanged += filterchanged;
        dateto.ValueChanged += filterchanged;
        librarian.SelectedIndexChanged += filterchanged;
        shelf.SelectedIndexChanged += filterchanged;
        year.ValueChanged += filterchanged;
        excelbutton.Click += (sender, e) => exportreport(true);
        pdfbutton.Click += (sender, e) => exportreport(false);
    }

    private void filterchanged(object? sender, EventArgs e)
    {
        clearreport();
    }

    // добавление поля с подписью

    // загрузка библиотекарей и стеллажей
    private void loadfilters()
    {
        try
        {
            DataTable librarians = repository.getlibrarians();
            addall(librarians, "код_библиотекаря", "ФИО", "Все библиотекари");
            librarian.DisplayMember = "ФИО";
            librarian.ValueMember = "код_библиотекаря";
            librarian.DataSource = librarians;
            DataTable shelves = repository.getshelves();
            addall(shelves, "код_стеллажа", "наименование", "Все стеллажи");
            shelf.DisplayMember = "наименование";
            shelf.ValueMember = "код_стеллажа";
            shelf.DataSource = shelves;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки данных", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // показываем только фильтры выбранного отчета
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
        if ((index == 0 || index == 2 || index == 4) && datefrom.Value.Date > dateto.Value.Date)
        {
            MessageBox.Show("Дата начала не может быть позже даты окончания.");
            return;
        }
        try
        {
            DataTable table;
            int librarianid = librarian.SelectedValue is int staffid ? staffid : 0;
            int shelfid = shelf.SelectedValue is int id ? id : 0;
            switch (index)
            {
                case 0:
                    table = repository.getmovements(datefrom.Value, dateto.Value, librarianid);
                    break;
                case 1:
                    table = repository.getoverdue();
                    break;
                case 2:
                    table = repository.getfines(datefrom.Value, dateto.Value, librarianid);
                    break;
                case 3:
                    table = repository.getstock(shelfid);
                    break;
                case 4:
                    table = repository.getreaderactivity(datefrom.Value, dateto.Value);
                    break;
                case 5:
                    table = repository.getreadersbyyear((int)year.Value);
                    break;
                default:
                    return;
            }
            reporttable.DataSource = table;
            reporttitle = reporttype.Text;
            reportparameters = getparameters();
            excelbutton.Enabled = table.Rows.Count > 0;
            pdfbutton.Enabled = table.Rows.Count > 0;
            foreach (DataGridViewColumn column in reporttable.Columns)
                formatcolumn(column);
            resultlabel.Text = table.Rows.Count == 0 ? "Данные не найдены" : $"Количество записей: {table.Rows.Count}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка формирования отчёта", MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    // после смены фильтра старый отчет больше нельзя сохранить
    private void clearreport()
    {
        reporttable.DataSource = null;
        resultlabel.Text = "Сформируйте отчёт";
        excelbutton.Enabled = false;
        pdfbutton.Enabled = false;
        reporttitle = "";
        reportparameters = "";
    }

    // запоминаем параметры, с которыми построили таблицу
    private string getparameters()
    {
        string period = $"Период: {datefrom.Value:dd.MM.yyyy} — " + $"{dateto.Value:dd.MM.yyyy}";
        switch (reporttype.SelectedIndex)
        {
            case 0:
            case 2:
                return period + $"; Библиотекарь: {librarian.Text}";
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

    // сохранение сформированного отчёта
    private void exportreport(bool excel)
    {
        if (reporttable.DataSource is not DataTable table || table.Rows.Count == 0)
        {
            MessageBox.Show("Сначала сформируйте отчёт.");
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
        dialog.FileName = $"{reporttitle}_{DateTime.Now:yyyy-MM-dd}";
        if (dialog.ShowDialog() != DialogResult.OK)
            return;
        try
        {
            if (excel)
            {
                ReportExporter.exportexcel(table, reporttitle, reportparameters, dialog.FileName);
            }
            else
            {
                ReportExporter.exportpdf(table, reporttitle, reportparameters, dialog.FileName);
            }
            MessageBox.Show("Отчёт успешно сохранён.", "Экспорт", MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка экспорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
    // сброс параметров
    private void resetfilters()
    {
        reporttype.SelectedIndex = 0;
        datefrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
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
