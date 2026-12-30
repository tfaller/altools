using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using TFaller.ALTools.Transformation.Deployment;

namespace TFaller.ALTools.Transformation.Tests;

public class EntraAppCredentialsTest
{
    private const string BaseUri = "https://businesscentral.dynamics.com/tenant/MySandbox?environmentType=Sandbox";

    [Fact]
    public void TestFromUri()
    {
        var credentials = EntraAppCredentials.FromUri(new Uri(BaseUri + "&clientId=my-id&clientSecret=a~b%2Bc%26d%3D"));

        Assert.NotNull(credentials);
        Assert.Equal("my-id", credentials.ClientId);
        Assert.Equal("a~b+c&d=", credentials.ClientSecret);
    }

    [Fact]
    public void TestFromUriWithoutCredentials()
    {
        Assert.Null(EntraAppCredentials.FromUri(new Uri(BaseUri)));
    }

    [Theory]
    [InlineData("&clientId=my-id")]
    [InlineData("&clientSecret=secret")]
    [InlineData("&clientId=my-id&clientSecret=")]
    [InlineData("&clientId=&clientSecret=secret")]
    public void TestFromUriIncomplete(string query)
    {
        Assert.Throws<ArgumentException>(() => EntraAppCredentials.FromUri(new Uri(BaseUri + query)));
    }

    [Fact]
    public async Task TestRequestAccessToken()
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, """{"token_type":"Bearer","expires_in":3599,"access_token":"my-token"}""");
        using var httpClient = new HttpClient(handler);

        var token = await new EntraAppCredentials("my-id", "a~b+c&d=").RequestAccessTokenAsync(httpClient, "contoso.onmicrosoft.com");

        Assert.Equal("my-token", token);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://login.microsoftonline.com/contoso.onmicrosoft.com/oauth2/v2.0/token", handler.RequestUri?.AbsoluteUri);

        var form = HttpUtility.ParseQueryString(handler.Body!);
        Assert.Equal("client_credentials", form["grant_type"]);
        Assert.Equal("my-id", form["client_id"]);
        Assert.Equal("a~b+c&d=", form["client_secret"]);
        Assert.Equal("https://api.businesscentral.dynamics.com/.default", form["scope"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"AADSTS7000215: Invalid client secret"}""", "AADSTS7000215")]
    [InlineData(HttpStatusCode.BadGateway, "<html></html>", "502")]
    [InlineData(HttpStatusCode.OK, "{}", "access token")]
    public async Task TestRequestAccessTokenFails(HttpStatusCode statusCode, string response, string expectedMessage)
    {
        using var handler = new FakeHandler(statusCode, response);
        using var httpClient = new HttpClient(handler);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new EntraAppCredentials("my-id", "my-secret").RequestAccessTokenAsync(httpClient, "tenant"));

        Assert.Contains(expectedMessage, exception.Message);
        Assert.DoesNotContain("my-secret", exception.Message);
    }

    private sealed class FakeHandler(HttpStatusCode statusCode, string response) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode) { Content = new StringContent(response) };
        }
    }
}
