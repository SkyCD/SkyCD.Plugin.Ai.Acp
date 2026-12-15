namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AmbiguousUvAgentLaunchFileException() : DescriptionAgentException("the uv package did not provide an unambiguous ACP launch file");
