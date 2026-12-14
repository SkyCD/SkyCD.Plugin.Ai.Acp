using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Services;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.Plugin.Ai.Description.Models;
using SkyCD.Plugin.Ai.Description.AgentInstallers;
using SkyCD.Plugin.Ai.Description.Sources;

namespace SkyCD.Plugin.Ai.Description;

public sealed partial class AiDescriptionPlugin
{
    private sealed record ManagedLaunch(string Directory, string EntryPoint, bool UsesNode, IReadOnlyList<string> Arguments)
    {
        public string? Version { get; init; }
        public string? NodePath { get; init; }
        public string? RegistryId { get; init; }
        public string? Name { get; init; }
    }

    private static AcpAgentChoice WithRegistryDetails(AcpAgentChoice choice, AcpRegistryAgent agent) => choice with
    {
        RegistryId = agent.Id,
        RegistryVersion = agent.Version,
        Description = agent.Description,
        ExpectedExecutable = NativeFileName(agent.BinaryCommand),
        CanInstall = !choice.IsInstalled && !choice.IsManaged && HasInstaller(agent),
        CanUpdate = choice.IsManaged && HasInstaller(agent) && IsNewerVersion(agent.Version, choice.InstalledVersion)
    };

    private static bool HasInstaller(AcpRegistryAgent agent) => GetNativeUri(agent) is not null ||
        NpmAgentInstaller.Supports(agent.NpmPackage) || UvAgentInstaller.Supports(agent.UvPackage);

    private static bool IsNewerVersion(string incoming, string? installed)
    {
        if (string.Equals(incoming, installed, StringComparison.OrdinalIgnoreCase)) return false;
        return !Version.TryParse(incoming, out var newVersion) || !Version.TryParse(installed, out var oldVersion) || newVersion > oldVersion;
    }

    public Task<AcpAgentChoice> InstallAgentAsync(string registryId, CancellationToken cancellationToken)
        => InstallOrUpdateAgentAsync(registryId, update: false, cancellationToken);

    public Task<AcpAgentChoice> UpdateAgentAsync(string registryId, CancellationToken cancellationToken)
        => InstallOrUpdateAgentAsync(registryId, update: true, cancellationToken);

    private async Task<AcpAgentChoice> InstallOrUpdateAgentAsync(string registryId, bool update, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await installGate.WaitAsync(cancellationToken);
        try
        {
            return await InstallAgentCoreAsync(registryId, update, cancellationToken);
        }
        finally
        {
            installGate.Release();
        }
    }

