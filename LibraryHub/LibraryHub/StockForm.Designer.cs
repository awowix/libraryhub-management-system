namespace LibraryHub
{
    partial class StockForm
    {
        // контейнер компонентов формы
        private System.ComponentModel.IContainer components = null;

        // освобождаем компоненты при закрытии формы
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region код конструктора winforms

        // начальные свойства формы из конструктора winforms
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Text = "StockForm";
        }

        #endregion
    }
}