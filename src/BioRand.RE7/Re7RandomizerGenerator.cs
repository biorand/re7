using BioRand.RE7.Modifiers;
using BioRand.RE7.Scenes;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7;

internal sealed class Re7RandomizerGenerator : ReeRandomizerGenerator, IReeRandomizerContext, IDisposable {
    internal const string CampaignName = "ethan";

    internal const string PauseInventoryConfigKey = "pause-inventory";
    internal const string DisableMiaOpeningDamageConfigKey = "disable-mia-opening-damage";
    internal const string SkipTitlePromptConfigKey = "skip-title-prompt";
    internal const string SkipCutscenesConfigKey = "skip-cutscenes";
    internal const string RandomEnemyDropsConfigKey = "random-enemy-drops";
    internal const string RandomEventsConfigKey = "random-events";
    internal const string DebugDownloadDataConfigKey = "debug-download-data";
    internal const string DebugForceREFrameworkConfigKey = "debug-force-reframework";
    internal const string DebugDownloadREFrameworkNightlyConfigKey = "debug-download-reframework-nightly";

    private const string REFrameworkNightlyUrl =
        "https://github.com/praydog/REFramework-nightly/releases/latest/download/RE7.zip";

    private static readonly HttpClient Http = new();

    private static readonly string[] REFrameworkScriptPaths = [
        "BioRand7.lua",
        "BioRand7/config.lua",
        "BioRand7/context.lua",
        "BioRand7/crafting.lua",
        "BioRand7/cutscene_skip.lua",
        "BioRand7/data.lua",
        "BioRand7/dlc_ch9_item.lua",
        "BioRand7/dlc_ch9_pool.lua",
        "BioRand7/dlc_ch9_throwable.lua",
        "BioRand7/dlc_content.lua",
        "BioRand7/dlc_enemies.lua",
        "BioRand7/dlc_gauntlet.lua",
        "BioRand7/dlc_grenade.lua",
        "BioRand7/dlc_grenade_pool.lua",
        "BioRand7/dlc_weapon_player.lua",
        "BioRand7/dlc_weapons.lua",
        "BioRand7/em3300_explosions.lua",
        "BioRand7/em8000_knee_down.lua",
        "BioRand7/enemy_drops.lua",
        "BioRand7/game.lua",
        "BioRand7/inventory.lua",
        "BioRand7/inventory_pause.lua",
        "BioRand7/logger.lua",
        "BioRand7/madhouse_saves.lua",
        "BioRand7/mia_opening_damage.lua",
        "BioRand7/object_cache.lua",
        "BioRand7/random_events.lua",
        "BioRand7/reload_speed.lua",
        "BioRand7/rng.lua",
        "BioRand7/static_mia.lua",
        "BioRand7/title_prompt.lua",
        "BioRand7/spawn_groups.lua",
        "BioRand7/spawn_group_engine.lua",
        "BioRand7/spawn_group_static.lua",
        "BioRand7/ui.lua",
    ];

    private const string RuntimeScriptDirectory = "reframework/autorun";
    internal const string RuntimeModuleDirectory = "reframework/autorun/BioRand7";
    internal const string RuntimeDataDirectory = "reframework/data/BioRand7";
    private const string RuntimeConfigFile = "config.json";
    private const string RuntimeSpawnGroupsFile = "spawn_groups.json";

    internal const string DevLuaPath = "reframework/autorun/biorand_dev.lua";
    internal const string TrainerLuaPath = "reframework/autorun/biorand_trainer.lua";
    internal static readonly ImmutableArray<string> DebugArtifactFiles = [DevLuaPath, TrainerLuaPath];

#if DEBUG
    private const bool IsDebugBuild = true;
#else
    private const bool IsDebugBuild = false;
#endif

