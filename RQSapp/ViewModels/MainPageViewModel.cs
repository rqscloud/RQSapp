using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RQSapp;
using RQSapp.Core.Studies;
using RQSapp.Helpers;
using RQSapp.Persistence;
using RQSapp.Services;
using RQSapp.Views;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

public partial class MainPageViewModel : ObservableObject
{
    public ObservableCollection<RecentStudy> RecentStudies { get; } = new();

    [ObservableProperty]
    private string quoteText = "";

    [ObservableProperty]
    private string quoteAuthor = "";

    private void LoadRandomQuote()
    {
        string langCode = LanguageManager.CurrentLanguage?.Code ?? "en";
        string baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Languages");

        string path = Path.Combine(baseDir, $"Quotes.{langCode}.json");

        // Fallback to English if the target language file doesn't exist
        if (!File.Exists(path))
        {
            path = Path.Combine(baseDir, "Quotes.en.json");
        }

        if (!File.Exists(path))
            return;

        string json = File.ReadAllText(path);
        var quotes = JsonSerializer.Deserialize<List<Quote>>(json);

        if (quotes == null || quotes.Count == 0)
            return;

        var random = new Random();
        var selected = quotes[random.Next(quotes.Count)];

        QuoteText = $"\"{selected.Text}\"";
        QuoteAuthor = selected.Author;
    }

    public MainPageViewModel()
    {
        LoadRecentStudies();
        LoadRandomQuote();
    }

    private void LoadRecentStudies()
    {
        RecentStudies.Clear();

        string connectionString = $"Data Source={AppPaths.DatabasePath}";

        try
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
            SELECT Id, StudyType, StudyName, CreatedAt, MetadataJson, ResultJson 
            FROM Studies 
            WHERE StudyType NOT IN ('Reference', 'Instrument', 'CorrectiveAction')
            ORDER BY LastModifiedAt DESC 
            LIMIT 5";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                int id = reader.GetInt32(0);
                string studyType = reader.GetString(1);
                string rawStudyName = reader.GetString(2);
                DateTime createdAt = DateTime.Parse(reader.GetString(3));
                string metadataJson = reader.GetString(4);
                string resultJson = reader.GetString(5);

                string studyName = string.IsNullOrWhiteSpace(rawStudyName)
                    ? "Untitled Study"
                    : rawStudyName;

                // Extract Responsible and Project from MetadataJson safely
                string responsible = "";
                string project = "";

                if (!string.IsNullOrWhiteSpace(metadataJson))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(metadataJson);
                        var root = doc.RootElement;

                        if (root.TryGetProperty("Responsible", out var respProp) && respProp.ValueKind == JsonValueKind.String)
                        {
                            responsible = respProp.GetString() ?? "";
                        }

                        if (root.TryGetProperty("Project", out var projProp) && projProp.ValueKind == JsonValueKind.String)
                        {
                            project = projProp.GetString() ?? "";
                        }
                    }
                    catch
                    {
                        // Fallback if metadata is malformed JSON
                    }
                }

                if (string.IsNullOrWhiteSpace(responsible)) responsible = "Without responsible";
                if (string.IsNullOrWhiteSpace(project)) responsible = "Without project"; // Fixed typo

                RecentStudies.Add(new RecentStudy
                {
                    Id = id,
                    StudyType = studyType,
                    StudyName = studyName,
                    CreatedAt = createdAt,
                    Responsible = responsible,
                    Project = project,
                    Results1 = GetStudyResult(studyType, resultJson, 1),
                    Results2 = GetStudyResult(studyType, resultJson, 2)
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Database error: {ex.Message}");
        }
    }

    private string GetStudyResult(string studyType, string resultJson, int row)
    {
        if (string.IsNullOrWhiteSpace(resultJson) || resultJson == "{}")
            return "No result";

        try
        {
            using var doc = JsonDocument.Parse(resultJson);
            var root = doc.RootElement;

            switch (studyType)
            {
                case "BasicStatistics":
                    if (row == 1)
                    {
                        double mean = root.TryGetProperty("Mean", out var m) ? m.GetDouble() : 0;
                        double sd = root.TryGetProperty("StandardDeviation", out var s) ? s.GetDouble() : 0;
                        return $"μ={mean:0.##}, σ={sd:0.##}";
                    }
                    return "";

                case "Capability":
                    double usl = root.TryGetProperty("USL", out var u) ? u.GetDouble() : 0;
                    double lsl = root.TryGetProperty("LSL", out var l) ? l.GetDouble() : 0;
                    double cp = root.TryGetProperty("Cp", out var c) ? c.GetDouble() : 0;
                    double cpk = root.TryGetProperty("Cpk", out var ck) ? ck.GetDouble() : 0;

                    if (row == 1) return $"LSL={usl:0.##}, USL={lsl:0.##}";
                    if (row == 2) return $"Cp={cp:0.##}, Cpk={cpk:0.##}";
                    return "";

                case "RQS":
                    if (row == 1) return "RQS Score";
                    if (row == 2)
                    {
                        double rqsValue = root.TryGetProperty("RQSValue", out var r) ? r.GetDouble() : 0;
                        return $"{rqsValue:0.##}";
                    }
                    return "";

                case "Trend":
                    if (row == 1 && root.TryGetProperty("CpkTrendResult", out var cpkTrend))
                    {
                        double cpkPred = cpkTrend.TryGetProperty("PredictedValue", out var cpV) ? cpV.GetDouble() : 0;
                        return $"Capability Prediction={cpkPred:0.##}";
                    }
                    if (row == 2 && root.TryGetProperty("RQSTrendResult", out var rqsTrend))
                    {
                        double rqsPred = rqsTrend.TryGetProperty("PredictedValue", out var rpV) ? rpV.GetDouble() : 0;
                        return $"RQS Prediction={rqsPred:0.##}";
                    }
                    return "";

                default:
                    return "No result";
            }
        }
        catch
        {
            return "Error parsing results";
        }
    }

    [RelayCommand]
    private void OpenStudy(RecentStudy? selectedStudy)
    {
        if (selectedStudy == null)
            return;

        // 1. Load the real domain study from repository
        var repository = new StudyRepository();
        var allStudies = repository.LoadAll();

        var fullStudy = allStudies.FirstOrDefault(s => s.Id == selectedStudy.Id);

        if (fullStudy == null)
            return;

        // 2. SET THE ACTIVE STUDY IN ApplicationStateService
        var appState = App.ServiceProvider.GetRequiredService<ApplicationStateService>();
        appState.CurrentStudy = fullStudy;

        // 3. Navigate to study in MainWindow
        if (System.Windows.Application.Current.MainWindow is MainWindow mainWindow)
        {
            mainWindow.NavigateToStudy(fullStudy);
        }
    }

    public class RecentStudy
    {
        public int Id { get; set; }
        public string StudyType { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string StudyName { get; set; } = "";
        public string Responsible { get; set; } = "";
        public string Project { get; set; } = "";
        public string Results1 { get; set; } = "";
        public string Results2 { get; set; } = "";
    }

    public class Quote
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = "";

        [JsonPropertyName("author")]
        public string Author { get; set; } = "";
    }
}