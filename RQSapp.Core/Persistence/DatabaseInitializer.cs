using Microsoft.Data.Sqlite;
using System.IO;

namespace RQSapp.Persistence;

public static class DatabaseInitializer
{
    public static void Initialize()
    {
        string databasePath = AppPaths.DatabasePath;

        // Ensure directory exists
        string? directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connectionString = $"Data Source={databasePath}";

        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        string createTableSql = @"
        CREATE TABLE IF NOT EXISTS Studies
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            StudyType TEXT NOT NULL,
            StudyName TEXT NOT NULL,
            CreatedAt TEXT NOT NULL,
            LastModifiedAt TEXT NOT NULL,
            Version INTEGER NOT NULL,
            MetadataJson TEXT NOT NULL,
            DataJson TEXT NOT NULL,
            ResultJson TEXT NOT NULL
        );";

        using var command = connection.CreateCommand();
        command.CommandText = createTableSql;
        command.ExecuteNonQuery();
    }
}