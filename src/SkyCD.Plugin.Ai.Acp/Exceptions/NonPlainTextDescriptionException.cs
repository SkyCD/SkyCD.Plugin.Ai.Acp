namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class NonPlainTextDescriptionException() : DescriptionAgentException("description output must be plain text");
