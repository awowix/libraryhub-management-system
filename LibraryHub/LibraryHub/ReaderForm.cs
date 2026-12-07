using System.Data;
using Microsoft.Data.SqlClient;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public class ReaderForm : Form
{
    private readonly ReaderRepository repository = new ReaderRepository();
    private readonly int? readerid;
    private bool viewing;

    private readonly TextBox namebox = new TextBox();
    private readonly TextBox phonebox = new TextBox();
    private readonly TextBox addressbox = new TextBox();
    private readonly TextBox workplacebox = new TextBox();
    private readonly TextBox professionbox = new TextBox();
    private readonly ComboBox genderbox = new ComboBox();
    private readonly DateTimePicker birthpicker = new DateTimePicker();
    private readonly CheckBox unknownbirth = new CheckBox();

    private readonly Panel content = new Panel();
    private readonly Label heading = new Label();

    public ReaderForm(int? id = null, bool viewonly = false)
    {
        readerid = id;
        viewing = viewonly && id.HasValue;
        Text = "LibraryHub — Читатель";
        Size = new Size(680, 690);
        MinimumSize = new Size(600, 620);
        StartPosition = FormStartPosition.CenterParent;
        genderbox.DropDownStyle = ComboBoxStyle.DropDownList;
        genderbox.Items.AddRange(new object[] { "Не указан", "М", "Ж" });
        genderbox.SelectedIndex = 0;
        birthpicker.Format = DateTimePickerFormat.Short;
        birthpicker.Width = 150;
        unknownbirth.Text = "Не указана";
        unknownbirth.AutoSize = true;
        unknownbirth.Checked = true;
        unknownbirth.CheckedChanged += (s, e) =>
            birthpicker.Enabled = !unknownbirth.Checked;
        if (readerid.HasValue)
            loadreader();
        buildinterface();
    }

    private void buildinterface()
    {
        Controls.Clear();
        TableLayoutPanel root = layout();
        root.Padding = new Padding(28, 20, 28, 20);
        Controls.Add(root);
        heading.Text = viewing ? namebox.Text : readerid.HasValue ? "Редактирование читателя" : "Новый читатель";
        heading.Dock = DockStyle.Top;
        heading.Height = 55;
        heading.AutoEllipsis = true;
        string subtitle = readerid.HasValue ? $"Читатель №{readerid.Value}" : "Заполните данные нового читателя";
        Panel header = new Panel();
        header.Controls.Add(new Label { Text = subtitle, Dock = DockStyle.Top, Height = 30 });
        header.Controls.Add(heading);
        addrow(root, header, SizeType.Absolute, 105);
        content.Padding = new Padding(20);
        content.AutoScroll = true;
        addrow(root, content, SizeType.Percent, 100);
        Button close = button("Закрыть", (sender, e) => Close());
        Button action = viewing ? button("Редактировать", edit) : button("Сохранить", savereader);
        FlowLayoutPanel buttons = bar(close, action);
        buttons.FlowDirection = FlowDirection.RightToLeft;
        buttons.WrapContents = false;
        buttons.Padding = new Padding(0, 12, 0, 0);
        addrow(root, buttons, SizeType.Absolute, 65);
        showfields();
    }

    private void edit(object? sender, EventArgs e)
    {
        viewing = false;
        buildinterface();
    }

    private static TableLayoutPanel makegrid(int rows)
    {
        TableLayoutPanel panel = layout(2);
        panel.Dock = DockStyle.Top;
        panel.AutoSize = true;
        panel.RowCount = rows;
        for (int row = 0; row < rows; row++)
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        return panel;
    }

    // поля остаются на своих местах при переходе из просмотра в редактирование
    private void showfields()
    {
        content.Controls.Clear();
        TableLayoutPanel panel = makegrid(4);
        Control birth = birthpicker;
        if (!viewing)
        {
            FlowLayoutPanel birthpanel = bar(birthpicker, unknownbirth);
            birthpanel.WrapContents = false;
            birth = birthpanel;
        }
        string date = unknownbirth.Checked ? "Не указано" : birthpicker.Value.ToString("dd.MM.yyyy");
        addcell(panel, viewing ? "ФИО" : "ФИО *", namebox, namebox.Text, 0);
        addcell(panel, "Телефон", phonebox, phonebox.Text, 1);
        addcell(panel, "Адрес проживания", addressbox, addressbox.Text, 2);
        addcell(panel, "Дата рождения", birth, date, 3);
        addcell(panel, "Пол", genderbox, genderbox.Text, 4);
        addcell(panel, "Профессия", professionbox, professionbox.Text, 5);
        addcell(panel, "Место работы / учёбы", workplacebox, workplacebox.Text, 6);
        content.Controls.Add(panel);
    }

    private void addcell(TableLayoutPanel panel, string caption, Control input, string value, int position)
    {
        Panel cell = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 12, 5) };
        Label title = new Label { Text = caption, Dock = DockStyle.Top, Height = 25 };
        if (viewing)
        {
            input = new Label
            {
                Text = string.IsNullOrWhiteSpace(value) ? "Не указано" : value,
                Dock = DockStyle.Fill,
                AutoEllipsis = true
            };
        }
        else
        {
            input.Dock = DockStyle.Top;
            input.Height = 32;
        }
        cell.Controls.Add(input);
        cell.Controls.Add(title);
        panel.Controls.Add(cell, position % 2, position / 2);
    }

    private void loadreader()
    {
        try
        {
            DataRow? row = repository.getreaderbyid(readerid!.Value);
            if (row == null)
            {
                MessageBox.Show("Читатель не найден.");
                Shown += (s, e) => Close();
                return;
            }
            namebox.Text = row["ФИО"].ToString();
            phonebox.Text = row["Телефон"].ToString();
            addressbox.Text = row["Адрес"].ToString();
            workplacebox.Text = row["Место работы/учёбы"].ToString();
            professionbox.Text = row["Профессия"].ToString();
            string gender = row["Пол"].ToString() ?? "";
            genderbox.SelectedItem = gender == "М" || gender == "Ж"
                    ? gender : "Не указан";
            if (row["Дата рождения"] != DBNull.Value)
            {
                birthpicker.Value = Convert.ToDateTime(row["Дата рождения"]);
                unknownbirth.Checked = false;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка загрузки:\n" + ex.Message);
        }
    }

    // пустые необязательные поля потом станут null в бд
    private void savereader(object? sender, EventArgs e)
    {
        string name = namebox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Введите ФИО читателя.");
            namebox.Focus();
            return;
        }
        if (name.Length > 100 || phonebox.Text.Trim().Length > 20 || addressbox.Text.Trim().Length > 200 ||
            workplacebox.Text.Trim().Length > 150 || professionbox.Text.Trim().Length > 100)
        {
            MessageBox.Show("Превышена допустимая длина поля.");
            return;
        }
        DateTime? birthdate = unknownbirth.Checked
            ? null : birthpicker.Value.Date;
        string? gender = genderbox.SelectedIndex == 0
            ? null : genderbox.Text;
        try
        {
            int result = readerid.HasValue
                ? repository.updatereader(readerid.Value, name, phonebox.Text,
                    addressbox.Text, birthdate, gender,
                    workplacebox.Text, professionbox.Text)
                : repository.addreader(name, phonebox.Text, addressbox.Text, birthdate, gender,
                    workplacebox.Text, professionbox.Text);
            if (result == 0)
            {
                MessageBox.Show("Запись не найдена.");
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (SqlException ex)
            when (ex.Number == 2601 || ex.Number == 2627)
        {
            MessageBox.Show("Такой телефон уже зарегистрирован.");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Ошибка сохранения:\n" + ex.Message);
        }
    }
}
