namespace SkyCD.Plugin.Ai.Acp.Models;

internal sealed record AcpSessionSelection(
    string Method, string Id, string Category, string Label, string Value, bool IsBoolean = false);
