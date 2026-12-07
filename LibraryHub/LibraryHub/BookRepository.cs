using System.Data;
using Microsoft.Data.SqlClient;

namespace LibraryHub;

public class BookRepository
{
    public DataTable getbooks(string search)
    {
        const string query = @"
            select [код_книги] as [Код книги], [наименование] as [Название книги],
                   [год_издания] as [Год издания]
            from [Книги]
            where [наименование] like @search
            order by [код_книги] asc";
        return Database.gettable(query, new SqlParameter("@search", SqlDbType.NVarChar, 150) { Value = "%" + search + "%" });
    }

    public DataTable getpublishers()
    {
        const string query = @"
            select [код_издательства], [наименование]
            from [Издательства]
            order by [наименование]";
        return Database.gettable(query);
    }

    public DataTable getcategories()
    {
        const string query = @"
            select [раздел_классификатора], [наименование]
            from [Классификатор]
            order by [раздел_классификатора]";
        return Database.gettable(query);
    }

    public DataTable getbookdetails(int bookid)
    {
        const string query = @"
            select [наименование], [год_издания], [код_издательства], [раздел_классификатора]
            from [Книги]
            where [код_книги] = @bookid";
        return Database.gettable(query, Database.intparameter("@bookid", bookid));
    }

    public int savebook(int? bookid, string name, int? year, int publisherid, string categoryid)
    {
        string query = bookid.HasValue
            ? @"update [Книги]
                set [наименование] = @name, [код_издательства] = @publisher, [год_издания] = @year,
                    [раздел_классификатора] = @category
                where [код_книги] = @bookid"
            : @"insert into [Книги]
                    ([наименование], [код_издательства], [год_издания], [раздел_классификатора])
                values (@name, @publisher, @year, @category)";
        using SqlConnection connection = Database.createconnection();
        using SqlCommand command = new SqlCommand(query, connection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 150).Value = name;
        command.Parameters.Add("@publisher", SqlDbType.Int).Value = publisherid;
        command.Parameters.Add("@year", SqlDbType.Int).Value =
            year.HasValue ? (object)year.Value : DBNull.Value;
        command.Parameters.Add("@category", SqlDbType.NVarChar, 150).Value = categoryid;
        if (bookid.HasValue)
            command.Parameters.Add("@bookid", SqlDbType.Int).Value = bookid.Value;
        connection.Open();
        return command.ExecuteNonQuery();
    }

    public int deletebook(int bookid)
    {
        const string query = "delete from [Книги] where [код_книги] = @bookid";
        return Database.execute(query, Database.intparameter("@bookid", bookid));
    }
}
