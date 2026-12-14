namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class ArchiveEntrySizeMismatchException() : DescriptionAgentException("the archive entry exceeds its advertised size");
