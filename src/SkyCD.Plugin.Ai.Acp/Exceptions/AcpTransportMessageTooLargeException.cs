namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AcpTransportMessageTooLargeException() : DescriptionAgentException("an ACP message exceeded the 1 MiB transport limit");
