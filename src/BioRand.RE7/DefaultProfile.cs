using IntelOrca.Biohazard.BioRand;
using System.Globalization;
using System.Text.Json;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;

namespace BioRand.RE7;

internal static class DefaultProfile {
    public const string FileName = "default-profile.json";

    internal static string? Check(GroupItem item, JsonElement value) {
        switch (item.Type) {
            case "switch":
                return value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? null
                    : $"is {Describe(value)}, expected true or false";
            case "range":
            case "percent":
                if (value.ValueKind != JsonValueKind.Number)
                    return $"is {Describe(value)}, expected a number";

                var number = value.GetDouble();
                if (item.Min is { } min && number < min)
                    return $"is {Describe(value)}, below the minimum {Format(min)}";
                if (item.Max is { } max && number > max)
                    return $"is {Describe(value)}, above the maximum {Format(max)}";
                return null;
            case "dropdown":
                if (value.ValueKind != JsonValueKind.String)
                    return $"is {Describe(value)}, expected one of: {string.Join(", ", item.Options ?? [])}";
                return item.Options?.Contains(value.GetString()) == true
                    ? null
                    : $"is {Describe(value)}, expected one of: {string.Join(", ", item.Options ?? [])}";
            default:
                return $"has option type '{item.Type}', which {nameof(DefaultProfile)} cannot check";
        }
    }

    internal static List<string> Validate(RandomizerConfigurationDefinition definition, string profileJson) {
        var problems = new List<string>();
        using var document = JsonDocument.Parse(profileJson);
        var profile = Read(document, problems);
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in definition.AllItems) {
            var id = item.Id!;
            declared.Add(id);
            if (!profile.TryGetValue(id, out var value)) {
                problems.Add($"{id}: missing from the profile");
            } else if (Check(item, value) is { } problem) {
                problems.Add($"{id}: {problem}");
            }
        }

        problems.AddRange(profile.Keys.Where(key => !declared.Contains(key)).Select(key => $"{key}: not a declared option"));
        return problems;
    }

    internal static string Build(RandomizerConfigurationDefinition definition, string profileJson, out List<string> changes) {
        changes = [];
        using var document = JsonDocument.Parse(profileJson);
        var profile = Read(document, []);
        var declared = new HashSet<string>(StringComparer.Ordinal);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n" })) {
            writer.WriteStartObject();
            foreach (var item in definition.AllItems) {
                var id = item.Id!;
                if (!declared.Add(id))
                    throw new InvalidDataException($"Option '{id}' is declared twice.");

                writer.WritePropertyName(id);
                if (profile.TryGetValue(id, out var value) && Check(item, value) is not { } problem) {
                    value.WriteTo(writer);
                    continue;
                }

                var declaredDefault = JsonSerializer.SerializeToElement(item.Default);
                if (Check(item, declaredDefault) is { } defaultProblem)
                    throw new InvalidDataException($"The declared default of '{id}' {defaultProblem}.");

                declaredDefault.WriteTo(writer);
                changes.Add(profile.ContainsKey(id)
                    ? $"{id}: reset to {Describe(declaredDefault)}"
                    : $"{id}: added as {Describe(declaredDefault)}");
            }

            writer.WriteEndObject();
        }

        changes.AddRange(profile.Keys.Where(key => !declared.Contains(key)).Select(key => $"{key}: removed"));
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static Dictionary<string, JsonElement> Read(JsonDocument document, List<string> problems) {
        var profile = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (document.RootElement.ValueKind != JsonValueKind.Object) {
            problems.Add("The profile is not a JSON object.");
            return profile;
        }

        foreach (var property in document.RootElement.EnumerateObject()) {
            if (!profile.TryAdd(property.Name, property.Value))
                problems.Add($"{property.Name}: listed twice");
        }

        return profile;
    }

    private static string Describe(JsonElement value) => value.GetRawText();

    private static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);
}
