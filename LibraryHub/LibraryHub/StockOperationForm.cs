using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace LibraryHub
{
    public enum StockOperation
    {
        Receive,
        WriteOff,
        Transfer
    }

    public class StockOperationForm : Form
    {
        private readonly StockRepository repository = new();

        private readonly StockOperation operation;
        private readonly int bookId;
        private readonly DataTable stock;

        private readonly ComboBox sourceShelf = new();
        private readonly ComboBox targetShelf = new();

        private readonly NumericUpDown quantity = new()
        {
            Minimum = 1,
            Maximum = int.MaxValue,
            Value = 1
        };

        private readonly NumericUpDown deposit = new()
        {
            Minimum = 0,
            Maximum = 922337203685477.58m,
            DecimalPlaces = 2,
            ThousandsSeparator = true
        };

        private readonly Label availableLabel = new();
        private readonly Label depositHint = new();

        private readonly Button confirmButton = new()
        {
            Text = "Подтвердить",
            AutoSize = true
        };

        public StockOperationForm(
            StockOperation operation,
            int bookId,
            string bookName,
            int selectedShelf = 0)
        {
            this.operation = operation;
            this.bookId = bookId;

            stock = repository.GetBookStock(bookId);

            Text = operation switch
            {
                StockOperation.Receive => "Поступление экземпляров",
                StockOperation.WriteOff => "Списание экземпляров",
                StockOperation.Transfer => "Перемещение экземпляров",
                _ => "Операция"
            };

            ClientSize = new Size(550, 370);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;

            Font = new Font("Segoe UI", 10);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(15),
                ColumnCount = 2,
                RowCount = 0,
                AutoScroll = true,
                GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };

            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.AutoSize));

            layout.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            Controls.Add(layout);

            AddField(layout, "Книга:", new Label
            {
                Text = bookName,
                AutoSize = true
            });

            DataTable shelves = repository.GetShelves();

            BindCombo(targetShelf, shelves);

            DataTable sources = stock.Clone();

            foreach (DataRow row in stock.Rows)
            {
                if (Convert.ToInt32(row["Доступно"]) > 0)
                    sources.ImportRow(row);
            }

            BindCombo(sourceShelf, sources);

            if (operation != StockOperation.Receive)
            {
                AddField(layout, "Исходный стеллаж:", sourceShelf);
                AddField(layout, "Доступно:", availableLabel);

                if (selectedShelf > 0)
                    sourceShelf.SelectedValue = selectedShelf;
            }

            if (operation != StockOperation.WriteOff)
            {
                AddField(layout,
                    operation == StockOperation.Receive
                        ? "Стеллаж:"
                        : "Целевой стеллаж:",
                    targetShelf);

                if (operation == StockOperation.Receive &&
                    selectedShelf > 0)
                {
                    targetShelf.SelectedValue = selectedShelf;
                }
            }

            AddField(layout, "Количество:", quantity);

            if (operation != StockOperation.WriteOff)
            {
                AddField(layout, "Залоговая стоимость:", deposit);
                AddWideRow(layout, depositHint);
            }

            var cancelButton = new Button
            {
                Text = "Отмена",
                AutoSize = true,
                DialogResult = DialogResult.Cancel
            };

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill
            };

            buttons.Controls.Add(confirmButton);
            buttons.Controls.Add(cancelButton);

            AddWideRow(layout, buttons);

            AcceptButton = confirmButton;
            CancelButton = cancelButton;

            sourceShelf.SelectedIndexChanged +=
                (s, e) => UpdateFields();

            targetShelf.SelectedIndexChanged +=
                (s, e) => UpdateFields();

            quantity.ValueChanged +=
                (s, e) => UpdateConfirmButton();

            quantity.TextChanged +=
                (s, e) => UpdateConfirmButton();

            deposit.TextChanged +=
                (s, e) => UpdateConfirmButton();

            confirmButton.Click += Confirm;

            Shown += (s, e) =>
            {
                if (selectedShelf > 0)
                {
                    if (operation == StockOperation.Receive)
                    {
                        targetShelf.SelectedValue = selectedShelf;
                    }
                    else
                    {
                        sourceShelf.SelectedValue = selectedShelf;
                    }
                }

                UpdateFields();
            };

            UpdateFields();
        }

        private void UpdateFields()
        {
            if (operation != StockOperation.Receive)
            {
                int available = 0;

                if (sourceShelf.SelectedItem is DataRowView source)
                {
                    available = Convert.ToInt32(
                        source["Доступно"]);
                }

                availableLabel.Text = available + " экз.";

                quantity.Maximum = Math.Max(1, available);
                quantity.Enabled = available > 0;
            }

            if (operation != StockOperation.WriteOff)
            {
                deposit.Enabled = false;
                depositHint.Text = "";

                if (targetShelf.SelectedValue is int targetId)
                {
                    DataRow? existing = FindStock(targetId);

                    if (existing != null)
                    {
                        deposit.Value = Convert.ToDecimal(
                            existing["Залог"]);

                        depositHint.Text =
                            "Используется существующая стоимость.";
                    }
                    else
                    {
                        deposit.Enabled = true;

                        if (operation == StockOperation.Transfer &&
                            sourceShelf.SelectedItem is DataRowView source)
                        {
                            deposit.Value = Convert.ToDecimal(
                                source["Залог"]);
                        }
                        else
                        {
                            deposit.Value = 0;
                        }

                        depositHint.Text =
                            "Укажите стоимость для нового места хранения.";
                    }
                }
            }

            UpdateConfirmButton();
        }

        private bool TryGetQuantity(out int count)
        {
            return int.TryParse(quantity.Text, out count)
                && count >= quantity.Minimum
                && count <= quantity.Maximum;
        }

        private bool TryGetDeposit(out decimal amount)
        {
            return decimal.TryParse(deposit.Text, out amount)
                && amount >= deposit.Minimum
                && amount <= deposit.Maximum
                && decimal.Round(amount, 2) == amount;
        }

        private void UpdateConfirmButton()
        {
            bool sourceValid =
                sourceShelf.SelectedValue is int;

            bool targetValid =
                targetShelf.SelectedValue is int;

            bool quantityValid = TryGetQuantity(out _);
            bool depositValid = TryGetDeposit(out _);

            confirmButton.Enabled = quantityValid &&
                (operation switch
                {
                    StockOperation.Receive =>
                        targetValid && depositValid,

                    StockOperation.WriteOff =>
                        sourceValid && quantity.Enabled,

                    StockOperation.Transfer =>
                        sourceValid &&
                        targetValid &&
                        quantity.Enabled &&
                        depositValid &&
                        !Equals(
                            sourceShelf.SelectedValue,
                            targetShelf.SelectedValue),

                    _ => false
                });
        }

        private DataRow? FindStock(int shelfId)
        {
            foreach (DataRow row in stock.Rows)
            {
                if (Convert.ToInt32(row["Код стеллажа"])
                    == shelfId)
                {
                    return row;
                }
            }

            return null;
        }

        private void Confirm(object? sender, EventArgs e)
        {
            UpdateConfirmButton();

            if (!confirmButton.Enabled)
                return;

            if (!TryGetQuantity(out int count))
                return;

            decimal amount = 0;

            if (operation != StockOperation.WriteOff &&
                !TryGetDeposit(out amount))
            {
                MessageBox.Show("Введите корректную стоимость.");
                return;
            }

            int sourceId =
                sourceShelf.SelectedValue is int source
                    ? source : 0;

            int targetId =
                targetShelf.SelectedValue is int target
                    ? target : 0;

            string message = operation switch
            {
                StockOperation.Receive =>
                    $"Оформить поступление {count} экз.?",

                StockOperation.WriteOff =>
                    $"Списать {count} доступных экз.?",

                StockOperation.Transfer =>
                    $"Переместить {count} доступных экз.?",

                _ => ""
            };

            if (MessageBox.Show(
                this,
                message,
                "Подтверждение операции",
                MessageBoxButtons.YesNo,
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
                    case StockOperation.Receive:
                        repository.Receive(
                            bookId, targetId, count, amount);
                        break;

                    case StockOperation.WriteOff:
                        repository.WriteOff(
                            bookId, sourceId, count);
                        break;

                    case StockOperation.Transfer:
                        repository.Transfer(
                            bookId, sourceId, targetId,
                            count, amount);
                        break;
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "Операция не выполнена",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private static void BindCombo(
            ComboBox combo, DataTable data)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.DisplayMember = "Стеллаж";
            combo.ValueMember = "Код стеллажа";
            combo.DataSource = data;
            combo.SelectedIndex = -1;
        }

        private static void AddField(
            TableLayoutPanel layout,
            string text,
            Control control)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            var label = new Label
            {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left
            };

            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(5, 6, 5, 6);

            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(control, 1, row);
        }

        private static void AddWideRow(
            TableLayoutPanel layout,
            Control control)
        {
            int row = layout.RowCount++;

            layout.RowStyles.Add(
                new RowStyle(SizeType.AutoSize));

            control.Dock = DockStyle.Fill;

            if (control is Label label)
                label.AutoSize = true;

            layout.Controls.Add(control, 0, row);
            layout.SetColumnSpan(control, 2);
        }
    }
}