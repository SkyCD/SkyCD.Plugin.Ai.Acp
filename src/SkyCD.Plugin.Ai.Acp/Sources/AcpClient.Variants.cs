using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.Plugin.Ai.Acp.Models;

namespace SkyCD.Plugin.Ai.Acp.Sources;

public sealed partial class AcpClient
{
    private const string SetOptionMethod = "session/set_config_option";
    private const string SetModelMethod = "session/set_model";
    private const string SetModeMethod = "session/set_mode";

    internal async Task<IReadOnlyList<AcpSessionVariant>> DiscoverVariantsAsync(
        DescriptionAgentOptions options, string directory, CancellationToken cancellationToken)
    {
        await InitializeAsync(options, cancellationToken);
        var sessionOptions = options with { Model = null };
        var initial = await OpenSessionAsync(sessionOptions, directory, cancellationToken);
        var pending = new Queue<(IReadOnlyList<AcpSessionOption> Options, AcpSessionSelection[] Steps)>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var variants = new Dictionary<string, AcpSessionVariant>(StringComparer.Ordinal);
        Enqueue(ReadOptions(initial), []);

        while (pending.TryDequeue(out var state))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selections = state.Options
                .Select(option => option.Choices.FirstOrDefault(choice => choice.Value == option.Current))
                .OfType<AcpSessionSelection>().ToArray();
            if (selections.Length == state.Options.Count)
                variants.TryAdd(SelectionKey(selections), new AcpSessionVariant(selections, state.Steps));

            foreach (var choice in state.Options.SelectMany(option =>
                option.Choices.Where(choice => choice.Value != option.Current)))
            {
                var session = await OpenSessionAsync(sessionOptions, directory, cancellationToken);
                var available = await ApplySelectionsAsync(ReadOptions(session), state.Steps, cancellationToken);
                try
                {
                    var updated = await ApplySelectionAsync(available, choice, cancellationToken);
                    Enqueue(updated, [.. state.Steps, choice]);
                }
                catch (AcpRequestFailureException)
                {
                    // A listed value can be rejected in combination with the current selections.
                }
            }
        }

        return variants.Values.ToArray();

