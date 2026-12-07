using RQSapp.Core.Studies;
using System.Diagnostics;
using System.Text.Json;
using RQSapp.Persistence;

namespace RQSapp.Core.Persistence
{
    public class StudyStorageService
    {

        public void SaveStudy(
            IStudy study,
            string path)
        {
            // Existing JSON save
            var document = new StudyDocument
            {
                StudyType = study.GetType().Name,

                StudyJson =
                    JsonSerializer.Serialize(
                        study,
                        study.GetType())
            };

            string json =
                JsonSerializer.Serialize(
                    document,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

            File.WriteAllText(path, json);

            // NEW: SQLite save
            StudyRepository repository = new();
            repository.Save(study);
        }

        public IStudy LoadStudy(string path)
        {
            string json =
                File.ReadAllText(path);

            var document =
                JsonSerializer.Deserialize<StudyDocument>(json)!;

            //var study = JsonSerializer.Deserialize<BasicStatisticsStudy>(document.StudyJson)!;

            //Console.WriteLine($"Department: {study.Metadata?.DepartmentName}");
            //Console.WriteLine($"Org: {study.Metadata?.OrganizationName}");
            //Console.WriteLine($"Created At: {study.CreatedAt}");

            if (document.FileVersion > 1)
            {
                throw new NotSupportedException(
                    $"File version {document.FileVersion} is newer than this application.");
            }

            return document.StudyType switch
            {
                nameof(BasicStatisticsStudy)
                    => JsonSerializer.Deserialize<BasicStatisticsStudy>(
                        document.StudyJson)!,

                nameof(CapabilityStudy)
                    => JsonSerializer.Deserialize<CapabilityStudy>(
                        document.StudyJson)!,

                nameof(RQSStudy)
                    => JsonSerializer.Deserialize<RQSStudy>(
                        document.StudyJson)!,

                nameof(TrendStudy)
                    => JsonSerializer.Deserialize<TrendStudy>(
                    document.StudyJson)!,

                nameof(SuiteStudy)
                    => JsonSerializer.Deserialize<SuiteStudy>(
                    document.StudyJson)!,

                _ => throw new NotSupportedException(
                    $"Unsupported study type: {document.StudyType}")
            };
        }
    }
}