using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Collections;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Acp.Sources;

internal sealed class AcpRegistrySource(
    IHttpClient httpClient, IPluginDatabaseService storage, string dataDirectory)
{
    internal const string CollectionName = "acp-registry-cache";
    private const string DocumentId = "registry";
    private const string JsonField = "json";

    private readonly IPluginCollection<AcpStoredRecord, string> collection = storage.GetCollection<AcpStoredRecord, string>(CollectionName);
    private readonly string legacyPath = Path.Combine(dataDirectory, AcpAgentRegistry.FileName);

    public IReadOnlyList<AcpRegistryAgent> GetAgents() => Load().Agents;

    public AcpRegistryAgent? FindAgent(string id) => Load().Find(id);

    public async Task<IReadOnlyList<AcpRegistryAgent>> RefreshAsync(CancellationToken cancellationToken)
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
        Save(content.Span);
        return registry.Agents;
    }

    private AcpAgentRegistry Load()
    {
        AcpStoredRecord? document;
        try
        {
            document = collection.FindById(DocumentId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RegistryCacheReadFailureException(exception);
        }

        // Older versions cached the registry on disk. Keep it available offline until a refresh succeeds.
        if (document is null) return AcpAgentRegistry.Load(legacyPath);
        if (document.Json is not string json)
            throw new MalformedRegistryCacheException();
        if (Encoding.UTF8.GetByteCount(json) > AcpAgentRegistry.MaximumBytes)
            throw new RegistryCacheTooLargeException();
        return AcpAgentRegistry.Parse(Encoding.UTF8.GetBytes(json));
    }

    private void Save(ReadOnlySpan<byte> content)
    {
        var json = Encoding.UTF8.GetString(content);
        try
        {
            collection[DocumentId] = new AcpStoredRecord { Id = DocumentId, Json = json };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new RegistryCacheSaveFailureException(exception);
        }
    }
}
