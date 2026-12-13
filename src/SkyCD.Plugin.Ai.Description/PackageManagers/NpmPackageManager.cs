using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.Plugin.Ai.Description.Sources;
using SkyCD.Plugin.Ai.Description.Models;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Description.PackageManagers;

internal static class NpmPackageManager
{
    private static readonly Regex PackageSpec = new(@"\A(?<name>(?:@[a-z0-9_.-]+/)?[a-z0-9][a-z0-9_.-]*)(?:@[0-9][a-zA-Z0-9.+-]*)?\z");

    internal static bool Supports(string? package) => PackageSpec.IsMatch(package ?? string.Empty);

    internal static string? FindNodeExecutable(string[]? searchDirectories = null) =>
        ExecutableSearch.FindExecutable("node", searchDirectories ?? ExecutableSearch.SystemSearchDirectories());

    internal static async Task<string> InstallAsync(string? packageSpec, string directory,
        CancellationToken cancellationToken, RuntimeInstallation? runtime = null)
    {
        var package = packageSpec ?? string.Empty;
        var match = PackageSpec.Match(package);
        if (!match.Success) throw new UnsupportedAgentInstallerException();
        var search = ExecutableSearch.SystemSearchDirectories();
        var node = runtime?.ExecutablePath ?? FindNodeExecutable(search) ?? throw new MissingNpmInstallerException();
        var npm = runtime?.PackageManagerPath ?? (OperatingSystem.IsWindows() ? node : ExecutableSearch.FindExecutable("npm", search));
        if (npm is null) throw new MissingNpmInstallerException();
        var start = new ProcessStartInfo(npm) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = directory };
        start.Environment["PATH"] = Path.GetDirectoryName(node) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        if (runtime is not null)
        {
            foreach (var argument in runtime.PackageManagerArguments) start.ArgumentList.Add(argument);
        }
        else if (OperatingSystem.IsWindows())
        {
            var npmScript = Path.Combine(Path.GetDirectoryName(node)!, "node_modules", "npm", "bin", "npm-cli.js");
            if (!File.Exists(npmScript)) throw new MissingNpmInstallerException();
            start.ArgumentList.Add(npmScript);
        }
        foreach (var argument in new[] { "install", "--prefix", directory, "--no-audit", "--no-fund", "--", package })
            start.ArgumentList.Add(argument);
        await InstallerProcess.RunAsync(start, "npm", cancellationToken);
        var packageName = match.Groups["name"].Value;
        var root = Path.GetFullPath(Path.Combine(directory, "node_modules", packageName));
        var script = FindPackageScript(root, packageName, packageName.Split('/')[^1]);
        if (script is null || !IsJavaScriptLauncher(script))
            throw new MissingNpmAgentLaunchScriptException();
        return Path.GetRelativePath(directory, script);
    }

    internal static AcpAgentChoice? FindInstalledAgent(AcpRegistryAgent agent, string[] searchDirectories)
    {
        if (agent.NpmPackage is not { } package) return null;
        var versionAt = package.IndexOf('@', 1);
        if (versionAt >= 0) package = package[..versionAt];
        var segments = package.Split('/');
        if (segments.Length != (package.StartsWith('@') ? 2 : 1) || segments.Any(segment =>
            segment.TrimStart('@') is "" or "." or ".." ||
            segment.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_' or '.' or '@'))))
            return null;

        var node = FindNodeExecutable(searchDirectories);
        if (node is null) return null;
        foreach (var directory in searchDirectories)
        {
            var modules = OperatingSystem.IsWindows()
                ? Path.Combine(directory, "node_modules")
                : Path.Combine(directory, "..", "lib", "node_modules");
            var root = Path.GetFullPath(Path.Combine(modules, package));
            var script = FindPackageScript(root, package, segments[^1]);
            if (script is not null && IsJavaScriptLauncher(script))
                return new AcpAgentChoice(agent.Name, node, [script, .. agent.NpmArguments]);
        }

        return null;
    }

    private static bool IsJavaScriptLauncher(string path)
    {
        var extension = Path.GetExtension(path);
        return extension is ".js" or ".cjs" or ".mjs";
    }

    private static string? FindPackageScript(string root, string package, string command)
    {
        try
        {
            var manifest = new FileInfo(Path.Combine(root, "package.json"));
            if (!manifest.Exists || manifest.Length > 256 * 1024) return null;
            using var document = JsonDocument.Parse(File.ReadAllBytes(manifest.FullName));
            var metadata = document.RootElement;
            if (metadata.ValueKind != JsonValueKind.Object || !metadata.TryGetProperty("name", out var name) ||
                name.ValueKind != JsonValueKind.String || name.GetString() != package ||
                !metadata.TryGetProperty("bin", out var bin)) return null;

            if (bin.ValueKind == JsonValueKind.Object)
            {
                var commands = bin.EnumerateObject().ToArray();
                if (commands.Length == 1) bin = commands[0].Value;
                else if (bin.TryGetProperty(command, out var matchingCommand)) bin = matchingCommand;
                else return null;
            }

            if (bin.ValueKind != JsonValueKind.String || bin.GetString() is not { Length: > 0 } relative ||
                Path.IsPathRooted(relative)) return null;
            var script = Path.GetFullPath(relative, root);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return script.StartsWith(root + Path.DirectorySeparatorChar, comparison) && File.Exists(script) ? script : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return null;
        }
    }
}
