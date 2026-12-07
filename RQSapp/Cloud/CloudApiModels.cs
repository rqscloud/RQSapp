using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace RQSapp.Core.Cloud;

public enum CloudErrorCategory
{
    None,
    LicenseInvalidOrRevoked,
    QuotaExceeded,
    ValidationFailed,
    ServerTransient,
    NetworkOffline,
    IntegrityCheckFailed,
    Cancelled,
    Unknown
}

public sealed record CloudTelemetrySnapshot(
    string ExecutionId,
    double DurationMs,
    int EmbeddingTokens,
    int SlmInputTokens,
    int SlmOutputTokens,
    string BillingTier,
    int NormsUsed = 0,
    int NormsLimit = 15,
    int NormsGraceRemaining = 5,
    int SentencesUsed = 0,
    int SentencesLimit = 300,
    int SentencesGraceRemaining = 50)
{
    public int TotalTokens => EmbeddingTokens + SlmInputTokens + SlmOutputTokens;

    public bool IsUsingGraceBuffer =>
        string.Equals(BillingTier, "grace_low_priority", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(BillingTier, "soft_overage", StringComparison.OrdinalIgnoreCase);

    public string NormAllowanceDisplay => NormsUsed <= NormsLimit
        ? $"{NormsUsed} / {NormsLimit} ISO Norms Indexed"
        : $"Grace Buffer: {NormsGraceRemaining} Extra Norms Remaining";

    public string DrafterAllowanceDisplay => SentencesUsed <= SentencesLimit
        ? $"{SentencesUsed} / {SentencesLimit} Audit Clauses Drafted"
        : $"Grace Buffer: {SentencesGraceRemaining} Extra Clauses Remaining";
}

public sealed class CloudApiResult<T>
{
    public bool IsSuccess { get; init; }
    public T? Data { get; init; }
    public CloudErrorCategory ErrorCategory { get; init; } = CloudErrorCategory.None;
    public string ErrorCode { get; init; } = string.Empty;
    public string UserMessage { get; init; } = string.Empty;
    public bool IsRetryable { get; init; }
    public CloudTelemetrySnapshot? Telemetry { get; init; }

    public static CloudApiResult<T> Ok(
        T data,
        CloudTelemetrySnapshot? telemetry = null,
        string message = "OK") => new()
        {
            IsSuccess = true,
            Data = data,
            ErrorCategory = CloudErrorCategory.None,
            UserMessage = message,
            Telemetry = telemetry
        };

    public static CloudApiResult<T> Fail(
        CloudErrorCategory category,
        string userMessage,
        string errorCode = "",
        bool isRetryable = false) => new()
        {
            IsSuccess = false,
            ErrorCategory = category,
            ErrorCode = errorCode,
            UserMessage = userMessage,
            IsRetryable = isRetryable
        };
}

// --- Endpoint DTOs ---

public sealed class HealthCheckResult
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("dry_run")]
    public bool DryRun { get; set; }
}

public sealed class NormParseRequest
{
    public required string PdfFilePath { get; init; }
    public required string IsoCode { get; init; }
    public required string EditionYear { get; init; }
    public string Language { get; init; } = "es";
    public List<int> ExcludedPages { get; init; } = new();
    public string? SourcePdfSha256 { get; init; }
    public string? LicenseId { get; init; }
    public string? MachineHash { get; init; }
    public string? ExecutionId { get; init; }
}

public sealed class NormParseResult
{
    [JsonPropertyName("execution_id")]
    public string ExecutionId { get; set; } = string.Empty;

    [JsonPropertyName("iso_code")]
    public string IsoCode { get; set; } = string.Empty;

    [JsonPropertyName("edition_year")]
    public string EditionYear { get; set; } = string.Empty;

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;

    [JsonPropertyName("clauses")]
    public JsonElement Clauses { get; set; }

    [JsonPropertyName("duration_ms")]
    public double DurationMs { get; set; }
}

public sealed class VaultBuildInput
{
    public required object CorrectedClauses { get; init; }
    public required string OutputVaultPath { get; init; }
    public int EmbeddingDimensions { get; init; } = 1024;
    public string VectorPrecision { get; init; } = "float16";
    public int BatchSize { get; init; } = 500;
    public bool ForceRecompute { get; init; } = false;
    public string? ReviewedBy { get; init; }
    public int EditsAppliedCount { get; init; }
    public string? ParentExecutionId { get; init; }
    public string? LicenseId { get; init; }
    public string? MachineHash { get; init; }
    public string? ExecutionId { get; init; }
}

public sealed class VaultBuildResult
{
    public string SavedVaultPath { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public int ClausesCount { get; init; }
    public long FileSizeBytes { get; init; }
}

public sealed class AuditorRunInput
{
    public required IReadOnlyList<string> VaultFilePaths { get; init; }

    /// <summary>
    /// Accepts your FullPayloadContract object or pre-serialized JSON string.
    /// </summary>
    public required object AuditPayload { get; init; }

    public int NSentences { get; init; } = 5;
    public string OutputLanguage { get; init; } = "es";
    public double MinSimilarity { get; init; } = 0.50;
    public string? AuditSessionId { get; init; }
    public int DraftIteration { get; init; } = 1;
    public string? ExecutionId { get; init; }
}

public sealed class AuditorRunResult
{
    public JsonElement RawResponse { get; init; }
    public IReadOnlyList<VerifiedVaultInfo> VerifiedVaults { get; init; } = Array.Empty<VerifiedVaultInfo>();
}

public sealed class VerifiedVaultInfo
{
    [JsonPropertyName("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonPropertyName("vault_sha256")]
    public string VaultSha256 { get; set; } = string.Empty;
}
