using System;
using System.Text.Json.Serialization;
using RQSapp.Reports;

namespace RQSapp.Core.Studies;

public enum CapaActionType
{
    Corrective,
    Preventive
    // Future types (e.g., Containment, Improvement) can be added here
}

public class CorrectiveActionStudy : IStudy
{
    // Fixed internal SQLite ID
    public int Id { get; set; }
    public string StudyName { get; set; } = "";
    public string StudyType => "CorrectiveAction";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? FilePath { get; set; }
    public bool IsDirty { get; set; }
    public StudyMetadata Metadata { get; set; } = new();

    // Classification (Defaults to Corrective for backward compatibility)
    public CapaActionType ActionType { get; set; } = CapaActionType.Corrective;

    // Auto-Generated Traceability Fields
    public string CapaId { get; set; } = "";
    public string StudyOriginId { get; set; } = "";
    public string InstrumentId { get; set; } = "";
    public DateTime ActivationDate { get; set; } = DateTime.Now;
    public DateTime? CutOffDate { get; set; }
    public string TriggerEvent { get; set; } = "";

    // Optional External Traceability (Always starts empty, not required for CutOffDate)
    public string ExternalId { get; set; } = "";

    // Manual Fields (Filled later by the user)
    public string RootCauseMethodology { get; set; } = "";
    public string ActionTaken { get; set; } = "";
    public string EffectivenessVerification { get; set; } = "";

    // Legacy / Additional Notes
    public string Description { get; set; } = "";

    [JsonIgnore]
    public bool IsCompleted => CutOffDate.HasValue;

    [JsonIgnore]
    public string ActivationDateDisplay => ActivationDate.ToString("yyyy-MM-dd HH:mm");

    [JsonIgnore]
    public string CutOffDateDisplay => CutOffDate.HasValue
        ? CutOffDate.Value.ToString("yyyy-MM-dd HH:mm")
        : "Pending";

    [JsonIgnore]
    public bool AreManualFieldsComplete =>
        !string.IsNullOrWhiteSpace(RootCauseMethodology) &&
        !string.IsNullOrWhiteSpace(ActionTaken) &&
        !string.IsNullOrWhiteSpace(EffectivenessVerification);
}