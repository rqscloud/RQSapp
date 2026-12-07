using Microsoft.Data.Sqlite;
using RQSapp.Core.Studies;

namespace RQSapp.Persistence;

public class StudyRepository
{
    // Evaluate dynamically in case AppPaths.DatabasePath changes at runtime
    private string ConnectionString => $"Data Source={AppPaths.DatabasePath}";

    public StudyRepository()
    {
        // Ensures the schema exists for whatever database file AppPaths currently points to
        DatabaseInitializer.Initialize();
    }

    public void Save(IStudy study)
    {
        if (study == null)
            throw new ArgumentNullException(nameof(study));

        StudyRecord record = StudyMapper.ToRecord(study);

        if (study.Id == 0)
        {
            Insert(record);
            study.Id = record.Id;
        }
        else
        {
            record.Id = study.Id;
            Update(record);
        }
    }

    public void Delete(int id)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Studies WHERE Id = @Id;";
        command.Parameters.AddWithValue("@Id", id);

        command.ExecuteNonQuery();
    }

    private void Insert(StudyRecord study)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        string sql = @"
    INSERT INTO Studies
    (StudyType, StudyName, CreatedAt, LastModifiedAt, Version, MetadataJson, DataJson, ResultJson)
    VALUES
    (@StudyType, @StudyName, @CreatedAt, @LastModifiedAt, @Version, @MetadataJson, @DataJson, @ResultJson);
    SELECT last_insert_rowid();";

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        command.Parameters.AddWithValue("@StudyType", study.StudyType);
        command.Parameters.AddWithValue("@StudyName", study.StudyName);
        command.Parameters.AddWithValue("@CreatedAt", study.CreatedAt);
        command.Parameters.AddWithValue("@LastModifiedAt", study.LastModifiedAt);
        command.Parameters.AddWithValue("@Version", study.Version);
        command.Parameters.AddWithValue("@MetadataJson", study.MetadataJson);
        command.Parameters.AddWithValue("@DataJson", study.DataJson);
        command.Parameters.AddWithValue("@ResultJson", study.ResultJson);

        var id = (long)command.ExecuteScalar();
        study.Id = (int)id;
    }

    private void Update(StudyRecord study)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        string sql = @"
    UPDATE Studies SET
        StudyType = @StudyType,
        StudyName = @StudyName,
        CreatedAt = @CreatedAt,
        LastModifiedAt = @LastModifiedAt,
        Version = @Version,
        MetadataJson = @MetadataJson,
        DataJson = @DataJson,
        ResultJson = @ResultJson
    WHERE Id = @Id;";

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        command.Parameters.AddWithValue("@Id", study.Id);
        command.Parameters.AddWithValue("@StudyType", study.StudyType);
        command.Parameters.AddWithValue("@StudyName", study.StudyName);
        command.Parameters.AddWithValue("@CreatedAt", study.CreatedAt);
        command.Parameters.AddWithValue("@LastModifiedAt", study.LastModifiedAt);
        command.Parameters.AddWithValue("@Version", study.Version);
        command.Parameters.AddWithValue("@MetadataJson", study.MetadataJson);
        command.Parameters.AddWithValue("@DataJson", study.DataJson);
        command.Parameters.AddWithValue("@ResultJson", study.ResultJson);

        command.ExecuteNonQuery();
    }

    public List<TStudy> LoadByType<TStudy>(string studyType) where TStudy : class, IStudy
    {
        var result = new List<TStudy>();

        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Studies WHERE StudyType = @StudyType ORDER BY StudyName ASC;";
        command.Parameters.AddWithValue("@StudyType", studyType);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var record = new StudyRecord
            {
                Id = reader.GetInt32(0),
                StudyType = reader.GetString(1),
                StudyName = reader.GetString(2),
                CreatedAt = DateTime.Parse(reader.GetString(3)),
                LastModifiedAt = DateTime.Parse(reader.GetString(4)),
                Version = reader.GetInt32(5),
                MetadataJson = reader.GetString(6),
                DataJson = reader.GetString(7),
                ResultJson = reader.GetString(8)
            };

            if (StudyMapper.FromRecord(record) is TStudy typedStudy)
            {
                result.Add(typedStudy);
            }
        }

        return result;
    }

    public List<IStudy> LoadAll()
    {
        var result = new List<IStudy>();

        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Studies";

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            var record = new StudyRecord
            {
                Id = reader.GetInt32(0),
                StudyType = reader.GetString(1),
                StudyName = reader.GetString(2),
                CreatedAt = DateTime.Parse(reader.GetString(3)),
                LastModifiedAt = DateTime.Parse(reader.GetString(4)),
                Version = reader.GetInt32(5),
                MetadataJson = reader.GetString(6),
                DataJson = reader.GetString(7),
                ResultJson = reader.GetString(8)
            };

            result.Add(StudyMapper.FromRecord(record));
        }

        return result;
    }
}