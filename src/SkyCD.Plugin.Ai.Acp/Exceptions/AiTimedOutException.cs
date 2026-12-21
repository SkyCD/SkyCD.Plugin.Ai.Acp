using System;

using SkyCD.SDK.ArtificialIntelligence.Exceptions;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

/// <summary>The AI request timed out.</summary>
public sealed class AiTimedOutException(Exception? inner = null)
    : AiGenerationException("The AI request timed out.", inner);
