using System.Data;
using static LibraryHub.LibraryUi;

namespace LibraryHub;

public enum StockOperation
{
    receive,
    writeoff,
    transfer
}

public class StockOperationForm : Form
{
    private readonly StockRepository repository = new();

    private readonly StockOperation operation;
    private readonly int bookid;
    private readonly DataTable stock;

    private readonly ComboBox sourceshelf = new();
    private readonly ComboBox targetshelf = new();

    private readonly NumericUpDown quantity = new()
    {
        Minimum = 1, Maximum = int.MaxValue,
        Value = 1
    };

    private readonly NumericUpDown deposit = new()
    {
        Minimum = 0,
        Maximum = 922337203685477.58m,
        DecimalPlaces = 2,
        ThousandsSeparator = true
    };

    private readonly Label availablelabel = new();
    private readonly Label deposithint = new();

    private readonly Button confirmbutton = button("Подтвердить");

    public StockOperationForm(StockOperation operation, int bookid, string bookname, int selectedshelf = 0)
    {
        this.operation = operation;
        this.bookid = bookid;
        stock = repository.getbookstock(bookid);
        switch (operation)
        {
            case StockOperation.receive:
                Text = "Поступление экземпляров";
                break;
            case StockOperation.writeoff:
                Text = "Списание экземпляров";
                break;
            case StockOperation.transfer:
                Text = "Перемещение экземпляров";
                break;
            default:
                Text = "Операция";
                break;
        }
        ClientSize = new Size(550, 370);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TableLayoutPanel layout = LibraryUi.layout(2);
        layout.Padding = new Padding(15);
        layout.AutoScroll = true;
        layout.ColumnStyles.Clear();
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(layout);
        addfield(layout, "Книга:", label(bookname));
        DataTable shelves = repository.getshelves();
        bindshelves(targetshelf, shelves);
        DataTable sources = stock.Clone();
        foreach (DataRow row in stock.Rows)
        {
            if (Convert.ToInt32(row["Доступно"]) > 0)
                sources.ImportRow(row);
        }
        bindshelves(sourceshelf, sources);
        if (operation != StockOperation.receive)
        {
            addfield(layout, "Исходный стеллаж:", sourceshelf);
            addfield(layout, "Доступно:", availablelabel);
            if (selectedshelf > 0)
                sourceshelf.SelectedValue = selectedshelf;
        }
        if (operation != StockOperation.writeoff)
        {
            addfield(layout, operation == StockOperation.receive
                    ? "Стеллаж:"
                    : "Целевой стеллаж:",
                targetshelf);
            if (operation == StockOperation.receive && selectedshelf > 0)
            {
                targetshelf.SelectedValue = selectedshelf;
            }
        }
        addfield(layout, "Количество:", quantity);
        if (operation != StockOperation.writeoff)
        {
            addfield(layout, "Залоговая стоимость:", deposit);
            addrow(layout, deposithint, span: 2);
        }
        Button cancelbutton = button("Отмена");
        cancelbutton.DialogResult = DialogResult.Cancel;
        addrow(layout, bar(confirmbutton, cancelbutton), span: 2);
        AcceptButton = confirmbutton;
        CancelButton = cancelbutton;
        sourceshelf.SelectedIndexChanged += (s, e) => updatefields();
        targetshelf.SelectedIndexChanged += (s, e) => updatefields();
        quantity.ValueChanged += (s, e) => updateconfirmbutton();
        quantity.TextChanged += (s, e) => updateconfirmbutton();
        deposit.TextChanged += (s, e) => updateconfirmbutton();
        confirmbutton.Click += confirm;
        Shown += (s, e) =>
        {
            if (selectedshelf > 0)
            {
                if (operation == StockOperation.receive)
                {
                    targetshelf.SelectedValue = selectedshelf;
                }
                else
                {
                    sourceshelf.SelectedValue = selectedshelf;
                }
            }
            updatefields();
        };
        updatefields();
    }

