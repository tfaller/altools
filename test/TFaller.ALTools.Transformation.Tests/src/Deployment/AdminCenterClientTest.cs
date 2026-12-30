using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using TFaller.ALTools.Transformation.Deployment;

namespace TFaller.ALTools.Transformation.Tests;

public class AdminCenterClientTest
{
    private const string AppId = "11111111-1111-1111-1111-111111111111";
    private const string OperationId = "22222222-2222-2222-2222-222222222222";
    private const string AppsUrl = "https://api.businesscentral.dynamics.com/admin/v2.29/applications/BusinessCentral/environments/My%20Sandbox/apps";

    [Fact]
    public async Task TestInstallPte()
    {
        var body = await InstallPteAsync(new PteInstallOptions
        {
            Schedule = PteDeploymentSchedule.UpdateWindow,
            SyncMode = PteSyncMode.ForceSync,
            Language = "de-DE",
            AcceptIsvEula = true,
            InstallDependencies = true,
        });

        AssertField(body, "deploymentSchedule", "UpdateWindow");
        AssertField(body, "syncMode", "ForceSync");
        AssertField(body, "languageId", "de-DE");
        AssertField(body, "acceptIsvEula", "true");
        AssertField(body, "installOrUpdateNeededDependencies", "true");
    }

    [Fact]
    public async Task TestInstallPteOmitsUnsetOptions()
    {
        var body = await InstallPteAsync(new PteInstallOptions { AcceptIsvEula = true });

        AssertField(body, "acceptIsvEula", "true");
        Assert.DoesNotContain("deploymentSchedule", body);
        Assert.DoesNotContain("syncMode", body);
        Assert.DoesNotContain("languageId", body);
        Assert.DoesNotContain("installOrUpdateNeededDependencies", body);
    }

    [Theory]
    [InlineData("Scheduled", PteOperationStatus.Scheduled, true)]
    [InlineData("running", PteOperationStatus.Running, true)]
    [InlineData("Succeeded", PteOperationStatus.Succeeded, false)]
    [InlineData("failed", PteOperationStatus.Failed, false)]
    [InlineData("Canceled", PteOperationStatus.Canceled, false)]
    [InlineData("Skipped", PteOperationStatus.Skipped, false)]
    public async Task TestGetOperation(string status, PteOperationStatus expected, bool pending)
    {
        var json = $$"""{"id":"{{OperationId}}","status":"{{status}}","errorMessage":"message"}""";
        using var handler = new FakeHandler(HttpStatusCode.OK, json);
        using var httpClient = new HttpClient(handler);

        var deploymentId = PteDeploymentId.Parse($"{AppId}/{OperationId}");
        var operation = await CreateClient(httpClient).GetOperationAsync(deploymentId);

        Assert.Equal(new PteOperation(deploymentId, expected, "message", json), operation);
        Assert.Equal(pending, operation.IsPending);
        Assert.Equal(HttpMethod.Get, handler.Method);
        Assert.Equal($"{AppsUrl}/{AppId}/operations/{OperationId}", handler.RequestUri?.AbsoluteUri);
        Assert.Equal("Bearer my-token", handler.Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"code":"MissingDependency","message":"Dependency is missing"}""", "Dependency is missing")]
    [InlineData(HttpStatusCode.Forbidden, "", "AdminCenter.ReadWrite.All")]
    [InlineData(HttpStatusCode.OK, "<html></html>", "Unexpected response")]
    [InlineData(HttpStatusCode.OK, "{}", "Unexpected response")]
    [InlineData(HttpStatusCode.OK, $$"""{"id":"{{OperationId}}","status":"unknown"}""", "Unexpected response")]
    [InlineData(HttpStatusCode.OK, $$"""{"id":"{{AppId}}","status":"succeeded"}""", "instead of")]
    public async Task TestGetOperationFails(HttpStatusCode statusCode, string response, string expectedMessage)
    {
        using var handler = new FakeHandler(statusCode, response);
        using var httpClient = new HttpClient(handler);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateClient(httpClient).GetOperationAsync(PteDeploymentId.Parse($"{AppId}/{OperationId}")));

        Assert.Contains(expectedMessage, exception.Message);
        Assert.DoesNotContain("my-token", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(OperationId)]
    [InlineData("app/" + OperationId)]
    [InlineData(AppId + "/" + OperationId + "/more")]
    public void TestInvalidDeploymentId(string value)
    {
        Assert.Throws<ArgumentException>(() => PteDeploymentId.Parse(value));
    }

    [Fact]
    public void TestCloudEnvironmentFromUri()
    {
        // The environment type is not needed by the Admin Center API
        Assert.Equal(
            new CloudEnvironment("contoso.onmicrosoft.com", "My Sandbox"),
            CloudEnvironment.FromUri(new Uri("https://businesscentral.dynamics.com/contoso.onmicrosoft.com/My%20Sandbox")));

        Assert.Throws<ArgumentException>(() => CloudEnvironment.FromUri(new Uri("https://bc.example.com/tenant/MySandbox")));
    }

    private static async Task<string> InstallPteAsync(PteInstallOptions options)
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, $$"""{"id":"{{OperationId}}","type":"install","status":"running","appId":"{{AppId}}"}""");
        using var httpClient = new HttpClient(handler);
        var appFile = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".app");
        await File.WriteAllTextAsync(appFile, "app-content");

        try
        {
            var operation = await CreateClient(httpClient).InstallPteAsync(appFile, options);

            Assert.Equal($"{AppId}/{OperationId}", operation.DeploymentId.ToString());
            Assert.Equal(PteOperationStatus.Running, operation.Status);
        }
        finally
        {
            File.Delete(appFile);
        }

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal(AppsUrl + "/pteInstall", handler.RequestUri?.AbsoluteUri);
        Assert.Equal("Bearer my-token", handler.Authorization);
        Assert.Contains($"name=extensionFile; filename={Path.GetFileName(appFile)}", handler.Body);
        Assert.Contains("app-content", handler.Body);
        return handler.Body!;
    }

    private static AdminCenterClient CreateClient(HttpClient httpClient) => new(httpClient, "my-token", "My Sandbox");

    private static void AssertField(string body, string name, string value) =>
        Assert.Contains($"name={name}\r\n\r\n{value}\r\n", body);

    private sealed class FakeHandler(HttpStatusCode statusCode, string response) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? Authorization { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode) { Content = new StringContent(response) };
        }
    }
}
