using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class ArchitectureInvariantTests {
    private static Assembly LibraryAssembly => typeof(Re7Randomizer).Assembly;

    private static string LibrarySourceDirectory
        => Path.Combine(RepoHygieneTests.FindRepoRoot(), "src", "BioRand.RE7");

    private static void AssertNone(IReadOnlyCollection<string?> violations)
        => Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));

    private static Type RootDeclaringType(Type type) {
        while (type.DeclaringType != null)
            type = type.DeclaringType;
        return type;
    }

    private static IEnumerable<(string RelativePath, string Code)> LibrarySourceFiles(bool includeGenerated = false) {
        var srcDir = LibrarySourceDirectory;
        foreach (var file in Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories)) {
            var rel = Path.GetRelativePath(srcDir, file).Replace('\\', '/');
            if (rel.StartsWith("obj/", StringComparison.Ordinal) ||
                rel.StartsWith("bin/", StringComparison.Ordinal) ||
                rel.StartsWith("data/", StringComparison.Ordinal))
                continue;
            if (!includeGenerated && IsGeneratedMirror(rel))
                continue;
            yield return (rel, File.ReadAllText(file, Encoding.UTF8));
        }
    }

    private static bool IsGeneratedMirror(string relativePath)
        => relativePath is "GeneratedTypes.cs" or "GeneratedEnums.cs";

    [Fact]
    public void AllTypes_UseCanonicalBioRandCasing() {
        static bool IsCanonical(string? ns)
            => ns == "BioRand.RE7" || ns?.StartsWith("BioRand.RE7.", StringComparison.Ordinal) == true;

        var violations = new List<string?>();
        var namespaceDeclaration = new Regex(@"(?m)^namespace\s+([\w.@]+)");
        var mirrorNamespaces = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (rel, code) in LibrarySourceFiles(includeGenerated: true)) {
            var declared = namespaceDeclaration.Matches(code).Select(m => m.Groups[1].Value.Replace("@", "")).ToArray();
            if (IsGeneratedMirror(rel)) {
                mirrorNamespaces.UnionWith(declared);
                continue;
            }

            violations.AddRange(declared.Where(ns => !IsCanonical(ns)).Select(ns => $"{rel}: declares namespace {ns}"));
        }

        violations.AddRange(LibraryAssembly.GetTypes()
            .Where(t => t.DeclaringType == null)
            .Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) && !t.Name.StartsWith('<'))
            .Where(t => !IsCanonical(t.Namespace))
            .Where(t => t.Namespace == null ||
                        (!mirrorNamespaces.Contains(t.Namespace) &&
                         !t.Namespace.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal) &&
                         !t.Namespace.StartsWith("System.Runtime.CompilerServices", StringComparison.Ordinal) &&
                         !t.Namespace.StartsWith("System.Text.RegularExpressions.Generated", StringComparison.Ordinal)))
            .Select(t => $"{t.FullName}: type outside BioRand.RE7 and the generated game mirrors"));

        AssertNone(violations);
    }

    [Fact]
    public void NamespaceAndLayerBoundaries_AreEnforced() {
        var violations = new List<string>();
        var namespacePattern = new Regex(@"(?m)^namespace\s+([\w.]+)\s*[;{]");
        var usingPattern = new Regex(@"(?m)^using\s+(?:static\s+)?([\w.]+)\s*;");

        foreach (var (rel, code) in LibrarySourceFiles()) {
            var parts = rel.Split('/');
            if (parts.Length > 3) {
                violations.Add($"{rel}: nesting deeper than one sub-category under src/BioRand.RE7 is not allowed");
                continue;
            }

            var expectedNs = parts.Length == 1 ? "BioRand.RE7" : $"BioRand.RE7.{parts[0]}";
            var declared = namespacePattern.Matches(code).Select(m => m.Groups[1].Value).ToArray();
            if (declared.Length > 0 && declared.Any(ns => ns != expectedNs)) {
                violations.Add($"{rel}: expected namespace {expectedNs}, found {string.Join(", ", declared)}");
            }

            var usings = usingPattern.Matches(code).Select(m => m.Groups[1].Value).ToArray();
            if (parts.Length >= 2 && parts[0] == "Graph") {
                foreach (var u in usings.Where(u => u is "BioRand.RE7.Modifiers" or "BioRand.RE7.Services"))
                    violations.Add($"{rel}: Graph must not depend on {u}");
            } else if (parts.Length >= 2 && parts[0] == "Scenes") {
                foreach (var u in usings.Where(u => u is "BioRand.RE7.Metadata" or "BioRand.RE7.Models" or "BioRand.RE7.Modifiers" or "BioRand.RE7.Services"))
                    violations.Add($"{rel}: Scenes must not depend on {u}");
            }
        }

        AssertNone(violations);
    }

    [Fact]
    public void Modifiers_MatchModifierOrdersOneToOne() {
        var modifiers = LibraryAssembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Modifier).IsAssignableFrom(t))
            .ToArray();

        var orderFields = typeof(ModifierOrders)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(int))
            .ToDictionary(f => f.Name, f => (int)f.GetRawConstantValue()!);

        Assert.Equal(orderFields.Count, orderFields.Values.Distinct().Count());

        var modifierBaseNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var modifier in modifiers) {
            Assert.EndsWith("Modifier", modifier.Name, StringComparison.Ordinal);
            Assert.Equal("BioRand.RE7.Modifiers", modifier.Namespace);
            var baseName = modifier.Name[..^"Modifier".Length];
            modifierBaseNames.Add(baseName);

            var attr = modifier.GetCustomAttribute<OrderAttribute>();
            Assert.NotNull(attr);
            Assert.True(orderFields.TryGetValue(baseName, out var expectedOrder),
                $"ModifierOrders lacks constant '{baseName}' for {modifier.Name}");
            Assert.Equal(expectedOrder, attr!.Order);
        }

        Assert.Equal(orderFields.Keys.OrderBy(x => x), modifierBaseNames.OrderBy(x => x));
    }

    [Fact]
    public void ModifierOrders_PreservesCanonicalPipelineOrder() {
        int[] orderedStages = [
            ModifierOrders.BiorandTitle,
            ModifierOrders.InventoryManagement,
            ModifierOrders.TrancePainting,
            ModifierOrders.BasementChainsaw,
            ModifierOrders.EnemyDirective,
            ModifierOrders.Enemy,
            ModifierOrders.EnemyMultiplier,
            ModifierOrders.SpawnGroup,
            ModifierOrders.Player,
            ModifierOrders.StartingInventory,
            ModifierOrders.InventorySize,
            ModifierOrders.Recipe,
            ModifierOrders.ItemStack,
            ModifierOrders.ExtraPlacement,
            ModifierOrders.Item,
            ModifierOrders.BirdCage,
            ModifierOrders.ItemDropTable,
            ModifierOrders.LucasPuzzleInventory,
            ModifierOrders.KeyItemLocation,
            ModifierOrders.Weapon,
            ModifierOrders.DlcWeaponMotion,
            ModifierOrders.MadhouseSave,
            ModifierOrders.ChapterJumpData,
            ModifierOrders.Message,
            ModifierOrders.Subtitle,
            ModifierOrders.PlayerGuide,
            ModifierOrders.UvarDefaults,
            ModifierOrders.SkipIntroMovies,
            ModifierOrders.SkipCarDriveIntro,
        ];

        var constants = typeof(ModifierOrders)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Count(f => f.IsLiteral);
        Assert.Equal(constants, orderedStages.Length);

        for (var i = 1; i < orderedStages.Length; i++)
            Assert.True(orderedStages[i - 1] < orderedStages[i],
                $"Pipeline stage order broken at index {i}: {orderedStages[i - 1]} >= {orderedStages[i]}");
    }

    private static Func<Guid> SampleMethodGroupForTest() => Guid.NewGuid;

    [Fact]
    public void IlScanner_CatchesMethodGroupDelegatesAndWalksExactMethodBounds() {
        var sampleMethod = typeof(ArchitectureInvariantTests)
            .GetMethod(nameof(SampleMethodGroupForTest), BindingFlags.NonPublic | BindingFlags.Static)!;
        var sampleTargets = DecodeMethodCalls(typeof(ArchitectureInvariantTests).Assembly.ManifestModule,
                typeof(ArchitectureInvariantTests), sampleMethod)
            .Select(t => $"{t.DeclaringType?.FullName}.{t.Name}")
            .ToArray();
        Assert.Contains("System.Guid.NewGuid", sampleTargets);

        var allCalls = EnumerateMethodCalls(LibraryAssembly).ToArray();
        Assert.True(allCalls.Length > 500, $"Expected >500 decoded IL calls, got {allCalls.Length}");
    }

    [Fact]
    public void LibraryIl_NeverCallsNonDeterministicApis() {
        var violations = new List<string>();
        foreach (var (_, caller, target) in EnumerateMethodCalls(LibraryAssembly)) {
            var type = target.DeclaringType;
            if (type == typeof(Guid) && target.Name == nameof(Guid.NewGuid))
                violations.Add($"{caller}: calls Guid.NewGuid()");
            if (type == typeof(Random))
                violations.Add($"{caller}: uses System.Random.{target.Name}");
            if (type == typeof(RandomNumberGenerator))
                violations.Add($"{caller}: uses RandomNumberGenerator.{target.Name}");
            if ((type == typeof(DateTime) || type == typeof(DateTimeOffset)) &&
                target.Name is "get_Now" or "get_UtcNow" or "get_Today")
                violations.Add($"{caller}: reads the clock through {type.Name}.{target.Name}");
            if (type == typeof(Environment) && target.Name is "get_TickCount" or "get_TickCount64")
                violations.Add($"{caller}: reads Environment.{target.Name}");
            if (type == typeof(Stopwatch))
                violations.Add($"{caller}: uses Stopwatch.{target.Name}");
            if (type == typeof(Path) && target.Name is nameof(Path.GetRandomFileName) or nameof(Path.GetTempFileName))
                violations.Add($"{caller}: calls Path.{target.Name}()");
            if (target.Name == "Clone" &&
                (type == typeof(RszGameObject) ||
                 target.GetParameters() is [{ ParameterType: var firstParam }] && firstParam == typeof(RszGameObject)))
                violations.Add($"{caller}: calls RszGameObject.Clone()");
        }

        AssertNone(violations);
    }

    [Fact]
    public void DynamicData_IsTheOnlySheetAndCsvSource() {
        var sheetFiles = Enum.GetValues<DynamicDataName>()
            .Select(name => Assert.IsType<string>(DynamicData.GetFileName(name)))
            .ToArray();
        Assert.NotEmpty(sheetFiles);

        var violations = new List<string>();
        foreach (var (rel, code) in LibrarySourceFiles()) {
            if (rel == "Services/DynamicData.cs")
                continue;

            if (code.Contains("docs.google.com", StringComparison.OrdinalIgnoreCase) ||
                code.Contains("spreadsheets", StringComparison.OrdinalIgnoreCase))
                violations.Add($"{rel}: refers to the Google Sheet outside DynamicData");

            foreach (var sheetFile in sheetFiles) {
                if (code.Contains($"\"{sheetFile}\"", StringComparison.OrdinalIgnoreCase))
                    violations.Add($"{rel}: names sheet file '{sheetFile}' instead of asking DynamicData for it");
            }

            if (rel != "Commands/UpdateCommand.cs" && code.Contains("DynamicData.GetFileName", StringComparison.Ordinal))
                violations.Add($"{rel}: resolves sheet file names outside DynamicData/UpdateCommand");

            if (rel != "Re7RandomizerGenerator.cs" && code.Contains("HttpClient", StringComparison.Ordinal))
                violations.Add($"{rel}: uses HttpClient outside DynamicData");
        }

        AssertNone(violations);
    }

    [Fact]
    public void Patches_RespectAlwaysOnContract() {
        var violations = new List<string>();

        var patchTypes = LibraryAssembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IPatch).IsAssignableFrom(t))
            .ToArray();
        Assert.NotEmpty(patchTypes);
        foreach (var patch in patchTypes) {
            if (patch.Namespace != "BioRand.RE7.Patches")
                violations.Add($"{patch.FullName}: IPatch outside BioRand.RE7.Patches");
            if (!patch.Name.EndsWith("Patch", StringComparison.Ordinal))
                violations.Add($"{patch.FullName}: IPatch name does not end with 'Patch'");
        }

        foreach (var (rel, code) in LibrarySourceFiles()) {
            if (rel.StartsWith("Patches/", StringComparison.Ordinal) && Regex.IsMatch(code, @"\b(GetConfigOption|GetRng)\b"))
                violations.Add($"{rel}: names GetConfigOption or GetRng in a patch file");
        }

        violations.AddRange(FindConfigAndRngReads(LibraryAssembly, patchTypes));

        AssertNone(violations);
    }

    private interface ISampleReader {
        bool Read(IReeRandomizerContext context);
    }

    private sealed class SampleConfigReader : ISampleReader {
        public bool Read(IReeRandomizerContext context) => context.GetConfigOption<bool>("random-enemies");
    }

    private sealed class SampleRngService(IReeRandomizerContext context) {
        public object Stream { get; } = context.GetRng("sample");
    }

    private static class SampleHelpers {
        public static bool ReadThroughTwoHelpers(IReeRandomizerContext context) => ReadConfig(context);
        private static bool ReadConfig(IReeRandomizerContext context) => context.GetConfigOption<bool>("random-enemies");
        public static int Pure(int value) => value + 1;
    }

    private sealed class SampleDirectPatch(IReeRandomizerContext context) {
        public bool Apply() => context.GetConfigOption<bool>("random-enemies");
    }

    private sealed class SampleHelperPatch(IReeRandomizerContext context) {
        public bool Apply() => SampleHelpers.ReadThroughTwoHelpers(context);
    }

    private sealed class SampleLambdaPatch(IReeRandomizerContext context) {
        public bool Apply() => new[] { 1 }.Any(_ => SampleHelpers.ReadThroughTwoHelpers(context));
    }

    private sealed class SampleInterfacePatch(IReeRandomizerContext context) {
        public bool Apply(ISampleReader reader) => reader.Read(context);
    }

    private sealed class SampleServicePatch(IReeRandomizerContext context) {
        public object Apply() => context.GetService<SampleRngService>().Stream;
    }

    private sealed class SamplePurePatch(IReeRandomizerContext context) {
        public int Apply() => SampleHelpers.Pure(context.PakList.Entries.Length);
    }

    [Theory]
    [InlineData(typeof(SampleDirectPatch), "GetConfigOption")]
    [InlineData(typeof(SampleHelperPatch), "GetConfigOption")]
    [InlineData(typeof(SampleLambdaPatch), "GetConfigOption")]
    [InlineData(typeof(SampleInterfacePatch), "GetConfigOption")]
    [InlineData(typeof(SampleServicePatch), "GetRng")]
    [InlineData(typeof(SamplePurePatch), null)]
    public void PatchPurityScan_FollowsHelpersLambdasInterfacesAndServices(Type patch, string? expected) {
        var violations = FindConfigAndRngReads(typeof(ArchitectureInvariantTests).Assembly, [patch]);

        if (expected == null) {
            AssertNone(violations);
        } else {
            var violation = Assert.Single(violations);
            Assert.StartsWith($"{patch.FullName}.", violation, StringComparison.Ordinal);
            Assert.EndsWith(expected, violation, StringComparison.Ordinal);
        }
    }

    private static List<string> FindConfigAndRngReads(Assembly assembly, IReadOnlyCollection<Type> rootTypes) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                   BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var module = assembly.ManifestModule;
        var assemblyTypes = assembly.GetTypes();
        var cameFrom = new Dictionary<MethodBase, MethodBase?>();
        var queue = new Queue<MethodBase>();
        var violations = new List<string>();

        static string Describe(MethodBase method) => $"{method.DeclaringType?.FullName}.{method.Name}";

        string Path(MethodBase method) {
            var path = new List<string>();
            for (MethodBase? m = method; m != null; m = cameFrom[m])
                path.Add(Describe(m));
            path.Reverse();
            return string.Join(" -> ", path);
        }

        void Visit(MethodBase method, MethodBase? caller) {
            if (method.DeclaringType is { IsConstructedGenericType: true } || method is MethodInfo { IsConstructedGenericMethod: true })
                method = module.ResolveMethod(method.MetadataToken)!;
            if (cameFrom.TryAdd(method, caller))
                queue.Enqueue(method);
        }

        void VisitType(Type type, MethodBase? caller, bool instanceConstructors) {
            if (type.IsGenericParameter || type.Assembly != assembly)
                return;
            if (type.IsConstructedGenericType)
                type = type.GetGenericTypeDefinition();
            if (type.TypeInitializer is { } initializer)
                Visit(initializer, caller);
            if (instanceConstructors) {
                foreach (var constructor in type.GetConstructors(flags).Where(c => !c.IsStatic))
                    Visit(constructor, caller);
            }
        }

        bool IsRootOrNestedInOne(Type? type) {
            for (; type != null; type = type.DeclaringType) {
                if (rootTypes.Contains(type))
                    return true;
            }

            return false;
        }

        foreach (var type in assemblyTypes.Where(IsRootOrNestedInOne)) {
            foreach (var method in type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags)))
                Visit(method, null);
        }

        while (queue.TryDequeue(out var method)) {
            foreach (var target in DecodeMethodCalls(module, method.DeclaringType!, method)) {
                if (target.Name is "GetConfigOption" or "GetRng" || target.DeclaringType == typeof(Rng)) {
                    violations.Add($"{Path(method)} -> {target.DeclaringType?.Name}.{target.Name}");
                    continue;
                }

                if (target.Name == "GetService" && target is MethodInfo { IsGenericMethod: true } getService) {
                    foreach (var service in getService.GetGenericArguments())
                        VisitType(service, method, instanceConstructors: true);
                }

                if (target.DeclaringType is not { } declaringType || declaringType.Assembly != assembly)
                    continue;

                VisitType(declaringType, method, instanceConstructors: false);
                Visit(target, method);
                if (target is MethodInfo { IsVirtual: true } virtualTarget) {
                    foreach (var implementation in FindImplementations(assemblyTypes, virtualTarget))
                        Visit(implementation, method);
                }
            }
        }

        return violations.Distinct().Order(StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<MethodInfo> FindImplementations(Type[] assemblyTypes, MethodInfo target) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                                   BindingFlags.DeclaredOnly;
        static Type Definition(Type type) => type.IsConstructedGenericType ? type.GetGenericTypeDefinition() : type;

        var declaringType = Definition(target.DeclaringType!);
        var baseDefinition = target.GetBaseDefinition();
        foreach (var type in assemblyTypes.Where(t => t is { IsInterface: false } && t != declaringType)) {
            if (declaringType.IsInterface) {
                var contract = type.GetInterfaces().FirstOrDefault(i => Definition(i) == declaringType);
                if (contract == null)
                    continue;

                foreach (var method in type.GetMethods(flags)) {
                    if (method.Name == target.Name || method.Name.EndsWith("." + target.Name, StringComparison.Ordinal))
                        yield return method;
                }
            } else {
                foreach (var method in type.GetMethods(flags)) {
                    if (method.IsVirtual && method.GetBaseDefinition().MetadataToken == baseDefinition.MetadataToken &&
                        method.GetBaseDefinition().Module == baseDefinition.Module)
                        yield return method;
                }
            }
        }
    }

    [Fact]
    public void StaticRszCaches_UseLazy() {
        var forbiddenTypes = new HashSet<Type>{
            typeof(RszTypeRepository),
            typeof(RszScene),
            typeof(ScnFile),
            typeof(UserFile),
            typeof(PfbFile),
            typeof(RszGameObject),
            typeof(RszObjectNode),
        };

        static bool ContainsUnwrappedRszType(Type t, HashSet<Type> forbidden) {
            if (typeof(Delegate).IsAssignableFrom(t))
                return false;
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Lazy<>))
                return false;
            if (forbidden.Contains(t))
                return true;
            if (t.IsArray && ContainsUnwrappedRszType(t.GetElementType()!, forbidden))
                return true;
            return t.IsGenericType && t.GetGenericArguments().Any(arg => ContainsUnwrappedRszType(arg, forbidden));
        }

        var bad = LibraryAssembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(f => ContainsUnwrappedRszType(f.FieldType, forbiddenTypes))
            .Select(f => $"{f.DeclaringType!.FullName}.{f.Name} ({f.FieldType.Name})")
            .ToArray();

        AssertNone(bad);
    }

    [Fact]
    public void GeneratedTypes_MatchRszTypeRepository() {
        var repo = EmbeddedData.RszTypeRepository;
        var mirrorTypes = LibraryAssembly.GetTypes()
            .Where(t => !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .Where(t => !t.IsEnum)
            .Where(t => (t.FullName ?? "").StartsWith("app.", StringComparison.Ordinal))
            .ToArray();

        Assert.NotEmpty(mirrorTypes);
        var violations = new List<string>();
        foreach (var mirror in mirrorTypes) {
            var rszTypeName = mirror.FullName!.Replace('+', '.');
            var rszType = repo.FromName(rszTypeName);
            if (rszType == null) {
                violations.Add($"RSZ type '{rszTypeName}' from GeneratedTypes.cs is not in the embedded RSZ type repository");
                continue;
            }

            var fieldNames = rszType.Fields.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var prop in mirror.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)) {
                if (!fieldNames.Contains(prop.Name))
                    violations.Add($"Property '{prop.Name}' on {rszTypeName} is not a field of the RSZ type");
            }
        }

        AssertNone(violations);
    }

    private static readonly HashSet<string> UndeclaredConfigKeys = new(StringComparer.Ordinal){
        "username", "tags", "special",
        "shuffle-chapters",
    };

    [Fact]
    public void EveryConfigKeyReadInSource_IsDeclaredOrAllowlisted() {
        var declaredIds = Re7RandomizerConfigurationDefinition.Create().Pages
            .SelectMany(p => p.Groups)
            .SelectMany(g => g.Items)
            .Select(i => i.Id)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(declaredIds);

        var missing = new List<string>();
        var literalCall = new Regex(@"GetConfigOption(?:<[^>]+>)?\s*\(\s*""([^""${}]+)""");
        var interpolatedCall = new Regex(@"GetConfigOption(?:<[^>]+>)?\s*\(\s*\$""([^""{]+)\{");
        var constCall = new Regex(@"GetConfigOption(?:<[^>]+>)?\s*\(\s*([A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)?)\s*[,)]");
        var typeDecl = new Regex(@"\b(?:class|interface|struct|record)\s+([A-Za-z_][A-Za-z0-9_]*)");

        const BindingFlags constFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var stringConstants = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in LibraryAssembly.GetTypes()) {
            foreach (var field in type.GetFields(constFlags)) {
                if (field.IsLiteral && !field.IsInitOnly && field.FieldType == typeof(string) &&
                    field.GetRawConstantValue() is string value) {
                    stringConstants[$"{type.Name}.{field.Name}"] = value;
                }
            }
        }

        foreach (var (rel, code) in LibrarySourceFiles()) {
            foreach (Match m in literalCall.Matches(code)) {
                var key = m.Groups[1].Value;
                if (!declaredIds.Contains(key) && !UndeclaredConfigKeys.Contains(key))
                    missing.Add($"{rel}: literal '{key}'");
            }

            foreach (Match m in interpolatedCall.Matches(code)) {
                var prefix = m.Groups[1].Value;
                if (!declaredIds.Any(id => id.StartsWith(prefix, StringComparison.Ordinal)))
                    missing.Add($"{rel}: interpolated prefix '{prefix}' matches no declared config item");
            }

            var declaredTypes = typeDecl.Matches(code).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
            foreach (Match m in constCall.Matches(code)) {
                var token = m.Groups[1].Value;
                string? key = null;
                if (token.Contains('.')) {
                    stringConstants.TryGetValue(token, out key);
                } else {
                    foreach (var typeName in declaredTypes) {
                        if (stringConstants.TryGetValue($"{typeName}.{token}", out key))
                            break;
                    }
                }

                if (key != null && !declaredIds.Contains(key) && !UndeclaredConfigKeys.Contains(key))
                    missing.Add($"{rel}: constant '{token}' ('{key}')");
            }
        }

        AssertNone(missing);
    }

    internal static IEnumerable<(Type CallerType, string Caller, MethodBase Target)> EnumerateMethodCalls(Assembly assembly) {
        var module = assembly.ManifestModule;
        foreach (var type in assembly.GetTypes()) {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                       BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var methods = type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags));
            foreach (var method in methods) {
                foreach (var target in DecodeMethodCalls(module, type, method))
                    yield return (type, $"{type.FullName}.{method.Name}", target);
            }
        }
    }

    private static List<MethodBase> DecodeMethodCalls(Module module, Type declaringType, MethodBase method) {
        var results = new List<MethodBase>();
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il == null)
            return results;

        var typeArgs = declaringType.IsGenericType ? declaringType.GetGenericArguments() : Type.EmptyTypes;
        var methodArgs = method is MethodInfo { IsGenericMethod: true } mi ? mi.GetGenericArguments() : Type.EmptyTypes;

        var i = 0;
        while (i < il.Length) {
            var op = il[i++];
            if (op is 0x27 or 0x28 or 0x6F or 0x73) {
                Assert.True(i + 4 <= il.Length, $"Truncated method token in {declaringType.FullName}.{method.Name}");
                var token = BitConverter.ToInt32(il, i);
                i += 4;
                var resolved = module.ResolveMethod(token, typeArgs, methodArgs);
                if (resolved != null)
                    results.Add(resolved);
                continue;
            }

            if (op == 0xFE) {
                Assert.True(i < il.Length, $"Truncated 0xFE opcode in {declaringType.FullName}.{method.Name}");
                var second = il[i++];
                if (second is 0x06 or 0x07) {
                    Assert.True(i + 4 <= il.Length, $"Truncated ldftn/ldvirtftn token in {declaringType.FullName}.{method.Name}");
                    var token = BitConverter.ToInt32(il, i);
                    i += 4;
                    var resolved = module.ResolveMethod(token, typeArgs, methodArgs);
                    if (resolved != null)
                        results.Add(resolved);
                    continue;
                }

                i += TwoByteIlOperandSize(second);
                continue;
            }

            i += SingleByteIlOperandSize(il, op, i);
        }

        Assert.Equal(il.Length, i);
        return results;
    }

    private static int TwoByteIlOperandSize(byte second) => second switch {
        0x09 or 0x0A or 0x0B or 0x0C or 0x0D or 0x0E => 2,
        0x15 or 0x16 or 0x1C => 4,
        0x12 or 0x19 => 1,
        _ => 0
    };

    private static int SingleByteIlOperandSize(byte[] il, byte op, int index) => op switch {
        >= 0x2B and <= 0x37 => 1,
        0x0E or 0x0F or 0x10 or 0x11 or 0x12 or 0x13 or 0x1F or 0xDE => 1,
        0x20 or 0x22 or 0x29 or 0x38 or 0x39 or 0x3A or 0x3B or 0x3C or 0x3D or 0x3E or 0x3F or 0x40 or
            0x41 or 0x42 or 0x43 or 0x44 or 0x70 or 0x71 or 0x72 or 0x74 or 0x75 or 0x79 or 0x7B or
            0x7C or 0x7D or 0x7E or 0x7F or 0x80 or 0x81 or 0x8C or 0x8D or 0x8F or 0xA3 or 0xA4 or
            0xA5 or 0xC2 or 0xC6 or 0xD0 or 0xDD => 4,
        0x21 or 0x23 => 8,
        0x45 => 4 + 4 * BitConverter.ToInt32(il, index),
        _ => 0
    };
}
