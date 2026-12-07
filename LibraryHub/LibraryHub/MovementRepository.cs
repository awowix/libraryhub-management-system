using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public class MovementRepository
{
    // общий запрос журнала выдач и возвратов.
    private const string movementquery = @"
        select д.код_движения as [Код выдачи], к.наименование as [Книга], ч.ФИО as [Читатель],
            б.ФИО as [Библиотекарь], м.наименование as [Стеллаж], д.дата_выдачи as [Дата выдачи],
            dateadd(day, д.на_сколько_дней, д.дата_выдачи) as [Вернуть до],
            д.дата_возврата as [Дата возврата], case
                when д.дата_возврата is not null then N'Возвращена'
                when dateadd(day, д.на_сколько_дней, д.дата_выдачи)
                    < cast(getdate() as date) then N'Просрочена'
                else N'На руках'
            end as [Статус], case
                when datediff(day, dateadd(day, д.на_сколько_дней, д.дата_выдачи),
                    isnull(д.дата_возврата, cast(getdate() as date))) > 0
                then datediff(day, dateadd(day, д.на_сколько_дней, д.дата_выдачи),
                    isnull(д.дата_возврата, cast(getdate() as date)))
                else 0
            end as [Дней просрочки]
        from dbo.Движение д
        join dbo.Книги к on к.код_книги = д.код_книги
        join dbo.Читатели ч on ч.код_читателя = д.код_читателя
        join dbo.Библиотекари б on б.код_библиотекаря = д.код_библиотекаря
        left join dbo.Места_хранения м on м.код_стеллажа = д.код_стеллажа";

    public DataTable searchmovements(string search, string status = "Все")
    {
        return Database.gettable(@"
            select *
            from (" + movementquery + @") as журнал
            where ( [Книга] like @search
                or [Читатель] like @search
                or [Библиотекарь] like @search
                or convert(nvarchar(20), [Код выдачи]) like @search )
            and (@status = N'Все' or [Статус] = @status)
            order by [Код выдачи] desc",
            pattern(search), textparameter("@status", status));
    }

    public DataTable findreaders(string search)
    {
        return Database.gettable(@"
            select top (8) код_читателя as id, ФИО as name, телефон as phone,
                concat(ФИО, N' | Код: ', код_читателя, N' | ', телефон) as display
            from dbo.Читатели
            where ФИО like @search
                or телефон like @search
                or convert(nvarchar(20), код_читателя) = @exact
            order by ФИО",
            pattern(search), textparameter("@exact", search));
    }

    public DataTable getreadersummary(int readerid)
    {
        return Database.gettable(@"
            select count(*) as на_руках, isnull(sum(case
                    when dateadd(day, на_сколько_дней, дата_выдачи)
                        < cast(getdate() as date)
                    then 1 else 0
                end), 0) as просрочено
            from dbo.Движение
            where код_читателя = @id
                and дата_возврата is null",
            Database.intparameter("@id", readerid));
    }

    public DataTable getreaderloans(int readerid)
    {
        return Database.gettable(movementquery + @"
            where д.код_читателя = @id
                and д.дата_возврата is null
            order by [Вернуть до]",
            Database.intparameter("@id", readerid));
    }

    public DataTable findbooks(string search)
    {
        return Database.gettable(@"
            select top (8) к.код_книги as id, к.наименование as name,
                isnull(а.author, N'Автор не указан') as author, isnull(н.stock, 0) as stock,
                concat(к.наименование, N' | ', а.author, N' | Код: ', к.код_книги,
                    N' | Доступно: ', isnull(н.stock, 0)) as display
            from dbo.Книги к
            outer apply (
                select sum(доступное_кол_во) as stock
                from dbo.Наличие
                where код_книги = к.код_книги ) н
            outer apply (
                select stuff((
                    select distinct N', ' + ф.ФИО
                    from dbo.Авторы ав
                    join dbo.ФИО_авторов ф on ф.код_автора = ав.код_автора
                    where ав.код_книги = к.код_книги
                    for xml path(''), type ).value('.', 'nvarchar(max)'), 1, 2, N'') as author ) а
            where к.наименование like @search
                or а.author like @search
                or convert(nvarchar(20), к.код_книги) = @exact
            order by к.наименование",
            pattern(search), textparameter("@exact", search));
    }

    public DataTable getavailableshelves(int bookid)
    {
        return Database.gettable(@"
            select н.код_стеллажа, н.доступное_кол_во, concat(м.наименование, N' | Доступно: ',
                    н.доступное_кол_во) as описание
            from dbo.Наличие н
            join dbo.Места_хранения м on м.код_стеллажа = н.код_стеллажа
            where н.код_книги = @id
                and н.доступное_кол_во > 0
            order by м.наименование",
            Database.intparameter("@id", bookid));
    }

    // выдача и возврат

    public void issuebook(int bookid, int readerid, int librarianid, int shelfid, int days = 14)
    {
        executeprocedure("dbo.выдать_книгу", Database.intparameter("@код_книги", bookid),
            Database.intparameter("@код_читателя", readerid),
            Database.intparameter("@код_библиотекаря", librarianid),
            Database.intparameter("@код_стеллажа", shelfid), Database.intparameter("@на_сколько_дней", days));
    }

    public DataTable findreturns(string search, int id = 0)
    {
        return Database.gettable(@"
            select top (8) журнал.*, журнал.[Стеллаж] as [Место хранения], concat(журнал.[Читатель], N' | ',
                    журнал.[Книга], N' | Выдача: ', журнал.[Код выдачи]) as display
            from (" + movementquery + @") as журнал
            join dbo.Движение д on д.код_движения = журнал.[Код выдачи]
            join dbo.Читатели ч on ч.код_читателя = д.код_читателя
            where д.дата_возврата is null
                and ( (@id > 0 and д.код_движения = @id)
                    or (@id = 0 and ( журнал.[Книга] like @search
                        or журнал.[Читатель] like @search
                        or ч.телефон like @search
                        or convert(nvarchar(20), д.код_движения) = @exact
                        or convert(nvarchar(20), д.код_читателя) = @exact
                        or convert(nvarchar(20), д.код_книги) = @exact
                        or exists (
                            select 1
                            from dbo.Авторы ав
                            join dbo.ФИО_авторов ф on ф.код_автора = ав.код_автора
                            where ав.код_книги = д.код_книги
                                and ф.ФИО like @search ) )) )
            order by журнал.[Код выдачи] desc",
            Database.intparameter("@id", id), pattern(search), textparameter("@exact", search));
    }

    // возврат и ручное начисление штрафа.
    public void returnbook(int movementid, int librarianid, decimal fine)
    {
        if (fine < 0)
            throw new ArgumentException("Штраф не может быть отрицательным.");
        if (fine > 0 && librarianid <= 0)
            throw new ArgumentException("Выберите библиотекаря.");
        using SqlConnection connection = Database.createconnection();
        connection.Open();

        // сохраняем возврат и штраф в одной транзакции
        using SqlTransaction transaction = connection.BeginTransaction();
        try
        {
            const string query = @"
                select код_читателя
                from dbo.Движение with (updlock, holdlock)
                where код_движения = @id
                    and дата_возврата is null";
            using SqlCommand readercommand = new SqlCommand(query, connection, transaction);
            readercommand.Parameters.Add(Database.intparameter("@id", movementid));
            object result = readercommand.ExecuteScalar();
            if (result == null || result == DBNull.Value)
                throw new InvalidOperationException("Активная выдача не найдена.");
            int readerid = Convert.ToInt32(result);
            using SqlCommand returncommand = new SqlCommand("dbo.вернуть_книгу", connection, transaction);
            returncommand.CommandType = CommandType.StoredProcedure;
            returncommand.Parameters.Add(Database.intparameter("@код_движения", movementid));
            returncommand.ExecuteNonQuery();
            if (fine > 0)
            {
                const string insertfine = @"
                    insert into dbo.Штраф
                        (дата, код_читателя, сумма_штрафа, код_библиотекаря)
                    values (cast(getdate() as date), @reader, @fine, @librarian)";
                using SqlCommand finecommand = new SqlCommand(insertfine, connection, transaction);
                finecommand.Parameters.Add(Database.intparameter("@reader", readerid));
                finecommand.Parameters.Add(Database.intparameter("@librarian", librarianid));
                finecommand.Parameters.Add("@fine", SqlDbType.Money).Value = fine;
                finecommand.ExecuteNonQuery();
            }
            transaction.Commit();
        }
        catch
        {
            if (transaction.Connection != null)
                transaction.Rollback();
            throw;
        }
    }

    private static void executeprocedure(string name, params SqlParameter[] parameters)
    {
        using SqlConnection connection = Database.createconnection();
        using SqlCommand command = new SqlCommand(name, connection);
        command.CommandType = CommandType.StoredProcedure;
        command.Parameters.AddRange(parameters);
        connection.Open();
        command.ExecuteNonQuery();
    }

    private static SqlParameter textparameter(string name, string value)
    {
        return new SqlParameter(name, SqlDbType.NVarChar, -1)
        {
            Value = value.Trim()
        };
    }

    private static SqlParameter pattern(string value)
    {
        string text = value.Trim()
            .Replace("[", "[[]")
            .Replace("%", "[%]")
            .Replace("_", "[_]");
        return textparameter("@search", "%" + text + "%");
    }
}
