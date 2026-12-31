using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using Enums.app.GameManager;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests.TestInfrastructure;

internal sealed class InMemoryModifierFixture {
    internal const string Chapter1LevelFsmScenePath = "natives/stm/leveldesign/fsm/chapter1/levelfsm_c01.scn.20";
    internal static readonly Guid MadhouseScorpionKeyBirdCageGuid = new("c5f2b3fd-0732-468a-b8d6-017a8f1f20f2");

    private static readonly string[] DefaultBirdCageScenes = [
        RandomizerTestPaths.BirdCageScenePath,
        "leveldesign/itemset/chapter3/mainhouse_hall/hard.scn".SceneFile(),
        "environment/scene/chapter4/c04_cottage.scn".SceneFile(),
        "leveldesign/itemset/chapter4/shipoutside/hard.scn".SceneFile(),
    ];

    public InMemorySceneEnvironment Environment { get; } = new();
    public RszTypeRepository TypeRepository => Environment.TypeRepository;

    public InMemoryModifierFixture AddScene(string path, RszScene scene) {
        Environment.AddScene(path, scene);
        return this;
    }

    public InMemoryModifierFixture AddUserFile(string path, RszObjectNode root) {
        Environment.AddUserFile(path, root);
        return this;
    }

    public InMemoryModifierFixture AddUserFile<T>(string path, T value) where T : notnull {
        Environment.AddUserFile(path, value);
        return this;
    }

    public InMemoryModifierFixture AddChapterJumpScene(ChapterNo guestHouseJump = ChapterNo.Chapter1) {
        var jump = TypeRepository.Serialize(new app.ChapterJumpData {
            Enabled = true,
            JumpPositionName = "ChapterJumpData_c01",
            JumpChapter = guestHouseJump,
            IsGetPlayerPos = false,
        });
        var gameObject = CreateGameObject(RandomizerTestPaths.GuestHouseJumpGuid, "ChapterJumpData_c01", jump);
        return AddScene(RandomizerTestPaths.ChapterJumpScenePath, CreateScene(CreateFolder("ChapterJumpData", gameObject)));
    }

