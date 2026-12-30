using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Installs per-tenant extensions with the Business Central Admin Center API
/// </summary>
/// <remarks>
/// https://learn.microsoft.com/en-us/dynamics365/business-central/dev-itpro/administration/administration-center-api_app_management
/// </remarks>
public sealed class AdminCenterClient(HttpClient httpClient, string accessToken, string environmentName)
{
    // The first version that is able to install PTEs
    private const string ApiVersion = "v2.29";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        // The casing of the status differs between the endpoints, the converter ignores it
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _appsUrl = $"https://{CloudEnvironment.ApiHost}/admin/{ApiVersion}/applications/BusinessCentral/environments/{Uri.EscapeDataString(environmentName)}/apps";

    /// <summary>
    /// Uploads the app and starts (or schedules) the installation, without waiting for it to complete
    /// </summary>
    public async Task<PteOperation> InstallPteAsync(string appFile, PteInstallOptions options)
    {
        using var file = new StreamContent(File.OpenRead(appFile));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        using var content = new MultipartFormDataContent
        {
            { file, "extensionFile", Path.GetFileName(appFile) },
            { new StringContent(options.AcceptIsvEula ? "true" : "false"), "acceptIsvEula" },
        };

        // Optional fields are only sent if set, otherwise the defaults of the API apply
        if (options.Schedule is { } schedule)
        {
            content.Add(new StringContent(schedule.ToString()), "deploymentSchedule");
        }

        if (options.SyncMode is { } syncMode)
        {
            content.Add(new StringContent(syncMode.ToString()), "syncMode");
        }

        if (options.Language is { } language)
        {
            content.Add(new StringContent(language), "languageId");
        }

        if (options.InstallDependencies)
        {
            content.Add(new StringContent("true"), "installOrUpdateNeededDependencies");
        }

        var (response, json) = await SendAsync(HttpMethod.Post, $"{_appsUrl}/pteInstall", content);
        if (response.AppId is not { } appId)
        {
            throw new InvalidOperationException($"The Admin Center API returned no app id for the operation '{response.Id}'");
        }

        return ToOperation(response, appId, json);
    }

    public async Task<PteOperation> GetOperationAsync(PteDeploymentId deploymentId)
    {
        var (response, json) = await SendAsync(HttpMethod.Get, $"{_appsUrl}/{deploymentId.AppId}/operations/{deploymentId.OperationId}");
        if (response.Id != deploymentId.OperationId)
        {
            throw new InvalidOperationException($"The Admin Center API returned the operation '{response.Id}' instead of '{deploymentId.OperationId}'");
        }

        return ToOperation(response, deploymentId.AppId, json);
    }

    private static PteOperation ToOperation(OperationResponse response, Guid appId, string json) =>
        new(new PteDeploymentId(appId, response.Id!.Value), response.Status!.Value, response.ErrorMessage, json);

    private async Task<(OperationResponse Operation, string Json)> SendAsync(HttpMethod method, string url, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            var hint = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? " Check that the Entra app has the permission AdminCenter.ReadWrite.All and is authorized in the Business Central admin center."
                : "";
            // The body contains details like missing dependencies, so it is not reduced to the message
            throw new InvalidOperationException($"The Admin Center API request failed (HTTP {(int)response.StatusCode}).{hint} {body}");
        }

        OperationResponse? operation;
        try
        {
            operation = JsonSerializer.Deserialize<OperationResponse>(body, _jsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Unexpected response of the Admin Center API: {body}", ex);
        }

        return operation is { Id: not null, Status: not null }
            ? (operation, body)
            : throw new InvalidOperationException($"Unexpected response of the Admin Center API: {body}");
    }

    private sealed record OperationResponse(Guid? Id, Guid? AppId, PteOperationStatus? Status, string? ErrorMessage);
}