    internal static readonly ImmutableArray<string> RuntimeFiles = [
        .. REFrameworkScriptPaths.Select(path => $"{RuntimeScriptDirectory}/{path}"),
        $"{RuntimeDataDirectory}/{RuntimeConfigFile}",
        $"{RuntimeDataDirectory}/{RuntimeSpawnGroupsFile}",
        .. DebugArtifactFiles,
    ];

    private static readonly string[] OptionsThatRequireREFramework = [
        DebugForceREFrameworkConfigKey,
        MadhouseSaveModifier.ConfigKey,
        DisableMiaOpeningDamageConfigKey,
        PauseInventoryConfigKey,
        SkipCutscenesConfigKey,
        SkipTitlePromptConfigKey,
        InventoryManagementModifier.ConfigKey,
        RandomEventsConfigKey,
        StartingInventoryModifier.RandomSkillsEthanConfigKey,
        StartingInventoryModifier.RandomSkillsMiaConfigKey,
        RecipeModifier.AddNewRecipesConfigKey,
        WeaponModifier.RandomizeReloadSpeedConfigKey,
        StartingInventoryModifier.RandomEthanConfigKey,
        StartingInventoryModifier.RandomMiaConfigKey,
        StartingInventoryModifier.AdditionalGunEthanConfigKey,
        StartingInventoryModifier.AdditionalGunMiaConfigKey,
        ExtraPlacementModifier.AdditionalItemsConfigKey,
        BirdCageModifier.RandomMagnumConfigKey,
        BirdCageModifier.RandomDrugsAndPowerCoinsConfigKey,
    ];

    private readonly SharedVanillaFiles? _sharedVanillaFiles;
    private readonly SceneScope _sceneScope;
    private readonly ConcurrentDictionary<string, byte[]?> _inputFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> _outputFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> _additionalOutputFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _additionalOutputAssetBundles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RandomizerOutputAsset> _seedOutputAssets = [];
    private Lazy<IPakFile?> _inputPakFile;
    private DebugRecipeTable? _debugRecipes;

    public Re7RandomizerGenerator(
        IReeRandomizer randomizer, RandomizerInput input, RandomizerOptions options, IRandomizerProgress progress)
        : base(randomizer, input, options, progress) {
        _sharedVanillaFiles = SharedVanillaFiles.For(options.GameInputPath ?? "");
        _sceneScope = new SceneScope(new GeneratorSceneEnvironment(this), allowModeUpgrade: true);
        _inputPakFile = OpenInputPakFile();
        SheetSource = (GetConfigOption<bool>(DebugDownloadDataConfigKey), this.IsDebugger);
    }

    internal SceneScope SceneScope => _sceneScope;

    internal void CommitScenes() => _sceneScope.CommitAll();

    internal (bool Download, bool DownloadDebuggerData) SheetSource { get; }

    public void Dispose() {
        _sceneScope.Dispose();
        var inputPakFile = _inputPakFile;
        _inputPakFile = OpenInputPakFile();
        if (inputPakFile.IsValueCreated) {
            (inputPakFile.Value as IDisposable)?.Dispose();
        }
    }

