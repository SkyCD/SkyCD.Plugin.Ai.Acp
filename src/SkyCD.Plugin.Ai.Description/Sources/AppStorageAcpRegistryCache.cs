using System;
using System.Collections.Generic;
using System.Text;
using SkyCD.Plugin.Ai.Description.Exceptions;
using SkyCD.SDK.Capabilities.Storage;

namespace SkyCD.Plugin.Ai.Description.Sources;

internal sealed class AppStorageAcpRegistryCache(IPluginCollection collection, string legacyPath)
{
    internal const string CollectionName = "acp-registry-cache";
    private const string DocumentId = "registry";
    private const string JsonField = "json";

    public AcpAgentRegistry Load()
    {
        PluginDocumentRecord? document;
        try
        {
            document = collection.Get(DocumentId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RegistryCacheReadFailureException(exception);
        }

        // Older versions cached the registry on disk. Keep it available offline until a refresh succeeds.
        if (document is null) return AcpAgentRegistry.Load(legacyPath);
        if (!document.Fields.TryGetValue(JsonField, out var value) || value is not string json)
            throw new MalformedRegistryCacheException();
        if (Encoding.UTF8.GetByteCount(json) > AcpAgentRegistry.MaximumBytes)
            throw new RegistryCacheTooLargeException();
        return AcpAgentRegistry.Parse(Encoding.UTF8.GetBytes(json));
    }

    public void Save(ReadOnlySpan<byte> content)
    {
        var json = Encoding.UTF8.GetString(content);
        try
        {
            collection.Upsert(DocumentId, new Dictionary<string, object?> { [JsonField] = json });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RegistryCacheSaveFailureException(exception);
        }
    }
}
