namespace RQSapp.Licensing;

public class LicenseFile
{
    public int Version { get; set; }
    public string? LicenseNumber { get; set; }

    public string? CustomerName { get; set; }

    public string? ContactName { get; set; }

    public bool IsLicensed { get; set; }

    public bool IsTrial { get; set; }

    public DateTime? ExpirationDate { get; set; }

    public string? MachineId { get; set; }

    public List<string> Features { get; set; }
        = new();
}

