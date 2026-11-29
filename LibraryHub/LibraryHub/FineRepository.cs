using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub
{
    public class FineRepository
    {
        private const string FineSelect = @"
            SELECT
                ш.[дата] AS [Дата начисления],
                ч.[код_читателя] AS [Код читателя],
                ч.[ФИО] AS [Читатель],
                ч.[телефон] AS [Телефон],
                ш.[сумма_штрафа] AS [Сумма, ₸],
                б.[ФИО] AS [Библиотекарь]";

        private const string FineFrom = @"
            FROM dbo.[Штраф] ш
            INNER JOIN dbo.[Читатели] ч
                ON ш.[код_читателя] = ч.[код_читателя]
            INNER JOIN dbo.[Библиотекари] б
                ON ш.[код_библиотекаря] =
                   б.[код_библиотекаря]";

        private const string FineFilter = @"
            WHERE
                (
                    @exact = N''
                    OR ч.[ФИО] LIKE @search ESCAPE N'~'
                    OR ч.[телефон] LIKE @search ESCAPE N'~'
                    OR ч.[код_читателя] = TRY_CONVERT(int, @exact)
                )
                AND (
                    @dateFrom IS NULL
                    OR ш.[дата] >= @dateFrom
                )
                AND (
                    @dateTo IS NULL
                    OR ш.[дата] <= @dateTo
                )
                AND (
                    @librarianId = 0
                    OR ш.[код_библиотекаря] = @librarianId
                )";

        private const string FineOrder = @"
            ORDER BY
                ш.[дата] DESC,
                ч.[ФИО],
                ш.[код_читателя],
                ш.[сумма_штрафа] DESC,
                ш.[код_библиотекаря]";

        // Поиск читателей

        public DataTable FindReaders(string search)
        {
            const string query = @"
                SELECT TOP (10)
                    [код_читателя],
                    [ФИО],
                    [телефон],
                    CONCAT(
                        [ФИО],
                        N' | Код: ',
                        [код_читателя],
                        N' | ',
                        [телефон]
                    ) AS [описание]
                FROM dbo.[Читатели]
                WHERE @exact <> N''
                    AND (
                        [ФИО] LIKE @search ESCAPE N'~'
                        OR [телефон] LIKE @search ESCAPE N'~'
                        OR [код_читателя] =
                            TRY_CONVERT(int, @exact)
                    )
                ORDER BY [ФИО], [код_читателя]";

            return GetTable(
                query,
                TextParameter("@search", Pattern(search)),
                TextParameter("@exact", search.Trim()));
        }

        // Список библиотекарей

        public DataTable GetLibrarians()
        {
            return GetTable(@"
                SELECT
                    [код_библиотекаря],
                    [ФИО]
                FROM dbo.[Библиотекари]
                ORDER BY [ФИО]");
        }

        // Просроченные выдачи читателя

        public DataTable GetOverdueLoans(int readerId)
        {
            const string query = @"
                SELECT
                    д.[код_движения] AS [Код выдачи],
                    к.[наименование] AS [Книга],
                    д.[дата_выдачи] AS [Дата выдачи],
                    д.[на_сколько_дней] AS [Срок, дней],

                    DATEADD(
                        day,
                        д.[на_сколько_дней],
                        д.[дата_выдачи]
                    ) AS [Вернуть до],

                    д.[дата_возврата] AS [Дата возврата],

                    DATEDIFF(
                        day,
                        DATEADD(
                            day,
                            д.[на_сколько_дней],
                            д.[дата_выдачи]
                        ),
                        COALESCE(
                            д.[дата_возврата],
                            CAST(GETDATE() AS date)
                        )
                    ) AS [Дней просрочки],

                    CASE
                        WHEN д.[дата_возврата] IS NULL
                            THEN N'На руках'
                        ELSE N'Возвращена'
                    END AS [Статус]

                FROM dbo.[Движение] д

                INNER JOIN dbo.[Книги] к
                    ON д.[код_книги] = к.[код_книги]

                WHERE д.[код_читателя] = @readerId
                    AND COALESCE(
                        д.[дата_возврата],
                        CAST(GETDATE() AS date)
                    ) > DATEADD(
                        day,
                        д.[на_сколько_дней],
                        д.[дата_выдачи]
                    )

                ORDER BY
                    CASE
                        WHEN д.[дата_возврата] IS NULL
                            THEN 0
                        ELSE 1
                    END,
                    [Дней просрочки] DESC";

            return GetTable(
                query,
                IntParameter("@readerId", readerId));
        }

        // История штрафов конкретного читателя

        public DataTable GetReaderFines(int readerId)
        {
            const string query = @"
                SELECT
                    ш.[дата] AS [Дата начисления],
                    ш.[сумма_штрафа] AS [Сумма, ₸],
                    б.[ФИО] AS [Библиотекарь]

                FROM dbo.[Штраф] ш

                INNER JOIN dbo.[Библиотекари] б
                    ON ш.[код_библиотекаря] =
                       б.[код_библиотекаря]

                WHERE ш.[код_читателя] = @readerId

                ORDER BY
                    ш.[дата] DESC,
                    ш.[сумма_штрафа] DESC,
                    ш.[код_библиотекаря]";

            return GetTable(
                query,
                IntParameter("@readerId", readerId));
        }

        // Полная выборка штрафов.
        // Сохраняем метод для совместимости.

        public DataTable GetFines(
            string search,
            DateTime? dateFrom,
            DateTime? dateTo,
            int librarianId)
        {
            return GetTable(
                FineSelect + FineFrom + FineFilter + FineOrder,
                FilterParameters(
                    search, dateFrom, dateTo, librarianId));
        }

        // Постраничная загрузка журнала

        public DataTable GetFinesPage(
            string search,
            DateTime? dateFrom,
            DateTime? dateTo,
            int librarianId,
            long page,
            int pageSize)
        {
            if (page < 1)
                throw new ArgumentOutOfRangeException(nameof(page));

            if (pageSize < 1 || pageSize > 200)
                throw new ArgumentOutOfRangeException(nameof(pageSize));

            string query =
                FineSelect +
                FineFrom +
                FineFilter +
                FineOrder + @"
                OFFSET @offset ROWS
                FETCH NEXT @pageSize ROWS ONLY";

            using SqlConnection connection =
                Database.CreateConnection();

            using SqlCommand command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(
                FilterParameters(
                    search, dateFrom, dateTo, librarianId));

            command.Parameters.Add(
                "@offset", SqlDbType.BigInt).Value =
                (page - 1) * pageSize;

            command.Parameters.Add(
                "@pageSize", SqlDbType.Int).Value = pageSize;

            using SqlDataAdapter adapter =
                new SqlDataAdapter(command);

            DataTable table = new();

            adapter.Fill(table);

            return table;
        }

        // Итоги по всей отфильтрованной выборке

        public (long Count, decimal Total) GetFinesSummary(
            string search,
            DateTime? dateFrom,
            DateTime? dateTo,
            int librarianId)
        {
            string query = @"
                SELECT
                    COUNT_BIG(*) AS [Количество],
                    COALESCE(
                        SUM(CONVERT(decimal(28, 4),
                            ш.[сумма_штрафа])),
                        0
                    ) AS [Сумма]"
                + FineFrom + FineFilter;

            DataTable table = GetTable(
                query,
                FilterParameters(
                    search, dateFrom, dateTo, librarianId));

            return (
                Convert.ToInt64(table.Rows[0]["Количество"]),
                Convert.ToDecimal(table.Rows[0]["Сумма"])
            );
        }

        // Начисление штрафа

        public void AddFine(
            int readerId,
            int librarianId,
            decimal amount)
        {
            if (readerId <= 0)
                throw new ArgumentException("Выберите читателя.");

            if (librarianId <= 0)
                throw new ArgumentException("Выберите библиотекаря.");

            if (amount <= 0 ||
                amount > 922337203685477.58m)
            {
                throw new ArgumentException(
                    "Укажите допустимую сумму штрафа.");
            }

            amount = Math.Round(amount, 2);

            if (amount <= 0)
                throw new ArgumentException(
                    "Сумма должна быть больше нуля.");

            const string query = @"
                INSERT INTO dbo.[Штраф]
                (
                    [дата],
                    [код_читателя],
                    [сумма_штрафа],
                    [код_библиотекаря]
                )
                VALUES
                (
                    CAST(GETDATE() AS date),
                    @readerId,
                    @amount,
                    @librarianId
                )";

            using SqlConnection connection =
                Database.CreateConnection();

            using SqlCommand command =
                new SqlCommand(query, connection);

            command.Parameters.Add(
                "@readerId", SqlDbType.Int).Value = readerId;

            command.Parameters.Add(
                "@librarianId", SqlDbType.Int).Value = librarianId;

            command.Parameters.Add(
                "@amount", SqlDbType.Money).Value = amount;

            connection.Open();
            command.ExecuteNonQuery();
        }

        // Дата SQL Server

        public DateTime GetServerDate()
        {
            DataTable table = GetTable(
                "SELECT CAST(GETDATE() AS date)");

            return Convert.ToDateTime(table.Rows[0][0]);
        }

        // Общие параметры фильтрации

        private static SqlParameter[] FilterParameters(
            string search,
            DateTime? dateFrom,
            DateTime? dateTo,
            int librarianId)
        {
            return new[]
            {
                TextParameter("@search", Pattern(search)),
                TextParameter("@exact", search.Trim()),
                DateParameter("@dateFrom", dateFrom),
                DateParameter("@dateTo", dateTo),
                IntParameter("@librarianId", librarianId)
            };
        }

        private DataTable GetTable(
            string query,
            params SqlParameter[] parameters)
        {
            using SqlConnection connection =
                Database.CreateConnection();

            using SqlCommand command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            using SqlDataAdapter adapter =
                new SqlDataAdapter(command);

            DataTable table = new();

            adapter.Fill(table);

            return table;
        }

        private static SqlParameter IntParameter(
            string name, int value)
        {
            return new SqlParameter(name, SqlDbType.Int)
            {
                Value = value
            };
        }

        private static SqlParameter TextParameter(
            string name, string value)
        {
            return new SqlParameter(name, SqlDbType.NVarChar, -1)
            {
                Value = value
            };
        }

        private static SqlParameter DateParameter(
            string name, DateTime? value)
        {
            return new SqlParameter(name, SqlDbType.Date)
            {
                Value = value.HasValue
                    ? (object)value.Value.Date
                    : DBNull.Value
            };
        }

        private static string Pattern(string value)
        {
            return "%" + value.Trim()
                .Replace("~", "~~")
                .Replace("%", "~%")
                .Replace("_", "~_")
                .Replace("[", "~[") + "%";
        }
    }
}