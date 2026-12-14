using System;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.SDK.Capabilities.ArtificialIntelligence;

namespace SkyCD.Plugin.Ai.Acp;

/// <summary>
/// Maps the agent's fixed failure messages to the shared machine-readable reason so the
/// Translation test can explain what happened without exposing agent output (issue #2563).
/// </summary>
internal static class AiTextFailures
{
    internal static AiGenerationException FromAgentError(DescriptionAgentException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return new AiGenerationException(Classify(exception.Message), exception.Message, exception);
    }

    internal static AiFailureKind Classify(string message) =>
        message.Contains("requires authentication", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("sign-in", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("sign in", StringComparison.OrdinalIgnoreCase)
            ? AiFailureKind.AuthenticationRequired
        : message.Contains("could not start", StringComparison.OrdinalIgnoreCase)
            ? AiFailureKind.AgentNotStarted
        : message.Contains("timed out", StringComparison.OrdinalIgnoreCase)
            ? AiFailureKind.TimedOut
        : message.Contains("no longer configured", StringComparison.OrdinalIgnoreCase)
            ? AiFailureKind.TargetUnavailable
        : message.Contains("did not return generated text", StringComparison.OrdinalIgnoreCase) ||
          message.Contains("returned an empty description", StringComparison.OrdinalIgnoreCase)
            ? AiFailureKind.EmptyResult
        : AiFailureKind.Unknown;
}
