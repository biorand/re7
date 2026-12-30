using IntelOrca.Biohazard.REE.Rsz;
using System.Text.RegularExpressions;

namespace BioRand.RE7.Commands;

internal static partial class RszCodeGenerator {
    public const string GeneratedTypesFileName = "GeneratedTypes.cs";

    private const string GeneratedTypesHeader = """
        #pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        #pragma warning disable IDE1006 // These words must begin with upper case characters
        #pragma warning disable IDE0130 // Namespace does not match folder structure
        #pragma warning disable IDE0001 // Underscore as first character in properties
        #pragma warning disable CS0108 // Inherited member hides base member

        using IntelOrca.Biohazard.REE.Rsz;
        using System.Numerics;

        """;

    [GeneratedRegex(@"^namespace\s+([\w.]+)\s*\{", RegexOptions.Compiled)]
    private static partial Regex NamespaceLineRegex();

    [GeneratedRegex(@"^    public class\s+(\w+)", RegexOptions.Compiled)]
    private static partial Regex TopLevelClassLineRegex();

    public static string Generate(string typeName, bool generateEnums = false, RszTypeRepository? rszRepository = null)
        => GenerateMany([typeName], generateEnums, rszRepository);

    public static string GenerateMany(
        IEnumerable<string> typeNames,
        bool generateEnums = false,
        RszTypeRepository? rszRepository = null) {
        rszRepository ??= EmbeddedData.RszTypeRepository;
        var types = new List<RszType>();
        foreach (var typeName in typeNames) {
            var type = rszRepository.FromName(typeName)
                ?? throw new ArgumentException($"Type name '{typeName}' was not found in the RSZ type repository.", nameof(typeNames));
            types.Add(type);
        }

        var writer = new RszTypeCsharpWriter {
            GenerateEnums = generateEnums,
            UseEnumTypes = true,
            EnumNamespace = nameof(Enums),
        };
        return writer.Generate(types);
    }

    public static string[] ExtractDeclaredTypeNames(string generatedTypesSource) {
        var result = new List<string>();
        string? currentNamespace = null;
        foreach (var rawLine in generatedTypesSource.Split('\n')) {
            var line = rawLine.TrimEnd('\r');
            var nsMatch = NamespaceLineRegex().Match(line);
            if (nsMatch.Success) {
                currentNamespace = nsMatch.Groups[1].Value;
                continue;
            }

            if (currentNamespace == null)
                continue;

            var classMatch = TopLevelClassLineRegex().Match(line);
            if (classMatch.Success) {
                result.Add($"{currentNamespace}.{classMatch.Groups[1].Value}");
            }
        }

        return [.. result.Distinct(StringComparer.Ordinal)];
    }

    public static string RegenerateGeneratedTypes(
        string existingGeneratedTypesSource,
        IEnumerable<string>? additionalTypeNames = null,
        RszTypeRepository? rszRepository = null) {
        rszRepository ??= EmbeddedData.RszTypeRepository;
        var names = ExtractDeclaredTypeNames(existingGeneratedTypesSource)
            .Where(name => !name.StartsWith("via.", StringComparison.Ordinal))
            .Concat(additionalTypeNames ?? [])
            .Distinct(StringComparer.Ordinal)
            .Where(name => rszRepository.FromName(name) != null)
            .ToArray();

        return GeneratedTypesHeader + GenerateMany(names, generateEnums: false, rszRepository);
    }
}
