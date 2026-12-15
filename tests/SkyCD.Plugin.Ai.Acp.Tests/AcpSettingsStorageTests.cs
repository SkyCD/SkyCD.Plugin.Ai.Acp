using SkyCD.SDK.Services;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Storage;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

/// <summary>
/// ACP settings persist through host-provided application storage.
/// </summary>
public sealed class AcpSettingsStorageTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    private string DataDirectory => Path.Combine(workspace.Root, "config");

    private AcpPlugin CreatePlugin(IPluginDatabaseService storage) => AcpPluginFixture.Create(DataDirectory, settingsStorage: storage);

    private static string Executable() => Environment.ProcessPath!;

    [Fact]
    public void AppStorage_PersistsSelectionAcrossInstances()
    {
        var storage = new FakeSettingsStorage();
        var executable = Executable();
        var first = CreatePlugin(storage);

        first.SaveAgentSettings(new AcpAgentChoice("Agent", executable, ["--acp"]), activate: true);

        Assert.Equal(["acp-description-settings", "acp-registry-cache"], storage.OpenedCollections);
        Assert.False(Directory.Exists(DataDirectory));

        var second = CreatePlugin(storage);

        Assert.Equal(executable, second.GetAgentSettings().SelectedAgent?.Executable);
        Assert.True((second.AvailableAIServiceProviders.Count > 0));
    }

    [Fact]
    public void AppStorage_ReadFailureReturnsUnavailablePlanWithoutLeakingDetails()
    {
        var storage = new FakeSettingsStorage();
        storage.Collection.OnGet = _ => throw new IOException("permission denied for /home/secret");
        var plugin = CreatePlugin(storage);

        Assert.Empty(plugin.AvailableAIServiceProviders);
    }

    [Fact]
    public void AppStorage_SaveFailureReportsActionableErrorWithoutLeakingDetails()
    {
        var storage = new FakeSettingsStorage();
        var plugin = CreatePlugin(storage);
        storage.Collection.OnUpsert = () => throw new UnauthorizedAccessException("denied C:\\Users\\secret");

        var exception = Assert.ThrowsAny<DescriptionAgentException>(() =>
            plugin.SaveAgentSettings(new AcpAgentChoice("Agent", Executable(), ["--acp"])));

        Assert.Contains("could not be saved", exception.Message, StringComparison.Ordinal);
        Assert.Contains("UnauthorizedAccessException", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("denied", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\Users\\secret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStorage_ConcurrentSavesAreSerializedAndLeaveAReadableRecord()
    {
        var storage = new FakeSettingsStorage();
        storage.Collection.OnUpsert = () => Thread.Sleep(15);
        var plugin = CreatePlugin(storage);
        var executable = Executable();

        Parallel.For(0, 8, index =>
            plugin.SaveAgentSettings(new AcpAgentChoice("Agent", executable, ["--run-" + index])));

        Assert.Equal(1, storage.Collection.MaxConcurrentUpserts);
        var selected = plugin.GetAgentSettings().SelectedAgent;
        Assert.Equal(executable, selected?.Executable);
        Assert.StartsWith("--run-", Assert.Single(selected!.Arguments), StringComparison.Ordinal);
    }

    [Fact]
    public void SavingNeverCreatesALegacySettingsFile()
    {
        var storage = new FakeSettingsStorage();
        var plugin = CreatePlugin(storage);

        plugin.SaveAgentSettings(new AcpAgentChoice("Agent", Executable(), ["--acp"]), activate: true);

        Assert.False(File.Exists(Path.Combine(DataDirectory, "ai-descriptions.json")));
        Assert.False(Directory.Exists(DataDirectory));
        Assert.True((CreatePlugin(storage).AvailableAIServiceProviders.Count > 0));
    }
}
