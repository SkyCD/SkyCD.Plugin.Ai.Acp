using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.Sources;
using SkyCD.SDK.ArtificialIntelligence;
using SkyCD.SDK.ArtificialIntelligence.Models;

namespace SkyCD.Plugin.Ai.Acp;

public sealed partial class AcpPlugin
{
    private readonly object variantsLock = new();
    private string? variantsConfiguration;
    private Task<IReadOnlyList<AcpSessionVariant>>? variantsDiscovery;
    private IReadOnlyList<AcpSessionVariant> variants = [];

    private IReadOnlyList<IArtificialIntelligenceService> GetConfiguredServices(DescriptionAgentOptions options)
    {
        var configuration = ConfigurationKey(options);
        var discovered = GetVariants(configuration);
        var name = $"{ResolveAgentDisplayName(options)} · ACP";
        var icon = ResolveAgentIcon(options);
        var provider = Path.GetFileName(options.Executable);

        if (discovered.Count == 0 || discovered.Count == 1 && discovered[0].Selections.Length == 0)
        {
            return [new ConfiguredAcpService(this, configuration, ServiceId(provider, options.Model),
                name, options.Model ?? string.Empty, options.ProcessingDestination, icon)];
        }

        var preferred = string.IsNullOrWhiteSpace(options.Model) ? discovered[0] :
            discovered.FirstOrDefault(variant => variant.Selections.Any(selection =>
                selection.Category == "model" && selection.Value == options.Model));
        return discovered.Select(variant =>
        {
            var selections = variant.Selections;
            var model = selections.FirstOrDefault(selection => selection.Category == "model")?.Value
                ?? options.Model ?? string.Empty;
            var thought = selections.FirstOrDefault(selection => selection.Category == "thought_level");
            var suffix = string.Join(" · ", selections.Select(selection => selection.Label));
            var identity = JsonSerializer.SerializeToUtf8Bytes(new
            {
                options.RegistryId,
                options.Executable,
                options.Arguments,
                Selection = AcpClient.SelectionKey(selections)
            });
            var id = ReferenceEquals(variant, preferred)
                ? ServiceId(provider, options.Model)
                : ServiceId(provider, Convert.ToHexString(SHA256.HashData(identity)));
            var reasoning = ReasoningFrom(thought?.Value);
            bool? isThinking = thought?.Value switch
            {
                "true" => true,
                "false" or "off" or "none" => false,
                _ when reasoning != AIReasoningLevel.None => true,
                _ => null
            };
            return (IArtificialIntelligenceService)new ConfiguredAcpService(this, configuration,
                id, $"{name} · {suffix}", model,
                options.ProcessingDestination, icon, variant, reasoning, isThinking);
        }).ToArray();
    }

    private IReadOnlyList<AcpSessionVariant> GetVariants(string configuration)
    {
        lock (variantsLock)
        {
            if (variantsConfiguration != configuration)
                return [];

            CollectDiscoveredVariants();
            return variants;
        }
    }

    private void QueueVariantDiscovery(DescriptionAgentOptions options)
    {
        var configuration = ConfigurationKey(options);
        lock (variantsLock)
        {
            if (variantsConfiguration != configuration)
            {
                variantsConfiguration = configuration;
                variantsDiscovery = null;
                variants = [];
            }

            CollectDiscoveredVariants();
            variantsDiscovery ??= Task.Run(() => DiscoverVariantsAsync(options));
        }
    }

    private void CollectDiscoveredVariants()
    {
        if (variantsDiscovery is not { IsCompleted: true } completed)
            return;

        if (completed.IsCompletedSuccessfully)
            variants = completed.Result;

        _ = completed.Exception;
        variantsDiscovery = null;
    }

    private async Task<IReadOnlyList<AcpSessionVariant>> DiscoverVariantsAsync(DescriptionAgentOptions options)
    {
        try
        {
            options = await WithPreferredNodeAsync(options, CancellationToken.None);
            return await service.DiscoverVariantsAsync(options, CancellationToken.None);
        }
        catch (Exception exception) when (exception is Exceptions.DescriptionAgentException or JsonException or IOException
            or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException
            or KeyNotFoundException or FormatException or TimeoutException)
        {
            // Discovery is optional for agents that do not support session configuration.
            return [];
        }
    }

    private static string ConfigurationKey(DescriptionAgentOptions options) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(options)));

    private static string ResolveAgentDisplayName(DescriptionAgentOptions options) =>
        string.IsNullOrWhiteSpace(options.AgentName)
            ? Path.GetFileName(options.Executable)
            : options.AgentName;

    private static AIReasoningLevel ReasoningFrom(string? value) => value?.ToLowerInvariant() switch
    {
        "low" => AIReasoningLevel.Low,
        "medium" => AIReasoningLevel.Medium,
        "high" => AIReasoningLevel.High,
        "xhigh" or "extra-high" or "extra_high" => AIReasoningLevel.ExtraHigh,
        "max" or "maximum" => AIReasoningLevel.Maximum,
        _ => AIReasoningLevel.None
    };

    private sealed class ConfiguredAcpService(AcpPlugin plugin, string configuration, string id, string name, string model,
        string processingDestination, byte[] icon, AcpSessionVariant? variant = null,
        AIReasoningLevel reasoning = AIReasoningLevel.None, bool? isThinking = null) : IArtificialIntelligenceService
    {
        public string Id => id;
        public string Name => name;
        public string Model => model;
        public AIReasoningLevel Reasoning => reasoning;
        public bool? IsThinking => isThinking;
        public long ContextWindow => 0;
        public byte[] Icon => icon;
        public string ProcessingLocation => processingDestination;
        public IReadOnlyList<string> AttachmentMediaTypes { get; } = Array.AsReadOnly(new[] { "image/*", "audio/*" });

        public Task<AIResponse> AskAsync(string text, string? instructions = null, AttachedFile[]? files = null,
            CancellationToken cancellationToken = default) =>
            plugin.AskAsync(configuration, variant, text, instructions, files, cancellationToken);
    }
}
