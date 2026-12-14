namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class EmptyAgentRegistryException() : AcpRegistryException("download contains no supported agents");