    private async Task<AcpAgentChoice> InstallAgentCoreAsync(string registryId, bool update, CancellationToken cancellationToken)
    {
        var directory = dataDirectory;
        var agent = registrySource.FindAgent(registryId)
            ?? throw new AgentRemovedFromRegistryException();
        var local = Path.Combine(directory, "acp-agents");
        var previous = ReadManagedLaunch(local, agent.Id);
        if (update && previous is null) throw new UnmanagedDescriptionAgentException();
        if (previous is not null && (!update || !IsNewerVersion(agent.Version, previous.Version)) &&
            ResolveManagedAgent(agent.Id, agent.Name, local, previous) is { IsInstalled: true } existing)
            return WithRegistryDetails(existing, agent);

        var name = Guid.NewGuid().ToString("N");
        var installedDirectory = Path.Combine(local, name);
        var receipt = ReceiptPath(local, agent.Id);
        var temporaryReceipt = receipt + "." + name + ".tmp";
        Directory.CreateDirectory(installedDirectory);
        var committed = false;
        try
        {
            var launch = await InstallAgentPayloadAsync(agent, installedDirectory, name, cancellationToken);
            launch = launch with { Version = agent.Version, RegistryId = agent.Id, Name = agent.Name };
            var choice = ResolveManagedAgent(agent.Id, agent.Name, local, launch);
            if (!choice.IsInstalled) throw new MissingInstalledAgentLaunchFileException();
            await File.WriteAllTextAsync(temporaryReceipt, JsonSerializer.Serialize(launch), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            lock (settingsLock)
            {
                var options = previous is not null ? ReadAgentSettings() : null;
                var migrate = previous is not null && options is not null && UsesManagedLaunch(options, local, previous);
                if (migrate)
                {
                    var arguments = previous!.UsesNode ? options!.Arguments.Skip(1) : options!.Arguments;
                    if (arguments.SequenceEqual(previous.Arguments)) arguments = launch.Arguments;
                    if (launch.UsesNode) arguments = [choice.Arguments[0], .. arguments];
                    WriteAgentSettings(options! with { Executable = choice.Executable!, Arguments = arguments.ToArray() });
                }
                try
                {
                    File.Move(temporaryReceipt, receipt, overwrite: true);
                }
                catch
                {
                    if (migrate) WriteAgentSettings(options!);
                    throw;
                }
            }
            committed = true;
            if (previous is not null) AgentInstallationDirectory.TryDeleteInstallDirectory(ManagedDirectory(local, previous));
            return WithRegistryDetails(choice, agent);
        }
        finally
        {
            File.Delete(temporaryReceipt);
            if (!committed) Directory.Delete(installedDirectory, recursive: true);
        }
    }

    private static ManagedLaunch? ReadManagedLaunch(string directory, string registryId)
    {
        try
        {
            var receipt = new FileInfo(ReceiptPath(directory, registryId));
            if (!receipt.Exists || receipt.Length > 64 * 1024) return null;
            var launch = JsonSerializer.Deserialize<ManagedLaunch>(File.ReadAllText(receipt.FullName));
            if (launch is null || launch.Arguments is null || string.IsNullOrWhiteSpace(launch.EntryPoint) ||
                (launch.RegistryId is not null && launch.RegistryId != registryId)) return null;
            _ = AgentInstallationDirectory.SafeChildPath(ManagedDirectory(directory, launch), launch.EntryPoint);
            return launch;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or DescriptionAgentException)
        {
            return null;
        }
    }

    public void UninstallAgent(string registryId)
    {
        lock (settingsLock)
        {
            var local = Path.Combine(dataDirectory, "acp-agents");
            var launch = ReadManagedLaunch(local, registryId)
                ?? throw new UnmanagedDescriptionAgentException();
            var installed = ManagedDirectory(local, launch);
            var retired = Path.Combine(local, ".retired-" + Guid.NewGuid().ToString("N"));
            var options = ReadAgentSettings();
            var selected = UsesManagedLaunch(options, local, launch);
            var moved = Directory.Exists(installed);
            if (moved) Directory.Move(installed, retired);
            var cleared = false;
            try
            {
                if (selected)
                {
                    WriteAgentSettings(options with
                    {
                        Enabled = false,
                        Executable = string.Empty,
                        Arguments = [],
                        Environment = new Dictionary<string, string>(),
                        AuthMethodId = null,
                        Model = null,
                        ProcessingDestination = "unknown"
                    });
                    cleared = true;
                }
                File.Delete(ReceiptPath(local, registryId));
            }
            catch
            {
                if (moved) Directory.Move(retired, installed);
                if (cleared) WriteAgentSettings(options);
                throw;
            }
            if (moved) AgentInstallationDirectory.TryDeleteInstallDirectory(retired);
        }
    }

    private static string ManagedDirectory(string root, ManagedLaunch launch)
    {
        if (!Guid.TryParseExact(launch.Directory, "N", out _))
            throw new InvalidManagedInstallRecordException();
        var directory = Path.Combine(root, launch.Directory);
        if (File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint) ||
            (Directory.Exists(directory) && File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)))
            throw new ManagedInstallFolderRedirectException();
        return directory;
    }

    private static bool UsesManagedLaunch(DescriptionAgentOptions options, string root, ManagedLaunch launch)
    {
        var entryPoint = AgentInstallationDirectory.SafeChildPath(ManagedDirectory(root, launch), launch.EntryPoint);
        return launch.UsesNode
            ? options.Arguments.Count > 0 && SameExecutable(options.Arguments[0], entryPoint)
            : SameExecutable(options.Executable, entryPoint);
    }

    private static AcpAgentChoice? ReadUnlistedManagedAgent(string receipt, string directory)
    {
        try
        {
            if (new FileInfo(receipt).Length > 64 * 1024) return null;
            var launch = JsonSerializer.Deserialize<ManagedLaunch>(File.ReadAllText(receipt));
            if (launch is not { RegistryId: { } id, Name: { } name, Arguments: not null } ||
                string.IsNullOrWhiteSpace(launch.EntryPoint) ||
                !SameExecutable(receipt, ReceiptPath(directory, id))) return null;
            return ResolveManagedAgent(id, name, directory, launch);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or
            ArgumentException or DescriptionAgentException)
        {
            return null;
        }
    }

    private static AcpAgentChoice ResolveManagedAgent(string registryId, string name, string directory, ManagedLaunch launch)
    {
        var entryPoint = AgentInstallationDirectory.SafeChildPath(ManagedDirectory(directory, launch), launch.EntryPoint);
        var executable = File.Exists(entryPoint)
            ? launch.UsesNode ? ResolveManagedNode(launch.NodePath) : ExecutableSearch.IsExecutable(entryPoint) ? entryPoint : null
            : null;
        return new AcpAgentChoice(name, executable, launch.UsesNode ? [entryPoint, .. launch.Arguments] : launch.Arguments)
        {
            IsManaged = true,
            RegistryId = registryId,
            InstalledVersion = launch.Version
        };
    }

    private static string? ResolveManagedNode(string? path) =>
        path is not null && Path.IsPathFullyQualified(path) && ExecutableSearch.IsExecutable(path)
            ? path
            : NpmAgentInstaller.FindNodeExecutable(ExecutableSearch.SystemSearchDirectories());

    private static string ReceiptPath(string directory, string id) => Path.Combine(directory,
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id))) + ".json");

    private static string? NativeFileName(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var name = command.Replace('\\', '/').Split('/')[^1];
        return name.Length == 0 || (OperatingSystem.IsWindows() && !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            ? null : name;
    }

    private static Uri? GetNativeUri(AcpRegistryAgent agent) => NativeFileName(agent.BinaryCommand) is not null &&
        Uri.TryCreate(agent.BinaryArchive, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(uri.UserInfo) ? uri : null;

    private async Task<ManagedLaunch> InstallAgentPayloadAsync(AcpRegistryAgent agent, string directory,
        string name, CancellationToken cancellationToken)
    {
        if (GetNativeUri(agent) is { } uri)
        {
            var executable = await AgentExecutableArchive.DownloadAsync(httpClient, uri, agent.BinaryChecksum,
                agent.BinaryCommand!, directory, cancellationToken);
            return new ManagedLaunch(name, Path.GetRelativePath(directory, executable), false, agent.BinaryArguments);
        }

        if (NpmAgentInstaller.Supports(agent.NpmPackage))
        {
            var minimum = new Version(22, 0);
            if (runtimes is null) throw new RequiredRuntimeUnavailableException("Node.js", minimum);
            var node = await runtimes.ResolveRuntimePathAsync(RuntimeKind.NodeJs, minimum, cancellationToken)
                ?? throw new RequiredRuntimeUnavailableException("Node.js", minimum);
            var npmArgs = await runtimes.ResolveManagerArgsAsync(RuntimeKind.NodeJs, node, cancellationToken)
                ?? throw new RequiredRuntimeUnavailableException("Node.js with npm", minimum);
            var script = await NpmAgentInstaller.InstallAsync(agent.NpmPackage, directory, cancellationToken, node, npmArgs);
            return new ManagedLaunch(name, script, true, agent.NpmArguments) { NodePath = node };
        }

        var launcher = await uvAgentInstaller.InstallAsync(agent.UvPackage, directory, cancellationToken);
        return new ManagedLaunch(name, launcher, false, agent.UvArguments);
    }
}
