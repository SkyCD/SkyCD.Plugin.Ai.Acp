namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class UnknownAcpModelException() : DescriptionAgentException("the configured model is not advertised by this ACP agent");
