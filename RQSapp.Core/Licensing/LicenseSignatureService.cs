using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using RQSapp;
using RQSapp.Licensing;
using static SkiaSharp.HarfBuzz.SKShaper;

namespace RQSapp.Licensing;

public class LicenseSignatureService
{
    /*
       public bool VerifyLicense(string licensePath, string signaturePath)
       {
           if (!File.Exists(licensePath) || !File.Exists(signaturePath))
               return false;

           Debug.WriteLine("License file hash OK / FAIL");

           string json = File.ReadAllText(licensePath);
           byte[] signature = Convert.FromBase64String(File.ReadAllText(signaturePath));

           byte[] data = Encoding.UTF8.GetBytes(json);

           using var rsa = RSA.Create();
           rsa.ImportFromPem(LicenseKeys.PublicKey);


           Debug.WriteLine($"Signature valid: {rsa}");

           return rsa.VerifyData(
               data,
               signature,
               HashAlgorithmName.SHA256,
               RSASignaturePadding.Pkcs1);
       }
    */

    public bool VerifyLicense(string licensePath, string signaturePath)
    {
        if (!File.Exists(licensePath) || !File.Exists(signaturePath))
            return false;

        try
        {
            string json = File.ReadAllText(licensePath, Encoding.UTF8);
            string sigBase64 = File.ReadAllText(signaturePath).Trim();

            byte[] signature = Convert.FromBase64String(sigBase64);
            byte[] data = Encoding.UTF8.GetBytes(json);

            using var rsa = RSA.Create();
            rsa.ImportFromPem(LicenseKeys.PublicKey);

            return rsa.VerifyData(
                data,
                signature,
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or IOException)
        {
            return false;
        }
    }


}



internal static class LicenseKeys
{
    public const string PublicKey =
"""
-----BEGIN RSA PUBLIC KEY-----
MIIBCgKCAQEA3AEKB3tPn41F/1l5wttYiX1dJSb44wAh3nLdRe8ALfinS2VyfH7i
LwGI3oe5iw/bM4fW0Sv2/tqNh7WJ9Vo4syLPnWrNs368d1ME9zGB/ExFmJ/LV2t7
2I/fF4Jx1VpUQ909RCWx3d1J7MN4NlAHb+fhvpkgjpqrLWgVrBJS3fzEbFPVhwfa
4/MokxLzEJrnn0xoJ1G76b4Rq72XsYgJBm4fgkZ31PT0r8cLtONh3Wg16XCjctGH
yYIrE5G8/dBJh1jPheAaCMdBLdFxU2eaehkQUKOgcbDq4jNBY+1tITb2UvmEVMBd
pA8f/HsyNqSKJCdS55YfyUMIi6nhfU1UwQIDAQAB
-----END RSA PUBLIC KEY-----
""";
}