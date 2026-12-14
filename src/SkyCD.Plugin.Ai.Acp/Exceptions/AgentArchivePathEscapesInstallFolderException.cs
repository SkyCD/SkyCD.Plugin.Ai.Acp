namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AgentArchivePathEscapesInstallFolderException() : DescriptionAgentException("the agent archive contains a path outside its install folder");
