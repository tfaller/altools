using System;
using System.CommandLine;
using System.Threading.Tasks;
using TFaller.ALTools.Transformation.Deployment;

namespace TFaller.ALTools.Cli;

public static class PtePublish
{
    private const string Usage = """
        Usage: pte-publish <app-file> --url <connection-url> --accept-isv-eula [options]

        Uploads a built app and installs it as per-tenant extension in a cloud environment, using the Admin Center API.
        Does not wait for the installation. The deployment id is written to stdout, pass it to pte-status.

        Url: https://businesscentral.dynamics.com/<tenant>/<environment>?clientId=<id>&clientSecret=<secret>

        Options (the defaults are those of the API, omitted options are not sent):
          --accept-isv-eula       Accept the EULA of the app and its dependencies, required by the API
          --schedule <schedule>   Immediate (default), UpdateWindow, NextMinorUpdate or NextMajorUpdate
                                  (new apps only support Immediate and UpdateWindow)
          --sync-mode <mode>      Add (default) or ForceSync (destructive schema changes, can lead to data loss)
          --language <language>   Language of the installation, default is en-US
          --install-dependencies  Install or update needed dependencies, otherwise missing dependencies are an error

        The clientSecret must be URL encoded. Instead of clientId and clientSecret, an existing access token can be passed
        in the environment variable BC_ACCESS_TOKEN. The Entra app needs the application permission AdminCenter.ReadWrite.All
        and must be authorized in the Business Central admin center (Authorized Microsoft Entra apps).

        Exit codes: 0 = started or scheduled, 1 = error, 3 = deployment failed, canceled or skipped
        """;

    public static async Task<int> Publish(string[] args)
    {
        var appFileArg = new Argument<string>("app-file");
        var urlOption = new Option<string>("--url") { Required = true };
        var acceptEulaOption = new Option<bool>("--accept-isv-eula");
        var scheduleOption = new Option<PteDeploymentSchedule?>("--schedule");
        var syncModeOption = new Option<PteSyncMode?>("--sync-mode");
        var languageOption = new Option<string?>("--language");
        var dependenciesOption = new Option<bool>("--install-dependencies");

        var command = new Command("pte-publish")
        {
            appFileArg,
            urlOption,
            acceptEulaOption,
            scheduleOption,
            syncModeOption,
            languageOption,
            dependenciesOption,
        };

        var parseResult = command.Parse(args);
        if (PteStatus.PrintErrors(parseResult, Usage))
        {
            return 1;
        }

        if (!parseResult.GetValue(acceptEulaOption))
        {
            Console.Error.WriteLine("The API requires to accept the EULA, pass --accept-isv-eula");
            return 1;
        }

        var appFile = parseResult.GetRequiredValue(appFileArg);
        var operation = await PteDeployment.InstallAsync(appFile, parseResult.GetRequiredValue(urlOption), new PteInstallOptions
        {
            Schedule = parseResult.GetValue(scheduleOption),
            SyncMode = parseResult.GetValue(syncModeOption),
            Language = parseResult.GetValue(languageOption),
            AcceptIsvEula = true,
            InstallDependencies = parseResult.GetValue(dependenciesOption),
        });

        // Only the id is written to stdout, so that scripts can use it directly
        Console.Error.WriteLine($"Deployment of {appFile}: {operation.Status}");
        Console.WriteLine(operation.DeploymentId);

        var exitCode = PteStatus.ReportResult(operation);
        return exitCode == PteStatus.ExitCodePending ? 0 : exitCode;
    }
}
