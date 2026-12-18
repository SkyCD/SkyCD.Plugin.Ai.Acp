using System;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.SDK.Capabilities.ArtificialIntelligence;
using SkyCD.SDK.Capabilities.ArtificialIntelligence.Exceptions;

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
        var message = exception.Message;
        return message.Contains("requires authentication", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("sign-in", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("sign in", StringComparison.OrdinalIgnoreCase)
            ? new AiAuthenticationRequiredException(exception)
        : message.Contains("could not start", StringComparison.OrdinalIgnoreCase)
            ? new AiAgentNotStartedException(exception)
        : message.Contains("timed out", StringComparison.OrdinalIgnoreCase)
            ? new AiTimedOutException(exception)
        : message.Contains("no longer configured", StringComparison.OrdinalIgnoreCase)
            ? new AiTargetUnavailableException(exception)
        : message.Contains("did not return generated text", StringComparison.OrdinalIgnoreCase) ||
          message.Contains("returned an empty description", StringComparison.OrdinalIgnoreCase)
            ? new AiEmptyResultException(exception)
        : new AiUnknownFailureException(exception);
    }
}
