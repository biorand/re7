using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.BioRand.REE.Extensions;
using IntelOrca.Biohazard.REE.Messages;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.IO.Compression;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public static class RandomizerTest {
    private const string TestPAKPathEnvVariable = "BIORAND_RE7_TEST_PAK";
    private const string PAKName = "biorand-re7.pak";

    private static readonly string BiorandDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".biorand"
    );

    private static readonly string LocalPAKPath = Path.Combine(
        BiorandDirectory,
        PAKName
    );

    private static readonly Lazy<string> PakPath = new(ResolvePAKPath);
    private const int DefaultTestingSeed = 0x42424242;

    public static string InputPakPath => PakPath.Value;

    public static RandomizerConfiguration CreateFeatureTestConfiguration(
        Action<RandomizerConfiguration>? configure = null) {
        var configuration = Re7RandomizerConfigurationDefinition.Create().GetDefault();

        configuration["debug-download-data"] = false;

        configuration[DlcContent.BaseGameOnlyConfigKey] = false;
        configuration["allow-bonus-items"] = false;
        configuration["allow-dlc-items"] = true;

        configuration["randomized-messages"] = false;
        configuration[SubtitleModifier.ConfigKey] = false;
        configuration["random-enemies"] = false;
        configuration["extra-enemy-amount"] = 0.0;
        configuration["enemy-multiplier"] = 1.0;
        configuration["random-enemy-speed"] = false;
        configuration["random-enemy-damage"] = false;
        configuration["random-enemy-drops"] = false;
        configuration["boss-random-health"] = false;
        configuration["enemy-random-health"] = false;
        foreach (var drop in ItemDrops.HighValueDrops) {
            configuration[$"enemy-drop-valuable-{drop}"] = false;
        }

        configuration["random-items"] = false;
        configuration["random-key-item-locations"] = false;
        configuration["madhouse-normal-saves"] = false;
        configuration["disable-mia-opening-damage"] = false;
        configuration["pause-inventory"] = false;
        configuration["skip-title-prompt"] = false;
        configuration["skip-intro-movies"] = false;
        configuration["skip-car-drive-intro"] = false;
        configuration["inventory-unrestricted-management"] = false;
        configuration["replace-madhouse-tapes"] = false;
        configuration["replace-weapons"] = false;
        configuration["random-bird-cage-magnum"] = false;
        configuration["random-bird-cage-drugs-coins"] = false;
        configuration["additional-items"] = false;
        configuration["additional-wooden-crates"] = false;
        foreach (var drop in ItemDrops.GenericDrops) {
            configuration[$"item-drop-ratio-{ItemDrops.GetConfigId(drop)}"] = ItemDrops.GetDefaultGenericDropRatio(drop);
        }

        foreach (var drop in ItemDrops.HighValueDrops) {
            configuration[$"item-drop-valuable-{drop}"] = false;
        }

        configuration["random-starting-inventory-ethan"] = false;
        configuration["random-starting-inventory-mia"] = false;
        configuration["random-starting-inventory-additional-gun-ethan"] = false;
        configuration["random-starting-inventory-additional-gun-mia"] = false;
        configuration["random-starting-inventory-vhs"] = false;
        configuration["random-starting-inventory-skills-ethan"] = false;
        configuration["random-starting-inventory-skills-mia"] = false;
        configuration["random-starting-inventory-size-ethan"] = "12";
        configuration["random-starting-inventory-size-mia"] = "12";
        foreach (var item in ItemDefinitionRepository.Default.Items.Where(item => item.IsStackLimitConfigurable)) {
            configuration[item.StackLimitConfigId] = item.MaxStack;
        }

        configuration["player-random-max-health"] = false;
        configuration["player-random-reload-speed"] = false;
        configuration["player-random-psychostimulants"] = false;

        configuration["recipes-add-new"] = false;

        configuration["weapon-mod-damage"] = false;
        configuration["weapon-mod-ammo-capacity"] = false;
        configuration["weapon-mod-reload-speed"] = false;
        foreach (var stat in WeaponModifier.GunStatRandomizations) {
            configuration[stat.ToggleConfigId] = false;
        }

        configuration["random-events"] = false;

        configure?.Invoke(configuration);
        return configuration;
    }

    public static (ZipArchive, PakFile) Run(string configJson, int seed = DefaultTestingSeed) {
        var output = RunOutput(configJson, seed);

        var zipAsset = output.Assets.FirstOrDefault(asset => asset.Key == "1-patch")?.Data.Unzip();
        Assert.NotNull(zipAsset);

        return (
            zipAsset,
            new PakFile(
                zipAsset
                    .Entries
                    .Single(entry => entry.Name == "re_chunk_000.pak.patch_001.pak")
                    .GetBytes()
            )
        );
    }

    public static RandomizerOutput RunOutput(
        string configJson,
        int seed = DefaultTestingSeed) {
        var input = new RandomizerInput(){
            Seed = seed,
            Configuration = RandomizerConfiguration.FromJson(configJson)
        };

        var options = new RandomizerOptions { GameInputPath = InputPakPath };
        var generator = new Re7Randomizer()
            .CreateGeneratorAsync(input, options, new DummyRandomizerProgress()).GetAwaiter().GetResult();
        using var disposable = (IDisposable)generator;
        var output = generator.GenerateAsync().GetAwaiter().GetResult();
        Assert.NotNull(output);
        return output;
    }

    internal static RandomizerRunResult RunState(
        Action<RandomizerConfiguration>? configure = null,
        int seed = DefaultTestingSeed,
        Action<Re7RandomizerGenerator>? prepareRandomizer = null) {
        var configuration = CreateFeatureTestConfiguration(configure);
        var input = new RandomizerInput(){
            Seed = seed,
            UserName = "behavior-tests",
            ProfileName = "Behavior Tests",
            ProfileAuthor = "xUnit",
            ProfileDescription = "Randomizer behavior test profile.",
            Configuration = configuration
        };

        var randomizer = TestGenerator.Create(input, InputPakPath);
        var dynamicData = randomizer.GetService<DynamicData>();
        dynamicData.SetData(
            DynamicDataName.EnemyLimits,
            System.Text.Encoding.UTF8.GetBytes("SceneFile,MaxEnemies,Comment\r\n"));
        dynamicData.SetData(DynamicDataName.DebugRecipes, EmbeddedData.GetFile("debug_recipes.csv"));
        dynamicData.SetData(DynamicDataName.DebugStartItems, EmbeddedData.GetFile("debug_start_items.csv"));
        prepareRandomizer?.Invoke(randomizer);
        var beforeRepository = TestGenerator.Create(input, InputPakPath);
        randomizer.GenerateCampaigns();

        return new RandomizerRunResult(randomizer, beforeRepository);
    }

    private static string ResolvePAKPath() {
        var configuredPath = Environment.GetEnvironmentVariable(TestPAKPathEnvVariable);
        if (!string.IsNullOrWhiteSpace(configuredPath)) {
            if (!File.Exists(configuredPath)) {
                throw new FileNotFoundException("Configured baseline PAK not found.", configuredPath);
            }

            return configuredPath;
        }

        if (File.Exists(LocalPAKPath)) {
            return LocalPAKPath;
        }

        var embeddedPAK = EmbeddedData.TryGetFile(PAKName);
        if (embeddedPAK is not null) {
            Directory.CreateDirectory(BiorandDirectory);
            File.WriteAllBytes(LocalPAKPath, embeddedPAK);
            return LocalPAKPath;
        }

        throw new FileNotFoundException(
            $"Baseline {PAKName} not found. Put it at {LocalPAKPath} or set {TestPAKPathEnvVariable}.");
    }
}

