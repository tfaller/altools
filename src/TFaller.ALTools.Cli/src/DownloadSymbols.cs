using System;
using System.CommandLine;
using System.Threading.Tasks;

namespace TFaller.ALTools.Cli;

public static class DownloadSymbols
{
    public static async Task<int> Download(string[] args)
    {
        if (args.Length < 1)
        {
            Console.Error.WriteLine("""
                Usage: download-symbols <workspace-path> --url <connection-url>

                OnPrem: https://<user>:<password>@<server>:<port>/<instance>[?tenant=<tenant>&validateServerCertificate=<true|false>]
                Cloud:  https://businesscentral.dynamics.com/<tenant>/<environment>?environmentType=<Sandbox|Production>[&useInteractiveLogin=<true|false>][&clientId=<id>&clientSecret=<secret>]

                Cloud environments use the Entra ID device code login, or a browser with useInteractiveLogin=true.
                For non interactive usage, pass the clientId and clientSecret of an Entra app (the secret must be URL encoded),
                or pass an existing access token in the environment variable BC_ACCESS_TOKEN.
                The app needs the application permissions API.ReadWrite.All and app_access, and must be registered
                in the environment (Microsoft Entra Applications).
                """);
            return 1;
        }

        var workspaceArg = new Argument<string>("workspace") { Arity = ArgumentArity.ExactlyOne };
        var urlOption = new Option<string>("--url") { Description = "Connection URI" };

        var root = new RootCommand
        {
            workspaceArg,
            urlOption
        };

        var parseResult = root.Parse(args);
        var workspace = parseResult.GetValue(workspaceArg) ?? throw new ArgumentException("workspace path is required");
        var url = parseResult.GetValue(urlOption) ?? throw new ArgumentException("connection URI is required");

        await Transformation.Deployment.DownloadSymbols.DownloadSymbolsAsync(workspace, url);
        return 0;
    }
}