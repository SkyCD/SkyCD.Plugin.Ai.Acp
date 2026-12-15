using System;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public abstract class DescriptionAgentException(string reason) : InvalidOperationException($"AI description unavailable: {reason}");
