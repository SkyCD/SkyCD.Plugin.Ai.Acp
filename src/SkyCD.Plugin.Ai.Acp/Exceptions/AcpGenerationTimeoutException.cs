namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AcpGenerationTimeoutException() : DescriptionAgentException("the ACP agent timed out; earlier accepted descriptions were retained");
