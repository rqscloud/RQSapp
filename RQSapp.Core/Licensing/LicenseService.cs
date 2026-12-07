using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace RQSapp.Licensing;

public sealed class LicenseService : ILicenseService
{
    private static readonly TimeSpan LocalCheckInterval = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CloudRefreshInterval = TimeSpan.FromDays(25);

    private readonly LicenseStorageService _storage;
    private readonly LicenseSignatureService _signatureService;
    private readonly MachineFingerprintService _machineService;
    private readonly HttpClient _httpClient;

    private readonly string _licenseDir;
    private readonly string _licensePath;
    private readonly string _signaturePath;
    private readonly string _clockGuardPath;

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly CancellationTokenSource _lifecycleCts = new();
    private Task? _periodicLoopTask;

    private LicenseInfo _license = new();
    private LicenseState _state = LicenseState.MissingLicense;
    private DateTime _lastCloudCheckUtc = DateTime.MinValue;

    public event PropertyChangedEventHandler? PropertyChanged;

    public LicenseState State
    {
        get => _state;
        private set
        {
            if (_state == value) return;
            _state = value;
            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(IsValid));
            OnPropertyChanged(nameof(IsExpired));
            OnPropertyChanged(nameof(IsLicensed));
            OnPropertyChanged(nameof(IsTrial));
            OnPropertyChanged(nameof(ExpirationDate));
            OnPropertyChanged(nameof(CurrentLicenseNumber));
        }
    }

    public bool IsValid => _state == LicenseState.Valid;
    public bool IsExpired => _state == LicenseState.Expired;
    public bool IsLicensed => IsValid && _license.IsLicensed;
    public bool IsTrial => IsValid && _license.IsTrial;
    public DateTime? ExpirationDate => _license.ExpirationDate;
    public string CurrentLicenseNumber => _license.LicenseNumber ?? string.Empty;
    public string CurrentMachineId => _machineService.GetMachineId();
    public LicenseQuotaSnapshot? LatestQuota { get; private set; }
    public event EventHandler<LicenseQuotaSnapshot>? QuotaSynced;


    public LicenseService(
        LicenseStorageService storage,
        LicenseSignatureService signatureService,
        MachineFingerprintService machineService,
        HttpClient httpClient)
    {
        _storage = storage;
        _signatureService = signatureService;
        _machineService = machineService;
        _httpClient = httpClient;

        _licenseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RQSapp",
            "Licensing");
        Directory.CreateDirectory(_licenseDir);

        _licensePath = Path.Combine(_licenseDir, "license.json");
        _signaturePath = Path.Combine(_licenseDir, "license.sig");
        _clockGuardPath = Path.Combine(_licenseDir, ".last_seen_utc");

        // Immediate synchronous local verification on construction
        Reload();
        StartPeriodicValidation();
    }

    public void Reload()
    {
        if (!File.Exists(_licensePath))
        {
            _license = new LicenseInfo();
            State = LicenseState.MissingLicense;
            return;
        }

        if (!File.Exists(_signaturePath))
        {
            _license = new LicenseInfo();
            State = LicenseState.MissingSignature;
            return;
        }

        if (!_signatureService.VerifyLicense(_licensePath, _signaturePath))
        {
            _license = new LicenseInfo();
            State = LicenseState.InvalidSignature;
            return;
        }

        LicenseInfo loaded;
        try
        {
            loaded = _storage.Load(_licensePath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to deserialize license.json: {ex.Message}");
            _license = new LicenseInfo();
            State = LicenseState.InvalidSignature;
            return;
        }

        string currentMachineId = _machineService.GetMachineId();

        // Enforce exact non-empty hardware binding
        if (string.IsNullOrWhiteSpace(loaded.MachineId) ||
            !string.Equals(loaded.MachineId, currentMachineId, StringComparison.OrdinalIgnoreCase))
        {
            _license = new LicenseInfo();
            State = LicenseState.InvalidMachine;
            return;
        }

        DateTime nowUtc = DateTime.UtcNow;

        // Dead-man clock-rollback protection
        if (IsClockRolledBack(nowUtc, loaded.IssuedAtUtc, currentMachineId))
        {
            _license = loaded;
            State = LicenseState.Expired;
            return;
        }

        // 30-day rolling dead-man cutoff
        if (loaded.ExpirationDate.HasValue &&
            loaded.ExpirationDate.Value.ToUniversalTime() <= nowUtc)
        {
            _license = loaded;
            State = LicenseState.Expired;
            return;
        }

        RecordLatestUtc(nowUtc, currentMachineId);
        _license = loaded;
        State = LicenseState.Valid;
    }

    /// <summary>
    /// Call once during application startup. Refreshes the 30-day lease silently if a
    /// license key is already present (even if locally expired, to recover once back online).
    /// </summary>
    public async Task ValidateOnStartupAsync(CancellationToken ct = default)
    {
        Reload();

        if (!string.IsNullOrWhiteSpace(CurrentLicenseNumber))
        {
            await ActivateOrRefreshAsync(CurrentLicenseNumber, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Runs every 15 minutes to enforce the local 30-day dead-man timer while open,
    /// and checks in with Cloud Run every 6 hours to extend the lease or enforce revocations.
    /// </summary>
    private void StartPeriodicValidation()
    {
        if (_periodicLoopTask is not null) return;

        _periodicLoopTask = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(LocalCheckInterval);
            try
            {
                while (await timer.WaitForNextTickAsync(_lifecycleCts.Token).ConfigureAwait(false))
                {
                    // 1. Always run local dead-man and clock-tamper check
                    Reload();

                    // 2. Periodically refresh lease with Cloud Run when a key is configured
                    if (!string.IsNullOrWhiteSpace(CurrentLicenseNumber) &&
                        DateTime.UtcNow - _lastCloudCheckUtc >= CloudRefreshInterval)
                    {
                        await ActivateOrRefreshAsync(CurrentLicenseNumber, _lifecycleCts.Token)
                            .ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown
            }
        }, _lifecycleCts.Token);
    }

    public async Task<(bool Success, string Message)> ActivateOrRefreshAsync(
        string licenseNumber,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(licenseNumber))
            return (false, "License number is required.");

        await _refreshLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var payload = new
            {
                license_number = licenseNumber.Trim(),
                machine_id = _machineService.GetMachineId()
            };

            HttpResponseMessage response;
            try
            {
                response = await _httpClient
                    .PostAsJsonAsync("/v1/auth/activate", payload, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Offline: preserve existing local 30-day lease if still within window
                Reload();
                return (IsValid, $"Offline mode ({ex.Message})");
            }

            _lastCloudCheckUtc = DateTime.UtcNow;

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                // Remote kill-switch: revoked, subscription ended, or seat limit exceeded
                RevokeLocalLicense();
                string reason = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                return (false, $"License deactivated by server: {reason}");
            }

            if (!response.IsSuccessStatusCode)
            {
                return (IsValid, $"Activation server returned {(int)response.StatusCode}");
            }

            var result = await response.Content
                .ReadFromJsonAsync<ActivationApiResponse>(cancellationToken: ct)
                .ConfigureAwait(false);

            if (result is null ||
                string.IsNullOrWhiteSpace(result.license_json) ||
                string.IsNullOrWhiteSpace(result.signature_base64))
            {
                return (false, "Invalid activation payload from server.");
            }

            // Write UTF-8 without BOM so byte sequence matches Python's RSA signature exactly
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            await File.WriteAllTextAsync(_licensePath, result.license_json, utf8NoBom, ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(_signaturePath, result.signature_base64.Trim(), Encoding.ASCII, ct).ConfigureAwait(false);

            Reload();

            if (IsValid)
            {
                var quota = new LicenseQuotaSnapshot(
                    LicenseNumber: CurrentLicenseNumber,
                    NormsUsed: result.norms_used,
                    NormsLimit: result.norms_limit > 0 ? result.norms_limit : 15,
                    SentencesUsed: result.sentences_used,
                    SentencesLimit: result.sentences_limit > 0 ? result.sentences_limit : 300,
                    CycleResetUtc: result.cycle_reset_utc ?? string.Empty);

                LatestQuota = quota;
                QuotaSynced?.Invoke(this, quota);
            }
            return (IsValid, IsValid ? "Activated" : $"Local validation failed: {State}");
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void RevokeLocalLicense()
    {
        try
        {
            if (File.Exists(_licensePath)) File.Delete(_licensePath);
            if (File.Exists(_signaturePath)) File.Delete(_signaturePath);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to delete revoked license files: {ex.Message}");
        }

        Reload();
    }

    public bool IsFeatureEnabled(LicenseFeature feature)
    {
        if (!IsValid)
            return false;

        return _license.Features.Contains(feature);
    }

    private bool IsClockRolledBack(DateTime nowUtc, DateTime? issuedAtUtc, string machineId)
    {
        if (issuedAtUtc.HasValue && nowUtc < issuedAtUtc.Value.ToUniversalTime().AddMinutes(-5))
            return true;

        if (!File.Exists(_clockGuardPath))
            return false;

        try
        {
            string[] parts = File.ReadAllText(_clockGuardPath).Trim().Split('|');
            if (parts.Length != 2)
                return true; // Tampered file format

            string expectedHmac = ComputeClockHmac(parts[0], machineId);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(parts[1]),
                    Encoding.ASCII.GetBytes(expectedHmac)))
            {
                return true; // Tampered timestamp
            }

            if (DateTime.TryParse(parts[0], out var lastSeen) &&
                nowUtc < lastSeen.ToUniversalTime().AddMinutes(-5))
            {
                return true;
            }
        }
        catch
        {
            return true;
        }

        return false;
    }

    private void RecordLatestUtc(DateTime nowUtc, string machineId)
    {
        try
        {
            string iso = nowUtc.ToString("O");
            string hmac = ComputeClockHmac(iso, machineId);
            File.WriteAllText(_clockGuardPath, $"{iso}|{hmac}");
        }
        catch { /* Non-fatal if file is momentarily locked */ }
    }

    private static string ComputeClockHmac(string isoTimestamp, string machineId)
    {
        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes($"RQS-CLOCK-GUARD::{machineId}"));
        byte[] mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(isoTimestamp));
        return Convert.ToHexString(mac);
    }

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _lifecycleCts.Cancel();
        _lifecycleCts.Dispose();
        _refreshLock.Dispose();
    }

    private sealed class ActivationApiResponse
    {
        public string status { get; set; } = string.Empty;
        public string license_json { get; set; } = string.Empty;
        public string signature_base64 { get; set; } = string.Empty;
        public string expires_at_utc { get; set; } = string.Empty;
        public int norms_used { get; set; }
        public int norms_limit { get; set; } = 15;
        public int sentences_used { get; set; }
        public int sentences_limit { get; set; } = 300;
        public string cycle_reset_utc { get; set; } = string.Empty;
    }
}