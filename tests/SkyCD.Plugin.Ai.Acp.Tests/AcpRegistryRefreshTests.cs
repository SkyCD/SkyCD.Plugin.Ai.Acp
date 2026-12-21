using SkyCD.Plugin.Ai.Acp.Models;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Couchbase.Lite;
using SkyCD.Core.Storage;
using SkyCD.SDK.Networking;
using SkyCD.Plugin.Ai.Acp;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Sources;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

public sealed class AcpRegistryRefreshTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    private const string RegistryJson = """
        {"version":"1.0","agents":[{"id":"demo","name":"Demo","version":"1","description":"d","icon":"https://cdn.agentclientprotocol.com/registry/v1/demo.svg","distribution":{"npx":{"package":"demo-pkg","args":[]}}}]}
        """;

    private readonly FakeSettingsStorage storage = new();

    [Fact]
    public async Task RefreshRegistry_StoresRegistryForAnotherPluginInstance()
    {
        var databaseConfiguration = new DatabaseConfiguration { Directory = workspace.Root };
        using (var database = new Couchbase.Lite.Database("application", databaseConfiguration))
        {
            var pluginStorage = new AppPluginStorageApi(database, "acp-description");
            var plugin = AcpPluginFixture.Create(DataDirectory(), new RegistryHandler(RegistryJson), pluginStorage);

            await plugin.RefreshRegistryAsync(CancellationToken.None);

            Assert.Single(pluginStorage.GetCollection<AcpStoredRecord, string>(AcpRegistrySource.CollectionName));
            Assert.Empty(pluginStorage.GetCollection<AcpStoredRecord, string>("acp-description-settings"));
        }

        var configurationDirectory = DataDirectory();
        Assert.False(File.Exists(Path.Combine(configurationDirectory, AcpAgentRegistry.FileName)));
        Assert.Single(Directory.GetFiles(Path.Combine(configurationDirectory, "acp-icons"), "*.svg"));

        using var reopened = new Couchbase.Lite.Database("application", databaseConfiguration);
        var offlinePlugin = AcpPluginFixture.Create(DataDirectory(),
            settingsStorage: new AppPluginStorageApi(reopened, "acp-description"));
        Assert.Equal("demo", Assert.Single(offlinePlugin.GetAgentSettings().Agents).RegistryId);
    }

    [Fact]
    public async Task RefreshRegistry_ReplacesTheLegacyCacheForReaders()
    {
        var configurationDirectory = DataDirectory();
        Directory.CreateDirectory(configurationDirectory);
        File.WriteAllText(Path.Combine(configurationDirectory, AcpAgentRegistry.FileName),
            RegistryJson.Replace("\"demo\"", "\"legacy\"", StringComparison.Ordinal));
        var plugin = RefreshPlugin(RegistryJson);
        Assert.Equal("legacy", Assert.Single(plugin.GetAgentSettings().Agents).RegistryId);

        await plugin.RefreshRegistryAsync(CancellationToken.None);

        Assert.Equal("demo", Assert.Single(plugin.GetAgentSettings().Agents).RegistryId);
    }

    [Fact]
    public async Task RefreshRegistry_EmptyRegistryLeavesLastGoodCopy()
    {
        await RefreshPlugin(RegistryJson).RefreshRegistryAsync(CancellationToken.None);
        var plugin = RefreshPlugin("""{"version":"1.0","agents":[]}""");

        await Assert.ThrowsAsync<EmptyAgentRegistryException>(() => plugin.RefreshRegistryAsync(CancellationToken.None));

        Assert.Equal("demo", Assert.Single(plugin.GetAgentSettings().Agents).RegistryId);
    }

    [Fact]
    public async Task RefreshRegistry_RejectsOversizeDownloadBeforeSaving()
    {
        var plugin = RefreshPlugin(new string(' ', AcpAgentRegistry.MaximumBytes + 1));

        await Assert.ThrowsAsync<RegistryDownloadTooLargeException>(() => plugin.RefreshRegistryAsync(CancellationToken.None));

        Assert.Empty(storage.RegistryCache.GetAll());
    }

    [Fact]
    public async Task RefreshRegistry_SaveFailureLeavesLastGoodCopy()
    {
        await RefreshPlugin(RegistryJson).RefreshRegistryAsync(CancellationToken.None);
        var failure = new InvalidOperationException("simulated storage failure");
        storage.RegistryCache.OnUpsert = () => throw failure;
        var plugin = RefreshPlugin(RegistryJson.Replace("\"demo\"", "\"other\"", StringComparison.Ordinal));

        var exception = await Assert.ThrowsAsync<RegistryCacheSaveFailureException>(
            () => plugin.RefreshRegistryAsync(CancellationToken.None));

        Assert.Same(failure, exception.InnerException);
        Assert.Equal("demo", Assert.Single(plugin.GetAgentSettings().Agents).RegistryId);
    }

    [Fact]
    public async Task RefreshRegistry_FailedDownloadLeavesLastGoodCopy()
    {
        await RefreshPlugin(RegistryJson).RefreshRegistryAsync(CancellationToken.None);
        var plugin = CreatePlugin(new StatusHandler(HttpStatusCode.ServiceUnavailable));

        await Assert.ThrowsAsync<HttpRequestException>(() => plugin.RefreshRegistryAsync(CancellationToken.None));

        Assert.Equal("demo", Assert.Single(plugin.GetAgentSettings().Agents).RegistryId);
    }

    [Fact]
    public async Task RefreshRegistry_ReadFailureReportsTheDownload()
    {
        var plugin = CreatePlugin(new FailingReadHandler());

        var exception = await Assert.ThrowsAsync<RegistryDownloadReadFailureException>(
            () => plugin.RefreshRegistryAsync(CancellationToken.None));

        Assert.IsType<IOException>(exception.InnerException);
        Assert.Empty(storage.RegistryCache.GetAll());
    }

    [Fact]
    public async Task RefreshRegistry_CancellationDoesNotPublish()
    {
        var plugin = RefreshPlugin(RegistryJson);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => plugin.RefreshRegistryAsync(cancelled.Token));

        Assert.Empty(storage.RegistryCache.GetAll());
    }

    private AcpPlugin RefreshPlugin(string registryJson) => CreatePlugin(new RegistryHandler(registryJson));

    private AcpPlugin CreatePlugin(IHttpClientService httpClient) =>
        AcpPluginFixture.Create(DataDirectory(), httpClient, storage);

    private string DataDirectory() => Path.Combine(workspace.Root, "config");

    private sealed class RegistryHandler(string payload) : IHttpClientService
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(HttpMethod.Get, request.Method);
            if (request.RequestUri?.AbsolutePath.EndsWith("/registry.json", StringComparison.Ordinal) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(payload)
                });
            }

            Assert.Equal(new Uri("https://cdn.agentclientprotocol.com/registry/v1/demo.svg"), request.RequestUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<svg/>")
            });
        }
    }

    private sealed class StatusHandler(HttpStatusCode status) : IHttpClientService
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    private sealed class FailingReadHandler : IHttpClientService
    {
        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken,
            TimeSpan minimumRequestInterval = default) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new FailingContent()
            });

        private sealed class FailingContent : HttpContent
        {
            protected override Task<Stream> CreateContentReadStreamAsync() =>
                Task.FromResult<Stream>(new FailingStream());

            protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
                Task.FromException(new IOException("simulated read failure"));

            protected override bool TryComputeLength(out long length)
            {
                length = 0;
                return false;
            }

            private sealed class FailingStream : Stream
            {
                public override bool CanRead => true;
                public override bool CanSeek => false;
                public override bool CanWrite => false;
                public override long Length => throw new NotSupportedException();
                public override long Position
                {
                    get => throw new NotSupportedException();
                    set => throw new NotSupportedException();
                }

                public override int Read(byte[] buffer, int offset, int count) =>
                    throw new IOException("simulated read failure");

                public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
                    Task.FromException<int>(new IOException("simulated read failure"));

                public override void Flush()
                {
                }

                public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
                public override void SetLength(long value) => throw new NotSupportedException();
                public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            }
        }
    }
}
