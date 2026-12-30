using System;
using System.Collections.Immutable;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web;
using Microsoft.Dynamics.Nav.Deployment;

namespace TFaller.ALTools.Transformation.Deployment;

public static class DownloadSymbols
{
    /// <summary>
    /// The deployment assembly uses the access token of this environment variable, instead of asking the user to log in
    /// </summary>
    internal const string AccessTokenVariable = "BC_ACCESS_TOKEN";

    public static async Task DownloadSymbolsAsync(string workspace, string connectionUri)
    {
        var uri = new Uri(connectionUri);
        var options = ConnectionOptionsFromUri(uri);
        var logger = new DownloadSymbolsLogger();

        // Cloud environments authenticate with Entra ID, this is handled by the deployment assembly.
        // Only the login with an Entra app is not supported by it, so we have to provide the access token.
        if (options.IsOnPremise())
        {
            AddOnPremiseCredential(uri, options);
        }
        else
        {
            // The deployment assembly stores its encryption keys in this folder. If it doesn't exist (e.g. in containers),
            // the current directory would be used instead and the keys are not found again from another directory.
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);

            if (EntraAppCredentials.FromUri(uri) is { } credentials)
            {
                using var httpClient = new HttpClient();
                var accessToken = await credentials.RequestAccessTokenAsync(httpClient, options.Tenant!);
                Environment.SetEnvironmentVariable(AccessTokenVariable, accessToken);
            }
        }

        PackageDownloader downloader = options.EnvironmentType == EnvironmentType.Production
            ? new NavProductionServerPackageDownloader(options, logger)
            : new NavDevServerPackageDownloader(options, logger);

        var manifest = await WorkspaceHelper.LoadAppManifestAsync(workspace);
        var references = manifest.GetAllReferences().ToImmutableArray();

        await downloader.DownloadPackages(references, workspace + "/.alpackages");
    }

    private static void AddOnPremiseCredential(Uri uri, ConnectionOptions options)
    {
        var userInfosParts = uri.UserInfo.Split(':', 2);
        if (userInfosParts.Length != 2)
        {
            throw new ArgumentException("Connection URI must contain username and password");
        }

        OnPremiseHttpClientFactory.AddCredential(options, AuthenticationMethod.UserPassword, HttpUtility.UrlDecode(userInfosParts[0]), HttpUtility.UrlDecode(userInfosParts[1]));
    }

    public static ConnectionOptions ConnectionOptionsFromUri(Uri uri)
    {
        return CloudEnvironment.IsCloudUri(uri)
            ? CloudConnectionOptionsFromUri(uri)
            : OnPremiseConnectionOptionsFromUri(uri);
    }

    private static ConnectionOptions OnPremiseConnectionOptionsFromUri(Uri uri)
    {
        var queryParams = HttpUtility.ParseQueryString(uri.Query);

        return new ConnectionOptions
        {
            ValidateServerCertificate = (queryParams["validateServerCertificate"]?.ToLower() ?? "true") == "true",
            Authentication = AuthenticationMethod.UserPassword,
            Tenant = queryParams["tenant"] ?? "default",
            Server = uri.Scheme + "://" + uri.Host,
            ServerInstance = uri.AbsolutePath.TrimStart('/'),
            Port = uri.Port,
        };
    }

    private static ConnectionOptions CloudConnectionOptionsFromUri(Uri uri)
    {
        var environment = CloudEnvironment.FromUri(uri);
        var queryParams = HttpUtility.ParseQueryString(uri.Query);

        return new ConnectionOptions
        {
            Authentication = AuthenticationMethod.AAD,
            Tenant = environment.Tenant,
            EnvironmentName = environment.Name,
            EnvironmentType = CloudEnvironmentType(queryParams["environmentType"]),
            UseInteractiveLogin = queryParams["useInteractiveLogin"]?.ToLower() == "true",
        };
    }

    private static EnvironmentType CloudEnvironmentType(string? type) => type?.ToLower() switch
    {
        "sandbox" => EnvironmentType.Sandbox,
        "production" => EnvironmentType.Production,
        _ => throw new ArgumentException($"Unknown environmentType '{type}', must be 'Sandbox' or 'Production'"),
    };

    internal class DownloadSymbolsLogger : IEmitLogger
    {
        public void Error(string message, params object[] args)
        {
            Console.WriteLine(message, args);
        }

        public void Error(string message)
        {
            Console.WriteLine(message);
        }

        public void Exception(Exception ex)
        {
            throw ex;
        }

        public void Info(string message, params object[] args)
        {
            Console.WriteLine(message, args);
        }

        public void NetworkException(Exception ex)
        {
            throw ex;
        }

        public void OpenUri(string uri)
        {
            throw new NotImplementedException();
        }

        public void ShowDeviceLoginDialog(string message, string uri, string token)
        {
            // The message already contains the uri and token
            Console.WriteLine(message);
        }
    }
}