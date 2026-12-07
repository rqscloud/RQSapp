using Microsoft.Extensions.DependencyInjection;
using RQSapp.Licensing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace RQSapp.Core.Cloud;

public sealed class CloudApiManager : ICloudApiManager
{
    // Replace MaxApproxCharsPerNorm at the top of CloudApiManager:
    private const long MaxUploadBytes = 5L * 1024 * 1024; // 5 MB max upload size
    private const int MaxSentencesPerAuditRequest = 15;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _cloudClient;
    private readonly ILicenseService _licenseService;
    private readonly SemaphoreSlim _cloudOperationLock = new(1, 1);

    public CloudTelemetrySnapshot? LatestTelemetry { get; private set; }
    public event EventHandler<CloudTelemetrySnapshot>? TelemetryUpdated;

    public CloudApiManager(
        [FromKeyedServices("CloudAuditorClient")] HttpClient cloudClient,
        ILicenseService licenseService)
    {
        _cloudClient = cloudClient;
        _licenseService = licenseService;
        _licenseService.QuotaSynced += OnLicenseQuotaSynced;

        if (_licenseService.LatestQuota is { } liveQuota)
        {
            ApplyLicenseQuota(liveQuota);
        }
        else
        {
            LatestTelemetry = LoadPersistedTelemetry();
        }
    }

    private void OnLicenseQuotaSynced(object? sender, LicenseQuotaSnapshot quota)
    {
        ApplyLicenseQuota(quota);
    }

    private void ApplyLicenseQuota(LicenseQuotaSnapshot quota)
    {
        var snapshot = new CloudTelemetrySnapshot(
            ExecutionId: LatestTelemetry?.ExecutionId ?? "license-sync",
            DurationMs: LatestTelemetry?.DurationMs ?? 0,
            EmbeddingTokens: LatestTelemetry?.EmbeddingTokens ?? 0,
            SlmInputTokens: LatestTelemetry?.SlmInputTokens ?? 0,
            SlmOutputTokens: LatestTelemetry?.SlmOutputTokens ?? 0,
            BillingTier: LatestTelemetry?.BillingTier ?? "priority",
            NormsUsed: quota.NormsUsed,
            NormsLimit: quota.NormsLimit,
            SentencesUsed: quota.SentencesUsed,
            SentencesLimit: quota.SentencesLimit);

        PublishTelemetry(snapshot, quota.CycleResetUtc);
    }

    private void PublishTelemetry(CloudTelemetrySnapshot snapshot, string? cycleResetUtc = null)
    {
        LatestTelemetry = snapshot;
        SavePersistedTelemetry(snapshot, cycleResetUtc);
        TelemetryUpdated?.Invoke(this, snapshot);
    }

    private CloudTelemetrySnapshot? LoadPersistedTelemetry()
    {
        var settings = Properties.Settings.Default;
        string currentLicense = _licenseService.CurrentLicenseNumber?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(currentLicense) ||
            !string.Equals(settings.TelemetryLicenseId, currentLicense, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // If the stored cycle reset timestamp has already passed, treat cached counts as expired
        if (!string.IsNullOrWhiteSpace(settings.TelemetryPeriodKey) &&
            DateTime.TryParse(
                settings.TelemetryPeriodKey,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out DateTime resetUtc) &&
            DateTime.UtcNow >= resetUtc)
        {
            return null;
        }

        return new CloudTelemetrySnapshot(
            ExecutionId: "cached",
            DurationMs: 0,
            EmbeddingTokens: 0,
            SlmInputTokens: 0,
            SlmOutputTokens: 0,
            BillingTier: "priority",
            NormsUsed: settings.NormsUsed,
            NormsLimit: settings.NormsLimit > 0 ? settings.NormsLimit : 15,
            SentencesUsed: settings.SentencesUsed,
            SentencesLimit: settings.SentencesLimit > 0 ? settings.SentencesLimit : 300);
    }

    private void SavePersistedTelemetry(CloudTelemetrySnapshot snapshot, string? cycleResetUtc)
    {
        try
        {
            var settings = Properties.Settings.Default;
            settings.TelemetryLicenseId = _licenseService.CurrentLicenseNumber?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(cycleResetUtc))
            {
                settings.TelemetryPeriodKey = cycleResetUtc;
            }
            settings.NormsUsed = snapshot.NormsUsed;
            settings.NormsLimit = snapshot.NormsLimit;
            settings.SentencesUsed = snapshot.SentencesUsed;
            settings.SentencesLimit = snapshot.SentencesLimit;
            settings.Save();
        }
        catch
        {
            // UI telemetry cache is non-critical; never fail a cloud request if user.config is locked
        }
    }

