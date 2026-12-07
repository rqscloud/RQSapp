namespace RQSapp.Core.Cloud;

public interface ICloudApiManager
{
    CloudTelemetrySnapshot? LatestTelemetry { get; }

    event EventHandler<CloudTelemetrySnapshot>? TelemetryUpdated;

    Task<CloudApiResult<HealthCheckResult>> CheckHealthAsync(
        CancellationToken ct = default);

    Task<CloudApiResult<NormParseResult>> ExtractNormClausesAsync(
        NormParseRequest request,
        IProgress<string>? progress = null,
        CancellationToken ct = default);

    Task<CloudApiResult<VaultBuildResult>> BuildAndSaveVaultAsync(
        VaultBuildInput request,
        IProgress<string>? progress = null,
        CancellationToken ct = default);

    Task<CloudApiResult<AuditorRunResult>> RunAuditAsync(
        AuditorRunInput request,
        IProgress<string>? progress = null,
        CancellationToken ct = default);
}