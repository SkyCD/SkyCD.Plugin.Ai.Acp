namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class MissingRegistryAgentListException() : AcpRegistryException("the cached registry has no agent list");
