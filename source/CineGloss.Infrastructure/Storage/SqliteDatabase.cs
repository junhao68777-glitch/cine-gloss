using Microsoft.Data.Sqlite;

namespace CineGloss.Infrastructure.Storage;

public sealed class SqliteDatabase
{
    private readonly string connectionString;

    public SqliteDatabase(string databaseFile)
    {
        var path = Path.GetFullPath(databaseFile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        using var connection = OpenConnection();
        SqliteMigrator.Migrate(connection);
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA foreign_keys=ON";
            command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
