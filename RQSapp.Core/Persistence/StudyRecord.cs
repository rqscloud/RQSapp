namespace RQSapp.Persistence;

public class StudyRecord
{
    public int Id { get; set; }

    public string StudyType { get; set; } = "";

    public string StudyName { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public DateTime LastModifiedAt { get; set; }

    public int Version { get; set; } = 1;

    public string MetadataJson { get; set; } = "";

    public string DataJson { get; set; } = "";

    public string ResultJson { get; set; } = "";
}