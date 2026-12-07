using System.Diagnostics;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace RQSapp.Licensing;

public class MachineFingerprintService
{
    public string GetMachineId()
    {
        string uuid = GetSystemUuid();
        string cpuId = GetProcessorId();

        string rawFingerprint =
            $"{uuid}|{cpuId}";

        using SHA256 sha = SHA256.Create();

        byte[] hash =
            sha.ComputeHash(
                Encoding.UTF8.GetBytes(rawFingerprint));

        return Convert.ToHexString(hash);
    }

    public string GetSystemUuid()
    {
        using var searcher =
            new ManagementObjectSearcher(
                "SELECT UUID FROM Win32_ComputerSystemProduct");

        foreach (ManagementObject obj in searcher.Get())
        {
            return obj["UUID"]?.ToString() ?? "";
        }

        return "";
    }

    public string GetProcessorId()
    {
        using var searcher =
            new ManagementObjectSearcher(
                "SELECT ProcessorId FROM Win32_Processor");

        foreach (ManagementObject obj in searcher.Get())
        {
            return obj["ProcessorId"]?.ToString() ?? "";
        }

        return "";
    }
}