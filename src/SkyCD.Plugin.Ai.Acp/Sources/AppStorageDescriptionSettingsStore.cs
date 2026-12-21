using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.SDK.Database.PluginData;

namespace SkyCD.Plugin.Ai.Acp.Sources;

/// <summary>
/// Durable ACP settings stored through the host-provided application scope, so they survive restarts,
/// stay available while no catalog is open and never touch an application-data file or sidecar lock.
/// </summary>
internal sealed class AppStorageDescriptionSettingsStore(IPluginCollection<AcpStoredRecord, string> collection) : IDescriptionSettingsStore
{
    private const int MaximumBytes = 65536;

    internal const string DocumentId = "settings";
    internal const string JsonField = "json";
    internal const string SchemaVersionField = "schemaVersion";
    internal const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions ReadOptions =
        new() { PropertyNameCaseInsensitive = true, MaxDepth = 16 };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public DescriptionAgentOptions? Load()
    {
        try
        {
            var document = collection.FindById(DocumentId);
            if (document is null) return null;
            if (document.Json is not string json ||
                json.Length == 0)
                throw new InvalidDescriptionConfigurationException();
            if (Encoding.UTF8.GetByteCount(json) > MaximumBytes)
                throw new DescriptionConfigurationTooLargeException();
            var options = JsonSerializer.Deserialize<DescriptionAgentOptions>(json, ReadOptions)
                ?? throw new InvalidDescriptionConfigurationException();
            return options with { Arguments = options.Arguments ?? [] };
        }
        catch (DescriptionAgentException)
        {
            throw;
        }
        catch (JsonException)
        {
            throw new InvalidDescriptionConfigurationException();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new DescriptionSettingsReadFailureException(exception.GetType().Name);
        }
    }

    public void Save(DescriptionAgentOptions options)
    {
        string json;
        try
        {
            json = JsonSerializer.Serialize(options, WriteOptions);
        }
        catch (JsonException)
        {
            throw new InvalidDescriptionConfigurationException();
        }

        if (Encoding.UTF8.GetByteCount(json) > MaximumBytes)
            throw new DescriptionConfigurationTooLargeException();

        try
        {
            collection[DocumentId] = new AcpStoredRecord { Id = DocumentId, Json = json, SchemaVersion = SchemaVersion };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new DescriptionSettingsSaveFailureException(exception.GetType().Name);
        }
    }
}
