namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class RejectedAcpInputMediaTypeException(string mediaType) : DescriptionAgentException($"the ACP agent does not accept '{mediaType}'");
