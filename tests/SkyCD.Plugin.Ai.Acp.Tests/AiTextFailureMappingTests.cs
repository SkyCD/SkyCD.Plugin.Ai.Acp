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
    [InlineData("the configured ACP executable could not start", typeof(AiAgentNotStartedException))]
    [InlineData("the ACP agent timed out; earlier accepted descriptions were retained", typeof(AiTimedOutException))]
    [InlineData("the selected text-generation agent is no longer configured", typeof(AiTargetUnavailableException))]
    [InlineData("the agent requires authentication (oauth); complete its documented sign-in or configure AuthMethodId",
        typeof(AiAuthenticationRequiredException))]
    [InlineData("only agent-managed ACP authentication is supported; complete terminal or other interactive sign-in manually and clear AuthMethodId",
        typeof(AiAuthenticationRequiredException))]
    [InlineData("the configured ACP authentication method is not advertised by this agent", typeof(AiUnknownFailureException))]
    [InlineData("the ACP agent did not return generated text", typeof(AiEmptyResultException))]
    [InlineData("the agent returned an empty description", typeof(AiEmptyResultException))]
    [InlineData("the ACP agent closed its output before completing", typeof(AiUnknownFailureException))]
    public void AgentErrorsMapToFailureTypes(string message, Type expectedType)
    {
        var cause = new TestDescriptionAgentException(message);
        var failure = AiTextFailures.FromAgentError(cause);

        Assert.IsType(expectedType, failure);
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

        await Assert.ThrowsAsync<AiTargetUnavailableException>(() =>
            service.AskAsync("Hello", "Translate.", cancellationToken: CancellationToken.None));

    }
}

file sealed class TestDescriptionAgentException(string reason) : DescriptionAgentException(reason);
