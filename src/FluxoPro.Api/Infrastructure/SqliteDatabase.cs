using Microsoft.Data.Sqlite;

namespace FluxoPro.Api.Infrastructure;

public sealed record SqlStatement(
    string Text,
    SqliteTransaction? Transaction = null,
    params (string Name, object? Value)[] Parameters);

public sealed class SqliteDatabase
{
    private readonly string _path;

    public SqliteDatabase(IConfiguration configuration)
    {
        _path = Path.GetFullPath(configuration["FLUXOPRO_DB_PATH"] ??
            Path.Combine(AppContext.BaseDirectory, "data", "fluxopro.db"));
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _path,
            DefaultTimeout = 10
        }.ToString());
        connection.Open();
        return connection;
    }

    public static SqliteCommand Command(SqliteConnection connection, SqlStatement statement)
    {
        var command = connection.CreateCommand();
        command.CommandText = statement.Text;
        command.Transaction = statement.Transaction;
        foreach (var (name, value) in statement.Parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
