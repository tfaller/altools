using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Web;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Credentials of an Entra app, used to request access tokens for cloud environments (OAuth client credentials flow)
/// </summary>
public sealed class EntraAppCredentials(string clientId, string clientSecret)
{
    private const string Authority = "https://login.microsoftonline.com";
    private const string Scope = "https://api.businesscentral.dynamics.com/.default";

    public string ClientId { get; } = clientId;
    public string ClientSecret { get; } = clientSecret;

    /// <returns>null, if the uri contains neither a clientId nor a clientSecret</returns>
    public static EntraAppCredentials? FromUri(Uri uri)
    {
        var queryParams = HttpUtility.ParseQueryString(uri.Query);
        var clientId = queryParams["clientId"];
        var clientSecret = queryParams["clientSecret"];

        if (clientId is null && clientSecret is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new ArgumentException("Connection URI must contain both clientId and clientSecret to authenticate with an Entra app");
        }

        return new EntraAppCredentials(clientId, clientSecret);
    }

    public async Task<string> RequestAccessTokenAsync(HttpClient httpClient, string tenant)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
            ["scope"] = Scope,
        });

        using var response = await httpClient.PostAsync($"{Authority}/{Uri.EscapeDataString(tenant)}/oauth2/v2.0/token", content);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            var error = ReadStringProperty(body, "error_description") ?? ReadStringProperty(body, "error") ?? "no error description";
            throw new InvalidOperationException($"Could not get an access token for the Entra app (HTTP {(int)response.StatusCode}): {error}");
        }

        var accessToken = ReadStringProperty(body, "access_token");
        return !string.IsNullOrWhiteSpace(accessToken)
            ? accessToken
            : throw new InvalidOperationException("The token response for the Entra app does not contain an access token");
    }

    private static string? ReadStringProperty(string json, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(name, out var property)
                && property.ValueKind == JsonValueKind.String
                    ? property.GetString()
                    : null;
        }
        catch (JsonException)
        {
            // e.g. a html error page of a proxy
            return null;
        }
    }
}
