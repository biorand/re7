using IntelOrca.Biohazard.REE.Animation;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Commands;

internal sealed record DlcWeaponManifestResult(
    ImmutableDictionary<string, ImmutableArray<string>> Manifests,
    ImmutableArray<string> UnresolvedReferences,
    ImmutableArray<string> UnreadableAssets) {
    public ImmutableArray<string> AllAssets => [.. Manifests.Values
        .SelectMany(x => x)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.Ordinal)];
}

internal static partial class DlcWeaponManifestGenerator {
    public const string WeaponManifestName = "dlc_weapon_assets.txt";
    public const string GauntletManifestName = "dlc_gauntlet_assets.txt";
    public const string GrenadeManifestName = "dlc_grenade_assets.txt";
    public const string Ch9ThrowableManifestName = "dlc_ch9_throwable_assets.txt";

    public static ImmutableArray<string> ManifestNames { get; } = [
        WeaponManifestName,
        GauntletManifestName,
        GrenadeManifestName,
        Ch9ThrowableManifestName,
    ];

    private const string NativePrefix = "natives/stm/";
    private const string StreamingPrefix = "natives/stm/streaming/";
    private const string Ch8ScenePath = "ch8/scenes/chapter8.scn";
    private const string Ch9ScenePath = "ch9/scenes/chapter/chapter9.scn";
    private const string Ch9IngameScenePath = "ch9/scenes/chapter/c09_ingame.scn";
    private const string GauntletCollisionPath = "ch9/collision/collider/player/pl9000/pl9000.rcol";
    private const string StakeBombMotionPath = "CH9/Animation/Player/pl9000/motlist/pl9000_LiquidBomb.motlist";

    private static readonly ImmutableArray<uint> GauntletBankTypes = [5, 6, 7, 8];
    private static readonly ImmutableArray<uint> GrenadeBankTypes = [260, 270, 280];
    private static readonly ImmutableArray<uint> Ch9ThrowableBankTypes = [300, 310];

    [GeneratedRegex(@"\.\d+(\.stm)?$", RegexOptions.IgnoreCase)]
    private static partial Regex VersionSuffixRegex();

    [GeneratedRegex(@"^natives/stm/sound/resource/snd_eventlist_(.+)\.wel\.11$", RegexOptions.IgnoreCase)]
    private static partial Regex EventListNameRegex();

    public static DlcWeaponManifestResult Collect(IPakFile pak)
        => Collect(pak, EmbeddedData.PakList, EmbeddedData.RszTypeRepository, MainGamePak.Contains);

    public static DlcWeaponManifestResult Collect(
        IPakFile pak,
        PakList pakList,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset) {
        var resolver = new PakPathResolver(pakList);
        var unresolved = new SortedSet<string>(StringComparer.Ordinal);
        var unreadable = new SortedSet<string>(StringComparer.Ordinal);

        var settingsByChapter = DlcCampaignWeapons.Sources
            .Select(w => w.Chapter)
            .Distinct()
            .ToDictionary(chapter => chapter, chapter => ReadItemSettings(pak, rszRepo, chapter));

        var manifests = ImmutableDictionary.CreateBuilder<string, ImmutableArray<string>>(StringComparer.Ordinal);
        manifests[WeaponManifestName] = CollectWeaponManifest(pak, resolver, rszRepo, isMainGameAsset, settingsByChapter, unresolved, unreadable);
        manifests[GauntletManifestName] = CollectGauntletManifest(pak, resolver, rszRepo, isMainGameAsset, settingsByChapter, unresolved, unreadable);
        manifests[GrenadeManifestName] = CollectGrenadeManifest(pak, resolver, rszRepo, isMainGameAsset, settingsByChapter, unresolved, unreadable);
        manifests[Ch9ThrowableManifestName] = CollectCh9ThrowableManifest(pak, resolver, rszRepo, isMainGameAsset, settingsByChapter, unresolved, unreadable);

        return new DlcWeaponManifestResult(
            manifests.ToImmutable(),
            [.. unresolved],
            [.. unreadable]);
    }

