using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.Plugin.Ai.Description.Sources;
using SkyCD.Plugin.Ai.Description.Models;
using SkyCD.Plugin.Ai.Description.PackageManagers;

namespace SkyCD.Plugin.Ai.Description;

public sealed partial class AiDescriptionPlugin
{
    public async Task RefreshRegistryAsync(CancellationToken cancellationToken)
    {
        using var headersDeadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        headersDeadline.CancelAfter(TimeSpan.FromSeconds(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, AcpAgentRegistry.OfficialIndexUrl);
        using var response = await httpClient.SendAsync(request, headersDeadline.Token);
        response.EnsureSuccessStatusCode();

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        using var download = new MemoryStream();
        try
        {
            await using var source = await response.Content.ReadAsStreamAsync(deadline.Token);
            var buffer = new byte[8192];
            int count;
            while ((count = await source.ReadAsync(buffer, deadline.Token)) > 0)
            {
                if (download.Length + count > AcpAgentRegistry.MaximumBytes)
                    throw new RegistryDownloadTooLargeException();
                download.Write(buffer, 0, count);
            }
        }
        catch (IOException exception)
        {
            throw new RegistryDownloadReadFailureException(exception);
        }

        var content = download.GetBuffer().AsMemory(0, (int)download.Length);
        var registry = AcpAgentRegistry.Parse(content);
        if (registry.Agents.Count == 0)
            throw new EmptyAgentRegistryException();
        deadline.Token.ThrowIfCancellationRequested();
        registryCache.Save(content.Span);

        try
        {
            await RefreshAgentIconsAsync(registry, dataDirectory, cancellationToken);
        }
        catch (Exception exception) when ((exception is IOException or UnauthorizedAccessException) &&
            !cancellationToken.IsCancellationRequested)
        {
            // The registry is already cached. Unavailable icons fall back to agent card initials.
        }
    }

    public AcpAgentSettings GetAgentSettings()
    {
        var options = ReadAgentSettings();
        var directory = dataDirectory;
        List<AcpAgentChoice> agents = [];
        string? status = null;
        var localDirectory = Path.Combine(directory, "acp-agents");
        try
        {
            var searchDirectories = new[] { localDirectory }
                .Concat((System.Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
                .Where(Path.IsPathFullyQualified)
                .ToArray();
            foreach (var agent in registryCache.Load().Agents)
            {
                var executable = ExecutableSearch.FindExecutable(agent.BinaryCommand, searchDirectories);
                var npmChoice = executable is null ? NpmPackageManager.FindInstalledAgent(agent, searchDirectories) : null;
                var launch = ReadManagedLaunch(localDirectory, agent.Id);
                var choice = (launch is null ? null : ResolveManagedAgent(agent.Id, agent.Name, localDirectory, launch)) ?? npmChoice ??
                    new AcpAgentChoice(agent.Name, executable, agent.BinaryArguments);
                agents.Add(WithRegistryDetails(choice, agent) with { IconPaths = ReadAgentIcon(agent, directory) });
            }
        }
        catch (AcpRegistryException exception)
        {
            status = DescribeFailure(exception);
        }

        if (Directory.Exists(localDirectory))
        {
            foreach (var receipt in Directory.EnumerateFiles(localDirectory, "*.json"))
            {
                if (ReadUnlistedManagedAgent(receipt, localDirectory) is { } managed &&
                    !agents.Any(agent => agent.RegistryId == managed.RegistryId)) agents.Add(managed);
            }
            foreach (var executable in Directory.EnumerateFiles(localDirectory).Where(ExecutableSearch.IsExecutable))
            {
                if (agents.Any(agent => SameExecutable(agent.Executable, executable))) continue;
                agents.Add(new AcpAgentChoice(Path.GetFileName(executable), executable, []));
            }
        }

        AcpAgentChoice? selected = null;
        if (!string.IsNullOrWhiteSpace(options.Executable))
        {
            selected = agents.FirstOrDefault(agent => SameExecutable(agent.Executable, options.Executable)
                && agent.Arguments.SequenceEqual(options.Arguments));
            if (selected is null)
            {
                var installed = Path.IsPathFullyQualified(options.Executable) && File.Exists(options.Executable);
                selected = new AcpAgentChoice(Path.GetFileName(options.Executable), installed ? options.Executable : null, options.Arguments);
                agents.Insert(0, selected);
            }
        }

        return new AcpAgentSettings(agents, selected, status) { IsGenerationEnabled = options.Enabled };
    }

    public void SaveAgentSettings(AcpAgentChoice agent, bool activate = false)
    {
        lock (settingsLock)
        {
            var options = ReadAgentSettings();
            if (agent.Executable is { } executable)
            {
                if (!Path.IsPathFullyQualified(executable) || !File.Exists(executable))
                    throw new AcpExecutableNotSelectedException();
                if (!SameExecutable(executable, options.Executable) || !agent.Arguments.SequenceEqual(options.Arguments)
                    || !string.Equals(agent.Name, options.AgentName, StringComparison.Ordinal)
                    || !string.Equals(agent.RegistryId, options.RegistryId, StringComparison.Ordinal))
                {
                    if (!ExecutableSearch.IsExecutable(executable))
                        throw new AcpFileNotExecutableException();
                    options = options with
                    {
                        AgentName = agent.Name,
                        RegistryId = agent.RegistryId,
                        Executable = executable,
                        Arguments = agent.Arguments,
                        Environment = new Dictionary<string, string>(),
                        AuthMethodId = null,
                        Model = null,
                        ProcessingDestination = "unknown"
                    };
                }
            }
            else
            {
                throw new AcpExecutableNotSelectedException();
            }

            if (activate) options = options with { Enabled = true };
            options.ValidateSettings();
            WriteAgentSettings(options);
        }
    }

    private void WriteAgentSettings(DescriptionAgentOptions options) => settingsStore.Save(options);

    private DescriptionAgentOptions ReadAgentSettings() => settingsStore.Load() ?? new DescriptionAgentOptions();

    private static bool SameExecutable(string? first, string second) => string.Equals(first, second,
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