    public async Task<CloudApiResult<HealthCheckResult>> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _cloudClient.GetAsync("/health", ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return await MapHttpErrorAsync<HealthCheckResult>(response, ct).ConfigureAwait(false);
            }

            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var health = JsonSerializer.Deserialize<HealthCheckResult>(json, JsonOptions)
                ?? new HealthCheckResult { Status = "unknown" };

            return CloudApiResult<HealthCheckResult>.Ok(health);
        }
        catch (Exception ex)
        {
            return MapException<HealthCheckResult>(ex, ct);
        }
    }

    public async Task<CloudApiResult<NormParseResult>> ExtractNormClausesAsync(
     NormParseRequest request,
     IProgress<string>? progress = null,
     CancellationToken ct = default)
    {
        if (!TryValidatePreFlight(out CloudApiResult<NormParseResult>? gateFailure))
            return gateFailure!;

        if (string.IsNullOrWhiteSpace(request.PdfFilePath) || !File.Exists(request.PdfFilePath))
        {
            return CloudApiResult<NormParseResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "The selected PDF file could not be found on disk.",
                "FILE_NOT_FOUND");
        }

        long fileSizeBytes = new FileInfo(request.PdfFilePath).Length;
        if (fileSizeBytes > MaxUploadBytes)
        {
            return CloudApiResult<NormParseResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "The selected PDF exceeds the maximum allowed file size of 5 MB.",
                "FILE_TOO_LARGE");
        }

        if (!await _cloudOperationLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return CloudApiResult<NormParseResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "Another cloud operation is already running. Please wait for it to finish.",
                "CONCURRENT_REQUEST_BLOCKED");
        }

        string execId = string.IsNullOrWhiteSpace(request.ExecutionId)
            ? $"EXEC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}"
            : request.ExecutionId;

        string licenseId = !string.IsNullOrWhiteSpace(request.LicenseId)
            ? request.LicenseId.Trim()
            : _licenseService.CurrentLicenseNumber.Trim();

        string machineHash = !string.IsNullOrWhiteSpace(request.MachineHash)
            ? request.MachineHash.Trim().ToUpperInvariant()
            : _licenseService.CurrentMachineId.Trim().ToUpperInvariant();

        try
        {
            progress?.Report("Uploading ISO PDF and extracting clauses...");

            byte[] pdfBytes = await File.ReadAllBytesAsync(request.PdfFilePath, ct).ConfigureAwait(false);
            string pdfSha256 = !string.IsNullOrWhiteSpace(request.SourcePdfSha256)
                ? request.SourcePdfSha256
                : Convert.ToHexString(SHA256.HashData(pdfBytes)).ToLowerInvariant();

            var dataAObj = new
            {
                iso_code = request.IsoCode,
                edition_year = request.EditionYear,
                language = request.Language,
                excluded_pages = request.ExcludedPages ?? new List<int>(),
                source_pdf_sha256 = pdfSha256,
                software_status = new
                {
                    release_state = "TESTER",
                    software_version = "v2.5.0-beta.2",
                    license_id = licenseId,
                    machine_hash = machineHash,
                    execution_id = execId
                }
            };

            using var form = new MultipartFormDataContent();
            using var fileContent = new ByteArrayContent(pdfBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

            form.Add(fileContent, "pdf_file", Path.GetFileName(request.PdfFilePath));
            form.Add(
                new StringContent(JsonSerializer.Serialize(dataAObj, JsonOptions), Encoding.UTF8, "application/json"),
                "data_a");

            using var response = await _cloudClient
                .PostAsync("/v1/extractor/parse", form, ct)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return await MapHttpErrorAsync<NormParseResult>(response, ct).ConfigureAwait(false);
            }

            string responseJson = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var parsed = JsonSerializer.Deserialize<NormParseResult>(responseJson, JsonOptions);
            if (parsed is null)
            {
                return CloudApiResult<NormParseResult>.Fail(
                    CloudErrorCategory.Unknown,
                    "Received an empty response from the PDF extractor.");
            }

            if (LatestTelemetry is not null)
            {
                var telemetry = LatestTelemetry with
                {
                    ExecutionId = parsed.ExecutionId,
                    DurationMs = parsed.DurationMs
                };

                PublishTelemetry(telemetry);
                return CloudApiResult<NormParseResult>.Ok(parsed, telemetry, "PDF clauses extracted successfully.");
            }

            return CloudApiResult<NormParseResult>.Ok(parsed, message: "PDF clauses extracted successfully.");
        }
        catch (Exception ex)
        {
            return MapException<NormParseResult>(ex, ct);
        }
        finally
        {
            _cloudOperationLock.Release();
        }
    }

    public async Task<CloudApiResult<VaultBuildResult>> BuildAndSaveVaultAsync(
        VaultBuildInput request,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (!TryValidatePreFlight(out CloudApiResult<VaultBuildResult>? gateFailure))
            return gateFailure!;

        string execId = string.IsNullOrWhiteSpace(request.ExecutionId)
            ? $"EXEC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}"
            : request.ExecutionId;

        string licenseId = !string.IsNullOrWhiteSpace(request.LicenseId)
            ? request.LicenseId.Trim()
            : _licenseService.CurrentLicenseNumber.Trim();

        string machineHash = !string.IsNullOrWhiteSpace(request.MachineHash)
            ? request.MachineHash.Trim().ToUpperInvariant()
            : _licenseService.CurrentMachineId.Trim().ToUpperInvariant();

        object clausesPayload = request.CorrectedClauses is string rawJson
            ? JsonSerializer.Deserialize<JsonElement>(rawJson, JsonOptions)
            : request.CorrectedClauses;

        var bodyObj = new
        {
            data_b = new
            {
                reviewed_by = request.ReviewedBy ?? string.Empty,
                reviewed_at_utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                edits_applied_count = request.EditsAppliedCount,
                embedding_dimensions = request.EmbeddingDimensions,
                vector_precision = request.VectorPrecision,
                batch_size = request.BatchSize,
                force_recompute = request.ForceRecompute,
                parent_execution_id = request.ParentExecutionId ?? string.Empty,
                software_status = new
                {
                    release_state = "TESTER",
                    software_version = "v2.5.0-beta.2",
                    license_id = licenseId,
                    machine_hash = machineHash,
                    execution_id = execId
                }
            },
            corrected_clauses = clausesPayload
        };

        string jsonBody = JsonSerializer.Serialize(bodyObj, JsonOptions);
        if (Encoding.UTF8.GetByteCount(jsonBody) > MaxUploadBytes)
        {
            return CloudApiResult<VaultBuildResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "The norm payload exceeds the maximum allowed size of 5 MB.",
                "FILE_TOO_LARGE");
        }

        if (!await _cloudOperationLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return CloudApiResult<VaultBuildResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "Another cloud operation is already running. Please wait for it to finish.",
                "CONCURRENT_REQUEST_BLOCKED");
        }

        try
        {
            progress?.Report("Generating embeddings and building .isovault...");

            using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            using var response = await _cloudClient
                .PostAsync("/v1/extractor/vault", content, ct)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return await MapHttpErrorAsync<VaultBuildResult>(response, ct).ConfigureAwait(false);
            }

            byte[] vaultBytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);

            string actualSha256 = Convert.ToHexString(SHA256.HashData(vaultBytes)).ToLowerInvariant();
            string expectedSha256 = GetHeader(response, "X-Vault-Sha256").ToLowerInvariant();

            if (!string.IsNullOrEmpty(expectedSha256) &&
                !string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                return CloudApiResult<VaultBuildResult>.Fail(
                    CloudErrorCategory.IntegrityCheckFailed,
                    "Downloaded .isovault checksum did not match server hash. Please retry.",
                    "SHA256_MISMATCH",
                    isRetryable: true);
            }

            string? targetDir = Path.GetDirectoryName(request.OutputVaultPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            await File.WriteAllBytesAsync(request.OutputVaultPath, vaultBytes, ct).ConfigureAwait(false);

            int clausesCount = ParseIntHeader(response, "X-Clauses-Count");
            int embTokens = ParseIntHeader(response, "X-Embedding-Tokens");
            double durationMs = ParseDoubleHeader(response, "X-Processing-Ms");
            string billingTier = GetHeader(response, "X-Billing-Tier", "priority");
            int normsUsed = ParseIntHeader(response, "X-Norms-Used", (LatestTelemetry?.NormsUsed ?? 0) + 1);
            int normsLimit = ParseIntHeader(response, "X-Norms-Limit", 15);
            int normsGrace = ParseIntHeader(response, "X-Norms-Grace-Remaining", 5);

            var telemetry = new CloudTelemetrySnapshot(
                ExecutionId: execId,
                DurationMs: durationMs,
                EmbeddingTokens: embTokens,
                SlmInputTokens: 0,
                SlmOutputTokens: 0,
                BillingTier: billingTier,
                NormsUsed: normsUsed,
                NormsLimit: normsLimit,
                NormsGraceRemaining: normsGrace,
                SentencesUsed: LatestTelemetry?.SentencesUsed ?? 0,
                SentencesLimit: LatestTelemetry?.SentencesLimit ?? 300,
                SentencesGraceRemaining: LatestTelemetry?.SentencesGraceRemaining ?? 50);

            PublishTelemetry(telemetry);

            var result = new VaultBuildResult
            {
                SavedVaultPath = request.OutputVaultPath,
                Sha256 = actualSha256,
                ClausesCount = clausesCount,
                FileSizeBytes = vaultBytes.LongLength
            };

            return CloudApiResult<VaultBuildResult>.Ok(result, telemetry, ".isovault created successfully.");
        }
        catch (Exception ex)
        {
            return MapException<VaultBuildResult>(ex, ct);
        }
        finally
        {
            _cloudOperationLock.Release();
        }
    }

    public async Task<CloudApiResult<AuditorRunResult>> RunAuditAsync(
        AuditorRunInput request,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (!TryValidatePreFlight(out CloudApiResult<AuditorRunResult>? gateFailure, LicenseFeature.RQSAnalysis))
            return gateFailure!;

        if (request.NSentences < 1 || request.NSentences > MaxSentencesPerAuditRequest)
        {
            return CloudApiResult<AuditorRunResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                $"Select between 1 and {MaxSentencesPerAuditRequest} clauses per audit run.",
                "INVALID_SENTENCE_COUNT");
        }

        if (request.VaultFilePaths is null || request.VaultFilePaths.Count == 0)
        {
            return CloudApiResult<AuditorRunResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "At least one .isovault file is required to run an audit.",
                "NO_VAULTS_PROVIDED");
        }

        foreach (string vaultPath in request.VaultFilePaths)
        {
            if (!File.Exists(vaultPath))
            {
                return CloudApiResult<AuditorRunResult>.Fail(
                    CloudErrorCategory.ValidationFailed,
                    $"Vault file not found: {Path.GetFileName(vaultPath)}",
                    "VAULT_NOT_FOUND");
            }
        }

        if (!await _cloudOperationLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return CloudApiResult<AuditorRunResult>.Fail(
                CloudErrorCategory.ValidationFailed,
                "An audit or vault build is already running. Please wait for it to finish.",
                "CONCURRENT_REQUEST_BLOCKED");
        }

        string execId = string.IsNullOrWhiteSpace(request.ExecutionId)
            ? $"audit-{Guid.NewGuid():N}"
            : request.ExecutionId;

        string sessionId = string.IsNullOrWhiteSpace(request.AuditSessionId)
            ? Guid.NewGuid().ToString("N")
            : request.AuditSessionId;

        var openedStreams = new List<FileStream>();
        try
        {
            progress?.Report("Packaging .isovaults and running normative audit...");

            string auditPayloadJson = EnsureExecutionIdInPayload(request.AuditPayload, execId);

            var dataCObj = new
            {
                n_sentences = request.NSentences,
                output_language = request.OutputLanguage,
                min_similarity = request.MinSimilarity,
                audit_session_id = sessionId,
                draft_iteration = request.DraftIteration
            };

            using var form = new MultipartFormDataContent();

            foreach (string vaultPath in request.VaultFilePaths)
            {
                var stream = new FileStream(
                    vaultPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 81920,
                    useAsync: true);
                openedStreams.Add(stream);

                var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                form.Add(fileContent, "vault_files", Path.GetFileName(vaultPath));
            }

            form.Add(new StringContent(auditPayloadJson, Encoding.UTF8, "application/json"), "audit_payload");
            form.Add(
                new StringContent(JsonSerializer.Serialize(dataCObj, JsonOptions), Encoding.UTF8, "application/json"),
                "data_c");

            using var response = await _cloudClient
                .PostAsync("/v1/auditor/run", form, ct)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return await MapHttpErrorAsync<AuditorRunResult>(response, ct).ConfigureAwait(false);
            }

            string responseJson = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(responseJson);
            JsonElement root = doc.RootElement.Clone();

            var verifiedVaults = new List<VerifiedVaultInfo>();
            CloudTelemetrySnapshot? telemetry = null;

            if (root.TryGetProperty("telemetry_and_receipt", out JsonElement receiptEl))
            {
                int embTokens = receiptEl.TryGetProperty("embedding_tokens_consumed", out var e) ? e.GetInt32() : 0;
                int inTokens = receiptEl.TryGetProperty("llm_prompt_tokens", out var i) ? i.GetInt32() : 0;
                int outTokens = receiptEl.TryGetProperty("llm_completion_tokens", out var o) ? o.GetInt32() : 0;
                string tier = receiptEl.TryGetProperty("billing_tier", out var t) ? (t.GetString() ?? "priority") : "priority";
                string respExecId = receiptEl.TryGetProperty("execution_id", out var x) ? (x.GetString() ?? execId) : execId;

                int sentencesUsed = receiptEl.TryGetProperty("sentences_used", out var su)
                    ? su.GetInt32()
                    : (LatestTelemetry?.SentencesUsed ?? 0) + request.NSentences;
                int sentencesLimit = receiptEl.TryGetProperty("sentences_limit", out var sl) ? sl.GetInt32() : 300;
                int sentencesGrace = receiptEl.TryGetProperty("sentences_grace_remaining", out var sg) ? sg.GetInt32() : 50;

                double totalMs = 0;
                if (receiptEl.TryGetProperty("latency_ms", out var latEl) &&
                    latEl.TryGetProperty("total_ms", out var msEl))
                {
                    totalMs = msEl.GetDouble();
                }

                if (receiptEl.TryGetProperty("vaults_verified", out var vvEl))
                {
                    verifiedVaults = JsonSerializer.Deserialize<List<VerifiedVaultInfo>>(vvEl.GetRawText(), JsonOptions)
                        ?? new List<VerifiedVaultInfo>();
                }

                telemetry = new CloudTelemetrySnapshot(
                    ExecutionId: respExecId,
                    DurationMs: totalMs,
                    EmbeddingTokens: embTokens,
                    SlmInputTokens: inTokens,
                    SlmOutputTokens: outTokens,
                    BillingTier: tier,
                    NormsUsed: LatestTelemetry?.NormsUsed ?? 0,
                    NormsLimit: LatestTelemetry?.NormsLimit ?? 15,
                    NormsGraceRemaining: LatestTelemetry?.NormsGraceRemaining ?? 5,
                    SentencesUsed: sentencesUsed,
                    SentencesLimit: sentencesLimit,
                    SentencesGraceRemaining: sentencesGrace);

                PublishTelemetry(telemetry);
            }

            var result = new AuditorRunResult
            {
                RawResponse = root,
                VerifiedVaults = verifiedVaults
            };

            return CloudApiResult<AuditorRunResult>.Ok(result, telemetry, "Audit completed successfully.");
        }
        catch (Exception ex)
        {
            return MapException<AuditorRunResult>(ex, ct);
        }
        finally
        {
            foreach (var stream in openedStreams)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
            _cloudOperationLock.Release();
        }
    }

    // --- Internal Pipeline Helpers ---

    private bool TryValidatePreFlight<T>(
        out CloudApiResult<T>? failure,
        LicenseFeature? requiredFeature = null)
    {
        if (!_licenseService.IsValid)
        {
            failure = CloudApiResult<T>.Fail(
                CloudErrorCategory.LicenseInvalidOrRevoked,
                $"Cloud features are locked because the local license state is '{_licenseService.State}'. Please activate or renew your license.",
                _licenseService.State.ToString());
            return false;
        }

        if (requiredFeature.HasValue && !_licenseService.IsFeatureEnabled(requiredFeature.Value))
        {
            failure = CloudApiResult<T>.Fail(
                CloudErrorCategory.LicenseInvalidOrRevoked,
                $"Your current license plan does not include '{requiredFeature.Value}'.",
                "FEATURE_NOT_LICENSED");
            return false;
        }

        failure = null;
        return true;
    }

    private static string EnsureExecutionIdInPayload(object auditPayload, string fallbackExecId)
    {
        string rawJson = auditPayload is string s
            ? s
            : JsonSerializer.Serialize(auditPayload, JsonOptions);

        var node = JsonNode.Parse(rawJson)?.AsObject() ?? new JsonObject();
        if (node["SOFTWARE_STATUS"] is not JsonObject statusObj)
        {
            statusObj = new JsonObject();
            node["SOFTWARE_STATUS"] = statusObj;
        }

        string? existingExecId = statusObj["execution_id"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(existingExecId))
        {
            statusObj["execution_id"] = fallbackExecId;
        }

        return node.ToJsonString(JsonOptions);
    }

    private async Task<CloudApiResult<T>> MapHttpErrorAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        BackendErrorDto? err = null;
        try
        {
            err = JsonSerializer.Deserialize<BackendErrorDto>(body, JsonOptions);
        }
        catch { /* Non-JSON error body */ }

        string code = err?.ErrorCode ?? $"HTTP_{(int)response.StatusCode}";
        string detail = !string.IsNullOrWhiteSpace(err?.Detail) ? err.Detail : body;

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                CloudApiResult<T>.Fail(
                    CloudErrorCategory.LicenseInvalidOrRevoked,
                    $"License rejected by server ({detail}). Please re-activate your workstation.",
                    code,
                    isRetryable: false),

            HttpStatusCode.TooManyRequests =>
                detail.Contains("RATE_LIMIT", StringComparison.OrdinalIgnoreCase) ||
                detail.Contains("CONCURRENT", StringComparison.OrdinalIgnoreCase)
                    ? CloudApiResult<T>.Fail(
                        CloudErrorCategory.ServerTransient,
                        "You are sending requests too quickly. Please wait a moment and try again.",
                        code,
                        isRetryable: true)
                    : CloudApiResult<T>.Fail(
                        CloudErrorCategory.QuotaExceeded,
                        "Your monthly plan allowance and free grace buffer have been reached.",
                        code,
                        isRetryable: false),

            HttpStatusCode.UnprocessableEntity =>
                CloudApiResult<T>.Fail(
                    CloudErrorCategory.ValidationFailed,
                    $"Request validation failed: {detail}",
                    code,
                    isRetryable: false),

            _ =>
                CloudApiResult<T>.Fail(
                    CloudErrorCategory.ServerTransient,
                    $"Cloud service error ({(int)response.StatusCode}): {detail}",
                    code,
                    isRetryable: err?.Retryable ?? ((int)response.StatusCode >= 500))
        };
    }

    private static CloudApiResult<T> MapException<T>(Exception ex, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || ex is OperationCanceledException && ct.IsCancellationRequested)
        {
            return CloudApiResult<T>.Fail(
                CloudErrorCategory.Cancelled,
                "The cloud operation was cancelled.",
                "CANCELLED");
        }

        if (ex is InvalidOperationException invEx)
        {
            bool isQuota = invEx.Message.Contains("quota", StringComparison.OrdinalIgnoreCase);
            return CloudApiResult<T>.Fail(
                isQuota ? CloudErrorCategory.QuotaExceeded : CloudErrorCategory.LicenseInvalidOrRevoked,
                invEx.Message,
                isQuota ? "QUOTA_EXCEEDED" : "LICENSE_INVALID");
        }

        if (ex is HttpRequestException or TaskCanceledException)
        {
            return CloudApiResult<T>.Fail(
                CloudErrorCategory.NetworkOffline,
                "Unable to reach the cloud server. Check your internet connection and try again.",
                "NETWORK_UNREACHABLE",
                isRetryable: true);
        }

        return CloudApiResult<T>.Fail(
            CloudErrorCategory.Unknown,
            $"Unexpected error communicating with cloud service: {ex.Message}",
            ex.GetType().Name);
    }

    private static string GetHeader(HttpResponseMessage response, string name, string fallback = "") =>
        response.Headers.TryGetValues(name, out var values)
            ? values.FirstOrDefault() ?? fallback
            : fallback;

    private static int ParseIntHeader(HttpResponseMessage response, string name, int fallback = 0) =>
        int.TryParse(GetHeader(response, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val)
            ? val
            : fallback;

    private static double ParseDoubleHeader(HttpResponseMessage response, string name) =>
        double.TryParse(GetHeader(response, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double val)
            ? val
            : 0.0;

    private sealed class BackendErrorDto
    {
        [JsonPropertyName("error_code")]
        public string ErrorCode { get; set; } = string.Empty;

        [JsonPropertyName("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonPropertyName("retryable")]
        public bool Retryable { get; set; }
    }
}