using System.ComponentModel;

namespace RQSapp.Licensing;

public sealed record LicenseQuotaSnapshot(
    string LicenseNumber,
    int NormsUsed,
    int NormsLimit,
    int SentencesUsed,
    int SentencesLimit,
    string CycleResetUtc);

public interface ILicenseService : INotifyPropertyChanged, IDisposable
{
    LicenseState State { get; }

    bool IsValid { get; }

    bool IsExpired { get; }

    bool IsLicensed { get; }

    bool IsTrial { get; }

    DateTime? ExpirationDate { get; }

    string CurrentLicenseNumber { get; }

    string CurrentMachineId { get; }

    LicenseQuotaSnapshot? LatestQuota { get; }

    event EventHandler<LicenseQuotaSnapshot>? QuotaSynced;

    bool IsFeatureEnabled(LicenseFeature feature);

    void Reload();

    Task ValidateOnStartupAsync(CancellationToken ct = default);

    Task<(bool Success, string Message)> ActivateOrRefreshAsync(
        string licenseNumber,
        CancellationToken ct = default);

    void RevokeLocalLicense();
}