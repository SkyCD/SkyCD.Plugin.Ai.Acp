using System;
using System.Collections.Generic;
using SkyCD.Plugin.Ai.Acp.Exceptions;

namespace SkyCD.Plugin.Ai.Acp.Models;

public sealed record DescriptionAgentOptions
{
    public bool Enabled { get; init; }
    /// <summary>Registry display name recorded when the agent was selected; falls back to the executable name.</summary>
    public string? AgentName { get; init; }
    /// <summary>Registry identity recorded when the agent was selected; used to resolve cached artwork.</summary>
    public string? RegistryId { get; init; }
    public string Executable { get; init; } = string.Empty;
    public IReadOnlyList<string> Arguments { get; init; } = [];
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();
    public string? AuthMethodId { get; init; }
    public string? Model { get; init; }
    public string ProcessingDestination { get; init; } = "unknown";
    public int MaxOutputCharacters { get; init; } = 2000;
    public int TimeoutSeconds { get; init; } = 60;

    public void Validate()
    {
        if (!Enabled) throw new DescriptionGenerationDisabledException();
        ValidateSettings();
    }

    internal void ValidateSettings()
    {
        if (string.IsNullOrWhiteSpace(Executable) || !System.IO.Path.IsPathFullyQualified(Executable) || !System.IO.File.Exists(Executable))
            throw new AcpExecutablePathNotAbsoluteException();
        if (Arguments is null || Environment is null
            || Arguments.Count > 128 || Environment.Count > 64
            || MaxOutputCharacters is < 1 or > 8000 || TimeoutSeconds is < 1 or > 300
            || Model?.Length > 256 || AuthMethodId?.Length > 128
            || ProcessingDestination is not ("unknown" or "local-inference" or "cloud"))
            throw new InvalidDescriptionConfigurationValuesException();
    }
}
