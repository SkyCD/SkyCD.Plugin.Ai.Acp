namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MissingAgentSessionIdException() : DescriptionAgentException("the agent returned no session identity");
