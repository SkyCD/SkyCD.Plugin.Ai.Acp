using System.Collections.Generic;

namespace SkyCD.Plugin.Ai.Acp.Models;

internal sealed record AcpSessionOption(
    string Method, string Id, string Category, string? Current, IReadOnlyList<AcpSessionSelection> Choices);
