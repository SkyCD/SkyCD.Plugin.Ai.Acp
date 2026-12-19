using IRuntimeManager = SkyCD.Runtime.Environments.Management.IRuntimeManager;
using SkyCD.SDK.Services;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Capabilities.Storage;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.Sources;

namespace SkyCD.Plugin.Ai.Acp.Tests;

internal static class AcpPluginFixture
{
    internal static IHttpClient DefaultHttpClient { get; } = new UnexpectedHttpClient();

    internal static AcpPlugin Create(string dataDirectory,
        IHttpClient? httpClient = null,
        IPluginDatabaseService? settingsStorage = null, IRuntimeManager? runtimes = null,
        DescriptionAgentOptions? options = null, bool discoverVariants = false)
    {
        settingsStorage ??= new FakeSettingsStorage();
        if (options is not null)
        {
            new AppStorageDescriptionSettingsStore(settingsStorage.OpenCollection("acp-description-settings")).Save(options);
        }

        return new AcpPlugin(dataDirectory, httpClient ?? DefaultHttpClient, settingsStorage, runtimes: runtimes, discoverVariants: discoverVariants);
    }

    private sealed class UnexpectedHttpClient : IHttpClient
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default) =>
            throw new InvalidOperationException($"Unexpected HTTP request to {request.RequestUri}.");
    }
}
