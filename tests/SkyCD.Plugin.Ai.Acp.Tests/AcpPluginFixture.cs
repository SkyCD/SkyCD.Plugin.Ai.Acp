using SkyCD.Runtime.Environments.Management;
using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.Networking;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.Sources;

namespace SkyCD.Plugin.Ai.Acp.Tests;

internal static class AcpPluginFixture
{
    internal static IHttpClientService DefaultHttpClient { get; } = new UnexpectedHttpClient();

    internal static AcpPlugin Create(string dataDirectory,
        IHttpClientService? httpClient = null,
        IPluginDatabaseService? settingsStorage = null, IRuntimeManager? runtimes = null,
        DescriptionAgentOptions? options = null, bool discoverVariants = false)
    {
        settingsStorage ??= new FakeSettingsStorage();
        if (options is not null)
        {
            new AppStorageDescriptionSettingsStore(settingsStorage.GetCollection<AcpStoredRecord, string>("acp-description-settings")).Save(options);
        }

        return new AcpPlugin(dataDirectory, httpClient ?? DefaultHttpClient, settingsStorage, runtimes: runtimes, discoverVariants: discoverVariants);
    }

    private sealed class UnexpectedHttpClient : IHttpClientService
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default) =>
            throw new InvalidOperationException($"Unexpected HTTP request to {request.RequestUri}.");
    }
}
