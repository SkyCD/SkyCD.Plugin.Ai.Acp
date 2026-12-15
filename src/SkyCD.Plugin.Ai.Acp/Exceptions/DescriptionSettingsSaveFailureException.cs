namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class DescriptionSettingsSaveFailureException(string exceptionType) : DescriptionAgentException($"the ACP agent settings could not be saved ({exceptionType})");