    public InMemoryModifierFixture AddDefaultBirdCageScenes() {
        var trailerCages = new[] {
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000001"),
                "sm1001_CoinBox_Magnum",
                "Magnum",
                1,
                9),
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000002"),
                "sm1002_CoinBox_Steroids",
                "Stimulant",
                1,
                3),
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000003"),
                "sm1003_CoinBox_Stabilizer",
                "Depressant",
                1,
                5),
        };
        var mainHallHardCages = new[] {
            CreateBirdCage(
                MadhouseScorpionKeyBirdCageGuid,
                "sm1004_CoinBox_ScorpionKey",
                "MorgueKey",
                1,
                3),
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000005"),
                "sm1005_CoinBox_MainHallHard",
                "Stimulant",
                1,
                3,
                Quaternion.Normalize(new Quaternion(0.4f, 0.2f, 0.1f, 0.9f))),
        };
        var cottageCages = new[] {
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000006"),
                "sm1006_CoinBox_Cottage",
                "Stimulant",
                1,
                3),
        };
        var shipOutsideHardCages = new[] {
            CreateBirdCage(
                new Guid("10000000-0000-0000-0000-000000000007"),
                "sm1007_CoinBox_ShipOutside",
                "Depressant",
                1,
                5),
        };

        AddScene(DefaultBirdCageScenes[0], CreateScene(CreateFolder("BirdCages", trailerCages)));
        AddScene(DefaultBirdCageScenes[1], CreateScene(CreateFolder("BirdCages", mainHallHardCages)));
        AddScene(DefaultBirdCageScenes[2], CreateScene(CreateFolder("BirdCages", cottageCages)));
        AddScene(DefaultBirdCageScenes[3], CreateScene(CreateFolder("BirdCages", shipOutsideHardCages)));
        return this;
    }

    public InMemoryModifierFixture AddStartingInventoryUserFiles(
        IEnumerable<app.AddItemListData.Data>? ethan = null,
        IEnumerable<app.AddItemListData.Data>? clancy = null,
        IEnumerable<app.AddItemListData.Data>? mia = null,
        IEnumerable<app.AddItemListData.Data>? miaVhs = null) {
        AddUserFile(RandomizerTestPaths.EthanInventoryPath, new app.AddItemListData {
            _AddItems = ethan?.ToList() ?? [new() { ItemDataID = "MiaDriversLicense", Num = 1 }],
        });
        AddUserFile(RandomizerTestPaths.ClancyInventoryPath, new app.AddItemListData {
            _AddItems = clancy?.ToList() ?? [],
        });
        AddUserFile(RandomizerTestPaths.MiaInventoryPath, new app.AddItemListData {
            _AddItems = mia?.ToList() ?? [],
        });
        AddUserFile(RandomizerTestPaths.MiaVhsInventoryPath, new app.AddItemListData {
            _AddItems = miaVhs?.ToList() ?? [],
        });
        return this;
    }

    public InMemoryModifierFixture AddMainHouseStartScenes(uint transferUid = 4242) {
        var addItemListType = TypeRepository.FromName("app.AddItemListData")!;
        var addItem = TypeRepository.Create("app.AddItem")
            .Set("v0_Enabled", true)
            .Set("v1_Modified", false)
            .Set("v2_UID", 100u)
            .Set("v3_ListNo", (byte)1)
            .Set("Inventory", new RszUserDataNode(addItemListType, "LevelDesign/Fsm/Chapter1/Other/Ch1_StartInventory.user"));

        var c01Source = CreateGameObject(
            new Guid("20000000-0000-0000-0000-000000000001"),
            "0_MiaPhoto_AddItem",
            addItem);
        AddScene(Chapter1LevelFsmScenePath, CreateScene(CreateFolder("Fsm", c01Source)));

        var copySave = TypeRepository.Create("app.fsm.CopySaveItem2ItemBox")
            .Set("v0_Enabled", true)
            .Set("v1_Modified", false)
            .Set("v2_UID", transferUid)
            .Set("v3_ListNo", (byte)2);
        var forceSave = TypeRepository.Create("app.ForceFsmSave")
            .Set("Enabled", true);

        var c03Target = CreateGameObject(
            new Guid("20000000-0000-0000-0000-000000000002"),
            StartingInventoryModifier.MainHouseStartObject,
            copySave,
            forceSave);
        AddScene(StartingInventoryModifier.MainHouseStartScene, CreateScene(CreateFolder("Fsm", c03Target)));
        return this;
    }

    public RszGameObject CreateBirdCage(
        Guid containerGuid,
        string name,
        string itemId,
        int itemCount,
        int coinCount,
        Quaternion? itemRotation = null) {
        var reaction = TypeRepository.Serialize(new app.ItemSelectReaction {
            Enabled = true,
            ReactionSettings = [
                new app.ItemSelectReaction.ReactionSetting {
                    ItemID = "Coin",
                    StateName = "InsertCoin",
                    Result = Enums.app.ItemSelectReaction.Result.Success,
                }
            ],
        });
        var coinCounter = TypeRepository.Serialize(new app.CoinCounter {
            Enabled = true,
            CoinMax = coinCount,
        });
        var gimmick = CreateGameObject(
            DeriveGuid(containerGuid, 1),
            "CoinBox_Gimmick",
            reaction,
            coinCounter);

        var itemTransform = TypeRepository.Create("via.Transform")
            .Set("Rotation", itemRotation ?? Quaternion.Identity);
        var item = TypeRepository.Create("app.Item")
            .Set("Enabled", true)
            .Set("ItemDataID", itemId)
            .Set("ItemStackNum", itemCount)
            .Set("SaveGUID", DeriveGuid(containerGuid, 3));
        var mesh = TypeRepository.Create("via.render.Mesh")
            .Set("Mesh", new RszResourceNode("Props/default/default.mesh"))
            .Set("Material", new RszResourceNode("Props/default/default.mdf2"));
        var itemHolder = CreateGameObject(
            DeriveGuid(containerGuid, 2),
            "CoinBox_Item",
            itemTransform,
            item,
            mesh);

        var containerTransform = TypeRepository.Create("via.Transform");
        return CreateGameObject(containerGuid, name, containerTransform)
            .WithChildren([gimmick, itemHolder]);
    }

    public RszGameObject CreateGameObject(Guid guid, string name, params RszObjectNode[] components) {
        var settings = TypeRepository.Create("via.GameObject")
            .Set("Name", name)
            .Set("Update", true)
            .Set("Draw", true);
        return new RszGameObject(guid, "", settings, [.. components], []);
    }

    public RszFolder CreateFolder(string name, params IRszSceneNode[] children) {
        var settings = TypeRepository.Create("via.Folder")
            .Set("Name", name)
            .Set("Update", true)
            .Set("Draw", true)
            .Set("Standby", true);
        return new RszFolder(settings, [.. children]);
    }

    public static RszScene CreateScene(params IRszSceneNode[] children) => new([.. children]);

    public InMemoryModifierRunResult Run<TModifier>(
        Action<RandomizerConfiguration>? configure = null,
        int seed = TestGenerator.DefaultSeed,
        Action<Re7RandomizerGenerator>? prepareRandomizer = null,
        bool includeLogState = false) where TModifier : Modifier
        => Run(
            context => [(Modifier)Activator.CreateInstance(typeof(TModifier), context)!],
            configure,
            seed,
            prepareRandomizer,
            includeLogState);

    public InMemoryModifierRunResult Run(
        Func<IReeRandomizerContext, IReadOnlyList<Modifier>> createModifiers,
        Action<RandomizerConfiguration>? configure = null,
        int seed = TestGenerator.DefaultSeed,
        Action<Re7RandomizerGenerator>? prepareRandomizer = null,
        bool includeLogState = false) {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(configure);
        var input = new RandomizerInput {
            Seed = seed,
            UserName = "inmemory-tests",
            ProfileName = "In-Memory Tests",
            ProfileAuthor = "xUnit",
            ProfileDescription = "In-memory modifier test profile.",
            Configuration = configuration,
        };

        var generator = TestGenerator.Create(input, "");
        try {
            var beforeFiles = Environment.Files.ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value.ToArray(),
                StringComparer.OrdinalIgnoreCase);

            foreach (var (path, data) in beforeFiles) {
                generator.SetInputFile(path, data);
            }

            var dynamicData = generator.GetService<DynamicData>();
            dynamicData.SetData(DynamicDataName.EnemyLimits, Encoding.UTF8.GetBytes("SceneFile,MaxEnemies,Comment\r\n"));
            dynamicData.SetData(DynamicDataName.DebugRecipes, EmbeddedData.GetFile("debug_recipes.csv"));
            dynamicData.SetData(DynamicDataName.DebugStartItems, EmbeddedData.GetFile("debug_start_items.csv"));

            prepareRandomizer?.Invoke(generator);

            var logger = new RandomizerLogger();
            var modifiers = createModifiers(generator);
            if (includeLogState) {
                foreach (var modifier in modifiers) {
                    modifier.LogState(logger);
                }
            }

            foreach (var modifier in modifiers) {
                modifier.Apply(logger);
            }

            generator.CommitScenes();
            return new InMemoryModifierRunResult(generator, beforeFiles, logger.Output);
        } catch {
            generator.Dispose();
            throw;
        }
    }

    private static Guid DeriveGuid(Guid seed, byte salt) {
        var bytes = seed.ToByteArray();
        bytes[14] ^= salt;
        return new Guid(bytes);
    }
}

