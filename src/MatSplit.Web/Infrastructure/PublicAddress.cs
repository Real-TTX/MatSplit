using MatPlatform;

namespace MatSplit.Web.Infrastructure;

/// <summary>The address the absolute links of MatSplit start with (the invite link, the read-only link).</summary>
public static class PublicAddress
{
    /// <summary>
    /// <c>MAT_PUBLIC_URL</c> when it is set (MatOS sets it when it installs MatSplit), else the address of the request as before:
    /// scheme, host and path base, without a trailing slash.
    /// </summary>
    public static string Of(HttpRequest request, MatPlatformSettings platform)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(platform);

        return platform.AppPublicUrl ?? $"{request.Scheme}://{request.Host}{request.PathBase}";
    }
}
