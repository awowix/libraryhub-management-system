namespace LibraryHub
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            // готовим winforms и открываем главное окно
            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }
    }
}