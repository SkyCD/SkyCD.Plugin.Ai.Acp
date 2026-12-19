using System;
using SkyCD.Runtime.Environments.Providers.NodeJs;
using IRuntimeManager = SkyCD.Runtime.Environments.Management.IRuntimeManager;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Acp.AgentInstallers;

internal static class InstallerProcess
{
    internal static async Task RunAsync(IRuntimeManager runtimes, Type providerType, string runtimePath, string directory,
        IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?>? environment, CancellationToken cancellationToken)
    {
        var installer = providerType == typeof(NodeJsRuntimeProvider) ? "npm" : "uv";
        var exitCode = await runtimes.RunManagerAsync(providerType, runtimePath, arguments, directory, environment, cancellationToken)
            ?? throw new AgentInstallerStartFailureException(installer);
        if (exitCode != 0) throw new AgentInstallerExitFailureException(installer, exitCode);
    }
}
