namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class UnsupportedAcpAuthenticationConfigurationException() : DescriptionAgentException("only agent-managed ACP authentication is supported; complete terminal or other interactive sign-in manually and clear AuthMethodId");
