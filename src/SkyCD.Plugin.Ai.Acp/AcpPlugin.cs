using SkyCD.SDK.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text;
using System.Xml.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Capabilities.ArtificialIntelligence;
using SkyCD.SDK.Capabilities.Logging;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Capabilities.Storage;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.AgentInstallers;
using SkyCD.Plugin.Ai.Acp.Sources;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.Ai.Acp;

public sealed partial class AcpPlugin : IPluginConfigurationCapability, IArtifactIntelligentServicesProvider
{
    private const string SettingsCollectionName = "acp-description-settings";

    public static readonly string PluginVersion = typeof(AcpPlugin).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+', 2)[0];
    private readonly string dataDirectory;
    private readonly IHttpClient httpClient;
    private readonly UvAgentInstaller uvAgentInstaller;
    private readonly IRuntimeManager? runtimes;
    private readonly object settingsLock = new();
    private readonly SemaphoreSlim installGate = new(1, 1);
    private readonly IDescriptionSettingsStore settingsStore;
    private readonly AcpRegistrySource registrySource;
    private readonly AcpService service;

    private readonly ITranslationProvider? translations;

    public AcpPlugin(IPluginDatabaseService settingsStorage, ILogger logger, IHttpClient httpClient,
        IRuntimeManager runtimes, ITranslationProvider? translations = null) : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyCD", "ai-descriptions.json"),
        httpClient, settingsStorage, logger, translations, runtimes ?? throw new ArgumentNullException(nameof(runtimes)))
    {
    }

    internal AcpPlugin(string configurationPath,
        IHttpClient httpClient,
        IPluginDatabaseService settingsStorage, ILogger? logger = null, ITranslationProvider? translations = null,
        IRuntimeManager? runtimes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(settingsStorage);

        dataDirectory = Path.GetDirectoryName(Path.GetFullPath(configurationPath))!;
        var appStore = new AppStorageDescriptionSettingsStore(settingsStorage.OpenCollection(SettingsCollectionName));
        TryMigrateLegacySettings(configurationPath, appStore);
        settingsStore = appStore;
        registrySource = new AcpRegistrySource(httpClient, settingsStorage, dataDirectory);
        this.httpClient = httpClient;
        this.runtimes = runtimes;
        uvAgentInstaller = new UvAgentInstaller(runtimes);
        service = new AcpService(logger);
        this.translations = translations;
    }

    internal string DescribeFailure(Exception exception)
    {
        if (translations is null)
        {
            return exception.Message;
        }

        return translations.FindExceptionTranslation(exception) ?? exception.Message;
    }

    private static void TryMigrateLegacySettings(string configurationPath, AppStorageDescriptionSettingsStore appStore)
    {
        try
        {
            if (appStore.HasSettings()) return;
            if (new FileDescriptionSettingsStore(configurationPath).Load() is { } legacy) appStore.Save(legacy);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or DescriptionAgentException or JsonException)
        {
            // Migration is best effort: the host store stays usable and the legacy file is left in place.
        }
    }

    public IReadOnlyList<IArtificialIntelligenceService> AvailableAIServiceProviders
    {
        get
        {
            DescriptionAgentOptions options;
            try
            {
                options = settingsStore.Load() ?? throw new MissingDescriptionConfigurationException();
                options.Validate();
            }
            catch (Exception exception) when (exception is DescriptionAgentException or JsonException
                or IOException or UnauthorizedAccessException)
            {
                return [];
            }

            var icon = ResolveAgentIcon(options);
            return [new ConfiguredAcpService(this, ServiceId(Path.GetFileName(options.Executable), options.Model),
                $"{ResolveAgentDisplayName(options)} · ACP", options.Model ?? string.Empty,
                options.ProcessingDestination, icon)];
        }
    }

    private async Task<AIResponse> AskAsync(string id, string text, string? instructions, AttachedFile[]? files,
        CancellationToken cancellationToken)
    {
        try
        {
            var options = await LoadOptionsAsync(cancellationToken);
            if (id != ServiceId(Path.GetFileName(options.Executable), options.Model))
                throw new GenerationAgentNotConfiguredException();

            return new AIResponse(await service.AskAsync(options, text, instructions, files, cancellationToken));
        }
        catch (DescriptionAgentException exception)
        {
            throw AiTextFailures.FromAgentError(exception);
        }
    }

    private sealed class ConfiguredAcpService(AcpPlugin plugin, string id, string name, string model,
        string processingDestination, byte[] icon) : IArtificialIntelligenceService
    {
        public string Id => id;
        public string Name => name;
        public string Model => model;
        public AIReasoningLevel Reasoning => AIReasoningLevel.None;
        public bool? IsThinking => null;
        public long ContextWindow => 0;
        public byte[] Icon => icon;
        public string ProcessingDestination => processingDestination;
        public IReadOnlyList<string> AttachmentMediaTypes { get; } = Array.AsReadOnly(new[] { "image/*", "audio/*" });

        public Task<AIResponse> AskAsync(string text, string? instructions = null, AttachedFile[]? files = null,
            CancellationToken cancellationToken = default) =>
            plugin.AskAsync(Id, text, instructions, files, cancellationToken);
    }

    private static string ResolveAgentDisplayName(DescriptionAgentOptions options) =>
        string.IsNullOrWhiteSpace(options.AgentName)
            ? string.IsNullOrWhiteSpace(options.Executable) ? "ACP agent" : Path.GetFileName(options.Executable)
            : options.AgentName;

    private byte[] ResolveAgentIcon(DescriptionAgentOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.RegistryId))
        {
            return [];
        }

        try
        {
            var agent = registrySource.FindAgent(options.RegistryId);
            if (agent is null)
            {
                return [];
            }

            var paths = ReadAgentIcon(agent, dataDirectory);
            return paths.Count == 0 ? [] : Encoding.UTF8.GetBytes(
                new XElement("svg", paths.Select(path => new XElement("path", new XAttribute("d", path))))
                    .ToString(SaveOptions.DisableFormatting));
        }
        catch (Exception exception) when (exception is AcpRegistryException or IOException
            or UnauthorizedAccessException)
        {
            // A missing or unreadable registry cache keeps the neutral glyph.
            return [];
        }
    }

    private static string ServiceId(string provider, string? model) => model is null ? provider : provider + ":" + model;

    private async Task<DescriptionAgentOptions> LoadOptionsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = settingsStore.Load() ?? throw new MissingDescriptionConfigurationException();
        options = await WithPreferredNodeAsync(options, cancellationToken);
        options.Validate();
        return options;
    }

    private async Task<DescriptionAgentOptions> WithPreferredNodeAsync(DescriptionAgentOptions options,
        CancellationToken cancellationToken)
    {
        if (runtimes is null || !options.Enabled || options.Arguments.Count == 0 ||
            !string.Equals(Path.GetFileNameWithoutExtension(options.Executable), "node", StringComparison.OrdinalIgnoreCase))
            return options;

        var entryPoint = options.Arguments[0];
        var agentsFolder = Path.Combine(dataDirectory, "acp-agents") + Path.DirectorySeparatorChar;
        if (!Path.IsPathFullyQualified(entryPoint) ||
            !Path.GetFullPath(entryPoint).StartsWith(agentsFolder, StringComparison.Ordinal) || !File.Exists(entryPoint))
            return options;

        var minimum = new Version(22, 0);
        var node = await runtimes.ResolveRuntimePathAsync(RuntimeKind.NodeJs, minimum, cancellationToken)
            ?? throw new RequiredRuntimeUnavailableException("Node.js", minimum);
        return options with { Executable = node };
    }
}
