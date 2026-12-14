namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AcpUpdateSessionMismatchException() : DescriptionAgentException("an ACP update referenced a different session");