    public static IReadOnlyDictionary<string, int> RewriteManifests(string dataDirectory, DlcWeaponManifestResult result) {
        var written = new Dictionary<string, int>(StringComparer.Ordinal);
        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        foreach (var name in ManifestNames) {
            var assets = result.Manifests[name];
            var path = Path.Combine(dataDirectory, name);
            var content = string.Join("\n", assets) + "\n";
            File.WriteAllText(path, content, utf8NoBom);
            written[name] = assets.Length;
        }
        return written;
    }

    internal static ImmutableArray<string> ExtractUtf16Paths(byte[] data) {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = ImmutableArray.CreateBuilder<string>();
        for (var offset = 0; offset < 2; offset++) {
            var sb = new StringBuilder();
            for (var i = offset; i + 1 < data.Length; i += 2) {
                var c = (char)(data[i] | (data[i + 1] << 8));
                if (c >= 32 && c < 127) {
                    sb.Append(c);
                } else {
                    FlushCandidate(sb, seen, results);
                }
            }
            FlushCandidate(sb, seen, results);
        }
        return results.ToImmutable();
    }

    private static void FlushCandidate(StringBuilder sb, HashSet<string> seen, ImmutableArray<string>.Builder results) {
        if (sb.Length >= 4) {
            var value = sb.ToString();
            if ((value.Contains('/') || value.Contains('\\')) && value.Contains('.') && seen.Add(value)) {
                results.Add(value);
            }
        }
        sb.Clear();
    }

    private static ImmutableArray<string> CollectWeaponManifest(
        IPakFile pak,
        PakPathResolver resolver,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset,
        Dictionary<int, Dictionary<string, RszObjectNode>> settingsByChapter,
        SortedSet<string> unresolved,
        SortedSet<string> unreadable) {
        var candidates = DlcCampaignWeapons.Sources
            .Where(w => w.Adapter is DlcWeaponAdapter.Knife or DlcWeaponAdapter.Gun or DlcWeaponAdapter.SpiritBlade)
            .ToArray();
        var (roots, adaptedPrefabs) = BuildCandidateRoots(candidates, settingsByChapter, resolver);
        roots.AddRange(ReadMotbankSlots(pak, DlcWeaponMotions.ChrisBankPath, [DlcWeaponMotions.MachineGunBankType]));

        var leaves = candidates
            .Select(w => DlcWeaponCatalog.SettingsPath(w.Chapter))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return WalkClosure(pak, resolver, rszRepo, isMainGameAsset, roots, leaves, adaptedPrefabs, unresolved, unreadable);
    }

    private static ImmutableArray<string> CollectGauntletManifest(
        IPakFile pak,
        PakPathResolver resolver,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset,
        Dictionary<int, Dictionary<string, RszObjectNode>> settingsByChapter,
        SortedSet<string> unresolved,
        SortedSet<string> unreadable) {
        var candidates = DlcCampaignWeapons.Sources
            .Where(w => w.Adapter == DlcWeaponAdapter.Gauntlet)
            .ToArray();
        var (roots, adaptedPrefabs) = BuildCandidateRoots(candidates, settingsByChapter, resolver);
        roots.AddRange(ReadMotbankSlots(pak, DlcWeaponMotions.JoeBankPath, GauntletBankTypes));
        roots.Add(GauntletCollisionPath);

        var ingameScene = ReadScene(pak, rszRepo, Ch9IngameScenePath.SceneFile());
        foreach (var handName in new[] { "Pl9000HandR", "Pl9000HandL" }) {
            var hand = EnumerateGameObjects(ingameScene).Single(g => g.Name == handName);
            foreach (var component in hand.Components.Where(c => c.Type.Name == "via.render.Mesh")) {
                roots.AddRange(ExtractRszReferences(component));
            }
        }

        return WalkClosure(pak, resolver, rszRepo, isMainGameAsset, roots, [], adaptedPrefabs, unresolved, unreadable);
    }

