using System;
using System.Collections.Generic;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class RequiredRuntimeUnavailableException(string runtime, Version minimum)
    : DescriptionAgentException($"{runtime} {minimum} or newer is required. Check the selected runtime in SkyCD Options."),
        IExceptionTranslationArguments
{
    public IReadOnlyList<object> TranslationArguments { get; } = [runtime, minimum];
}
