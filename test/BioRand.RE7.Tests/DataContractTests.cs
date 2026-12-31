using BioRand.RE7.Services;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class DataContractTests {
    private static readonly Assembly Library = typeof(EmbeddedData).Assembly;

    private static string DataRoot
        => Path.Combine(RepoHygieneTests.FindRepoRoot(), "src", "BioRand.RE7", EmbeddedData.DataDirectoryName);

    private static IEnumerable<string> DataFiles()
        => Directory.EnumerateFiles(DataRoot, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(DataRoot, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

    private static readonly Dictionary<DynamicDataName, string> SheetHeaders = new() {
        [DynamicDataName.ItemPlacements] =
            "IsExtra,Tags,Comment,Id,Enabled,StackNum,EasyNum,HardNum,Difficulty,Chapter,Guid,SaveGuid," +
            "PosX,PosY,PosZ,RotX,RotY,RotZ,RotW,GameObjectName,SceneFile,Mesh,Material,Dlc",
        [DynamicDataName.Recipes] =
            "Enabled,Pool,Count1_Min,Count1_Max,Item1,Count2_Min,Count2_Max,Item2," +
            "OutputCount_Min,OutputCount_Max,OutputItem,Comment",
        [DynamicDataName.Enemies] =
            "EnemyID,Name,Tags,Include,Exclude,Comment,Enabled,Dlc,IsSpawnInfo,Chapter," +
            "PosX,PosY,PosZ,RotX,RotY,RotZ,RotW,Guid,SceneFile,SpawnGroup",
        [DynamicDataName.ExtraEnemies] =
            "Enabled,Id,Include,Exclude,Comment,SceneFile,Chapter,PosX,PosY,PosZ,RotX,RotY,RotZ,RotW,SpawnGroup",
        [DynamicDataName.EnemyLimits] = "SceneFile,Label,MaxEnemies,Comment",
        [DynamicDataName.Messages] = "MsgFileName,TextName,OriginalText,Replacement",
        [DynamicDataName.BirdCages] = "Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds,Comment",
        [DynamicDataName.DebugStartItems] = "ItemId,Quantity,Comment",
        [DynamicDataName.BirthdaySkills] =
            "ItemDataID,Name,PassiveSkillUserPath,InventoryDescription,AttackChangeRate,MeleeAttackChangeRate," +
            "DyingAttackChangeRate,StunChangeRate,MaxHealthChangeValue,DamageChangeRate," +
            "IdleAutoRecoverySpeedChangeValue,GuardDamageCutRateChangeValue,WalkSpeedChangeRate,MoveSpeedChangeRate," +
            "DyingMoveSpeedChangeRate,ReloadSpeedChangeRate,HitTimeBonusChangeRate,KillTimeBonusChangeRate," +
            "DamageTimeBonusChangeRate,IsBulletStackNumInfinity,IsPsychostimulantEffectInfinity",
        [DynamicDataName.DebugRecipes] = DebugRecipeTableTests.Header,
        [DynamicDataName.SpawnGroups] = "Name,Parameter,State,X,Y,Z,Radius,Time,Notes",
    };

    private static int HeaderRow(DynamicDataName name) => name == DynamicDataName.DebugRecipes ? 3 : 0;

    private static readonly Dictionary<string, string> RowTypeFiles = new(StringComparer.Ordinal) {
        ["BioRand.RE7.Metadata.AreaDefinition"] = "areas.csv",
        ["BioRand.RE7.Metadata.EnemySceneLimit"] = File(DynamicDataName.EnemyLimits),
        ["BioRand.RE7.Metadata.SpawnGroupTable+Row"] = File(DynamicDataName.SpawnGroups),
        ["BioRand.RE7.Models.ItemPlacement"] = File(DynamicDataName.ItemPlacements),
        ["BioRand.RE7.Modifiers.BirdCageModifier+BirdCageReplacement"] = File(DynamicDataName.BirdCages),
        ["BioRand.RE7.Modifiers.ExtraEnemyPlacement"] = File(DynamicDataName.ExtraEnemies),
        ["BioRand.RE7.Modifiers.MessageModifier+TextReplacementModel"] = File(DynamicDataName.Messages),
        ["BioRand.RE7.Modifiers.RecipeModifier+RecipeModel"] = File(DynamicDataName.Recipes),
        ["BioRand.RE7.Modifiers.StartingInventoryModifier+DebugStartItem"] = File(DynamicDataName.DebugStartItems),
        ["BioRand.RE7.Services.BirthdaySkillInventoryImport+BirthdaySkillValueRow"] = File(DynamicDataName.BirthdaySkills),
        ["BioRand.RE7.Services.EnemyPlacementService+PlacementRow"] = File(DynamicDataName.Enemies),
        ["BioRand.RE7.Services.EnemySceneLimitService+EnemyPlacementRow"] = File(DynamicDataName.Enemies),
        ["BioRand.RE7.Services.SpawnGroupService+PlacementRow"] = File(DynamicDataName.Enemies),
    };

    private static string File(DynamicDataName name) => DynamicData.GetFileName(name)!;

    [Fact]
    public void EveryDataFile_IsEmbeddedUnderTheNameEmbeddedDataAsksFor() {
        var files = DataFiles().ToArray();
        Assert.NotEmpty(files);

        var expected = files.Select(file => $"BioRand.RE7.{EmbeddedData.DataDirectoryName}.{file.Replace('/', '.')}");
        var missing = expected.Except(Library.GetManifestResourceNames(), StringComparer.Ordinal);

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryEmbeddedDataFile_HasTheBytesOfItsSourceFile() {
        foreach (var file in DataFiles()) {
            var embedded = EmbeddedData.TryGetFile(file);
            Assert.True(embedded != null, $"{file} cannot be read through EmbeddedData.");
            Assert.True(System.IO.File.ReadAllBytes(Path.Combine(DataRoot, file)).AsSpan().SequenceEqual(embedded),
                $"{file} is embedded with other bytes than its source file. Rebuild the library.");
        }
    }

    [Fact]
    public void EveryJsonGzipAndZipFile_IsWellFormed() {
        foreach (var file in DataFiles()) {
            var data = EmbeddedData.GetFile(file);
            if (file.EndsWith(".json", StringComparison.Ordinal)) {
                var error = Record.Exception(() => JsonDocument.Parse(data).Dispose());
                Assert.True(error == null, $"{file}: {error?.Message}");
            } else if (file.EndsWith(".gz", StringComparison.Ordinal)) {
                using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
                var error = Record.Exception(() => gzip.CopyTo(Stream.Null));
                Assert.True(error == null, $"{file}: {error?.Message}");
            } else if (file.EndsWith(".zip", StringComparison.Ordinal)) {
                var error = Record.Exception(() => {
                    using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
                    Assert.NotEmpty(zip.Entries);
                });
                Assert.True(error == null, $"{file}: {error?.Message}");
            }
        }
    }

    [Fact]
    public void EverySheetTable_HasAnEmbeddedCsvWithItsExpectedHeader() {
        var files = DataFiles().ToHashSet(StringComparer.Ordinal);
        var sheets = new DynamicData(download: false);
        Assert.Equal(Enum.GetValues<DynamicDataName>().Order(), SheetHeaders.Keys.Order());

        foreach (var (name, header) in SheetHeaders) {
            var file = DynamicData.GetFileName(name);
            Assert.True(file != null && files.Contains(file), $"{name}: '{file}' is not a file in data/.");
            Assert.Equal(System.IO.File.ReadAllBytes(Path.Combine(DataRoot, file!)), sheets.GetData(name));
            Assert.True(header.Split(',').SequenceEqual(Header(file!, HeaderRow(name))),
                $"{file}: header is '{string.Join(',', Header(file!, HeaderRow(name)))}', expected '{header}'.");
        }

        var tableFiles = SheetHeaders.Keys.Select(File).ToArray();
        Assert.Equal(tableFiles.Length, tableFiles.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void RowTypeList_CoversEveryCsvDeserializeCall() {
        var deserialize = typeof(Csv).GetMethod(nameof(Csv.Deserialize))!;
        var rowTypes = ArchitectureInvariantTests.EnumerateMethodCalls(Library)
            .Select(call => call.Target)
            .OfType<MethodInfo>()
            .Where(method => method.IsConstructedGenericMethod && method.GetGenericMethodDefinition() == deserialize)
            .Select(method => method.GetGenericArguments()[0].FullName!)
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(RowTypeFiles.Keys.Order(StringComparer.Ordinal), rowTypes);
    }

    [Fact]
    public void EveryRowProperty_HasAColumnInItsFile() {
        var missing = new List<string>();
        foreach (var (typeName, file) in RowTypeFiles) {
            var columns = Header(file, HeaderRow(file)).ToHashSet(StringComparer.Ordinal);
            missing.AddRange(RowProperties(Library.GetType(typeName, throwOnError: true)!)
                .Where(property => !columns.Contains(property.Name))
                .Select(property => $"{file}: no column for {typeName}.{property.Name}"));
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryEmbeddedCsv_ParsesIntoItsRowTypes() {
        var deserialize = typeof(Csv).GetMethod(nameof(Csv.Deserialize))!;
        foreach (var (typeName, file) in RowTypeFiles) {
            var type = Library.GetType(typeName, throwOnError: true)!;
            var error = Record.Exception(() => deserialize.MakeGenericMethod(type).Invoke(null, [EmbeddedData.GetFile(file)]));
            Assert.True(error == null, $"{file} as {typeName}: {(error?.InnerException ?? error)?.Message}");
        }

        var debugRecipes = Record.Exception(() => DebugRecipeTable.Parse(EmbeddedData.GetFile(File(DynamicDataName.DebugRecipes))));
        Assert.True(debugRecipes == null, $"{File(DynamicDataName.DebugRecipes)}: {debugRecipes?.Message}");
    }

    private static int HeaderRow(string file)
        => file == File(DynamicDataName.DebugRecipes) ? HeaderRow(DynamicDataName.DebugRecipes) : 0;

    private static IEnumerable<PropertyInfo> RowProperties(Type type)
        => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .Where(property => property.GetCustomAttributes().All(attribute => attribute.GetType().Name != "RowNumberAttribute"));

    private static string[] Header(string file, int row) {
        var text = Encoding.UTF8.GetString(EmbeddedData.GetFile(file)).TrimStart('\uFEFF');
        return [.. text.Split('\n')[row].TrimEnd('\r').Split(',').Select(cell => cell.Trim('"'))];
    }
}