    private Lazy<IPakFile?> OpenInputPakFile() => new(() =>
        Options.GameInputPath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase)
            ? new PatchedPakFile(Options.GameInputPath)
            : ExportingMod ? new RePakCollection(Options.GameInputPath) : null);

    public override RszTypeRepository TypeRepository => EmbeddedData.RszTypeRepository;

    public int PakVersion { get; set; } = 1;
    public override string PakName => GetPakName(PakVersion);

    internal static string SharedAssetPakName => GetPakName(2);

    internal bool IsInputPakOpen => _inputPakFile.IsValueCreated && _inputPakFile.Value != null;

    private static string GetPakName(int version) => $"re_chunk_000.pak.patch_{version:000}.pak";

    public bool ExportingMod { get; init; }

    internal DebugRecipeTable DebugRecipes => _debugRecipes ??= this.IsDebugger
        ? DebugRecipeTable.Parse(GetService<DynamicData>().GetData(DynamicDataName.DebugRecipes)
            ?? throw new InvalidDataException("Unable to get Debug Recipes data."))
        : DebugRecipeTable.Disabled;

    internal bool DebugArtifacts => Options.Beta || IsDebugBuild;

    internal bool IsREFrameworkRequired()
        => DebugRecipes.Enabled
           || GetService<SpawnGroupService>().Membership.Count != 0
           || GetConfigOption<bool>(EnemyModifier.RandomEnemiesConfigKey)
           || GetConfigOption<double>(EnemyModifier.ExtraEnemyAmountConfigKey) > 0
           || (GetConfigOption<bool>(ItemModifier.RandomItemsConfigKey) && GetConfigOption<bool>(ItemModifier.ReplaceWeaponsConfigKey))
           || GetConfigOption<bool>(RandomEnemyDropsConfigKey)
           || (DlcContent.IsAllowed(this) && GetConfigOption<bool>(ItemRandomizer.AllowDlcItemsConfigKey))
           || DlcEnemies.IsEnabled(this)
           || OptionsThatRequireREFramework.Any(option => GetConfigOption<bool>(option)
               && (DlcContent.IsAllowed(this) || option is not (StartingInventoryModifier.RandomSkillsEthanConfigKey or StartingInventoryModifier.RandomSkillsMiaConfigKey)));

    public override byte[]? GetSupplementFile(string path) => EmbeddedData.TryGetFile(path);

    public new byte[]? TryGetFile(string path) {
        _sceneScope.FlushIfDirty(path);
        return TryGetRawFile(path);
    }

    internal byte[]? TryGetRawFile(string path) {
        if (_outputFiles.TryGetValue(path, out var data))
            return data;

        if (_additionalOutputFiles.TryGetValue(path, out data))
            return data;

        if (_sharedVanillaFiles != null)
            return _sharedVanillaFiles.GetOrRead(path);

        return _inputFiles.GetOrAdd(path, ReadInputFile);
    }

    internal bool HasRawFile(string path) => TryGetRawFile(path) != null;

    internal bool HasWrittenFile(string path) => _outputFiles.ContainsKey(path);

    internal ScnFile GetRawScnFile(string path) {
        var data = TryGetRawFile(path) ?? throw new FileNotFoundException(path);
        return new ScnFile(FileVersions.SceneFileVersion, data);
    }

    private byte[]? ReadInputFile(string path) {
        byte[]? data;
        if (_inputPakFile.Value is { } pak) {
            data = pak.GetEntryData(path);
        } else {
            var fullPath = Path.Combine(Options.GameInputPath, path);
            data = File.Exists(fullPath) ? File.ReadAllBytes(fullPath) : null;
        }

        if (data != null)
            SharedVanillaFiles.Track(data);
        return data;
    }

    internal void SetInputFile(string path, byte[] data) {
        _inputFiles[path] = data;
        SharedVanillaFiles.Track(data);
        _sceneScope.Invalidate(path);
    }

    public new void SetFile(string path, byte[] data) {
        SetRawFile(path, data);
        _sceneScope.Invalidate(path);
    }

    internal void SetRawFile(string path, byte[] data) {
        _outputFiles[path] = data;
        if (_sharedVanillaFiles != null)
            SharedVanillaFiles.Track(data);
    }

    internal void SetAdditionalOutputAssetFile(string path, byte[] data) => _additionalOutputFiles[path] = data;

    internal bool HasAdditionalOutputAssetBundle(string name) => _additionalOutputAssetBundles.ContainsKey(name);

    internal void MarkAdditionalOutputAssetBundle(string name) => _additionalOutputAssetBundles[name] = 0;

    internal ImmutableDictionary<string, byte[]> GetOutputFilesSnapshot() => Snapshot(_outputFiles);

    internal ImmutableDictionary<string, byte[]> GetAdditionalOutputFilesSnapshot() => Snapshot(_additionalOutputFiles);

    internal ImmutableDictionary<string, byte[]> GetShippedSeedFilesSnapshot()
        => SeedFiles().ToImmutableDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.OrdinalIgnoreCase);

    private static ImmutableDictionary<string, byte[]> Snapshot(ConcurrentDictionary<string, byte[]> files)
        => files.ToImmutableDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.OrdinalIgnoreCase);

    internal void AddOutputAsset(RandomizerOutputAsset asset) => _seedOutputAssets[asset.Key] = asset;

    internal string? GetLogFile(string name)
        => base.GetAdditionalFiles().TryGetValue(name, out var content) ? Encoding.UTF8.GetString(content) : null;

    internal RandomizerOutput BuildOutput() => new(BuildAssets(), Instructions, RequiredUserTags);

    public override void GenerateCampaigns() {
        try {
            StalePatchGuard.ThrowIfInputLayersBiorandPatch(Options.GameInputPath);
            WithInvariantCulture(() => {
                var dynamicData = GetService<DynamicData>();
                if (dynamicData.DownloadEnabled) {
                    Progress.RunTask("Downloading latest spreadsheet data from Google Sheets", dynamicData.PrefetchAll);
                }

                var imports = DlcImports.GetSteps(this);
                if (!imports.IsEmpty) {
                    Progress.RunTask("Importing DLC content", () => DlcImports.Apply(this));
                }

                GenerateCampaign(CampaignName);
            });
        }
        catch {
            Dispose();
            throw;
        }
    }

    protected override void OnAfterModify() {
        _sceneScope.CommitAll();

        var logger = new RandomizerLogger();
        GetService<FlagService>().Save(logger);
        AddLogFile($"flags_{CampaignName}.log", logger.Output);

        var walkthrough = GetService<WalkthroughService>();
        if (walkthrough.HasContent) {
            AddOutputAsset(walkthrough.CreateAsset(Input.Seed));
        }
    }

    protected override string Instructions => """
        <p class="mt-3">What should I do if my game crashes?</p>
        <ol class="list-decimal text-gray-300" style="margin-left: 3rem;">
          <li>Reload from last checkpoint and try again.</li>
          <li>Alter the enemy sliders slightly or reduce the number temporarily. This will reshuffle the enemies. Reload from last checkpoint and try again.</li> <li>As a last resort, change your seed, and reload from last checkpoint.</li>
        </ol>
        """;

    protected override string RequiredUserTags => Options.Beta ? Re7Randomizer.TesterTag : "";

    protected override ImmutableArray<RandomizerOutputAsset> BuildAssets() {
        ImmutableArray<RandomizerOutputAsset> assets = [];
        try {
            WithInvariantCulture(() => {
                var common = GetAdditionalFiles();
                assets = [
                    new RandomizerOutputAsset(
                        "1-patch",
                        "Patch",
                        "Extract all contents of this ZIP into the folder containing re7.exe. Includes all required shared assets. " +
                        "Install REFramework separately when required, and remove any previous BioRand seed first. " +
                        "Use this instead of the Fluffy Mod ZIP.",
                        $"biorand-{Randomizer.GameMoniker}-{Input.Seed}.zip",
                        BuildPatchZip(common)),
                    new RandomizerOutputAsset(
                        "2-fluffy",
                        "Fluffy Mod",
                        "Enable this ZIP in Fluffy Mod Manager for RE7 RT/DX12. Includes shared assets. " +
                        "Install REFramework separately when required, and disable any previous BioRand seed first. " +
                        "Use this instead of the Patch ZIP.",
                        $"biorand-{Randomizer.GameMoniker}-{Input.Seed}-mod.zip",
                        BuildFluffyModZip(common)),
                    .. _seedOutputAssets.Values.OrderBy(asset => asset.Key, StringComparer.Ordinal),
                ];
            });
        }
        finally {
            Dispose();
        }

        return assets;
    }

    protected override ImmutableDictionary<string, byte[]> GetAdditionalFiles() {
        var result = base.GetAdditionalFiles().ToBuilder();
        var withREFramework = IsREFrameworkRequired();
        result["config.json"] = Encoding.UTF8.GetBytes(GetEffectiveConfiguration().ToJsonString());
        result["requirements.txt"] = Encoding.UTF8.GetBytes(
            "Requires Resident Evil 7 Steam RT/DX12.\n" + GetContentRequirement() + "\n" +
            (withREFramework ? "Requires REFramework for RE7 RT.\n" : "") +
            "Remove the previous BioRand seed and start a new game.\n");
        if (DlcEnemies.IsEnabled(this)) {
            result[RuntimeArgs.Path] = RuntimeArgs.LargerHeaps;
        }

        if (withREFramework) {
            foreach (var scriptPath in REFrameworkScriptPaths) {
                var autorunPath = $"{RuntimeScriptDirectory}/{scriptPath}";
                result[autorunPath] = EmbeddedData.GetFile(autorunPath);
            }

            result[$"{RuntimeDataDirectory}/{RuntimeConfigFile}"] = GetREFrameworkConfigBytes();
            result[$"{RuntimeDataDirectory}/{RuntimeSpawnGroupsFile}"] = JsonSerializer.SerializeToUtf8Bytes(
                GetService<SpawnGroupService>().Manifest, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (DebugArtifacts) {
                result[DevLuaPath] = EmbeddedData.GetFile("lua/shared/biorand_dev.lua");
                result[TrainerLuaPath] = EmbeddedData.GetFile("lua/shared/biorand_trainer.lua");
            }
        }

        if (GetConfigOption<bool>(DebugDownloadREFrameworkNightlyConfigKey)) {
            var zipBytes = Http.GetByteArrayAsync(REFrameworkNightlyUrl).GetAwaiter().GetResult();
            using var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
            result["dinput8.dll"] = zip.GetEntry("dinput8.dll")!.GetBytes();
        }

        return result.ToImmutable();
    }

    private JsonObject GetEffectiveConfiguration() {
        var config = JsonNode.Parse(Input.Configuration.ToJson())?.AsObject() ?? [];
        config[DlcContent.BaseGameOnlyConfigKey] = GetConfigOption(DlcContent.BaseGameOnlyConfigKey, true);
        return config;
    }

    private string GetContentRequirement()
        => GetConfigOption(DlcContent.BaseGameOnlyConfigKey, true)
            ? "Base Game Only: no DLC required. DLC content options are overridden."
            : "DLC content enabled: use an installation with all DLC installed.";

    private byte[] GetREFrameworkConfigBytes() {
        var config = GetEffectiveConfiguration();
        config["biorand-seed"] = Input.Seed;
        config["debug-recipes-enabled"] = DebugRecipes.Enabled;
        return Encoding.UTF8.GetBytes(config.ToJsonString());
    }

    private byte[] BuildPatchZip(ImmutableDictionary<string, byte[]> common) {
        var companions = common;
        if (!_additionalOutputFiles.IsEmpty) {
            companions = companions.Add(GetPakName(PakVersion + 1), SeedPakWriter.Write(SharedAssetFiles(), SeedPakWriter.SharedAssetLevel));
        }

        CompanionFiles = companions;
        (Randomizer as Re7Randomizer)?.CompanionFilesBuilt?.Invoke(companions);
        var entries = common.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        entries.Add(new(GetPakName(PakVersion), BuildSeedPak()));
        entries.AddRange(companions.Where(x => !common.ContainsKey(x.Key)));
        return BuildZipFile(entries);
    }

    internal ImmutableDictionary<string, byte[]> CompanionFiles { get; private set; } =
        ImmutableDictionary<string, byte[]>.Empty;

    private byte[] BuildFluffyModZip(ImmutableDictionary<string, byte[]> common) {
        var entries = common.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        entries.AddRange(SharedAssetFiles());
        entries.AddRange(SeedFiles());
        entries.Add(new("pic.jpg", EmbeddedData.GetFile("modimage.jpg")));
        entries.Add(new("modinfo.ini", GetModInfo()));
        return BuildZipFile(entries);
    }

    private IEnumerable<KeyValuePair<string, byte[]>> SharedAssetFiles()
        => Ordered(_additionalOutputFiles).Where(x => !_outputFiles.ContainsKey(x.Key));

    private static IEnumerable<KeyValuePair<string, byte[]>> Ordered(ConcurrentDictionary<string, byte[]> files)
        => files.OrderBy(x => x.Key, StringComparer.Ordinal);

    private IEnumerable<KeyValuePair<string, byte[]>> SeedFiles()
        => Ordered(_outputFiles)
            .Where(x => x.Key != StalePatchGuard.SeedMarkerPath)
            .Where(x => !IsUnchangedMainGameFile(x.Key, x.Value))
            .Append(new(StalePatchGuard.SeedMarkerPath, [.. StalePatchGuard.SeedMarkerData]));

    private bool IsUnchangedMainGameFile(string path, byte[] data)
        => MainGamePak.Contains(path)
           && _inputFiles.GetOrAdd(path, ReadInputFile) is { } input
           && input.AsSpan().SequenceEqual(data);

    internal byte[] BuildSeedPak() => SeedPakWriter.Write(SeedFiles(), SeedPakWriter.SeedFileLevel);

    private static byte[] BuildZipFile(IEnumerable<KeyValuePair<string, byte[]>> entries) {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true)) {
            foreach (var (path, data) in entries) {
                using var entry = zip.CreateEntry(path, CompressionLevel.Fastest).Open();
                entry.Write(data);
            }
        }

        return stream.ToArray();
    }

    private byte[] GetModInfo() {
        var withREFramework = IsREFrameworkRequired();
        var version = VersionHelper.GetVersion(Assembly.GetExecutingAssembly());
        var name = $"BioRand - {Sanitize(Input.ProfileName)} [{Input.Seed}]";
        var description = SanitizeParagraph(
            $"{Sanitize(Input.ProfileName)} by {Sanitize(Input.ProfileAuthor)} [{Input.Seed}]\n" +
            Input.ProfileDescription + "\n\n" +
            "Requires the Steam RT/DX12 version of RE7. Enable only one BioRand seed at a time. " +
            GetContentRequirement() + " " +
            "Shared assets are included; do not also install the Patch ZIP." +
            (withREFramework ? " Install REFramework for RE7 RT separately." : ""));

        var lines = new List<string> {
            $"name={name}",
            $"version={version.Major}.{version.Minor}.{version.Build} ({Randomizer.Version})",
            $"description={description}",
            "screenshot=pic.jpg",
            $"author=BioRand 7 by {Randomizer.Author}",
            "category=!Other > Misc",
        };
        if (withREFramework) {
            lines.Add("requirement=RE Framework");
        }

        lines.Add("");
        return Encoding.UTF8.GetBytes(string.Join('\n', lines));
    }

    private static string SanitizeParagraph(string? s) => (s ?? "").Trim().ReplaceLineEndings("\\n");

    private static string Sanitize(string? s) => (s ?? "").Trim().ReplaceLineEndings(" ");

    private static void WithInvariantCulture(Action action) {
        var thread = Thread.CurrentThread;
        var (culture, uiCulture) = (thread.CurrentCulture, thread.CurrentUICulture);
        thread.CurrentCulture = CultureInfo.InvariantCulture;
        thread.CurrentUICulture = CultureInfo.InvariantCulture;
        try {
            action();
        }
        finally {
            thread.CurrentCulture = culture;
            thread.CurrentUICulture = uiCulture;
        }
    }
}
