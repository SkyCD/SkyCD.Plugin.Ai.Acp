namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class DescriptionConfigurationTooLargeException() : DescriptionAgentException("configuration exceeds 64 KiB");
