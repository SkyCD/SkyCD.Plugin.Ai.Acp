using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.Plugin.Ai.Description.Sources;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Description.PackageManagers;

internal sealed class UvPackageManager(string runtimeRoot, IHttpClient httpClient, IRuntimeManager? runtimes)
{
    private readonly UvRuntime runtime = new(httpClient);
    private static readonly Regex PackageSpec = new(@"\A(?<name>[a-zA-Z0-9][a-zA-Z0-9_.-]*)(?:(?:==|@)(?<version>[0-9][a-zA-Z0-9.+-]*))?\z");

    internal static bool Supports(string? package) => PackageSpec.IsMatch(package ?? string.Empty);

    internal async Task<string> InstallAsync(string? packageSpec, string directory,
        CancellationToken cancellationToken)
    {
        var match = PackageSpec.Match(packageSpec ?? string.Empty);
        if (!match.Success) throw new UnsupportedAgentInstallerException();
        string? python = null;
        string uv;
        IReadOnlyList<string> uvArgs;
        if (runtimes is null)
        {
            uv = await runtime.GetExecutableAsync(runtimeRoot, cancellationToken);
            uvArgs = ["--no-config"];
        }
        else
        {
            var minimum = new Version(3, 10);
            python = await runtimes.ResolveRuntimePathAsync(RuntimeKind.Python, minimum, cancellationToken)
                ?? throw new RequiredRuntimeUnavailableException("Python", minimum);
            uv = await runtimes.ResolveManagerPathAsync(RuntimeKind.Python, python, cancellationToken)
                ?? throw new RequiredRuntimeUnavailableException("Python with uv", minimum);
            uvArgs = await runtimes.ResolveManagerArgsAsync(RuntimeKind.Python, python, cancellationToken)
                ?? throw new RequiredRuntimeUnavailableException("Python with uv", minimum);
        }

        var package = match.Groups["name"].Value;
        var scripts = Path.Combine(directory, "bin");
        var start = new ProcessStartInfo(uv) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = directory };
        start.Environment["UV_PYTHON_INSTALL_DIR"] = Path.Combine(runtimeRoot, "python");
        start.Environment["UV_PYTHON_INSTALL_BIN"] = "false";
        start.Environment["UV_PYTHON_NO_REGISTRY"] = "true";
        start.Environment["UV_MANAGED_PYTHON"] = "true";
        start.Environment.Remove("UV_NO_MANAGED_PYTHON");
        start.Environment["UV_PYTHON_DOWNLOADS"] = "automatic";
        start.Environment["UV_CACHE_DIR"] = Path.Combine(runtimeRoot, "cache");
        if (python is not null)
        {
            start.Environment["UV_PYTHON"] = python;
            start.Environment["UV_PYTHON_DOWNLOADS"] = "never";
            start.Environment.Remove("UV_MANAGED_PYTHON");
        }
        start.Environment["UV_TOOL_DIR"] = Path.Combine(directory, "tools");
        start.Environment["UV_TOOL_BIN_DIR"] = scripts;
        var version = match.Groups["version"];
        var requirement = version.Success ? $"{package}=={version.Value}" : package;
        foreach (var argument in uvArgs) start.ArgumentList.Add(argument);
        foreach (var argument in new[] { "tool", "install", "--", requirement })
            start.ArgumentList.Add(argument);
        await InstallerProcess.RunAsync(start, "uv", cancellationToken);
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
