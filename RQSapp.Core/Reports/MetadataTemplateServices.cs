using RQSapp.Core.Models;
using RQSapp.Reports;
using System.Text.Json;

namespace RQSapp.Services;

public class MetadataTemplateService
{
    private readonly string _rootFolder;

    public MetadataTemplateService()
    {
        _rootFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "RQSapp",
                "Templates");

        // Pre-create directories so the SaveFileDialog doesn't break
        Directory.CreateDirectory(Path.Combine(_rootFolder, "GeneralDetails"));
        Directory.CreateDirectory(Path.Combine(_rootFolder, "TechnicalParameters"));
    }

    public void SaveTemplate(
        string category,
        string templateName,
        StudyMetadata metadata)
    {
        Directory.CreateDirectory(
            Path.Combine(_rootFolder, category));

        string file =
            Path.Combine(
                _rootFolder,
                category,
                $"{templateName}.json");

        string json =
            JsonSerializer.Serialize(
                metadata,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

        File.WriteAllText(file, json);
    }

    public StudyMetadata LoadTemplate(
        string category,
        string templateName)
    {
        string file =
            Path.Combine(
                _rootFolder,
                category,
                $"{templateName}.json");

        string json =
            File.ReadAllText(file);

        return JsonSerializer.Deserialize<StudyMetadata>(json)!;
    }

    public List<string> GetTemplates(
        string category)
    {
        string folder =
            Path.Combine(_rootFolder, category);

        if (!Directory.Exists(folder))
            return new();

        return Directory
            .GetFiles(folder, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .ToList();
    }

    public void DeleteTemplate(
        string category,
        string templateName)
    {
        string file =
            Path.Combine(
                _rootFolder,
                category,
                $"{templateName}.json");

        if (File.Exists(file))
            File.Delete(file);
    }
}