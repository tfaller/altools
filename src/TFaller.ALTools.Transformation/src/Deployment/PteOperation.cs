using System;

namespace TFaller.ALTools.Transformation.Deployment;

public enum PteDeploymentSchedule
{
    Immediate,
    UpdateWindow,
    NextMinorUpdate,
    NextMajorUpdate,
}

public enum PteSyncMode
{
    Add,
    ForceSync,
}

public enum PteOperationStatus
{
    Scheduled,
    Running,
    Succeeded,
    Failed,
    Canceled,
    Skipped,
}

/// <summary>
/// Options which are not set are not sent, so that the defaults of the API apply
/// </summary>
public sealed record PteInstallOptions
{
    public PteDeploymentSchedule? Schedule { get; init; }
    public PteSyncMode? SyncMode { get; init; }
    public string? Language { get; init; }
    public bool AcceptIsvEula { get; init; }
    public bool InstallDependencies { get; init; }
}

/// <summary>
/// Both ids are required to find the operation of a deployment again
/// </summary>
public sealed record PteDeploymentId(Guid AppId, Guid OperationId)
{
    public static PteDeploymentId Parse(string value)
    {
        var parts = value.Trim().Split('/');
        return parts.Length == 2 && Guid.TryParse(parts[0], out var appId) && Guid.TryParse(parts[1], out var operationId)
            ? new PteDeploymentId(appId, operationId)
            : throw new ArgumentException($"Invalid deployment id '{value}', must have the format <app-id>/<operation-id>");
    }

    public override string ToString() => $"{AppId}/{OperationId}";
}

/// <param name="Json">The unmodified response of the API, contains further details of the operation</param>
public sealed record PteOperation(PteDeploymentId DeploymentId, PteOperationStatus Status, string? ErrorMessage, string Json)
{
    public bool IsPending => Status is PteOperationStatus.Scheduled or PteOperationStatus.Running;
}
