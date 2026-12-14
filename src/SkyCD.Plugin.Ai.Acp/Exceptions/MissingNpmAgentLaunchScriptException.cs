namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MissingNpmAgentLaunchScriptException() : DescriptionAgentException("the npm package did not provide a JavaScript ACP launch script");
