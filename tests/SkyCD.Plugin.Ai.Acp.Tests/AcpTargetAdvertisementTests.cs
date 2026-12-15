using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.ArtificialIntelligence;
using System.Security.Cryptography;
using System.Text;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

/// <summary>
/// Issue #2562: translation targets advertise the recognizable registry agent name and icon
/// while the target id stays executable-based so saved selections survive the rename.
/// </summary>
public sealed class AcpTargetAdvertisementTests
{
    [Fact]
    public void SavedAgentNameDrivesTargetDisplayName()
    {
        using var workspace = new TestWorkspace();
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            AgentName = "Gemini CLI",
            RegistryId = "gemini-cli",
            Executable = Environment.ProcessPath!
        });

        var target = Assert.Single(plugin.AvailableAIServiceProviders);

        Assert.Equal("Gemini CLI · ACP", target.Name);
        Assert.Empty(target.Icon);
    }

    [Fact]
    public void TargetIdStaysExecutableBased()
    {
        using var workspace = new TestWorkspace();
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            AgentName = "Gemini CLI",
            RegistryId = "gemini-cli",
            Executable = Environment.ProcessPath!,
            Model = "gemini-2.5-flash"
        });

        var target = Assert.Single(plugin.AvailableAIServiceProviders);

        Assert.Equal(Path.GetFileName(Environment.ProcessPath!) + ":gemini-2.5-flash", target.Id);
    }

    [Fact]
    public void UnnamedAgentUsesExecutableDisplayName()
    {
        using var workspace = new TestWorkspace();
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            Executable = Environment.ProcessPath!
        });

        var target = Assert.Single(plugin.AvailableAIServiceProviders);

        Assert.Equal(Path.GetFileName(Environment.ProcessPath!) + " · ACP", target.Name);
    }

    [Fact]
    public void CachedRegistryIconFlowsToTarget()
    {
        using var workspace = new TestWorkspace();
        var directory = workspace.Root;
        workspace.CreateFile("acp-registry.json", RegistryCache);
        Directory.CreateDirectory(Path.Combine(directory, "acp-icons"));
        File.WriteAllText(Path.Combine(directory, "acp-icons", IconReceipt + ".json.svg"), IconSvg);
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            AgentName = "Gemini CLI",
            RegistryId = "gemini-cli",
            Executable = Environment.ProcessPath!
        });

        var target = Assert.Single(plugin.AvailableAIServiceProviders);

        Assert.Equal("<svg><path d=\"M0 0h10v10H0z\" /></svg>", System.Text.Encoding.UTF8.GetString(target.Icon));
    }

    [Fact]
    public void MissingRegistryCacheKeepsNeutralGlyph()
    {
        using var workspace = new TestWorkspace();
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            AgentName = "Autohand",
            RegistryId = "autohand",
            Executable = Environment.ProcessPath!
        });

        var target = Assert.Single(plugin.AvailableAIServiceProviders);

        Assert.Empty(target.Icon);
    }

    [Fact]
    public void SaveAgentSettingsRecordsDisplayName()
    {
        using var workspace = new TestWorkspace();
        var plugin = AcpPluginFixture.Create(workspace.Root);

        plugin.SaveAgentSettings(
            new AcpAgentChoice("Gemini CLI", Environment.ProcessPath!, []) { RegistryId = "gemini-cli" },
            activate: true);

        Assert.Equal("Gemini CLI · ACP", Assert.Single(plugin.AvailableAIServiceProviders).Name);
        Assert.Equal("Gemini CLI", Assert.Single(plugin.AvailableAIServiceProviders).Name.Replace(" · ACP", ""));
    }

    [Fact]
    public void PlanUsesSavedAgentName()
    {
        using var workspace = new TestWorkspace();
        var plugin = OpenPlugin(workspace, new DescriptionAgentOptions
        {
            Enabled = true,
            AgentName = "Gemini CLI",
            Executable = Environment.ProcessPath!
        });

        Assert.Equal("Gemini CLI", Assert.Single(plugin.AvailableAIServiceProviders).Name.Replace(" · ACP", ""));
    }

    [Fact]
    public async Task ConfiguredAgentExposesEachAvailableVariantAndAppliesItBeforePrompting()
    {
        using var workspace = new TestWorkspace();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var executable = Path.Combine(AppContext.BaseDirectory, "FakeAgent",
            OperatingSystem.IsWindows() ? "SkyCD.Acp.FakeAgent.exe" : "SkyCD.Acp.FakeAgent");
        var plugin = AcpPluginFixture.Create(workspace.Root, options: new DescriptionAgentOptions
        {
            Enabled = true,
            Executable = executable,
            Arguments = ["variants"]
        }, discoverVariants: true);

        var services = plugin.AvailableAIServiceProviders;
        while (services.Count == 1)
        {
            await Task.Delay(25, timeout.Token);
            services = plugin.AvailableAIServiceProviders;
        }

        Assert.Equal(6, services.Count);
        Assert.Equal(6, services.Select(service => service.Id).Distinct().Count());
        Assert.Equal(2, services.Count(service => service.Model == "fast" && service.Reasoning == AIReasoningLevel.Low));
        Assert.Equal(2, services.Count(service => service.Model == "deep" && service.Reasoning == AIReasoningLevel.High));
        var selected = Assert.Single(services, service => service.Model == "deep"
            && service.Reasoning == AIReasoningLevel.Maximum && service.Name.EndsWith("Streaming: on", StringComparison.Ordinal));
        var result = await selected.AskAsync("Hello", cancellationToken: timeout.Token);
        Assert.Equal("deep/maximum/True", result.Text);
    }

    private static AcpPlugin OpenPlugin(TestWorkspace workspace, DescriptionAgentOptions options) =>
        AcpPluginFixture.Create(workspace.Root, options: options);

    private const string RegistryCache = """
        {"version":"1.0","agents":[{"id":"gemini-cli","name":"Gemini CLI","version":"0.2.0","distribution":{"npx":{"package":"@google/gemini-cli"}}}]}
        """;

    private const string IconSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0h10v10H0z"/></svg>
        """;

    private static string IconReceipt =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("gemini-cli")));
}
