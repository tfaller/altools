using Microsoft.Dynamics.Nav.Deployment;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Downloads packages from the snapshot debugger endpoint.
/// Cloud production environments do not offer the development endpoint.
/// </summary>
public class NavProductionServerPackageDownloader(ConnectionOptions options, IEmitLogger logger)
    : PackageDownloader("NavProductionServerPackageDownloader", options, logger);
