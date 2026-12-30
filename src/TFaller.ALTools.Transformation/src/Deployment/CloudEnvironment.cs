using System;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Identifies a Business Central cloud environment
/// </summary>
public sealed record CloudEnvironment(string Tenant, string Name)
{
    public const string WebClientHost = "businesscentral.dynamics.com";
    public const string ApiHost = "api.businesscentral.dynamics.com";

    public static bool IsCloudUri(Uri uri) => uri.Host is WebClientHost or ApiHost;

    public static CloudEnvironment FromUri(Uri uri)
    {
        if (!IsCloudUri(uri))
        {
            throw new ArgumentException($"'{uri.Host}' is not a cloud environment, the connection URI must start with https://{WebClientHost}/");
        }

        if (uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("Cloud environments do not support username and password, remove them from the connection URI");
        }

        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).AsSpan();
        if (uri.Host == ApiHost && path.Length > 0 && path[0] == "v2.0")
        {
            path = path[1..];
        }

        if (path.Length != 2)
        {
            throw new ArgumentException($"Cloud connection URI must have the format https://{WebClientHost}/<tenant>/<environment>?environmentType=<Sandbox|Production>");
        }

        return new CloudEnvironment(Uri.UnescapeDataString(path[0]), Uri.UnescapeDataString(path[1]));
    }
}
