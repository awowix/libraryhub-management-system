using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public class ReaderRepository
{
    private const string readers = @"
            select [код_читателя] as [Код], [ФИО], [телефон] as [Телефон], [адрес_проживания] as [Адрес],
                [дата_рождения] as [Дата рождения], [пол] as [Пол],
                [место_работы_учебы] as [Место работы/учёбы], [профессия] as [Профессия]
            from [Читатели]";

    // ищем читателя по фио или телефону
    public DataTable getreaders(string search)
    {
        const string query = readers + @"
            where [ФИО] like @search
               or [телефон] like @search
            order by [код_читателя] asc";
        SqlParameter parameter = new SqlParameter("@search", SqlDbType.NVarChar, 250)
        {
            Value = "%" + search.Trim() + "%"
        };
        return Database.gettable(query, parameter);
    }

    public DataRow? getreaderbyid(int readerid)
    {
        DataTable table = Database.gettable(readers + @"
            where [код_читателя] = @readerid",
            Database.intparameter("@readerid", readerid));
        return table.Rows.Count == 0 ? null : table.Rows[0];
    }

    public int addreader(string fullname, string? phone, string? address, DateTime? birthdate,
        string? gender, string? workplace, string? profession)
    {
        const string query = @"
            insert into [Читатели] ( [ФИО], [телефон], [адрес_проживания], [дата_рождения], [пол],
                [место_работы_учебы], [профессия] )
            values ( @fullname, @phone, @address, @birthdate, @gender, @workplace, @profession )";
        return savereader(query, null, fullname, phone, address, birthdate, gender, workplace, profession);
    }

    public int updatereader(int readerid, string fullname, string? phone, string? address,
        DateTime? birthdate, string? gender, string? workplace, string? profession)
    {
        const string query = @"
            update [Читатели]
            set [ФИО] = @fullname, [телефон] = @phone, [адрес_проживания] = @address,
                [дата_рождения] = @birthdate, [пол] = @gender, [место_работы_учебы] = @workplace,
                [профессия] = @profession
            where [код_читателя] = @readerid";
        return savereader(query, readerid, fullname, phone, address, birthdate, gender, workplace, profession);
    }

    // для добавления и изменения поля имеют одинаковые типы и длину
    private static int savereader(string query, int? readerid, string fullname, string? phone, string? address,
        DateTime? birthdate, string? gender, string? workplace, string? profession)
    {
        using SqlConnection connection = Database.createconnection();
        using SqlCommand command = new SqlCommand(query, connection);
        if (readerid.HasValue)
            command.Parameters.Add("@readerid", SqlDbType.Int).Value = readerid.Value;
        command.Parameters.Add("@fullname", SqlDbType.NVarChar, 100).Value = fullname.Trim();
        command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = dbtext(phone);
        command.Parameters.Add("@address", SqlDbType.NVarChar, 200).Value = dbtext(address);
        command.Parameters.Add("@birthdate", SqlDbType.Date).Value = birthdate.HasValue ? birthdate.Value.Date : DBNull.Value;
        command.Parameters.Add("@gender", SqlDbType.NVarChar, 10).Value = dbtext(gender);
        command.Parameters.Add("@workplace", SqlDbType.NVarChar, 150).Value = dbtext(workplace);
        command.Parameters.Add("@profession", SqlDbType.NVarChar, 100).Value = dbtext(profession);
        connection.Open();
        return command.ExecuteNonQuery();
    }

    private static object dbtext(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
    }

    // читателя с историей выдач или штрафов удалять нельзя
    public int deletereader(int readerid)
    {
        const string query = @"
    delete from [Читатели]
    where [код_читателя] = @readerid
      and not exists (
          select 1 from [Движение]
          where [код_читателя] = @readerid )
      and not exists (
          select 1 from [Штраф]
          where [код_читателя] = @readerid )";
        return Database.execute(query, Database.intparameter("@readerid", readerid));
    }
}
