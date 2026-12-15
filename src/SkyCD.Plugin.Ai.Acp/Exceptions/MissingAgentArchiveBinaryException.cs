namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MissingAgentArchiveBinaryException(string? command) : DescriptionAgentException($"the archive did not contain {command}");
