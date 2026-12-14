using System;

namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class RequiredRuntimeUnavailableException(string runtime, Version minimum)
    : DescriptionAgentException($"{runtime} {minimum} or newer is required. Check the selected runtime in SkyCD Options.");
