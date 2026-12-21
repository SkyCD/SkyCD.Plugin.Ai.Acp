using SkyCD.Runtime.Environments.Providers.NodeJs;
using SkyCD.Runtime.Environments.Management;
using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Networking;
using SkyCD.SDK.UI;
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
using SkyCD.SDK.UI.Configuration;
using SkyCD.SDK.ArtificialIntelligence;
using SkyCD.SDK.ArtificialIntelligence.Models;
using Microsoft.Extensions.Logging;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.AgentInstallers;
using SkyCD.Plugin.Ai.Acp.Sources;

namespace SkyCD.Plugin.Ai.Acp;

public sealed partial class AcpPlugin : IPluginConfigurationCapability, IArtifactIntelligentServicesProviderCapability
{
    private const string SettingsCollectionName = "acp-description-settings";

    public static readonly string PluginVersion = typeof(AcpPlugin).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+', 2)[0];
    private readonly string dataDirectory;
    private readonly IHttpClientService httpClient;
    private readonly UvAgentInstaller uvAgentInstaller;
    private readonly IRuntimeManager? runtimes;
    private readonly object settingsLock = new();
    private readonly SemaphoreSlim installGate = new(1, 1);
    private readonly IDescriptionSettingsStore settingsStore;
    private readonly AcpRegistrySource registrySource;
    private readonly AcpService service;
    private readonly bool discoverVariants;

    private readonly ITranslationService? translations;

    public AcpPlugin(IPluginDatabaseService settingsStorage, ILogger logger, IHttpClientService httpClient,
        IRuntimeManager runtimes, ITranslationService? translations = null, IUserInterfaceService? userInterface = null) : this(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyCD"),
        httpClient, settingsStorage, logger, translations, runtimes ?? throw new ArgumentNullException(nameof(runtimes)), userInterface: userInterface)
    {
    }

    internal AcpPlugin(string dataDirectory,
        IHttpClientService httpClient,
        IPluginDatabaseService settingsStorage, ILogger? logger = null, ITranslationService? translations = null,
        IRuntimeManager? runtimes = null, bool discoverVariants = true, IUserInterfaceService? userInterface = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(settingsStorage);

        this.dataDirectory = Path.GetFullPath(dataDirectory);
        settingsStore = new AppStorageDescriptionSettingsStore(settingsStorage.GetCollection<AcpStoredRecord, string>(SettingsCollectionName));
        registrySource = new AcpRegistrySource(httpClient, settingsStorage, this.dataDirectory);
        this.httpClient = httpClient;
        this.runtimes = runtimes;
        uvAgentInstaller = new UvAgentInstaller(runtimes);
        service = new AcpService(logger);
        this.discoverVariants = discoverVariants;
        if (discoverVariants && ReadConfiguredOptions() is { } configured)
            QueueVariantDiscovery(configured);
        this.translations = translations;
        ConfigurationPages = new Dictionary<string, IPluginConfigurationPage> { [AgentsConfigurationId] = new OptionsPage(this, userInterface) };
    }

    internal string DescribeFailure(Exception exception)
    {
        if (translations is null)
        {
            return exception.Message;
        }

        return translations.FindExceptionTranslation(exception) ?? exception.Message;
    }

    public IReadOnlyList<IArtificialIntelligenceService> AvailableAIServiceProviders =>
        ReadConfiguredOptions() is { } options ? GetConfiguredServices(options) : [];

    private DescriptionAgentOptions? ReadConfiguredOptions()
    {
        try
        {
            var options = settingsStore.Load();
            options?.Validate();
            return options;
        }
        catch (Exception exception) when (exception is DescriptionAgentException or JsonException
            or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task<AIResponse> AskAsync(string configuration, AcpSessionVariant? variant,
        string text, string? instructions, AttachedFile[]? files, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var options = settingsStore.Load() ?? throw new MissingDescriptionConfigurationException();
            if (configuration != ConfigurationKey(options))
                throw new GenerationAgentNotConfiguredException();

            options = await WithPreferredNodeAsync(options, cancellationToken);
            return new AIResponse(await service.AskAsync(options, text, instructions, files, cancellationToken, variant));
        }
        catch (DescriptionAgentException exception)
        {
            throw AiTextFailures.FromAgentError(exception);
        }
    }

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
        var node = await runtimes.ResolveRuntimePathAsync(typeof(NodeJsRuntimeProvider), minimum, cancellationToken)
            ?? throw new RequiredRuntimeUnavailableException("Node.js", minimum);
        return options with { Executable = node };
    }
}