public sealed class DefaultRandomizerRunFixture : IDisposable {
    private readonly Lazy<RandomizerRunResult> _result = new(() => RandomizerTest.RunState());

    public RandomizerRunResult Result => _result.Value;

    public void Dispose() {
        if (_result.IsValueCreated) {
            _result.Value.Dispose();
        }
    }
}

public sealed class RandomizerRunResult : IDisposable {
    private readonly Re7RandomizerGenerator _randomizer;
    private readonly Re7RandomizerGenerator _beforeRepository;

    internal RandomizerRunResult(Re7RandomizerGenerator randomizer, Re7RandomizerGenerator beforeRepository) {
        _randomizer = randomizer;
        _beforeRepository = beforeRepository;
        _changedFiles = new(_randomizer.GetOutputFilesSnapshot);
        _additionalAssetFiles = new(_randomizer.GetAdditionalOutputFilesSnapshot);
        _shippedSeedFiles = new(_randomizer.GetShippedSeedFilesSnapshot);
    }

    private readonly Lazy<ImmutableDictionary<string, byte[]>> _changedFiles;
    private readonly Lazy<ImmutableDictionary<string, byte[]>> _additionalAssetFiles;
    private readonly Lazy<ImmutableDictionary<string, byte[]>> _shippedSeedFiles;

    public ImmutableDictionary<string, byte[]> ChangedFiles => _changedFiles.Value;
    public ImmutableDictionary<string, byte[]> AdditionalAssetFiles => _additionalAssetFiles.Value;
    public ImmutableDictionary<string, byte[]> ShippedSeedFiles => _shippedSeedFiles.Value;
    internal Re7RandomizerGenerator Randomizer => _randomizer;
    internal ItemRandomizer ItemRandomizer => _randomizer.GetService<ItemRandomizer>();
    internal ItemPlacementService ItemPlacementService => _randomizer.GetService<ItemPlacementService>();
    internal AreaService AreaService => _randomizer.GetService<AreaService>();

    public string ProcessLog =>
        _randomizer.GetLogFile($"process_{Re7RandomizerGenerator.CampaignName}.log") +
        _randomizer.GetLogFile($"flags_{Re7RandomizerGenerator.CampaignName}.log");

    public byte[] ReadBeforeBytes(string path)
        => _beforeRepository.TryGetFile(path) ?? throw new InvalidOperationException($"Missing baseline file '{path}'.");

    public byte[] ReadAfterBytes(string path)
        => _randomizer.TryGetFile(path) ??
           throw new InvalidOperationException($"Missing output file '{path}'.");

    public T ReadBeforeUserFile<T>(string path) => _beforeRepository.DeserializeUserFile<T>(path);

    public T ReadAfterUserFile<T>(string path) => _randomizer.DeserializeUserFile<T>(path);

    public MsgFile ReadBeforeMsgFile(string path) => _beforeRepository.GetMsgFile(path);

    public MsgFile ReadAfterMsgFile(string path) => _randomizer.GetMsgFile(path);

    public RszScene ReadBeforeScene(string path)
        => _beforeRepository.GetScnFile(path).ReadScene(_beforeRepository.TypeRepository);

    public RszScene ReadAfterScene(string path)
        => _randomizer.GetScnFile(path).ReadScene(_randomizer.TypeRepository);

    public RszScene ReadAfterPfb(string path)
        => new PfbFile(FileVersions.PfbFileVersion, ReadAfterBytes(path))
            .ReadScene(_randomizer.TypeRepository);

    public bool WasFileModified(string path) => ChangedFiles.ContainsKey(path);

    public void Dispose() {
        _beforeRepository.Dispose();
        _randomizer.Dispose();
    }
}
