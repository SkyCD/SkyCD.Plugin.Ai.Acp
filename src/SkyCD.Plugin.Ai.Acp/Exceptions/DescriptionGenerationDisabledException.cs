namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class DescriptionGenerationDisabledException() : DescriptionAgentException("generation is disabled; enable the configured ACP agent explicitly");
