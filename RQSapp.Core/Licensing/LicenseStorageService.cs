using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace RQSapp.Licensing;

public class LicenseStorageService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public LicenseInfo Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"License file not found: {path}");

        string json = File.ReadAllText(path, Encoding.UTF8);
        LicenseFile? file = JsonSerializer.Deserialize<LicenseFile>(json, SerializerOptions)
            ?? throw new InvalidOperationException("Failed to deserialize license file.");

        var features = new HashSet<LicenseFeature>();
        if (file.Features is not null)
        {
            foreach (string featureName in file.Features)
            {
                if (Enum.TryParse<LicenseFeature>(featureName, ignoreCase: true, out var feature))
                {
                    features.Add(feature);
                }
                else
                {
                    Debug.WriteLine($"Unknown feature '{featureName}' in license.");
                }
            }
        }

        return new LicenseInfo
        {
            Version = file.Version,
            LicenseNumber = file.LicenseNumber ?? string.Empty,
            CustomerName = file.CustomerName ?? string.Empty,
            ContactName = file.ContactName ?? string.Empty,
            IsLicensed = file.IsLicensed,
            IsTrial = file.IsTrial,
            IssuedAtUtc = file.IssuedAtUtc,
            ExpirationDate = file.ExpirationDate,
            SubscriptionExpirationDate = file.SubscriptionExpirationDate,
            MachineId = file.MachineId ?? string.Empty,
            Features = features
        };
    }
}

public sealed class LicenseFile
{
    public int Version { get; set; } = 1;
    public string? LicenseNumber { get; set; }
    public string? CustomerName { get; set; }
    public string? ContactName { get; set; }
    public bool IsLicensed { get; set; }
    public bool IsTrial { get; set; }
    public DateTime? IssuedAtUtc { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public DateTime? SubscriptionExpirationDate { get; set; }
    public string? MachineId { get; set; }
    public List<string>? Features { get; set; }
}