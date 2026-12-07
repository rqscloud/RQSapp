namespace RQSapp.Licensing;

public class LicenseInfo
{
    public int Version { get; set; } = 1;
    public string LicenseNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public bool IsLicensed { get; set; }
    public bool IsTrial { get; set; }
    public DateTime? IssuedAtUtc { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public DateTime? SubscriptionExpirationDate { get; set; }
    public string MachineId { get; set; } = string.Empty;
    public HashSet<LicenseFeature> Features { get; set; } = new();
}