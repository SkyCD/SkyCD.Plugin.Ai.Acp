using System;
using System.Collections.Generic;
using System.Text.Json;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

public sealed class AcpConfigurationMatrixTests
{
    public static IEnumerable<object[]> Configurations()
    {
        foreach (var destination in new[] { "unknown", "local-inference", "cloud" })
            foreach (var enabled in new[] { false, true })
                yield return new object[] { destination, enabled };
    }

    [Theory]
    [MemberData(nameof(Configurations))]
    public void SavedAgentSettingsDriveThePlan(string destination, bool enabled)
    {
        using var workspace = new TestWorkspace();
        var options = new DescriptionAgentOptions
        {
            Enabled = enabled,
            Executable = Environment.ProcessPath!,
            Model = "test-model",
            ProcessingDestination = destination
        };
        var path = workspace.CreateFile("ai-descriptions.json", JsonSerializer.Serialize(options));
        var plugin = AcpPluginFixture.Create(path);

        var services = plugin.AvailableAIServiceProviders;
        if (!enabled)
        {
            Assert.Empty(services);
            return;
        }

        var service = Assert.Single(services);
        Assert.Equal(options.Model, service.Model);
        Assert.Equal(destination, service.ProcessingDestination);
        Assert.Contains("image/*", service.AttachmentMediaTypes);
        Assert.Contains("audio/*", service.AttachmentMediaTypes);
    }
}
