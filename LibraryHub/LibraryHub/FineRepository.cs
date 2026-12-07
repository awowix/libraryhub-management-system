using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public class FineRepository
{
    private const string fineselect = @"
        select ш.[дата] as [Дата начисления], ч.[код_читателя] as [Код читателя], ч.[ФИО] as [Читатель],
            ч.[телефон] as [Телефон], ш.[сумма_штрафа] as [Сумма, ₸], б.[ФИО] as [Библиотекарь]";

    private const string finefrom = @"
        from dbo.[Штраф] ш
        inner join dbo.[Читатели] ч on ш.[код_читателя] = ч.[код_читателя]
        inner join dbo.[Библиотекари] б on ш.[код_библиотекаря] = б.[код_библиотекаря]";

    private const string finefilter = @"
        where ( @exact = N''
                or ч.[ФИО] like @search escape N'~'
                or ч.[телефон] like @search escape N'~'
                or ч.[код_читателя] = try_convert(int, @exact) )
            and ( @datefrom is null
                or ш.[дата] >= @datefrom )
            and ( @dateto is null
                or ш.[дата] <= @dateto )
            and ( @librarianid = 0
                or ш.[код_библиотекаря] = @librarianid )";

    private const string fineorder = @"
        order by
            ш.[дата] desc,
            ч.[ФИО],
            ш.[код_читателя],
            ш.[сумма_штрафа] desc,
            ш.[код_библиотекаря]";

    // поиск читателей

    public DataTable findreaders(string search)
    {
        const string query = @"
            select top (10) [код_читателя], [ФИО], [телефон], concat( [ФИО], N' | Код: ', [код_читателя],
                    N' | ', [телефон] ) as [описание]
            from dbo.[Читатели]
            where @exact <> N''
                and ( [ФИО] like @search escape N'~'
                    or [телефон] like @search escape N'~'
                    or [код_читателя] = try_convert(int, @exact) )
            order by [ФИО], [код_читателя]";
        return Database.gettable(query, textparameter("@search", pattern(search)),
            textparameter("@exact", search.Trim()));
    }

    // список библиотекарей

    // просроченные выдачи читателя

    public DataTable getoverdueloans(int readerid)
    {
        const string query = @"
            select д.[код_движения] as [Код выдачи], к.[наименование] as [Книга],
                д.[дата_выдачи] as [Дата выдачи], д.[на_сколько_дней] as [Срок, дней], dateadd( day,
                    д.[на_сколько_дней], д.[дата_выдачи] ) as [Вернуть до],
                д.[дата_возврата] as [Дата возврата], datediff( day, dateadd( day, д.[на_сколько_дней],
                        д.[дата_выдачи] ), coalesce( д.[дата_возврата], cast(getdate() as date) )
                ) as [Дней просрочки], case
                    when д.[дата_возврата] is null
                        then N'На руках'
                    else N'Возвращена'
                end as [Статус]
            from dbo.[Движение] д
            inner join dbo.[Книги] к on д.[код_книги] = к.[код_книги]
            where д.[код_читателя] = @readerid
                and coalesce( д.[дата_возврата], cast(getdate() as date) ) > dateadd( day,
                    д.[на_сколько_дней], д.[дата_выдачи] )
            order by case
                    when д.[дата_возврата] is null
                        then 0
                    else 1
                end, [Дней просрочки] desc";
        return Database.gettable(query, Database.intparameter("@readerid", readerid));
    }

    // история штрафов конкретного читателя

    public DataTable getreaderfines(int readerid)
    {
        const string query = @"
            select ш.[дата] as [Дата начисления], ш.[сумма_штрафа] as [Сумма, ₸], б.[ФИО] as [Библиотекарь]
            from dbo.[Штраф] ш
            inner join dbo.[Библиотекари] б on ш.[код_библиотекаря] = б.[код_библиотекаря]
            where ш.[код_читателя] = @readerid
            order by ш.[дата] desc, ш.[сумма_штрафа] desc, ш.[код_библиотекаря]";
        return Database.gettable(query, Database.intparameter("@readerid", readerid));
    }

    // постраничная загрузка журнала

    public DataTable getfinespage(string search, DateTime? datefrom, DateTime? dateto, int librarianid,
        long page, int pagesize)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page));
        if (pagesize < 1 || pagesize > 200)
            throw new ArgumentOutOfRangeException(nameof(pagesize));
        string query = fineselect + finefrom + finefilter +
            fineorder + @"
            offset @offset rows
            fetch next @pagesize rows only";
        SqlParameter[] filters = filterparameters(search, datefrom, dateto, librarianid);
        SqlParameter[] parameters = new SqlParameter[filters.Length + 2];
        filters.CopyTo(parameters, 0);
        parameters[filters.Length] = new SqlParameter("@offset", SqlDbType.BigInt) { Value = (page - 1) * pagesize };
        parameters[filters.Length + 1] = Database.intparameter("@pagesize", pagesize);
        return Database.gettable(query, parameters);
    }

    // итоги по всей отфильтрованной выборке

    // считаем итог по всем строкам с этими фильтрами
    public (long count, decimal total) getfinessummary(string search, DateTime? datefrom, DateTime? dateto,
        int librarianid)
    {
        string query = @"
            select count_big(*) as [Количество], coalesce( sum(convert(decimal(28, 4), ш.[сумма_штрафа])), 0
                ) as [Сумма]"
            + finefrom + finefilter;
        DataTable table = Database.gettable(query, filterparameters(search, datefrom, dateto, librarianid));
        return (Convert.ToInt64(table.Rows[0]["Количество"]), Convert.ToDecimal(table.Rows[0]["Сумма"])
        );
    }

    // начисление штрафа

    public void addfine(int readerid, int librarianid, decimal amount)
    {
        if (readerid <= 0)
            throw new ArgumentException("Выберите читателя.");
        if (librarianid <= 0)
            throw new ArgumentException("Выберите библиотекаря.");
        if (amount <= 0 || amount > 922337203685477.58m)
        {
            throw new ArgumentException("Укажите допустимую сумму штрафа.");
        }
        amount = Math.Round(amount, 2);
        if (amount <= 0)
            throw new ArgumentException("Сумма должна быть больше нуля.");
        const string query = @"
            insert into dbo.[Штраф] ( [дата], [код_читателя], [сумма_штрафа], [код_библиотекаря] )
            values ( cast(getdate() as date), @readerid, @amount, @librarianid )";
        Database.execute(query, Database.intparameter("@readerid", readerid),
            Database.intparameter("@librarianid", librarianid),
            new SqlParameter("@amount", SqlDbType.Money) { Value = amount });
    }

    // дата sql server

    // общие параметры фильтрации

    private static SqlParameter[] filterparameters(string search, DateTime? datefrom, DateTime? dateto,
        int librarianid)
    {
        return new[]
        {
            textparameter("@search", pattern(search)), textparameter("@exact", search.Trim()),
            dateparameter("@datefrom", datefrom), dateparameter("@dateto", dateto),
            Database.intparameter("@librarianid", librarianid)
        };
    }

    private static SqlParameter textparameter(string name, string value)
    {
        return new SqlParameter(name, SqlDbType.NVarChar, -1)
        {
            Value = value
        };
    }

    private static SqlParameter dateparameter(string name, DateTime? value)
    {
        return new SqlParameter(name, SqlDbType.Date)
        {
            Value = value.HasValue
                ? (object)value.Value.Date
                : DBNull.Value
        };
    }

    private static string pattern(string value)
    {
        return "%" + value.Trim()
            .Replace("~", "~~")
            .Replace("%", "~%")
            .Replace("_", "~_")
            .Replace("[", "~[") + "%";
    }
}
