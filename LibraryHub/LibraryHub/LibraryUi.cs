using System.Data;

namespace LibraryHub;

internal static class LibraryUi
{
    internal static TableLayoutPanel layout(int columns = 1)
    {
        TableLayoutPanel panel = new TableLayoutPanel();
        panel.Dock = DockStyle.Fill;
        panel.ColumnCount = columns;
        panel.GrowStyle = TableLayoutPanelGrowStyle.AddRows;
        panel.Margin = Padding.Empty;
        for (int column = 0; column < columns; column++)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        return panel;
    }

    internal static void addrow(TableLayoutPanel panel, Control control,
        SizeType type = SizeType.AutoSize, float size = 0, int span = 1)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(type, size));
        control.Dock = DockStyle.Fill;
        panel.Controls.Add(control, 0, row);
        if (span > 1)
            panel.SetColumnSpan(control, span);
    }

    internal static FlowLayoutPanel bar(params Control[] controls)
    {
        FlowLayoutPanel panel = new FlowLayoutPanel();
        panel.AutoSize = true;
        panel.Controls.AddRange(controls);
        return panel;
    }

    internal static Label label(string text)
    {
        return new Label { Text = text, AutoSize = true };
    }

    internal static FlowLayoutPanel field(string title, Control control, int width = 0)
    {
        FlowLayoutPanel panel = bar(label(title), control);
        panel.FlowDirection = FlowDirection.TopDown;
        panel.WrapContents = false;
        panel.Margin = new Padding(0, 0, 16, 0);
        if (width > 0)
            control.Width = width;
        return panel;
    }

    internal static Button button(string text, EventHandler? click = null)
    {
        Button result = new Button { Text = text, AutoSize = true };
        if (click != null)
            result.Click += click;
        return result;
    }

    internal static DataGridView grid()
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

    internal static void bindcombo(ComboBox combo, DataTable data, string display, string value)
    {
        combo.DisplayMember = display;
        combo.ValueMember = value;
        combo.DataSource = data;
        combo.SelectedIndex = -1;
    }

    internal static void addall(DataTable data, string key, string display, string text)
    {
        DataRow row = data.NewRow();
        row[key] = 0;
        row[display] = text;
        data.Rows.InsertAt(row, 0);
    }

    internal static void formatcolumn(DataGridViewColumn column)
    {
        if (column.ValueType == typeof(DateTime))
            column.DefaultCellStyle.Format = "dd.MM.yyyy";
        else if (column.ValueType == typeof(decimal))
            column.DefaultCellStyle.Format = "N2";
    }

    internal static void showerror(Exception error, MessageBoxIcon icon, string title = "Ошибка")
    {
        MessageBox.Show(error.Message, title, MessageBoxButtons.OK, icon);
    }

    internal static void run(Action action, MessageBoxIcon icon = MessageBoxIcon.Warning, string title = "Ошибка")
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            showerror(error, icon, title);
        }
    }
    internal static TableLayoutPanel tab(TabControl tabs, string title, int padding = 0)
    {
        TabPage page = new TabPage(title) { Padding = new Padding(padding) };
        TableLayoutPanel panel = layout();
        page.Controls.Add(panel);
        tabs.TabPages.Add(page);
        return panel;
    }

    internal static void addpair(TableLayoutPanel panel, string title, Control input)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Label caption = label(title);
        caption.Anchor = AnchorStyles.Left;
        panel.Controls.Add(caption, 0, row);
        panel.Controls.Add(input, 1, row);
    }
}
