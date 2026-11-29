using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub
{
    public class MovementRepository
    {
        // Общий запрос журнала выдач и возвратов.
        private const string MovementQuery = @"
            SELECT
                д.код_движения AS [Код выдачи],
                к.наименование AS [Книга],
                ч.ФИО AS [Читатель],
                б.ФИО AS [Библиотекарь],
                м.наименование AS [Стеллаж],
                д.дата_выдачи AS [Дата выдачи],
                DATEADD(day, д.на_сколько_дней, д.дата_выдачи) AS [Вернуть до],
                д.дата_возврата AS [Дата возврата],
                CASE
                    WHEN д.дата_возврата IS NOT NULL THEN N'Возвращена'
                    WHEN DATEADD(day, д.на_сколько_дней, д.дата_выдачи)
                        < CAST(GETDATE() AS date) THEN N'Просрочена'
                    ELSE N'На руках'
                END AS [Статус],
                CASE
                    WHEN DATEDIFF(day,
                        DATEADD(day, д.на_сколько_дней, д.дата_выдачи),
                        ISNULL(д.дата_возврата, CAST(GETDATE() AS date))) > 0
                    THEN DATEDIFF(day,
                        DATEADD(day, д.на_сколько_дней, д.дата_выдачи),
                        ISNULL(д.дата_возврата, CAST(GETDATE() AS date)))
                    ELSE 0
                END AS [Дней просрочки]
            FROM dbo.Движение д
            JOIN dbo.Книги к ON к.код_книги = д.код_книги
            JOIN dbo.Читатели ч ON ч.код_читателя = д.код_читателя
            JOIN dbo.Библиотекари б
                ON б.код_библиотекаря = д.код_библиотекаря
            LEFT JOIN dbo.Места_хранения м
                ON м.код_стеллажа = д.код_стеллажа";

        public DataTable GetMovements()
        {
            return SearchMovements("");
        }

        public DataTable SearchMovements(string search, string status = "Все")
        {
            return GetTable(@"
                SELECT *
                FROM (" + MovementQuery + @") AS журнал
                WHERE (
                    [Книга] LIKE @search
                    OR [Читатель] LIKE @search
                    OR [Библиотекарь] LIKE @search
                    OR CONVERT(nvarchar(20), [Код выдачи]) LIKE @search
                )
                AND (@status = N'Все' OR [Статус] = @status)
                ORDER BY [Код выдачи] DESC",
                Pattern(search),
                TextParameter("@status", status));
        }

        public DataTable GetActiveLoans()
        {
            return GetTable(MovementQuery + @"
                WHERE д.дата_возврата IS NULL
                ORDER BY [Вернуть до]");
        }

        public DataTable GetOverdueLoans()
        {
            return GetTable(MovementQuery + @"
                WHERE д.дата_возврата IS NULL
                AND DATEADD(day, д.на_сколько_дней, д.дата_выдачи)
                    < CAST(GETDATE() AS date)
                ORDER BY [Дней просрочки] DESC");
        }

        // Читатели

        public DataTable GetReaders()
        {
            return GetTable(@"
                SELECT код_читателя, ФИО
                FROM dbo.Читатели
                ORDER BY ФИО");
        }

        public DataTable SearchReaders(string search)
        {
            return GetTable(@"
                SELECT код_читателя, ФИО, телефон
                FROM dbo.Читатели
                WHERE ФИО LIKE @search
                    OR телефон LIKE @search
                    OR CONVERT(nvarchar(20), код_читателя) = @exact
                ORDER BY ФИО",
                Pattern(search), TextParameter("@exact", search));
        }

        public DataTable FindReaders(string search)
        {
            return GetTable(@"
                SELECT TOP (8)
                    код_читателя AS id,
                    ФИО AS name,
                    телефон AS phone,
                    CONCAT(ФИО, N' | Код: ', код_читателя,
                        N' | ', телефон) AS display
                FROM dbo.Читатели
                WHERE ФИО LIKE @search
                    OR телефон LIKE @search
                    OR CONVERT(nvarchar(20), код_читателя) = @exact
                ORDER BY ФИО",
                Pattern(search), TextParameter("@exact", search));
        }

        public DataTable GetReaderDetails(int readerId)
        {
            return GetTable(@"
                SELECT код_читателя, ФИО, телефон,
                    адрес_проживания, дата_рождения
                FROM dbo.Читатели
                WHERE код_читателя = @id",
                IntParameter("@id", readerId));
        }

        public DataTable GetReaderSummary(int readerId)
        {
            return GetTable(@"
                SELECT
                    COUNT(*) AS на_руках,
                    ISNULL(SUM(CASE
                        WHEN DATEADD(day, на_сколько_дней, дата_выдачи)
                            < CAST(GETDATE() AS date)
                        THEN 1 ELSE 0
                    END), 0) AS просрочено
                FROM dbo.Движение
                WHERE код_читателя = @id
                    AND дата_возврата IS NULL",
                IntParameter("@id", readerId));
        }

        public DataTable GetReaderLoans(int readerId)
        {
            return GetTable(MovementQuery + @"
                WHERE д.код_читателя = @id
                    AND д.дата_возврата IS NULL
                ORDER BY [Вернуть до]",
                IntParameter("@id", readerId));
        }

        // Книги и места хранения

        public DataTable GetAvailableBooks()
        {
            return SearchAvailableBooks("");
        }

        public DataTable SearchAvailableBooks(string search)
        {
            return GetTable(@"
                SELECT
                    к.код_книги,
                    к.наименование,
                    SUM(н.доступное_кол_во) AS доступно,
                    CONCAT(к.наименование, N' | Доступно: ',
                        SUM(н.доступное_кол_во)) AS описание
                FROM dbo.Книги к
                JOIN dbo.Наличие н ON н.код_книги = к.код_книги
                WHERE к.наименование LIKE @search
                    OR CONVERT(nvarchar(20), к.код_книги) = @exact
                GROUP BY к.код_книги, к.наименование
                HAVING SUM(н.доступное_кол_во) > 0
                ORDER BY к.наименование",
                Pattern(search), TextParameter("@exact", search));
        }

        public DataTable FindBooks(string search)
        {
            return GetTable(@"
                SELECT TOP (8)
                    к.код_книги AS id,
                    к.наименование AS name,
                    ISNULL(а.author, N'Автор не указан') AS author,
                    ISNULL(н.stock, 0) AS stock,
                    CONCAT(к.наименование, N' | ', а.author,
                        N' | Код: ', к.код_книги,
                        N' | Доступно: ', ISNULL(н.stock, 0)) AS display
                FROM dbo.Книги к
                OUTER APPLY (
                    SELECT SUM(доступное_кол_во) AS stock
                    FROM dbo.Наличие
                    WHERE код_книги = к.код_книги
                ) н
                OUTER APPLY (
                    SELECT STUFF((
                        SELECT DISTINCT N', ' + ф.ФИО
                        FROM dbo.Авторы ав
                        JOIN dbo.ФИО_авторов ф
                            ON ф.код_автора = ав.код_автора
                        WHERE ав.код_книги = к.код_книги
                        FOR XML PATH(''), TYPE
                    ).value('.', 'nvarchar(max)'), 1, 2, N'') AS author
                ) а
                WHERE к.наименование LIKE @search
                    OR а.author LIKE @search
                    OR CONVERT(nvarchar(20), к.код_книги) = @exact
                ORDER BY к.наименование",
                Pattern(search), TextParameter("@exact", search));
        }

        public DataTable GetAvailableShelves(int bookId)
        {
            return GetTable(@"
                SELECT
                    н.код_стеллажа,
                    н.доступное_кол_во,
                    CONCAT(м.наименование, N' | Доступно: ',
                        н.доступное_кол_во) AS описание
                FROM dbo.Наличие н
                JOIN dbo.Места_хранения м
                    ON м.код_стеллажа = н.код_стеллажа
                WHERE н.код_книги = @id
                    AND н.доступное_кол_во > 0
                ORDER BY м.наименование",
                IntParameter("@id", bookId));
        }

        public DataTable GetLibrarians()
        {
            return GetTable(@"
                SELECT код_библиотекаря, ФИО
                FROM dbo.Библиотекари
                ORDER BY ФИО");
        }

        // Выдача и возврат

        public void IssueBook(int bookId, int readerId,
            int librarianId, int shelfId, int days = 14)
        {
            ExecuteProcedure("dbo.выдать_книгу",
                IntParameter("@код_книги", bookId),
                IntParameter("@код_читателя", readerId),
                IntParameter("@код_библиотекаря", librarianId),
                IntParameter("@код_стеллажа", shelfId),
                IntParameter("@на_сколько_дней", days));
        }

        public DataTable FindReturns(string search, int id = 0)
        {
            return GetTable(@"
                SELECT TOP (8)
                    журнал.*,
                    журнал.[Стеллаж] AS [Место хранения],
                    CONCAT(журнал.[Читатель], N' | ',
                        журнал.[Книга], N' | Выдача: ',
                        журнал.[Код выдачи]) AS display
                FROM (" + MovementQuery + @") AS журнал
                JOIN dbo.Движение д
                    ON д.код_движения = журнал.[Код выдачи]
                JOIN dbo.Читатели ч
                    ON ч.код_читателя = д.код_читателя
                WHERE д.дата_возврата IS NULL
                    AND (
                        (@id > 0 AND д.код_движения = @id)
                        OR (@id = 0 AND (
                            журнал.[Книга] LIKE @search
                            OR журнал.[Читатель] LIKE @search
                            OR ч.телефон LIKE @search
                            OR CONVERT(nvarchar(20), д.код_движения) = @exact
                            OR CONVERT(nvarchar(20), д.код_читателя) = @exact
                            OR CONVERT(nvarchar(20), д.код_книги) = @exact
                            OR EXISTS (
                                SELECT 1
                                FROM dbo.Авторы ав
                                JOIN dbo.ФИО_авторов ф
                                    ON ф.код_автора = ав.код_автора
                                WHERE ав.код_книги = д.код_книги
                                    AND ф.ФИО LIKE @search
                            )
                        ))
                    )
                ORDER BY журнал.[Код выдачи] DESC",
                IntParameter("@id", id),
                Pattern(search),
                TextParameter("@exact", search));
        }

        public void ReturnBook(int movementId)
        {
            ReturnBook(movementId, 0, 0);
        }

        // Возврат и ручное начисление штрафа.
        public void ReturnBook(int movementId, int librarianId, decimal fine)
        {
            if (fine < 0)
                throw new ArgumentException("Штраф не может быть отрицательным.");

            if (fine > 0 && librarianId <= 0)
                throw new ArgumentException("Выберите библиотекаря.");

            using var connection = Database.CreateConnection();
            connection.Open();

            using var transaction = connection.BeginTransaction();

            try
            {
                const string query = @"
                    SELECT код_читателя
                    FROM dbo.Движение WITH (UPDLOCK, HOLDLOCK)
                    WHERE код_движения = @id
                        AND дата_возврата IS NULL";

                using var readerCommand =
                    new SqlCommand(query, connection, transaction);

                readerCommand.Parameters.Add(IntParameter("@id", movementId));

                object result = readerCommand.ExecuteScalar();

                if (result == null || result == DBNull.Value)
                    throw new InvalidOperationException(
                        "Активная выдача не найдена.");

                int readerId = Convert.ToInt32(result);

                using var returnCommand = new SqlCommand(
                    "dbo.вернуть_книгу", connection, transaction);

                returnCommand.CommandType = CommandType.StoredProcedure;
                returnCommand.Parameters.Add(
                    IntParameter("@код_движения", movementId));

                returnCommand.ExecuteNonQuery();

                if (fine > 0)
                {
                    const string insertFine = @"
                        INSERT INTO dbo.Штраф
                            (дата, код_читателя,
                             сумма_штрафа, код_библиотекаря)
                        VALUES
                            (CAST(GETDATE() AS date),
                             @reader, @fine, @librarian)";

                    using var fineCommand = new SqlCommand(
                        insertFine, connection, transaction);

                    fineCommand.Parameters.Add(
                        IntParameter("@reader", readerId));

                    fineCommand.Parameters.Add(
                        IntParameter("@librarian", librarianId));

                    fineCommand.Parameters.Add(
                        "@fine", SqlDbType.Money).Value = fine;

                    fineCommand.ExecuteNonQuery();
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

        public DateTime GetServerDate()
        {
            return Convert.ToDateTime(
                GetTable("SELECT CAST(GETDATE() AS date)").Rows[0][0]);
        }

        // Общие методы работы с SQL Server.

        private static DataTable GetTable(
            string query, params SqlParameter[] parameters)
        {
            using var connection = Database.CreateConnection();
            using var command = new SqlCommand(query, connection);
            using var adapter = new SqlDataAdapter(command);

            command.Parameters.AddRange(parameters);

            var table = new DataTable();
            adapter.Fill(table);

            return table;
        }

        private static void ExecuteProcedure(
            string name, params SqlParameter[] parameters)
        {
            using var connection = Database.CreateConnection();
            using var command = new SqlCommand(name, connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.AddRange(parameters);

            connection.Open();
            command.ExecuteNonQuery();
        }

        private static SqlParameter IntParameter(string name, int value)
        {
            return new SqlParameter(name, SqlDbType.Int)
            {
                Value = value
            };
        }

        private static SqlParameter TextParameter(string name, string value)
        {
            return new SqlParameter(name, SqlDbType.NVarChar, -1)
            {
                Value = value.Trim()
            };
        }

        private static SqlParameter Pattern(string value)
        {
            string text = value.Trim()
                .Replace("[", "[[]")
                .Replace("%", "[%]")
                .Replace("_", "[_]");

            return TextParameter("@search", "%" + text + "%");
        }
    }
}