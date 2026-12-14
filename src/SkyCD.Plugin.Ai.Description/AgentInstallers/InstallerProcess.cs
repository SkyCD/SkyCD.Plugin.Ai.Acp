using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Description.AgentInstallers;

internal static class InstallerProcess
{
    internal static async Task RunAsync(IRuntimeManager runtimes, RuntimeKind kind, string runtimePath, string directory,
        IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?>? environment, CancellationToken cancellationToken)
    {
        var installer = kind == RuntimeKind.NodeJs ? "npm" : "uv";
        var exitCode = await runtimes.RunManagerAsync(kind, runtimePath, arguments, directory, environment, cancellationToken)
            ?? throw new AgentInstallerStartFailureException(installer);
        if (exitCode != 0) throw new AgentInstallerExitFailureException(installer, exitCode);
    }
}
