using Microsoft.Dynamics.Nav.Deployment;

namespace TFaller.ALTools.Transformation.Deployment;

/// <summary>
/// Downloads packages from the development endpoint, available for OnPrem servers and cloud sandboxes
/// </summary>
public class NavDevServerPackageDownloader(ConnectionOptions options, IEmitLogger logger)
    : PackageDownloader("NavDevServerPackageDownloader", options, logger);
