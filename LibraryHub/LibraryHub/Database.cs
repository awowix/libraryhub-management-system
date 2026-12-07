using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public static class Database
{
    private const string connectionstring = "Server=sheelpek;" + "Database=biblioteka;" +
        "Integrated Security=True;" + "Encrypt=True;" + "TrustServerCertificate=True;";

    // тут создаем подключение к бд
    public static SqlConnection createconnection()
    {
        return new SqlConnection(connectionstring);
    }

    // выполняем запрос и собираем результат в таблицу
    public static DataTable gettable(string query, params SqlParameter[] parameters)
    {
        using SqlConnection connection = createconnection();
        using SqlCommand command = new SqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        using SqlDataAdapter adapter = new SqlDataAdapter(command);
        DataTable table = new DataTable();
        adapter.Fill(table);
        return table;
    }
    internal static SqlParameter intparameter(string name, int value)
    {
        return new SqlParameter(name, SqlDbType.Int) { Value = value };
    }

    internal static int execute(string query, params SqlParameter[] parameters)
    {
        using SqlConnection connection = createconnection();
        using SqlCommand command = new SqlCommand(query, connection);
        command.Parameters.AddRange(parameters);
        connection.Open();
        return command.ExecuteNonQuery();
    }

    internal static DateTime getserverdate()
    {
        return Convert.ToDateTime(gettable("select cast(getdate() as date)").Rows[0][0]);
    }

    internal static DataTable getlibrarians()
    {
        return gettable(@"select код_библиотекаря, ФИО
            from dbo.Библиотекари
            order by ФИО");
    }
}
