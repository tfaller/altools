using System;
using System.CommandLine;
using System.Threading.Tasks;
using TFaller.ALTools.Transformation.Deployment;

namespace TFaller.ALTools.Cli;

public static class PteStatus
{
    internal const int ExitCodePending = 2;
    private const int ExitCodeNotDeployed = 3;

    private const string Usage = """
        Usage: pte-status <deployment-id> --url <connection-url>

        Queries the status of a deployment once. The deployment id is the output of pte-publish, the url is the same.
        The JSON response of the API is written to stdout.

        Exit codes: 0 = succeeded, 1 = error (status unknown), 2 = scheduled or running, 3 = failed, canceled or skipped
        """;

    public static async Task<int> Query(string[] args)
    {
        var deploymentIdArg = new Argument<string>("deployment-id");
        var urlOption = new Option<string>("--url") { Required = true };

        var command = new Command("pte-status")
        {
            deploymentIdArg,
            urlOption,
        };

        var parseResult = command.Parse(args);
        if (PrintErrors(parseResult, Usage))
        {
            return 1;
        }

        var deploymentId = PteDeploymentId.Parse(parseResult.GetRequiredValue(deploymentIdArg));
        var operation = await PteDeployment.GetOperationAsync(deploymentId, parseResult.GetRequiredValue(urlOption));

        Console.WriteLine(operation.Json);
        return ReportResult(operation);
    }

    /// <summary>
    /// Prints the error message of the operation, if there is one
    /// </summary>
    /// <returns>exit code for the status of the operation</returns>
    internal static int ReportResult(PteOperation operation)
    {
        if (!string.IsNullOrWhiteSpace(operation.ErrorMessage))
        {
            Console.Error.WriteLine(operation.ErrorMessage);
        }

        return operation switch
        {
            { Status: PteOperationStatus.Succeeded } => 0,
            { IsPending: true } => ExitCodePending,
            _ => ExitCodeNotDeployed,
        };
    }

    internal static bool PrintErrors(ParseResult parseResult, string usage)
    {
        if (parseResult.Errors.Count == 0)
        {
            return false;
        }

        foreach (var error in parseResult.Errors)
        {
            Console.Error.WriteLine(error.Message);
        }

        Console.Error.WriteLine();
        Console.Error.WriteLine(usage);
        return true;
    }
}