    private static ImmutableArray<string> CollectGrenadeManifest(
        IPakFile pak,
        PakPathResolver resolver,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset,
        Dictionary<int, Dictionary<string, RszObjectNode>> settingsByChapter,
        SortedSet<string> unresolved,
        SortedSet<string> unreadable) {
        var candidates = DlcCampaignWeapons.Sources
            .Where(w => w.Adapter == DlcWeaponAdapter.Grenade)
            .ToArray();
        var (roots, adaptedPrefabs) = BuildCandidateRoots(candidates, settingsByChapter, resolver);
        roots.AddRange(ReadMotbankSlots(pak, DlcWeaponMotions.ChrisBankPath, GrenadeBankTypes));

        var chapterScene = ReadScene(pak, rszRepo, Ch8ScenePath.SceneFile());
        var shellManager = EnumerateGameObjects(chapterScene)
            .Single(g => g.Components.Any(c => c.Type.Name == "app.CH8ShellManager"))
            .Components.Single(c => c.Type.Name == "app.CH8ShellManager");
        roots.AddRange(ExtractRszReferences(shellManager));

        return WalkClosure(pak, resolver, rszRepo, isMainGameAsset, roots, [], adaptedPrefabs, unresolved, unreadable);
    }

    private static ImmutableArray<string> CollectCh9ThrowableManifest(
        IPakFile pak,
        PakPathResolver resolver,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset,
        Dictionary<int, Dictionary<string, RszObjectNode>> settingsByChapter,
        SortedSet<string> unresolved,
        SortedSet<string> unreadable) {
        var candidates = DlcCampaignWeapons.Sources
            .Where(w => w.Adapter is DlcWeaponAdapter.Ch9Throwable or DlcWeaponAdapter.Ch9Item)
            .ToArray();
        var (roots, adaptedPrefabs) = BuildCandidateRoots(candidates, settingsByChapter, resolver);
        roots.AddRange(ReadMotbankSlots(pak, DlcWeaponMotions.JoeBankPath, Ch9ThrowableBankTypes));
        roots.Add(StakeBombMotionPath);

        var chapterScene = ReadScene(pak, rszRepo, Ch9ScenePath.SceneFile());
        var shellManager = EnumerateGameObjects(chapterScene)
            .Single(g => g.Components.Any(c => c.Type.Name == "app.CH9ShellManager"))
            .Components.Single(c => c.Type.Name == "app.CH9ShellManager");
        roots.AddRange(ExtractRszReferences(shellManager));

        return WalkClosure(pak, resolver, rszRepo, isMainGameAsset, roots, [], adaptedPrefabs, unresolved, unreadable);
    }

