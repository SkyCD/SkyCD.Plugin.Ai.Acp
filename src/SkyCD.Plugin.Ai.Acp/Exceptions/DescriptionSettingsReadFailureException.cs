namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class DescriptionSettingsReadFailureException(string exceptionType) : DescriptionAgentException($"the ACP agent settings could not be read ({exceptionType})");
