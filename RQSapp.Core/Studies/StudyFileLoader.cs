using RQSapp.Core.Persistence;
using RQSapp.Core.Studies;
using System.IO;
using System.Text.Json;

public static class StudyFileLoader
{
    public static List<IStudy> LoadLastStudies(int count = 5)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RQSapp",
            "StatisticalStudies");

        if (!Directory.Exists(folder))
            return new List<IStudy>();

        return Directory.GetFiles(folder, "*.sa")
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTime)
            .Take(count)
            .Select(LoadStudyFromFile)
            .Where(s => s != null)
            .Cast<IStudy>()
            .ToList();
    }

    private static IStudy? LoadStudyFromFile(FileInfo file)
    {
        var json = File.ReadAllText(file.FullName);

        var doc = JsonSerializer.Deserialize<StudyDocument>(json);
        if (doc == null)
            return null;

        return doc.StudyType switch
        {
            "BasicStatisticsStudy" =>
                JsonSerializer.Deserialize<BasicStatisticsStudy>(doc.StudyJson),
            "CapabilityStudy" => 
                JsonSerializer.Deserialize<CapabilityStudy>(doc.StudyJson),
            "RQSStudy" => 
                JsonSerializer.Deserialize<RQSStudy>(doc.StudyJson),
            "TrendStudy" =>
                JsonSerializer.Deserialize<TrendStudy>(doc.StudyJson),

            _ => null
        };
    }

}