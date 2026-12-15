namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AgentDownloadTooLargeException() : DescriptionAgentException("the agent download exceeds 1 GiB");