        void Enqueue(IReadOnlyList<AcpSessionOption> available, AcpSessionSelection[] steps)
        {
            var key = JsonSerializer.Serialize(available.OrderBy(option => option.Method, StringComparer.Ordinal)
                .ThenBy(option => option.Id, StringComparer.Ordinal)
                .Select(option => new
                {
                    option.Method,
                    option.Id,
                    option.Current,
                    Choices = option.Choices.Select(choice => choice.Value).Order(StringComparer.Ordinal)
                }));
            if (visited.Add(key))
                pending.Enqueue((available, steps));
        }
    }

    internal static string SelectionKey(IEnumerable<AcpSessionSelection> selections) =>
        JsonSerializer.Serialize(selections.OrderBy(selection => selection.Method, StringComparer.Ordinal)
            .ThenBy(selection => selection.Id, StringComparer.Ordinal)
            .Select(selection => new { selection.Method, selection.Id, selection.Value }));

    private static bool MatchesSelections(IReadOnlyList<AcpSessionOption> available,
        IReadOnlyList<AcpSessionSelection> expected) => expected.All(selection => available.Any(option =>
            option.Method == selection.Method && option.Id == selection.Id && option.Current == selection.Value));

    private async Task<IReadOnlyList<AcpSessionOption>> ApplySelectionsAsync(
        IReadOnlyList<AcpSessionOption> available, IReadOnlyList<AcpSessionSelection> selections,
        CancellationToken cancellationToken)
    {
        foreach (var selection in selections)
        {
            available = await ApplySelectionAsync(available, selection, cancellationToken);
        }

        return available;
    }

    private async Task<IReadOnlyList<AcpSessionOption>> ApplySelectionAsync(
        IReadOnlyList<AcpSessionOption> available, AcpSessionSelection selection, CancellationToken cancellationToken)
    {
        var option = available.FirstOrDefault(candidate => candidate.Method == selection.Method && candidate.Id == selection.Id);
        if (option is null || !option.Choices.Any(choice => choice.Value == selection.Value && choice.IsBoolean == selection.IsBoolean))
            throw new GenerationAgentNotConfiguredException();
        if (option.Current == selection.Value)
            return available;

        object parameters = selection.Method switch
        {
            SetModelMethod => new { sessionId, modelId = selection.Value },
            SetModeMethod => new { sessionId, modeId = selection.Value },
            _ when selection.IsBoolean => new { sessionId, configId = selection.Id, type = "boolean", value = selection.Value == "true" },
            _ => new { sessionId, configId = selection.Id, value = selection.Value }
        };
        var result = await RequestAsync(selection.Method, parameters, cancellationToken);
        var updated = available.Select(candidate => candidate == option ? candidate with { Current = selection.Value } : candidate);
        var config = result.ValueKind == JsonValueKind.Object && result.TryGetProperty("configOptions", out var responseConfig)
            ? responseConfig : configUpdate;
        if (config.ValueKind != JsonValueKind.Array)
            return updated.ToArray();

        var current = ReadConfigOptions(config).ToArray();
        return SortOptions(current.Concat(updated.Where(candidate => candidate.Method != SetOptionMethod
            && !current.Any(option => option.Category == candidate.Category))));
    }

    private static IReadOnlyList<AcpSessionOption> ReadOptions(JsonElement session)
    {
        var options = session.TryGetProperty("configOptions", out var config) && config.ValueKind == JsonValueKind.Array
            ? ReadConfigOptions(config).ToList() : [];
        AddLegacyOption("models", "currentModelId", "availableModels", "modelId", "model", SetModelMethod);
        AddLegacyOption("modes", "currentModeId", "availableModes", "id", "mode", SetModeMethod);
        return SortOptions(options);

        void AddLegacyOption(string field, string current, string choices, string idField, string category, string method)
        {
            if (options.Any(option => option.Category == category) ||
                !session.TryGetProperty(field, out var state) || state.ValueKind != JsonValueKind.Object ||
                !state.TryGetProperty(choices, out var values) || values.ValueKind != JsonValueKind.Array)
                return;

            var selections = ReadChoices(values, idField, method, category, category).ToArray();
            if (selections.Length != 0)
                options.Add(new AcpSessionOption(method, category, category, ReadString(state, current), selections));
        }
    }

    private static AcpSessionOption[] SortOptions(IEnumerable<AcpSessionOption> options) =>
        options.OrderBy(option => option.Category switch { "model" => 0, "mode" => 1, _ => 2 }).ToArray();

    private static IEnumerable<AcpSessionOption> ReadConfigOptions(JsonElement config)
    {
        foreach (var item in config.EnumerateArray())
        {
            if (ReadString(item, "id") is not { Length: > 0 } id)
                continue;
            var category = ReadString(item, "category") ?? string.Empty;
            if (ReadString(item, "type") == "boolean" && item.TryGetProperty("currentValue", out var toggle)
                && toggle.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                var name = ReadString(item, "name") ?? id;
                yield return new AcpSessionOption(SetOptionMethod, id, category, toggle.GetBoolean() ? "true" : "false",
                    [new(SetOptionMethod, id, category, name + ": on", "true", true),
                     new(SetOptionMethod, id, category, name + ": off", "false", true)]);
            }
            else if (ReadString(item, "type") == "select" && item.TryGetProperty("options", out var options)
                && options.ValueKind == JsonValueKind.Array)
            {
                var choices = ReadChoices(options, "value", SetOptionMethod, id, category).ToArray();
                if (choices.Length != 0)
                    yield return new AcpSessionOption(SetOptionMethod, id, category, ReadString(item, "currentValue"), choices);
            }
        }
    }

    private static IEnumerable<AcpSessionSelection> ReadChoices(
        JsonElement choices, string idField, string method, string id, string category)
    {
        foreach (var choice in choices.EnumerateArray())
        {
            if (ReadString(choice, idField) is { Length: > 0 } value)
                yield return new AcpSessionSelection(method, id, category, ReadString(choice, "name") ?? value, value);
            else if (choice.ValueKind == JsonValueKind.Object && choice.TryGetProperty("options", out var group)
                && group.ValueKind == JsonValueKind.Array)
            {
                foreach (var member in ReadChoices(group, idField, method, id, category))
                    yield return member;
            }
        }
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
