namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MissingRegistryAgentListException() : AcpRegistryException("the cached registry has no agent list");