    private void updatefields()
    {
        if (operation != StockOperation.receive)
        {
            int available = 0;
            if (sourceshelf.SelectedItem is DataRowView source)
            {
                available = Convert.ToInt32(source["Доступно"]);
            }
            availablelabel.Text = available + " экз.";
            quantity.Maximum = Math.Max(1, available);
            quantity.Enabled = available > 0;
        }
        if (operation != StockOperation.writeoff)
        {
            deposit.Enabled = false;
            deposithint.Text = "";
            if (targetshelf.SelectedValue is int targetid)
            {
                DataRow? existing = findstock(targetid);
                if (existing != null)
                {
                    deposit.Value = Convert.ToDecimal(existing["Залог"]);
                    deposithint.Text = "Используется существующая стоимость.";
                }
                else
                {
                    deposit.Enabled = true;
                    if (operation == StockOperation.transfer && sourceshelf.SelectedItem is DataRowView source)
                    {
                        deposit.Value = Convert.ToDecimal(source["Залог"]);
                    }
                    else
                    {
                        deposit.Value = 0;
                    }
                    deposithint.Text = "Укажите стоимость для нового места хранения.";
                }
            }
        }
        updateconfirmbutton();
    }

    private bool trygetquantity(out int count)
    {
        return int.TryParse(quantity.Text, out count)
            && count >= quantity.Minimum
            && count <= quantity.Maximum;
    }

    private bool trygetdeposit(out decimal amount)
    {
        return decimal.TryParse(deposit.Text, out amount)
            && amount >= deposit.Minimum
            && amount <= deposit.Maximum
            && decimal.Round(amount, 2) == amount;
    }

    private void updateconfirmbutton()
    {
        bool sourcevalid = sourceshelf.SelectedValue is int;
        bool targetvalid = targetshelf.SelectedValue is int;
        bool quantityvalid = trygetquantity(out _);
        bool depositvalid = trygetdeposit(out _);
        bool canconfirm = false;
        if (quantityvalid)
        {
            switch (operation)
            {
                case StockOperation.receive:
                    canconfirm = targetvalid && depositvalid;
                    break;
                case StockOperation.writeoff:
                    canconfirm = sourcevalid && quantity.Enabled;
                    break;
                case StockOperation.transfer:
                    // при переносе стеллажи должны быть разными
                    canconfirm = sourcevalid && targetvalid && quantity.Enabled && depositvalid &&
                        !Equals(sourceshelf.SelectedValue, targetshelf.SelectedValue);
                    break;
            }
        }
        confirmbutton.Enabled = canconfirm;
    }

    private DataRow? findstock(int shelfid)
    {
        foreach (DataRow row in stock.Rows)
        {
            if (Convert.ToInt32(row["Код стеллажа"])
                == shelfid)
            {
                return row;
            }
        }
        return null;
    }

    private void confirm(object? sender, EventArgs e)
    {
        updateconfirmbutton();
        if (!confirmbutton.Enabled)
            return;
        if (!trygetquantity(out int count))
            return;
        decimal amount = 0;
        if (operation != StockOperation.writeoff && !trygetdeposit(out amount))
        {
            MessageBox.Show("Введите корректную стоимость.");
            return;
        }
        int sourceid = sourceshelf.SelectedValue is int source
                ? source : 0;
        int targetid = targetshelf.SelectedValue is int target
                ? target : 0;
        string message = "";
        switch (operation)
        {
            case StockOperation.receive:
                message = $"Оформить поступление {count} экз.?";
                break;
            case StockOperation.writeoff:
                message = $"Списать {count} доступных экз.?";
                break;
            case StockOperation.transfer:
                message = $"Переместить {count} доступных экз.?";
                break;
        }
        if (MessageBox.Show(this, message, "Подтверждение операции", MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)
            != DialogResult.Yes)
        {
            return;
        }
        try
        {
            switch (operation)
            {
                case StockOperation.receive:
                    repository.receive(bookid, targetid, count, amount);
                    break;
                case StockOperation.writeoff:
                    repository.writeoff(bookid, sourceid, count);
                    break;
                case StockOperation.transfer:
                    repository.transfer(bookid, sourceid, targetid, count, amount);
                    break;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Операция не выполнена", MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private static void bindshelves(ComboBox combo, DataTable data)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        bindcombo(combo, data, "Стеллаж", "Код стеллажа");
    }

    private static void addfield(TableLayoutPanel panel, string title, Control control)
    {
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(5, 6, 5, 6);
        addpair(panel, title, control);
    }

}
