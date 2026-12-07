using RQSapp.Core.Studies;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace RQSapp.Reports
{
    public enum ReportType
    {
        BasicStatistics,
        Capability,
        RQS,
        Trend,
        Suite,
        GageRR
    }

    public class ObservationTable
    {
        public string TableTitle { get; set; } = "";
        public List<string> Headers { get; set; } = new List<string>();
        public List<List<string>> MatrixRows { get; set; } = new List<List<string>>();
        public bool IsHorizontal { get; set; } = false;
    }

    public class ReportPlot
    {
        public string Title { get; set; } = "";
        public byte[] ImageBytes { get; set; } = Array.Empty<byte>();
    }

    public class StudyMetadata
    {
        public string OrganizationName { get; set; } = "";
        public string DepartmentName { get; set; } = "";
        public string StudyName { get; set; } = "";

        public DateTime StudyDate { get; set; } = DateTime.Now;
        public int MsaVersion { get; set; } = 4;

        public string Responsible { get; set; } = "";
        public string Project { get; set; } = "";
        public string StudyType { get; set; } = "";

        public string Characteristic { get; set; } = "";
        public string Units { get; set; } = "";

        public string Instrument1 { get; set; } = "";
        public string Resolution1 { get; set; } = "";

        public string Instrument2 { get; set; } = "";
        public string Resolution2 { get; set; } = "";

        public string StudyNotes { get; set; } = "";

        public bool IsInstrumentLocked { get; set; }
    }

    // ==========================================
    // DYNAMIC BLOCK ARCHITECTURE
    // ==========================================

    public abstract class ReportBlock
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public bool IsVisible { get; set; } = true;
        public int Order { get; set; }
    }

    public class KeyValueBlock : ReportBlock
    {
        public Dictionary<string, string> Items { get; set; } = new();
    }

    public class TextBlock : ReportBlock
    {
        public List<string> Paragraphs { get; set; } = new();
    }

    public class PlotGalleryBlock : ReportBlock
    {
        public List<ReportPlot> Plots { get; set; } = new();
    }

    public class TableBlock : ReportBlock
    {
        public List<ObservationTable> Tables { get; set; } = new();
    }

    public class NormRelationBlock : ReportBlock
    {
        public string DefenseContent { get; set; } = string.Empty;
        public string? ApproverName { get; set; }
        public byte[]? SignatureImageBytes { get; set; }
        public List<string> SelectedNormNames { get; set; } = new();    
    }

    // ==========================================
    // DECOUPLED REPORT MODEL
    // ==========================================

    public class ReportModel
    {
        public ReportType Type { get; set; }

        public int StudyId { get; set; }

        public string OriginStudyType { get; set; } = "";

        public string StudyName { get; set; } = "";

        public StudyMetadata Metadata { get; set; } = new();

        public List<ReportBlock> Blocks { get; set; } = new();

        [JsonIgnore]
        public IStudy? SourceStudy { get; private set; }

        /// <summary>
        /// Links the originating IStudy so its database Id and StudyType propagate automatically.
        /// </summary>
        public void AttachSourceStudy(IStudy study)
        {
            if (study == null) return;

            SourceStudy = study;
            StudyId = study.Id;
            OriginStudyType = study.StudyType;

            if (string.IsNullOrWhiteSpace(StudyName))
                StudyName = study.StudyName;

            Metadata ??= new StudyMetadata();
            if (string.IsNullOrWhiteSpace(Metadata.StudyType))
                Metadata.StudyType = study.StudyType;
            if (string.IsNullOrWhiteSpace(Metadata.StudyName))
                Metadata.StudyName = study.StudyName;

            if (study.Metadata != null)
            {
                if (string.IsNullOrWhiteSpace(Metadata.Instrument1)) Metadata.Instrument1 = study.Metadata.Instrument1;
                if (string.IsNullOrWhiteSpace(Metadata.Resolution1)) Metadata.Resolution1 = study.Metadata.Resolution1;
                if (string.IsNullOrWhiteSpace(Metadata.Instrument2)) Metadata.Instrument2 = study.Metadata.Instrument2;
                if (string.IsNullOrWhiteSpace(Metadata.Resolution2)) Metadata.Resolution2 = study.Metadata.Resolution2;
                if (string.IsNullOrWhiteSpace(Metadata.Characteristic)) Metadata.Characteristic = study.Metadata.Characteristic;
                if (string.IsNullOrWhiteSpace(Metadata.Units)) Metadata.Units = study.Metadata.Units;
                if (string.IsNullOrWhiteSpace(Metadata.OrganizationName)) Metadata.OrganizationName = study.Metadata.OrganizationName;
                if (string.IsNullOrWhiteSpace(Metadata.DepartmentName)) Metadata.DepartmentName = study.Metadata.DepartmentName;
                if (string.IsNullOrWhiteSpace(Metadata.Project)) Metadata.Project = study.Metadata.Project;
                if (string.IsNullOrWhiteSpace(Metadata.Responsible)) Metadata.Responsible = study.Metadata.Responsible;
            }
        }

        /// <summary>
        /// Resolves the canonical IStudy.StudyType string regardless of how the report was constructed.
        /// </summary>
        public string ResolveEffectiveStudyType()
        {
            if (!string.IsNullOrWhiteSpace(SourceStudy?.StudyType))
                return SourceStudy.StudyType;

            if (!string.IsNullOrWhiteSpace(OriginStudyType))
                return OriginStudyType;

            if (!string.IsNullOrWhiteSpace(Metadata?.StudyType))
                return Metadata.StudyType;

            return Type switch
            {
                ReportType.GageRR => "Gage R&R",
                ReportType.BasicStatistics => "BasicStatistics",
                ReportType.Capability => "Capability",
                ReportType.RQS => "RQS",
                ReportType.Trend => "Trend",
                ReportType.Suite => "Suite",
                _ => Type.ToString()
            };
        }

        public IEnumerable<ReportBlock> GetRenderableBlocks()
        {
            return Blocks
                .Where(b => b.IsVisible)
                .OrderBy(b => b.Order);
        }
    }
}