using System;
using System.Collections.Immutable;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Dynamics.Nav.CodeAnalysis;
using Microsoft.Dynamics.Nav.Deployment;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Wraps one of the internal package downloaders of the deployment assembly
/// </summary>
public abstract class PackageDownloader
{
    private readonly object _downloader;
    private readonly MethodInfo _downloadPackagesMethod;

    protected PackageDownloader(string typeName, ConnectionOptions options, IEmitLogger logger)
    {
        var type = DeploymentAssembly.Assembly.GetType("Microsoft.Dynamics.Nav.Deployment.ReferenceDownloader." + typeName) ??
            throw new InvalidOperationException($"{typeName} type not found.");

        _downloadPackagesMethod = type.GetMethod("DownloadPackages") ??
            throw new InvalidOperationException("DownloadPackages method not found.");

        _downloader = Activator.CreateInstance(type, [options, logger]) ??
            throw new InvalidOperationException("Could not create downloader instance.");
    }

    public Task DownloadPackages(ImmutableArray<SymbolReferenceSpecification> references, string outputPath)
    {
        return (Task?)_downloadPackagesMethod.Invoke(_downloader, [references, outputPath])
            ?? throw new InvalidOperationException("Could not invoke DownloadPackages method.");
    }
}
