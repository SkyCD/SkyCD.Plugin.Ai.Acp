using SkyCD.SDK.Services;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Capabilities.Storage;
using SkyCD.Plugin.Ai.Acp.Models;

namespace SkyCD.Plugin.Ai.Acp.Tests;

internal static class AcpPluginFixture
{
    internal static IHttpClient DefaultHttpClient { get; } = new UnexpectedHttpClient();

    internal static AcpPlugin Create(string configurationPath,
        IHttpClient? httpClient = null,
        IPluginDatabaseService? settingsStorage = null, IRuntimeManager? runtimes = null) =>
        new(configurationPath, httpClient ?? DefaultHttpClient, settingsStorage ?? new FakeSettingsStorage(), runtimes: runtimes);

    private sealed class UnexpectedHttpClient : IHttpClient
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default) =>
            throw new InvalidOperationException($"Unexpected HTTP request to {request.RequestUri}.");
    }
}
