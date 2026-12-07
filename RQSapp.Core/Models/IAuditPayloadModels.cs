using RQSapp.Core.Studies;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RQSapp.Core.Models
{
    public interface IAuditPayloadProvider
    {
        AuditDraftPayload BuildAuditDraftPayload();
    }

    public class AuditDraftPayload
    {
        [JsonPropertyName("STATISTICAL_ANALYSIS")]
        public StatisticalAnalysisDto StatisticalAnalysis { get; set; } = new();

        [JsonPropertyName("OPERATIONAL_MEASUREMENT_CONTEXT")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public OperationalContextDto? OperationalMeasurementContext { get; set; }

        [JsonPropertyName("CORRECTIVE_ACTIONS")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CorrectiveActionsDto? CorrectiveActions { get; set; }

        [JsonPropertyName("SOFTWARE_STATUS")]
        public SoftwareStatusDto SoftwareStatus { get; set; } = new();

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class StatisticalAnalysisDto
    {
        [JsonPropertyName("analysis_type")]
        public string AnalysisType { get; set; } = string.Empty; // "CAPABILITY" | "RQS" | "TREND" | "SUITE"

        [JsonPropertyName("status")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Status { get; set; }

        [JsonPropertyName("characteristic_evaluated")]
        public string CharacteristicEvaluated { get; set; } = string.Empty;

        [JsonPropertyName("sample_size")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SampleSize { get; set; }

        [JsonPropertyName("specification_limits")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? SpecificationLimits { get; set; }

        [JsonPropertyName("days_registered")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? DaysRegistered { get; set; }

        [JsonPropertyName("prediction_day")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PredictionDay { get; set; }

        [JsonPropertyName("quantiles_analyzed")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<double>? QuantilesAnalyzed { get; set; }

        [JsonPropertyName("quantiles_weigh")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? QuantilesWeigh { get; set; }

        [JsonPropertyName("calculated_metrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, object>? CalculatedMetrics { get; set; }

        [JsonPropertyName("acceptance_thresholds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, string>? AcceptanceThresholds { get; set; }

        [JsonPropertyName("failed_metrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? FailedMetrics { get; set; }

        // Only serialize "studies" when AnalysisType is "SUITE" (or explicitly assigned)
        private SuiteStudiesDto? _studies;

        [JsonPropertyName("studies")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SuiteStudiesDto? Studies
        {
            get
            {
                if (_studies is not null)
                    return _studies;

                return string.Equals(AnalysisType?.Trim(), "SUITE", StringComparison.OrdinalIgnoreCase)
                    ? new SuiteStudiesDto()
                    : null;
            }
            set => _studies = value;
        }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class SuiteStudiesDto
    {
        [JsonPropertyName("CAPABILITY")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SuiteSubStudyDto? Capability { get; set; }

        [JsonPropertyName("RQS")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SuiteSubStudyDto? Rqs { get; set; }

        [JsonPropertyName("TREND")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SuiteSubStudyDto? Trend { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class SuiteSubStudyDto
    {
        [JsonPropertyName("status")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Status { get; set; }

        [JsonPropertyName("sample_size")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? SampleSize { get; set; }

        [JsonPropertyName("days_registered")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? DaysRegistered { get; set; }

        [JsonPropertyName("prediction_day")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? PredictionDay { get; set; }

        [JsonPropertyName("quantiles_analyzed")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<double>? QuantilesAnalyzed { get; set; }

        [JsonPropertyName("quantiles_weigh")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? QuantilesWeigh { get; set; }

        [JsonPropertyName("calculated_metrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, object>? CalculatedMetrics { get; set; }

        [JsonPropertyName("acceptance_thresholds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, string>? AcceptanceThresholds { get; set; }

        [JsonPropertyName("failed_metrics")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string>? FailedMetrics { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class OperationalContextDto
    {
        [JsonPropertyName("calibration_status")]
        public string CalibrationStatus { get; set; } = "VIGENTE";

        [JsonPropertyName("process_evaluated")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ProcessEvaluated { get; set; }

        [JsonPropertyName("measured_characteristic")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? MeasuredCharacteristic { get; set; }

        [JsonPropertyName("measurement_method")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? MeasurementMethod { get; set; }

        [JsonPropertyName("specification_limits")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SpecificationLimits { get; set; }

        [JsonPropertyName("resolution")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Resolution { get; set; }

        [JsonPropertyName("instrument_type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? InstrumentType { get; set; }

        [JsonPropertyName("equipment_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EquipmentId { get; set; }

        [JsonPropertyName("calibration_certificate")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CalibrationCertificate { get; set; }

        [JsonPropertyName("accreditation_body")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? AccreditationBody { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class CorrectiveActionsDto
    {
        [JsonPropertyName("state")]
        public string State { get; set; } = "NO_ACTIVADO";

        [JsonPropertyName("action_type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ActionType { get; set; } = "CORRECTIVE";

        [JsonPropertyName("capa_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CapaId { get; set; }

        [JsonPropertyName("study_origin_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? StudyOriginId { get; set; }

        [JsonPropertyName("instrument_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? InstrumentId { get; set; }

        [JsonPropertyName("external_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ExternalId { get; set; }

        [JsonPropertyName("activation_date")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ActivationDate { get; set; }

        [JsonPropertyName("cut_off_date")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CutOffDate { get; set; }

        [JsonPropertyName("is_completed")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? IsCompleted { get; set; }

        [JsonPropertyName("trigger_event")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TriggerEvent { get; set; }

        [JsonPropertyName("containment_action")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ContainmentAction { get; set; }

        [JsonPropertyName("root_cause_methodology")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? RootCauseMethodology { get; set; }

        [JsonPropertyName("action_taken")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ActionTaken { get; set; }

        [JsonPropertyName("effectiveness_verification")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? EffectivenessVerification { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }

        public static CorrectiveActionsDto CreateInactive(string? triggerEvent) => new()
        {
            State = "NO_ACTIVADO",
            ActionType = "CORRECTIVE",
            TriggerEvent = triggerEvent
        };

        public static CorrectiveActionsDto FromStudy(
            CorrectiveActionStudy capa,
            string? studyTriggerEvent,
            string? fallbackInstrumentId = null)
        {
            string resolvedInstrumentId = !string.IsNullOrWhiteSpace(capa.InstrumentId)
                ? capa.InstrumentId
                : (fallbackInstrumentId ?? string.Empty);

            string resolvedTrigger = !string.IsNullOrWhiteSpace(capa.TriggerEvent)
                ? capa.TriggerEvent
                : (!string.IsNullOrWhiteSpace(studyTriggerEvent) ? studyTriggerEvent : capa.Description);

            return new CorrectiveActionsDto
            {
                State = "ACTIVADO",
                ActionType = capa.ActionType == CapaActionType.Preventive ? "PREVENTIVE" : "CORRECTIVE",
                CapaId = capa.CapaId,
                StudyOriginId = capa.StudyOriginId,
                InstrumentId = string.IsNullOrWhiteSpace(resolvedInstrumentId) ? null : resolvedInstrumentId,
                ExternalId = capa.ExternalId,
                ActivationDate = capa.ActivationDateDisplay,
                CutOffDate = capa.CutOffDate.HasValue ? capa.CutOffDateDisplay : null,
                IsCompleted = capa.IsCompleted,
                TriggerEvent = resolvedTrigger,
                RootCauseMethodology = capa.RootCauseMethodology,
                ActionTaken = capa.ActionTaken,
                EffectivenessVerification = capa.EffectivenessVerification
            };
        }
    }

    public class SoftwareStatusDto
    {
        [JsonPropertyName("release_state")]
        public string ReleaseState { get; set; } = "RELEASED";

        [JsonPropertyName("software_version")]
        public string SoftwareVersion { get; set; } = string.Empty;

        [JsonPropertyName("license_id")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LicenseId { get; set; }

        [JsonPropertyName("machine_hash")]
        public string MachineHash { get; set; } = string.Empty;

        [JsonPropertyName("execution_id")]
        public string ExecutionId { get; set; } = string.Empty;

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class DefenseApiResponse
    {
        [JsonPropertyName("raw_output")]
        public List<DefenseSectionOutput> RawOutput { get; set; } = new();

        [JsonPropertyName("telemetry_and_receipt")]
        public DefenseTelemetryReceipt? TelemetryAndReceipt { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class DefenseSectionOutput
    {
        [JsonPropertyName("tag_name")]
        public string TagName { get; set; } = string.Empty;

        [JsonPropertyName("input_context")]
        public string InputContext { get; set; } = string.Empty;

        [JsonPropertyName("section_contexts")]
        public Dictionary<string, string> SectionContexts { get; set; } = new();

        [JsonPropertyName("missing_flags")]
        public List<string> MissingFlags { get; set; } = new();

        [JsonPropertyName("missing_flags_by_section")]
        public Dictionary<string, List<string>> MissingFlagsBySection { get; set; } = new();

        [JsonPropertyName("verdicts")]
        public List<string> Verdicts { get; set; } = new();

        [JsonPropertyName("findings")]
        public List<DefenseFinding> Findings { get; set; } = new();

        [JsonPropertyName("relationship_analysis")]
        public string RelationshipAnalysis { get; set; } = string.Empty;

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class DefenseFinding
    {
        [JsonPropertyName("verdict")]
        public string Verdict { get; set; } = string.Empty;

        [JsonPropertyName("norm_origin")]
        public string NormOrigin { get; set; } = string.Empty;

        [JsonPropertyName("primary_norm_origin")]
        public string PrimaryNormOrigin { get; set; } = string.Empty;

        [JsonPropertyName("primary_norm_label")]
        public string PrimaryNormLabel { get; set; } = string.Empty;

        [JsonPropertyName("primary_section_id")]
        public string PrimarySectionId { get; set; } = string.Empty;

        [JsonPropertyName("primary_section_title")]
        public string PrimarySectionTitle { get; set; } = string.Empty;

        [JsonPropertyName("sources")]
        public List<List<string>> Sources { get; set; } = new();

        [JsonPropertyName("section_origin")]
        public string SectionOrigin { get; set; } = string.Empty;

        [JsonPropertyName("similarity_score")]
        public double SimilarityScore { get; set; }

        [JsonPropertyName("matched_section")]
        public string MatchedSection { get; set; } = string.Empty;

        [JsonPropertyName("cross_norm_similarities")]
        public List<JsonElement> CrossNormSimilarities { get; set; } = new();

        [JsonPropertyName("extracted_text")]
        public string ExtractedText { get; set; } = string.Empty;

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class DefenseTelemetryReceipt
    {
        [JsonPropertyName("embedding_tokens_consumed")]
        public int EmbeddingTokensConsumed { get; set; }

        [JsonPropertyName("llm_prompt_tokens")]
        public int LlmPromptTokens { get; set; }

        [JsonPropertyName("llm_completion_tokens")]
        public int LlmCompletionTokens { get; set; }

        [JsonPropertyName("llm_total_tokens")]
        public int LlmTotalTokens { get; set; }

        [JsonPropertyName("llm_context_limit")]
        public int LlmContextLimit { get; set; }

        [JsonPropertyName("context_utilization_percent")]
        public double ContextUtilizationPercent { get; set; }

        [JsonPropertyName("billing_tier")]
        public string BillingTier { get; set; } = string.Empty;

        [JsonPropertyName("execution_id")]
        public string ExecutionId { get; set; } = string.Empty;

        [JsonPropertyName("audit_session_id")]
        public string AuditSessionId { get; set; } = string.Empty;

        [JsonPropertyName("draft_iteration")]
        public int DraftIteration { get; set; }

        [JsonPropertyName("vaults_verified")]
        public List<DefenseVerifiedVault> VaultsVerified { get; set; } = new();

        [JsonPropertyName("latency_ms")]
        public DefenseLatency? LatencyMs { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? ExtraFields { get; set; }
    }

    public class DefenseVerifiedVault
    {
        [JsonPropertyName("filename")]
        public string Filename { get; set; } = string.Empty;

        [JsonPropertyName("vault_sha256")]
        public string VaultSha256 { get; set; } = string.Empty;
    }

    public class DefenseLatency
    {
        [JsonPropertyName("total_ms")]
        public double TotalMs { get; set; }
    }
}