using SkyCD.Plugin.Ai.Acp.Sources;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.SDK.Capabilities.ArtificialIntelligence;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

/// <summary>Issue #2563: agent failures surface a machine-readable reason for the Translation test.</summary>
public sealed class AiTextFailureMappingTests
{
    [Theory]
    [InlineData("the configured ACP executable could not start", AiFailureKind.AgentNotStarted)]
    [InlineData("the ACP agent timed out; earlier accepted descriptions were retained", AiFailureKind.TimedOut)]
    [InlineData("the selected text-generation agent is no longer configured", AiFailureKind.TargetUnavailable)]
    [InlineData("the agent requires authentication (oauth); complete its documented sign-in or configure AuthMethodId",
        AiFailureKind.AuthenticationRequired)]
    [InlineData("only agent-managed ACP authentication is supported; complete terminal or other interactive sign-in manually and clear AuthMethodId",
        AiFailureKind.AuthenticationRequired)]
    [InlineData("the configured ACP authentication method is not advertised by this agent", AiFailureKind.Unknown)]
    [InlineData("the ACP agent did not return generated text", AiFailureKind.EmptyResult)]
    [InlineData("the agent returned an empty description", AiFailureKind.EmptyResult)]
    [InlineData("the ACP agent closed its output before completing", AiFailureKind.Unknown)]
    public void AgentErrorsMapToFailureKinds(string message, AiFailureKind kind)
    {
        var cause = new TestDescriptionAgentException(message);
        var failure = AiTextFailures.FromAgentError(cause);

        Assert.Equal(kind, failure.Kind);
        Assert.Same(cause, failure.InnerException);
    }

    [Fact]
    public async Task StaleTargetReportsUnavailable()
    {
        using var workspace = new TestWorkspace();
        var storage = new FakeSettingsStorage();
        var plugin = AcpPluginFixture.Create(workspace.CreateFile("ai-descriptions.json",
            JsonSerializer.Serialize(new DescriptionAgentOptions
            {
                Enabled = true,
                Executable = Environment.ProcessPath!
            })), settingsStorage: storage);
        var service = Assert.Single(plugin.AvailableAIServiceProviders);
        new AppStorageDescriptionSettingsStore(storage.Collection).Save(new DescriptionAgentOptions
        {
            Enabled = true,
            Executable = Environment.ProcessPath!,
            Model = "changed"
        });

        var exception = await Assert.ThrowsAsync<AiGenerationException>(() =>
            service.AskAsync("Hello", "Translate.", cancellationToken: CancellationToken.None));

        Assert.Equal(AiFailureKind.TargetUnavailable, exception.Kind);
    }
}

file sealed class TestDescriptionAgentException(string reason) : DescriptionAgentException(reason);
