using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub
{
    public class StockRepository
    {
        public DataTable GetBooks(string search, int shelfId)
        {
            const string sql = """
                SELECT
                    k.код_книги AS [Код книги],
                    k.наименование AS [Название книги],
                    ISNULL(n.total, 0) AS [Всего],
                    ISNULL(n.available, 0) AS [Доступно],
                    d.borrowed AS [На руках],
                    CASE
                        WHEN ISNULL(n.total, 0)
                             - ISNULL(n.available, 0) = d.borrowed
                        THEN N'Согласовано'
                        ELSE N'Расхождение'
                    END AS [Учёт]
                FROM dbo.Книги k
                OUTER APPLY
                (
                    SELECT
                        SUM(CONVERT(bigint, общее_кол_во)) AS total,
                        SUM(CONVERT(bigint, доступное_кол_во)) AS available
                    FROM dbo.Наличие
                    WHERE код_книги = k.код_книги
                ) n
                OUTER APPLY
                (
                    SELECT COUNT_BIG(*) AS borrowed
                    FROM dbo.Движение
                    WHERE код_книги = k.код_книги
                      AND дата_возврата IS NULL
                ) d
                WHERE
                (
                    k.наименование LIKE @search
                    OR CONVERT(nvarchar(20), k.код_книги)
                        LIKE @search
                    OR EXISTS
                    (
                        SELECT 1
                        FROM dbo.Авторы a
                        JOIN dbo.ФИО_авторов f
                            ON f.код_автора = a.код_автора
                        WHERE a.код_книги = k.код_книги
                          AND f.ФИО LIKE @search
                    )
                )
                AND
                (
                    @shelf = 0
                    OR EXISTS
                    (
                        SELECT 1
                        FROM dbo.Наличие
                        WHERE код_книги = k.код_книги
                          AND код_стеллажа = @shelf
                          AND общее_кол_во > 0
                    )
                )
                ORDER BY k.наименование, k.код_книги;
                """;

            return GetTable(sql,
                new SqlParameter("@search", SqlDbType.NVarChar, -1)
                {
                    Value = "%" + search.Trim() + "%"
                },
                Int("@shelf", shelfId));
        }

        public DataTable GetBookStock(int bookId)
        {
            const string sql = """
                SELECT
                    n.код_стеллажа AS [Код стеллажа],
                    m.наименование AS [Стеллаж],
                    m.местонахождение_стеллажа AS [Расположение],
                    n.общее_кол_во AS [Всего],
                    n.доступное_кол_во AS [Доступно],
                    d.borrowed AS [На руках],
                    n.залоговая_стоимость AS [Залог],
                    CASE
                        WHEN n.общее_кол_во >= 0
                         AND n.доступное_кол_во >= 0
                         AND n.доступное_кол_во <= n.общее_кол_во
                         AND CONVERT(bigint, n.общее_кол_во)
                             - n.доступное_кол_во = d.borrowed
                        THEN N'Согласовано'
                        ELSE N'Расхождение'
                    END AS [Учёт]
                FROM dbo.Наличие n
                JOIN dbo.Места_хранения m
                    ON m.код_стеллажа = n.код_стеллажа
                OUTER APPLY
                (
                    SELECT COUNT_BIG(*) AS borrowed
                    FROM dbo.Движение d
                    WHERE d.код_книги = n.код_книги
                      AND d.код_стеллажа = n.код_стеллажа
                      AND d.дата_возврата IS NULL
                ) d
                WHERE n.код_книги = @book
                ORDER BY m.наименование;
                """;

            return GetTable(sql, Int("@book", bookId));
        }

        public int GetUnassignedLoans(int bookId)
        {
            const string sql = """
                SELECT COUNT(*)
                FROM dbo.Движение
                WHERE код_книги = @book
                  AND дата_возврата IS NULL
                  AND код_стеллажа IS NULL;
                """;

            using var connection = Database.CreateConnection();
            using var command = new SqlCommand(sql, connection);

            command.Parameters.Add(Int("@book", bookId));

            connection.Open();

            return Convert.ToInt32(command.ExecuteScalar());
        }

        public DataTable GetShelves()
        {
            const string sql = """
                SELECT
                    код_стеллажа AS [Код стеллажа],
                    наименование AS [Стеллаж],
                    местонахождение_стеллажа AS [Расположение]
                FROM dbo.Места_хранения
                ORDER BY наименование;
                """;

            return GetTable(sql);
        }

        public DataTable GetShelfBooks(int shelfId)
        {
            const string sql = """
                SELECT
                    k.код_книги AS [Код книги],
                    k.наименование AS [Название книги],
                    n.общее_кол_во AS [Всего],
                    n.доступное_кол_во AS [Доступно],
                    d.borrowed AS [На руках],
                    n.залоговая_стоимость AS [Залог]
                FROM dbo.Наличие n
                JOIN dbo.Книги k
                    ON k.код_книги = n.код_книги
                OUTER APPLY
                (
                    SELECT COUNT_BIG(*) AS borrowed
                    FROM dbo.Движение d
                    WHERE d.код_книги = n.код_книги
                      AND d.код_стеллажа = n.код_стеллажа
                      AND d.дата_возврата IS NULL
                ) d
                WHERE n.код_стеллажа = @shelf
                  AND n.общее_кол_во > 0
                ORDER BY k.наименование;
                """;

            return GetTable(sql, Int("@shelf", shelfId));
        }

        public void Receive(
            int bookId,
            int shelfId,
            int quantity,
            decimal deposit)
        {
            ValidateQuantity(quantity);
            ValidateDeposit(deposit);

            ExecuteTransaction((connection, transaction) =>
            {
                AddCopies(
                    connection, transaction,
                    bookId, shelfId, quantity, deposit);
            });
        }

        public void WriteOff(
            int bookId,
            int shelfId,
            int quantity)
        {
            ValidateQuantity(quantity);

            ExecuteTransaction((connection, transaction) =>
            {
                EnsureConsistent(
                    connection, transaction, bookId);

                RemoveCopies(
                    connection, transaction,
                    bookId, shelfId, quantity);
            });
        }

        public void Transfer(
            int bookId,
            int sourceShelf,
            int targetShelf,
            int quantity,
            decimal deposit)
        {
            ValidateQuantity(quantity);
            ValidateDeposit(deposit);

            if (sourceShelf == targetShelf)
            {
                throw new InvalidOperationException(
                    "Исходный и целевой стеллажи должны отличаться.");
            }

            ExecuteTransaction((connection, transaction) =>
            {
                EnsureConsistent(
                    connection, transaction, bookId);

                RemoveCopies(
                    connection, transaction,
                    bookId, sourceShelf, quantity);

                AddCopies(
                    connection, transaction,
                    bookId, targetShelf, quantity, deposit);
            });
        }

        private static void AddCopies(
            SqlConnection connection,
            SqlTransaction transaction,
            int bookId,
            int shelfId,
            int quantity,
            decimal deposit)
        {
            const string sql = """
                IF EXISTS
                (
                    SELECT 1
                    FROM dbo.Наличие WITH (UPDLOCK, HOLDLOCK)
                    WHERE код_книги = @book
                      AND код_стеллажа = @shelf
                )
                BEGIN
                    IF EXISTS
                    (
                        SELECT 1
                        FROM dbo.Наличие
                        WHERE код_книги = @book
                          AND код_стеллажа = @shelf
                          AND
                          (
                              общее_кол_во < 0
                              OR доступное_кол_во < 0
                              OR доступное_кол_во > общее_кол_во
                          )
                    )
                    BEGIN
                        THROW 50001,
                            N'Обнаружены некорректные остатки.', 1;
                    END;

                    UPDATE dbo.Наличие
                    SET общее_кол_во = общее_кол_во + @quantity,
                        доступное_кол_во =
                            доступное_кол_во + @quantity
                    WHERE код_книги = @book
                      AND код_стеллажа = @shelf;
                END
                ELSE
                BEGIN
                    INSERT INTO dbo.Наличие
                    (
                        код_книги,
                        код_стеллажа,
                        общее_кол_во,
                        доступное_кол_во,
                        залоговая_стоимость
                    )
                    VALUES
                    (
                        @book,
                        @shelf,
                        @quantity,
                        @quantity,
                        @deposit
                    );
                END;
                """;

            using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add(Int("@book", bookId));
            command.Parameters.Add(Int("@shelf", shelfId));
            command.Parameters.Add(Int("@quantity", quantity));

            command.Parameters.Add(
                new SqlParameter("@deposit", SqlDbType.Money)
                {
                    Value = deposit
                });

            command.ExecuteNonQuery();
        }

        private static void RemoveCopies(
            SqlConnection connection,
            SqlTransaction transaction,
            int bookId,
            int shelfId,
            int quantity)
        {
            const string sql = """
                UPDATE dbo.Наличие
                SET общее_кол_во = общее_кол_во - @quantity,
                    доступное_кол_во =
                        доступное_кол_во - @quantity
                WHERE код_книги = @book
                  AND код_стеллажа = @shelf
                  AND доступное_кол_во >= @quantity
                  AND общее_кол_во >= доступное_кол_во;

                IF @@ROWCOUNT <> 1
                BEGIN
                    THROW 50002,
                        N'Недостаточно доступных экземпляров.', 1;
                END;
                """;

            using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add(Int("@book", bookId));
            command.Parameters.Add(Int("@shelf", shelfId));
            command.Parameters.Add(Int("@quantity", quantity));

            command.ExecuteNonQuery();
        }

        private static void EnsureConsistent(
            SqlConnection connection,
            SqlTransaction transaction,
            int bookId)
        {
            const string sql = """
                IF EXISTS
                (
                    SELECT 1
                    FROM dbo.Движение WITH (UPDLOCK, HOLDLOCK)
                    WHERE код_книги = @book
                      AND дата_возврата IS NULL
                      AND код_стеллажа IS NULL
                )
                BEGIN
                    THROW 50003,
                        N'Есть активные выдачи без стеллажа. Операция недоступна.', 1;
                END;

                IF EXISTS
                (
                    SELECT 1
                    FROM dbo.Наличие n WITH (UPDLOCK, HOLDLOCK)
                    OUTER APPLY
                    (
                        SELECT COUNT_BIG(*) AS borrowed
                        FROM dbo.Движение d
                            WITH (UPDLOCK, HOLDLOCK)
                        WHERE d.код_книги = n.код_книги
                          AND d.код_стеллажа = n.код_стеллажа
                          AND d.дата_возврата IS NULL
                    ) d
                    WHERE n.код_книги = @book
                      AND
                      (
                          n.общее_кол_во < 0
                          OR n.доступное_кол_во < 0
                          OR n.доступное_кол_во > n.общее_кол_во
                          OR CONVERT(bigint, n.общее_кол_во)
                             - n.доступное_кол_во <> d.borrowed
                      )
                )
                BEGIN
                    THROW 50004,
                        N'Остатки не согласованы с активными выдачами.', 1;
                END;
                """;

            using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add(Int("@book", bookId));

            command.ExecuteNonQuery();
        }

        private static void ValidateQuantity(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentException(
                    "Количество должно быть больше нуля.");
            }
        }

        private static void ValidateDeposit(decimal deposit)
        {
            if (deposit < 0 ||
                deposit > 922337203685477.58m)
            {
                throw new ArgumentException(
                    "Некорректная залоговая стоимость.");
            }
        }

        private static void ExecuteTransaction(
            Action<SqlConnection, SqlTransaction> action)
        {
            using var connection = Database.CreateConnection();

            connection.Open();

            using var transaction = connection.BeginTransaction(
                IsolationLevel.Serializable);

            try
            {
                action(connection, transaction);
                transaction.Commit();
            }
            catch
            {
                if (transaction.Connection != null)
                    transaction.Rollback();

                throw;
            }
        }

        private static DataTable GetTable(
            string sql,
            params SqlParameter[] parameters)
        {
            using var connection = Database.CreateConnection();
            using var command = new SqlCommand(sql, connection);

            command.Parameters.AddRange(parameters);

            using var adapter = new SqlDataAdapter(command);

            var table = new DataTable();

            adapter.Fill(table);

            return table;
        }

        private static SqlParameter Int(string name, int value)
        {
            return new SqlParameter(name, SqlDbType.Int)
            {
                Value = value
            };
        }
    }
}