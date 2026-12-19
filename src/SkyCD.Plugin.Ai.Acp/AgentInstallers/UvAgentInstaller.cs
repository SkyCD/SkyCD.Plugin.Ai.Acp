using SkyCD.Runtime.Environments.Providers.Python;
using IRuntimeManager = SkyCD.Runtime.Environments.Management.IRuntimeManager;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Sources;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Acp.AgentInstallers;

internal sealed class UvAgentInstaller(IRuntimeManager? runtimes)
{
    private static readonly Regex PackageSpec = new(@"\A(?<name>[a-zA-Z0-9][a-zA-Z0-9_.-]*)(?:(?:==|@)(?<version>[0-9][a-zA-Z0-9.+-]*))?\z");

    internal static bool Supports(string? package) => PackageSpec.IsMatch(package ?? string.Empty);

    internal async Task<string> InstallAsync(string? packageSpec, string directory,
        CancellationToken cancellationToken)
    {
        var match = PackageSpec.Match(packageSpec ?? string.Empty);
        if (!match.Success) throw new UnsupportedAgentInstallerException();
        var minimum = new Version(3, 10);
        if (runtimes is null) throw new RequiredRuntimeUnavailableException("Python", minimum);
        var python = await runtimes.ResolveRuntimePathAsync(typeof(PythonRuntimeProvider), minimum, cancellationToken)
            ?? throw new RequiredRuntimeUnavailableException("Python", minimum);
        var package = match.Groups["name"].Value;
        var scripts = Path.Combine(directory, "bin");
        var environment = new Dictionary<string, string?>
        {
            ["UV_TOOL_DIR"] = Path.Combine(directory, "tools"),
            ["UV_TOOL_BIN_DIR"] = scripts
        };
        var version = match.Groups["version"];
        var requirement = version.Success ? $"{package}=={version.Value}" : package;
        await InstallerProcess.RunAsync(runtimes, typeof(PythonRuntimeProvider), python, directory,
            ["tool", "install", "--", requirement], environment, cancellationToken);
        var executable = ExecutableSearch.FindExecutable(package, [scripts]);
        if (executable is null && Directory.Exists(scripts))
        {
            var candidates = Directory.EnumerateFiles(scripts).Where(ExecutableSearch.IsExecutable).Take(2).ToArray();
            if (candidates.Length == 1) executable = candidates[0];
        }
        if (executable is null) throw new AmbiguousUvAgentLaunchFileException();
        return Path.GetRelativePath(directory, executable);
    }
}
