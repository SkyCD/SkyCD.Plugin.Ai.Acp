using System;

using SkyCD.SDK.ArtificialIntelligence.Exceptions;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

/// <summary>The AI request failed.</summary>
public sealed class AiUnknownFailureException(Exception? inner = null)
    : AiGenerationException("The AI request failed.", inner);
