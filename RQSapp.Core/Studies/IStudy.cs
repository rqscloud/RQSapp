using RQSapp.Core.Models;
using RQSapp.Reports;
using System.Collections.Specialized;

namespace RQSapp.Core.Studies
{
    public interface IStudy
    {
        int Id { get; set; }
        string StudyName { get; set; }
        string StudyType { get; }

        DateTime CreatedAt { get; set; }

        string? FilePath { get; set; }

        bool IsDirty { get; set; }
        StudyMetadata Metadata { get; set; }

    }
}