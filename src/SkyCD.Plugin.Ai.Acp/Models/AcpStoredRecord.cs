using SkyCD.SDK.Database.Collections;

namespace SkyCD.Plugin.Ai.Acp.Models;

internal sealed record AcpStoredRecord : IModel<string>
{
    public string Id { get; init; } = string.Empty;
    public string? Json { get; init; }
    public int? SchemaVersion { get; init; }
}