internal sealed class InMemoryModifierRunResult : IDisposable {
    private readonly Re7RandomizerGenerator _generator;
    private readonly ImmutableDictionary<string, byte[]> _beforeFiles;
    private readonly Lazy<ImmutableDictionary<string, byte[]>> _changedFiles;
    private readonly Lazy<ImmutableDictionary<string, byte[]>> _additionalAssetFiles;
    private readonly Lazy<ImmutableDictionary<string, byte[]>> _shippedSeedFiles;

    internal InMemoryModifierRunResult(
        Re7RandomizerGenerator generator,
        ImmutableDictionary<string, byte[]> beforeFiles,
        string processLog) {
        _generator = generator;
        _beforeFiles = beforeFiles;
        ProcessLog = processLog;
        _changedFiles = new(_generator.GetOutputFilesSnapshot);
        _additionalAssetFiles = new(_generator.GetAdditionalOutputFilesSnapshot);
        _shippedSeedFiles = new(_generator.GetShippedSeedFilesSnapshot);
    }

    public ImmutableDictionary<string, byte[]> ChangedFiles => _changedFiles.Value;
    public ImmutableDictionary<string, byte[]> AdditionalAssetFiles => _additionalAssetFiles.Value;
    public ImmutableDictionary<string, byte[]> ShippedSeedFiles => _shippedSeedFiles.Value;
    public string ProcessLog { get; }
    internal Re7RandomizerGenerator Randomizer => _generator;

    public byte[] ReadBeforeBytes(string path)
        => _beforeFiles.TryGetValue(path, out var data)
            ? data
            : throw new InvalidOperationException($"Missing baseline file '{path}'.");

    public byte[] ReadAfterBytes(string path)
        => _generator.TryGetFile(path)
           ?? throw new InvalidOperationException($"Missing output file '{path}'.");

    public T ReadBeforeUserFile<T>(string path)
        => RszSerializer.Deserialize<T>(new UserFile(ReadBeforeBytes(path)).GetObjects(_generator.TypeRepository)[0])!;

    public T ReadAfterUserFile<T>(string path) => _generator.DeserializeUserFile<T>(path);

    public RszScene ReadBeforeScene(string path)
        => new ScnFile(FileVersions.SceneFileVersion, ReadBeforeBytes(path)).ReadScene(_generator.TypeRepository);

    public RszScene ReadAfterScene(string path)
        => new ScnFile(FileVersions.SceneFileVersion, ReadAfterBytes(path)).ReadScene(_generator.TypeRepository);

    public bool WasFileModified(string path) => ChangedFiles.ContainsKey(path);

    public RandomizerOutput BuildOutput() => _generator.BuildOutput();

    public void Dispose() => _generator.Dispose();
}
