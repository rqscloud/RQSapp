using RQSapp.Core.Studies;

namespace RQSapp.Core.Persistence
{
    public class StudyDocument
    {
        public int FileVersion { get; set; } = 1;
        public string StudyType { get; set; } = "";

        public string StudyJson { get; set; } = "";

    }
}