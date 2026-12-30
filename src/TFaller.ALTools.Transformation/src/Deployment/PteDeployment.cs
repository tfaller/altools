using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Deploys per-tenant extensions to the cloud environment of a connection URI
/// </summary>
public static class PteDeployment
{
    public static async Task<PteOperation> InstallAsync(string appFile, string connectionUri, PteInstallOptions options)
    {
        // Apps can be up to 50 MB
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var client = await CreateClientAsync(httpClient, new Uri(connectionUri));
        return await client.InstallPteAsync(appFile, options);
    }

    public static async Task<PteOperation> GetOperationAsync(PteDeploymentId deploymentId, string connectionUri)
    {
        using var httpClient = new HttpClient();
        var client = await CreateClientAsync(httpClient, new Uri(connectionUri));
        return await client.GetOperationAsync(deploymentId);
    }

    private static async Task<AdminCenterClient> CreateClientAsync(HttpClient httpClient, Uri uri)
    {
        var environment = CloudEnvironment.FromUri(uri);

        var accessToken = EntraAppCredentials.FromUri(uri) is { } credentials
            ? await credentials.RequestAccessTokenAsync(httpClient, environment.Tenant)
            : Environment.GetEnvironmentVariable(DownloadSymbols.AccessTokenVariable);

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new ArgumentException($"Connection URI must contain clientId and clientSecret, or the environment variable {DownloadSymbols.AccessTokenVariable} must be set");
        }

        return new AdminCenterClient(httpClient, accessToken, environment.Name);
    }
}
