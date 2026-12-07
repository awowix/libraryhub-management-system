using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub
{
    public class ReportRepository
    {
        // отчёт по движению книг
        public DataTable getmovements(DateTime datefrom, DateTime dateto,
            int librarianid)
        {
            string sql = @"
                select
                    к.наименование as [книга],
                    ч.ФИО as [читатель],
                    д.дата_выдачи as [дата выдачи],
                    dateadd(day, д.на_сколько_дней, д.дата_выдачи)
                        as [вернуть до],
                    д.дата_возврата as [дата возврата],
                    б.ФИО as [библиотекарь выдачи]
                from Движение д
                join Книги к
                    on д.код_книги = к.код_книги
                join Читатели ч
                    on д.код_читателя = ч.код_читателя
                join Библиотекари б
                    on д.код_библиотекаря = б.код_библиотекаря
                where
                    (д.дата_выдачи between @datefrom and @dateto
                    or д.дата_возврата between @datefrom and @dateto)
                    and (@librarianid = 0
                    or д.код_библиотекаря = @librarianid)
                order by д.дата_выдачи desc";

            return gettable(sql,
                new SqlParameter("@datefrom", datefrom.Date),
                new SqlParameter("@dateto", dateto.Date),
                new SqlParameter("@librarianid", librarianid));
        }

        // просроченные книги
        public DataTable getoverdue()
        {
            string sql = @"
                select
                    ч.ФИО as [читатель],
                    ч.телефон as [телефон],
                    к.наименование as [книга],
                    д.дата_выдачи as [дата выдачи],
                    dateadd(day, д.на_сколько_дней, д.дата_выдачи)
                        as [вернуть до],
                    datediff(day,
                        dateadd(day, д.на_сколько_дней, д.дата_выдачи),
                        cast(getdate() as date))
                        as [дней просрочки]
                from Движение д
                join Читатели ч
                    on д.код_читателя = ч.код_читателя
                join Книги к
                    on д.код_книги = к.код_книги
                where д.дата_возврата is null
                    and dateadd(day, д.на_сколько_дней, д.дата_выдачи)
                        < cast(getdate() as date)
                order by [дней просрочки] desc";

            return gettable(sql);
        }

        // финансовый отчёт
        public DataTable getfines(DateTime datefrom, DateTime dateto,
            int librarianid)
        {
            string sql = @"
                select
                    б.ФИО as [библиотекарь],
                    count(ш.дата) as [количество штрафов],
                    sum(ш.сумма_штрафа) as [сумма штрафов, ₸]
                from Штраф ш
                join Библиотекари б
                    on ш.код_библиотекаря = б.код_библиотекаря
                where ш.дата between @datefrom and @dateto
                    and (@librarianid = 0
                    or ш.код_библиотекаря = @librarianid)
                group by б.код_библиотекаря, б.ФИО
                order by б.ФИО";

            return gettable(sql,
                new SqlParameter("@datefrom", datefrom.Date),
                new SqlParameter("@dateto", dateto.Date),
                new SqlParameter("@librarianid", librarianid));
        }

        // состояние книжного фонда
        public DataTable getstock(int shelfid)
        {
            string sql = @"
                select
                    м.наименование as [стеллаж],
                    isnull(sum(cast(н.общее_кол_во as bigint)), 0)
                        as [всего],
                    isnull(sum(cast(н.доступное_кол_во as bigint)), 0)
                        as [доступно],
                    (
                        select count(*)
                        from Движение д
                        where д.код_стеллажа = м.код_стеллажа
                            and д.дата_возврата is null
                    ) as [на руках]
                from Места_хранения м
                left join Наличие н
                    on м.код_стеллажа = н.код_стеллажа
                where @shelfid = 0
                    or м.код_стеллажа = @shelfid
                group by м.код_стеллажа, м.наименование
                order by м.наименование";

            return gettable(sql,
                new SqlParameter("@shelfid", shelfid));
        }

        // активность читателей
        public DataTable getreaderactivity(DateTime datefrom,
            DateTime dateto)
        {
            string sql = @"
                select
                    ч.код_читателя as [код читателя],
                    ч.ФИО as [читатель],
                    sum(case
                        when д.дата_выдачи between @datefrom and @dateto
                        then 1 else 0 end) as [выдано книг],
                    sum(case
                        when д.дата_возврата between @datefrom and @dateto
                        then 1 else 0 end) as [возвращено книг]
                from Читатели ч
                join Движение д
                    on ч.код_читателя = д.код_читателя
                where д.дата_выдачи between @datefrom and @dateto
                    or д.дата_возврата between @datefrom and @dateto
                group by ч.код_читателя, ч.ФИО
                order by [выдано книг] desc, ч.ФИО";

            return gettable(sql,
                new SqlParameter("@datefrom", datefrom.Date),
                new SqlParameter("@dateto", dateto.Date));
        }

        // читатели по году рождения
        public DataTable getreadersbyyear(int year)
        {
            DataTable table = gettable(
                "exec dbo.читатели_по_году @год",
                new SqlParameter("@год", year));

            table.Columns.Remove("адрес_проживания");
            table.Columns.Remove("телефон");
            table.Columns.Remove("пол");
            table.Columns.Remove("место_работы_учебы");
            table.Columns.Remove("профессия");

            table.Columns["код_читателя"]!.ColumnName = "код читателя";
            table.Columns["ФИО"]!.ColumnName = "читатель";
            table.Columns["дата_рождения"]!.ColumnName = "дата рождения";

            return table;
        }

        // список библиотекарей
        public DataTable getlibrarians()
        {
            string sql = @"
                select код_библиотекаря, ФИО
                from Библиотекари
                order by ФИО";

            return gettable(sql);
        }

        // список стеллажей
        public DataTable getshelves()
        {
            string sql = @"
                select код_стеллажа, наименование
                from Места_хранения
                order by наименование";

            return gettable(sql);
        }

        // выполнение sql-запроса
        private DataTable gettable(string sql,
            params SqlParameter[] parameters)
        {
            using var connection = Database.CreateConnection();
            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddRange(parameters);

            using var adapter = new SqlDataAdapter(command);

            DataTable table = new DataTable();
            adapter.Fill(table);

            return table;
        }
    }
}