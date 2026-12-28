using Microsoft.Dynamics.Nav.Deployment;
using System;
using TFaller.ALTools.Transformation.Deployment;

namespace TFaller.ALTools.Transformation.Tests;

public class DownloadSymbolsTest
{
    public static TheoryData<string, ConnectionOptions> ConnectionOptionsFromUriData =>
        new()
        {
            {
                "https://bc.example.com:8049/Instance?tenant=nonDefault",
                new ConnectionOptions
                {
                    Server = "https://bc.example.com",
                    ServerInstance = "Instance",
                    Port = 8049,
                    Authentication = AuthenticationMethod.UserPassword,
                    Tenant = "nonDefault"
                }
            },
            {
                "https://bc.example.com:8049/Instance",
                new ConnectionOptions
                {
                    Server = "https://bc.example.com",
                    ServerInstance = "Instance",
                    Port = 8049,
                    Authentication = AuthenticationMethod.UserPassword,
                    Tenant = "default"
                }
            },
            {
                "https://businesscentral.dynamics.com/contoso.onmicrosoft.com/MySandbox?company=CRONUS&environmentType=Sandbox",
                CloudOptions("contoso.onmicrosoft.com", "MySandbox", EnvironmentType.Sandbox)
            },
            {
                "https://api.businesscentral.dynamics.com/v2.0/contoso.onmicrosoft.com/MySandbox/?environmentType=Sandbox",
                CloudOptions("contoso.onmicrosoft.com", "MySandbox", EnvironmentType.Sandbox)
            },
            {
                "https://businesscentral.dynamics.com/contoso.onmicrosoft.com/Production?environmentType=Production",
                CloudOptions("contoso.onmicrosoft.com", "Production", EnvironmentType.Production)
            },
            {
                "https://businesscentral.dynamics.com/contoso.onmicrosoft.com/Live?environmentType=Production",
                CloudOptions("contoso.onmicrosoft.com", "Live", EnvironmentType.Production)
            },
            {
                "https://businesscentral.dynamics.com/contoso.onmicrosoft.com/Production?environmentType=sandbox&useInteractiveLogin=true",
                CloudOptions("contoso.onmicrosoft.com", "Production", EnvironmentType.Sandbox, true)
            }
        };

    private static ConnectionOptions CloudOptions(string tenant, string environment, EnvironmentType type, bool interactive = false) => new()
    {
        Authentication = AuthenticationMethod.AAD,
        Tenant = tenant,
        EnvironmentName = environment,
        EnvironmentType = type,
        UseInteractiveLogin = interactive,
    };

    [Theory]
    [MemberData(nameof(ConnectionOptionsFromUriData))]
    public void TestConnectionOptionsFromUri(string uri, ConnectionOptions expected)
    {
        var result = DownloadSymbols.ConnectionOptionsFromUri(new Uri(uri));
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("https://businesscentral.dynamics.com/?environmentType=Sandbox")]
    [InlineData("https://businesscentral.dynamics.com/MySandbox?environmentType=Sandbox")]
    [InlineData("https://businesscentral.dynamics.com/tenant/MySandbox/more?environmentType=Sandbox")]
    [InlineData("https://businesscentral.dynamics.com/tenant/MySandbox")]
    [InlineData("https://businesscentral.dynamics.com/tenant/Production")]
    [InlineData("https://businesscentral.dynamics.com/tenant/MySandbox?environmentType=unknown")]
    [InlineData("https://user:password@businesscentral.dynamics.com/tenant/MySandbox?environmentType=Sandbox")]
    public void TestInvalidCloudUri(string uri)
    {
        Assert.Throws<ArgumentException>(() => DownloadSymbols.ConnectionOptionsFromUri(new Uri(uri)));
    }

    [Fact]
    public void TestDownloadersCanBeCreated()
    {
        var options = new ConnectionOptions();

        _ = new NavDevServerPackageDownloader(options, null!);
        _ = new NavProductionServerPackageDownloader(options, null!);
    }
}