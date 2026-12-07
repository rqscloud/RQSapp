using System.Net;

namespace RQSapp.Licensing;

public sealed class LicenseAuthHandler : DelegatingHandler
{
    private readonly ILicenseService _licenseService;

    public LicenseAuthHandler(ILicenseService licenseService)
    {
        _licenseService = licenseService;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // Do not require license headers on the public activation endpoint
        if (request.RequestUri?.AbsolutePath.EndsWith("/v1/auth/activate", StringComparison.OrdinalIgnoreCase) == true)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        request.Headers.Remove("X-License-Key");
        request.Headers.Remove("X-Machine-Id");
        request.Headers.Add("X-License-Key", _licenseService.CurrentLicenseNumber);
        request.Headers.Add("X-Machine-Id", _licenseService.CurrentMachineId);

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            // License revoked, subscription expired, or machine unbound -> wipe local files immediately
            _licenseService.RevokeLocalLicense();
        }
        else if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new InvalidOperationException(
                "Cloud quota exceeded: monthly priority tokens and free grace credits have been exhausted.");
        }

        return response;
    }
}