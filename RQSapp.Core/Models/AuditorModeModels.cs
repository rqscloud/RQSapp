using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RQSapp.Models
{
    public enum ActionPhase
    {
        Extract,
        Tag
    }

    public enum ReviewPointType
    {
        ContentVerification,
        HierarchyNesting,
        BoundaryAttachment
    }

    public class SavedNormItem
    {
        public string DisplayName { get; set; }
        public string FilePath { get; set; }
        public bool IsVault => FilePath != null && FilePath.EndsWith(".isovault", StringComparison.OrdinalIgnoreCase);
        public bool IsJson => FilePath != null && FilePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    }

    public class IsoDocument
    {
        [JsonPropertyName("document_name")]
        public string DocumentName { get; set; }

        [JsonPropertyName("preamble")]
        public List<IsoParagraph> Preamble { get; set; } = new();

        [JsonPropertyName("sections")]
        public List<IsoSection> Sections { get; set; } = new();
    }

    public class IsoSection
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }

        [JsonPropertyName("page_source")]
        public int PageSource { get; set; }

        [JsonPropertyName("paragraphs")]
        public List<IsoParagraph> Paragraphs { get; set; } = new();

        [JsonPropertyName("has_tables")]
        public bool HasTables { get; set; }

        [JsonPropertyName("subsections")]
        public List<IsoSection> Subsections { get; set; } = new();
    }

    public class IsoParagraph
    {
        [JsonPropertyName("tag")]
        public JsonElement? Tag { get; set; }

        [JsonPropertyName("sentence")]
        public string Sentence { get; set; }

        [JsonPropertyName("page")]
        public int Page { get; set; }

        [JsonPropertyName("bboxes")]
        public List<List<double>> BBoxes { get; set; } = new();
    }

    public class ReviewPoint
    {
        public string Id { get; set; }
        public string SectionId { get; set; }
        public int PageNumber { get; set; }
        public string Description { get; set; }
        public string TargetText { get; set; }
        public List<List<double>> BBoxes { get; set; } = new();

        public ReviewPointType CheckType { get; set; } = ReviewPointType.ContentVerification;
        public string HierarchyBreadcrumb { get; set; }
        public List<string> AncestorSectionIds { get; set; } = new();
        public IsoParagraph TargetParagraph { get; set; }
        public bool IsVisited { get; set; }
        public int DocumentOrder { get; set; }
    }

    public class ExtractionApprovalRecord
    {
        public string NormFileName { get; set; }
        public string IsoCode { get; set; }
        public int EditionYear { get; set; }
        public string Language { get; set; }
        public string ApproverName { get; set; }
        public string SignatureFileName { get; set; }
        public DateTime ApprovalTimestampUtc { get; set; }
        public string VaultFileName { get; set; }
        public string VaultSha256 { get; set; }
        public int ClausesCount { get; set; }
        public int EditsAppliedCount { get; set; }
    }
}