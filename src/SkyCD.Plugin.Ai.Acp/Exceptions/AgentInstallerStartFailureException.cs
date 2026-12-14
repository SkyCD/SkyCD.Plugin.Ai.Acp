using System.Collections.Generic;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AgentInstallerStartFailureException(string installer) : DescriptionAgentException($"{installer} could not be started"), IExceptionTranslationArguments
{
    public IReadOnlyList<object> TranslationArguments { get; } = [installer];
}
