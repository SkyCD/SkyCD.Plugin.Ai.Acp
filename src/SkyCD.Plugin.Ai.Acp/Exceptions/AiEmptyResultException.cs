using System;

using SkyCD.SDK.ArtificialIntelligence.Exceptions;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

/// <summary>The AI service returned no usable text.</summary>
public sealed class AiEmptyResultException(Exception? inner = null)
    : AiGenerationException("The AI service returned no usable text.", inner);
