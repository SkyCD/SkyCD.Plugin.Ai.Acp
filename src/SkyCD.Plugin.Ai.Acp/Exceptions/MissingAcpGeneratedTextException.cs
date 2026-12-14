namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MissingAcpGeneratedTextException() : DescriptionAgentException("the ACP agent did not return generated text");
