using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public class StockRepository
{
    public DataTable getbooks(string search, int shelfid)
    {
        const string sql = """
            select k.код_книги as [Код книги], k.наименование as [Название книги],
                isnull(n.total, 0) as [Всего], isnull(n.available, 0) as [Доступно], d.borrowed as [На руках],
                case
                    when isnull(n.total, 0)
                         - isnull(n.available, 0) = d.borrowed
                    then N'Согласовано'
                    else N'Расхождение'
                end as [Учёт]
            from dbo.Книги k
            outer apply (
                select sum(convert(bigint, общее_кол_во)) as total,
                    sum(convert(bigint, доступное_кол_во)) as available
                from dbo.Наличие
                where код_книги = k.код_книги ) n
            outer apply (
                select count_big(*) as borrowed
                from dbo.Движение
                where код_книги = k.код_книги
                  and дата_возврата is null ) d
            where ( k.наименование like @search
                or convert(nvarchar(20), k.код_книги)
                    like @search
                or exists (
                    select 1
                    from dbo.Авторы a
                    join dbo.ФИО_авторов f on f.код_автора = a.код_автора
                    where a.код_книги = k.код_книги
                      and f.ФИО like @search ) )
            and ( @shelf = 0
                or exists (
                    select 1
                    from dbo.Наличие
                    where код_книги = k.код_книги
                      and код_стеллажа = @shelf
                      and общее_кол_во > 0 ) )
            order by k.наименование, k.код_книги;
            """;
        return Database.gettable(sql, new SqlParameter("@search", SqlDbType.NVarChar, -1)
            {
                Value = "%" + search.Trim() + "%"
            }, Database.intparameter("@shelf", shelfid));
    }

    public DataTable getbookstock(int bookid)
    {
        const string sql = """
            select n.код_стеллажа as [Код стеллажа], m.наименование as [Стеллаж],
                m.местонахождение_стеллажа as [Расположение], n.общее_кол_во as [Всего],
                n.доступное_кол_во as [Доступно], d.borrowed as [На руках], n.залоговая_стоимость as [Залог],
                case
                    when n.общее_кол_во >= 0
                     and n.доступное_кол_во >= 0
                     and n.доступное_кол_во <= n.общее_кол_во
                     and convert(bigint, n.общее_кол_во)
                         - n.доступное_кол_во = d.borrowed
                    then N'Согласовано'
                    else N'Расхождение'
                end as [Учёт]
            from dbo.Наличие n
            join dbo.Места_хранения m on m.код_стеллажа = n.код_стеллажа
            outer apply (
                select count_big(*) as borrowed
                from dbo.Движение d
                where d.код_книги = n.код_книги
                  and d.код_стеллажа = n.код_стеллажа
                  and d.дата_возврата is null ) d
            where n.код_книги = @book
            order by m.наименование;
            """;
        return Database.gettable(sql, Database.intparameter("@book", bookid));
    }

    public int getunassignedloans(int bookid)
    {
        const string sql = """
            select count(*)
            from dbo.Движение
            where код_книги = @book
              and дата_возврата is null
              and код_стеллажа is null;
            """;
        using SqlConnection connection = Database.createconnection();
        using SqlCommand command = new SqlCommand(sql, connection);
        command.Parameters.Add(Database.intparameter("@book", bookid));
        connection.Open();
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public DataTable getshelves()
    {
        const string sql = """
            select код_стеллажа as [Код стеллажа], наименование as [Стеллаж],
                местонахождение_стеллажа as [Расположение]
            from dbo.Места_хранения
            order by наименование;
            """;
        return Database.gettable(sql);
    }

    public DataTable getshelfbooks(int shelfid)
    {
        const string sql = """
            select k.код_книги as [Код книги], k.наименование as [Название книги], n.общее_кол_во as [Всего],
                n.доступное_кол_во as [Доступно], d.borrowed as [На руках], n.залоговая_стоимость as [Залог]
            from dbo.Наличие n
            join dbo.Книги k on k.код_книги = n.код_книги
            outer apply (
                select count_big(*) as borrowed
                from dbo.Движение d
                where d.код_книги = n.код_книги
                  and d.код_стеллажа = n.код_стеллажа
                  and d.дата_возврата is null ) d
            where n.код_стеллажа = @shelf
              and n.общее_кол_во > 0
            order by k.наименование;
            """;
        return Database.gettable(sql, Database.intparameter("@shelf", shelfid));
    }

    public void receive(int bookid, int shelfid, int quantity, decimal deposit)
    {
        validatequantity(quantity);
        validatedeposit(deposit);
        executetransaction((connection, transaction) =>
        {
            addcopies(connection, transaction, bookid, shelfid, quantity, deposit);
        });
    }

    public void writeoff(int bookid, int shelfid, int quantity)
    {
        validatequantity(quantity);
        executetransaction((connection, transaction) =>
        {
            ensureconsistent(connection, transaction, bookid);
            removecopies(connection, transaction, bookid, shelfid, quantity);
        });
    }

    public void transfer(int bookid, int sourceshelf, int targetshelf, int quantity, decimal deposit)
    {
        validatequantity(quantity);
        validatedeposit(deposit);
        if (sourceshelf == targetshelf)
        {
            throw new InvalidOperationException("Исходный и целевой стеллажи должны отличаться.");
        }
        executetransaction((connection, transaction) =>
        {
            ensureconsistent(connection, transaction, bookid);
            removecopies(connection, transaction, bookid, sourceshelf, quantity);
            addcopies(connection, transaction, bookid, targetshelf, quantity, deposit);
        });
    }

    private static void addcopies(SqlConnection connection, SqlTransaction transaction, int bookid, int shelfid,
        int quantity, decimal deposit)
    {
        const string sql = """
            if exists (
                select 1
                from dbo.Наличие with (updlock, holdlock)
                where код_книги = @book
                  and код_стеллажа = @shelf )
            begin
                if exists (
                    select 1
                    from dbo.Наличие
                    where код_книги = @book
                      and код_стеллажа = @shelf
                      and ( общее_кол_во < 0
                          or доступное_кол_во < 0
                          or доступное_кол_во > общее_кол_во ) )
                begin
                    throw 50001, N'Обнаружены некорректные остатки.', 1;
                end;
                update dbo.Наличие
                set общее_кол_во = общее_кол_во + @quantity, доступное_кол_во = доступное_кол_во + @quantity
                where код_книги = @book
                  and код_стеллажа = @shelf;
            end
            else
            begin
                insert into dbo.Наличие ( код_книги, код_стеллажа, общее_кол_во, доступное_кол_во,
                    залоговая_стоимость )
                values ( @book, @shelf, @quantity, @quantity, @deposit );
            end;
            """;
        using SqlCommand command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add(Database.intparameter("@book", bookid));
        command.Parameters.Add(Database.intparameter("@shelf", shelfid));
        command.Parameters.Add(Database.intparameter("@quantity", quantity));
        command.Parameters.Add(new SqlParameter("@deposit", SqlDbType.Money)
            {
                Value = deposit
            });
        command.ExecuteNonQuery();
    }

    private static void removecopies(SqlConnection connection, SqlTransaction transaction, int bookid,
        int shelfid, int quantity)
    {
        const string sql = """
            update dbo.Наличие
            set общее_кол_во = общее_кол_во - @quantity, доступное_кол_во = доступное_кол_во - @quantity
            where код_книги = @book
              and код_стеллажа = @shelf
              and доступное_кол_во >= @quantity
              and общее_кол_во >= доступное_кол_во;
            if @@rowcount <> 1
            begin
                throw 50002, N'Недостаточно доступных экземпляров.', 1;
            end;
            """;
        using SqlCommand command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add(Database.intparameter("@book", bookid));
        command.Parameters.Add(Database.intparameter("@shelf", shelfid));
        command.Parameters.Add(Database.intparameter("@quantity", quantity));
        command.ExecuteNonQuery();
    }

    // сверяем остатки с выдачами перед списанием или перемещением
    private static void ensureconsistent(SqlConnection connection, SqlTransaction transaction, int bookid)
    {
        const string sql = """
            if exists (
                select 1
                from dbo.Движение with (updlock, holdlock)
                where код_книги = @book
                  and дата_возврата is null
                  and код_стеллажа is null )
            begin
                throw 50003, N'Есть активные выдачи без стеллажа. Операция недоступна.', 1;
            end;
            if exists (
                select 1
                from dbo.Наличие n with (updlock, holdlock)
                outer apply (
                    select count_big(*) as borrowed
                    from dbo.Движение d
                        with (updlock, holdlock)
                    where d.код_книги = n.код_книги
                      and d.код_стеллажа = n.код_стеллажа
                      and d.дата_возврата is null ) d
                where n.код_книги = @book
                  and ( n.общее_кол_во < 0
                      or n.доступное_кол_во < 0
                      or n.доступное_кол_во > n.общее_кол_во
                      or convert(bigint, n.общее_кол_во)
                         - n.доступное_кол_во <> d.borrowed ) )
            begin
                throw 50004, N'Остатки не согласованы с активными выдачами.', 1;
            end;
            """;
        using SqlCommand command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add(Database.intparameter("@book", bookid));
        command.ExecuteNonQuery();
    }

    private static void validatequantity(int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("Количество должно быть больше нуля.");
        }
    }

    private static void validatedeposit(decimal deposit)
    {
        if (deposit < 0 || deposit > 922337203685477.58m)
        {
            throw new ArgumentException("Некорректная залоговая стоимость.");
        }
    }

    private static void executetransaction(Action<SqlConnection, SqlTransaction> action)
    {
        using SqlConnection connection = Database.createconnection();
        connection.Open();
        using SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            action(connection, transaction);
            transaction.Commit();
        }
        catch
        {
            // если операция не прошла, откатываем изменения
            if (transaction.Connection != null)
                transaction.Rollback();
            throw;
        }
    }

}
