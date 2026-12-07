using System.Text.Json;
using RQSapp.Core.Studies;

namespace RQSapp.Core.Services
{
    public static class BasicStatisticsStudyFileService
    {
        private static readonly JsonSerializerOptions Options =
            new()
            {
                WriteIndented = true
            };

        public static void Save(
            BasicStatisticsStudy study,
            string filePath)
        {
            string json =
                JsonSerializer.Serialize(
                    study,
                    Options);

            File.WriteAllText(
                filePath,
                json);
        }

        public static BasicStatisticsStudy? Load(
            string filePath)
        {
            string json =
                File.ReadAllText(
                    filePath);

            return JsonSerializer.Deserialize
                <BasicStatisticsStudy>(json);
        }
    }
}