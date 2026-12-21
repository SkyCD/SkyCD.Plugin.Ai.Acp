using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Ai.Acp.Models;
using SkyCD.Plugin.Ai.Acp.Sources;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

public sealed class AcpServiceTests
{
    [Fact]
    public async Task ConstructionTimeLoggerReceivesRequestOutcomes()
    {
        using var workspace = new TestWorkspace();
        var logger = new RecordingLogger();
        var service = new AcpService(logger);
        var options = new DescriptionAgentOptions
        {
            Enabled = true,
            Executable = workspace.CreateFile("agent", []),
            MaxOutputCharacters = 100
        };

        await Assert.ThrowsAnyAsync<Exception>(() => service.AskAsync(options, "input", null, null, CancellationToken.None));

        Assert.Contains("Starting an ACP agent request.", logger.Messages);
        Assert.Contains(logger.Messages,
            message => message.StartsWith("The ACP agent request failed", StringComparison.Ordinal));
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public bool IsEnabled(LogLevel level) => true;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(level))
            {
                Messages.Add(formatter(state, exception));
            }
        }
    }
}