    private static (List<string> Roots, HashSet<string> AdaptedPrefabs) BuildCandidateRoots(
        IEnumerable<DlcWeaponSource> candidates,
        Dictionary<int, Dictionary<string, RszObjectNode>> settingsByChapter,
        PakPathResolver resolver) {
        var roots = new List<string>();
        var adaptedPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in candidates) {
            roots.Add(candidate.SourceResourceScene);
            if (!settingsByChapter[candidate.Chapter].TryGetValue(candidate.ItemId, out var itemNode)) {
                throw new InvalidDataException($"Missing DLC item entry '{candidate.ItemId}' in chapter {candidate.Chapter} settings.");
            }
            var itemRefs = ExtractRszReferences(itemNode);
            roots.AddRange(itemRefs);
            if (itemNode["ItemPrefab"] is RszObjectNode prefabObj
                && prefabObj["Path"] is RszResourceNode prefabPath
                && !string.IsNullOrEmpty(prefabPath.Value)
                && resolver.Resolve(prefabPath.Value) is { } resolvedPrefab) {
                adaptedPrefabs.Add(resolvedPrefab);
            }
        }
        return (roots, adaptedPrefabs);
    }

    private static ImmutableArray<string> WalkClosure(
        IPakFile pak,
        PakPathResolver resolver,
        RszTypeRepository rszRepo,
        Func<string, bool> isMainGameAsset,
        IEnumerable<string> rootReferences,
        IEnumerable<string> leafReferences,
        HashSet<string> adaptedPrefabs,
        SortedSet<string> unresolved,
        SortedSet<string> unreadable) {
        var assets = new SortedSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();

        void Enqueue(string rawReference, string source, bool traverse) {
            var resolved = resolver.Resolve(rawReference);
            if (resolved == null) {
                unresolved.Add($"{source} -> {rawReference}");
                return;
            }
            if (isMainGameAsset(resolved)) {
                return;
            }
            assets.Add(resolved);
            if (traverse && visited.Add(resolved)) {
                queue.Enqueue(resolved);
            }
        }

        foreach (var leaf in leafReferences) {
            Enqueue(leaf, "<leaf>", traverse: false);
        }
        foreach (var root in rootReferences) {
            Enqueue(root, "<root>", traverse: true);
        }

        while (queue.Count > 0) {
            var current = queue.Dequeue();
            if (resolver.ResolveStreamingCounterpart(current) is { } streaming && !isMainGameAsset(streaming)) {
                assets.Add(streaming);
            }

            var data = pak.GetEntryData(current);
            if (data == null) {
                unreadable.Add(current);
                if (InferBankFromEventList(current, resolver) is { } inferredBank && !isMainGameAsset(inferredBank)) {
                    assets.Add(inferredBank);
                }
                continue;
            }

            foreach (var raw in ExtractFileReferences(current, data, rszRepo, adaptedPrefabs.Contains(current))) {
                Enqueue(raw, current, traverse: true);
            }
        }

        return [.. assets];
    }

    private static string? InferBankFromEventList(string welPath, PakPathResolver resolver) {
        var match = EventListNameRegex().Match(welPath);
        if (!match.Success) {
            return null;
        }
        return resolver.Resolve($"Sound/Wwise/{match.Groups[1].Value}.bnk");
    }

    private static IEnumerable<string> ExtractFileReferences(
        string pakPath, byte[] data, RszTypeRepository rszRepo, bool stripAdaptedComponents) {
        var lower = pakPath.ToLowerInvariant();
        if (lower.EndsWith(".scn.20", StringComparison.Ordinal)) {
            var scn = new ScnFile(FileVersions.SceneFileVersion, data);
            return scn.Resources.Concat(ExtractRszReferences(scn.ReadScene(rszRepo)));
        }

        if (lower.EndsWith(".pfb.17", StringComparison.Ordinal)) {
            var pfb = new PfbFile(FileVersions.PfbFileVersion, data);
            if (stripAdaptedComponents) {
                return EnumerateGameObjects(pfb.ReadScene(rszRepo))
                    .SelectMany(go => go.Components)
                    .Where(c => !DlcWeaponImporter.StrippedAdapterComponents.Contains(c.Type.Name))
                    .SelectMany(ExtractRszReferences);
            }
            return pfb.Resources.Concat(ExtractRszReferences(pfb.ReadScene(rszRepo)));
        }

        if (lower.EndsWith(".user.2", StringComparison.Ordinal)) {
            var user = new UserFile(data);
            return user.GetObjects(rszRepo).SelectMany(ExtractRszReferences);
        }

        if (lower.EndsWith(".motbank.3", StringComparison.Ordinal)) {
            return new MotbankFile(data).Items
                .Select(item => item.Path)
                .Where(path => !string.IsNullOrEmpty(path));
        }

        if (lower.EndsWith(".mdf2.21", StringComparison.Ordinal)
            || lower.EndsWith(".efx.2818689", StringComparison.Ordinal)
            || lower.EndsWith(".uvs.7", StringComparison.Ordinal)
            || lower.EndsWith(".wcc.2", StringComparison.Ordinal)
            || lower.EndsWith(".wel.11", StringComparison.Ordinal)
            || lower.EndsWith(".wcrb.5", StringComparison.Ordinal)
            || lower.EndsWith(".wcsw.5", StringComparison.Ordinal)
            || lower.EndsWith(".wcmsw.4", StringComparison.Ordinal)) {
            return ExtractUtf16Paths(data);
        }

        return [];
    }

    private static List<string> ExtractRszReferences(IRszNodeContainer root) {
        var refs = new List<string>();
        root.Visit(node => {
            if (node is RszResourceNode resource && !string.IsNullOrEmpty(resource.Value)) {
                refs.Add(resource.Value);
            } else if (node is RszUserDataNode userData && !string.IsNullOrEmpty(userData.Path)) {
                refs.Add(userData.Path);
            }
        });
        return refs;
    }

    private static Dictionary<string, RszObjectNode> ReadItemSettings(IPakFile pak, RszTypeRepository rszRepo, int chapter) {
        var path = DlcWeaponCatalog.SettingsPath(chapter);
        var data = pak.GetEntryData(path)
            ?? throw new InvalidDataException($"Missing DLC item settings: {path}");
        var root = new UserFile(data).GetObjects(rszRepo)[0];
        var settings = (RszArrayNode)root["_Settings"];
        var result = new Dictionary<string, RszObjectNode>(StringComparer.Ordinal);
        foreach (RszObjectNode item in settings.Children) {
            result[item.Get<string>("ItemDataID")] = item;
        }
        return result;
    }

    private static IEnumerable<string> ReadMotbankSlots(IPakFile pak, string motbankPath, IEnumerable<uint> bankTypes) {
        var data = pak.GetEntryData(motbankPath)
            ?? throw new InvalidDataException($"Missing player motion bank: {motbankPath}");
        var wanted = bankTypes.ToHashSet();
        return new MotbankFile(data).Items
            .Where(item => item.BankId == 0 && wanted.Contains(item.BankType))
            .Select(item => item.Path)
            .Where(path => !string.IsNullOrEmpty(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static RszScene ReadScene(IPakFile pak, RszTypeRepository rszRepo, string scenePath) {
        var data = pak.GetEntryData(scenePath)
            ?? throw new InvalidDataException($"Missing DLC scene: {scenePath}");
        return new ScnFile(FileVersions.SceneFileVersion, data).ReadScene(rszRepo);
    }

    private static IEnumerable<RszGameObject> EnumerateGameObjects(IRszSceneNode node) {
        if (node is RszGameObject gameObject) {
            yield return gameObject;
        }
        foreach (var child in node.Children) {
            foreach (var sub in EnumerateGameObjects(child)) {
                yield return sub;
            }
        }
    }

    internal sealed class PakPathResolver {
        private readonly HashSet<string> _exactEntries;
        private readonly Dictionary<string, List<string>> _byUnversioned;

        public PakPathResolver(PakList pakList) {
            _exactEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _byUnversioned = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in pakList.Entries) {
                var normalized = entry.Replace('\\', '/').ToLowerInvariant();
                _exactEntries.Add(normalized);
                if (!normalized.StartsWith(NativePrefix, StringComparison.Ordinal)) {
                    continue;
                }
                var relative = normalized[NativePrefix.Length..];
                var unversioned = VersionSuffixRegex().Replace(relative, "");
                if (!_byUnversioned.TryGetValue(unversioned, out var list)) {
                    list = [];
                    _byUnversioned[unversioned] = list;
                }
                list.Add(normalized);
            }
        }

        public string? Resolve(string rawReference) {
            var cleaned = rawReference.Trim().TrimStart('@').Replace('\\', '/');
            if (string.IsNullOrEmpty(cleaned)) {
                return null;
            }
            if (cleaned.StartsWith(NativePrefix, StringComparison.OrdinalIgnoreCase)) {
                cleaned = cleaned[NativePrefix.Length..];
            }
            var exact = (NativePrefix + cleaned).ToLowerInvariant();
            if (_exactEntries.Contains(exact)) {
                return exact;
            }
            var unversioned = VersionSuffixRegex().Replace(cleaned, "");
            if (_byUnversioned.TryGetValue(unversioned, out var matches)) {
                return matches.FirstOrDefault(m => !m.StartsWith(StreamingPrefix, StringComparison.Ordinal)) ?? matches[0];
            }
            return null;
        }

        public string? ResolveStreamingCounterpart(string pakPath) {
            if (!pakPath.StartsWith(NativePrefix, StringComparison.OrdinalIgnoreCase)
                || pakPath.StartsWith(StreamingPrefix, StringComparison.OrdinalIgnoreCase)) {
                return null;
            }
            var candidate = (StreamingPrefix + pakPath[NativePrefix.Length..]).ToLowerInvariant();
            return _exactEntries.Contains(candidate) ? candidate : null;
        }
    }
}
