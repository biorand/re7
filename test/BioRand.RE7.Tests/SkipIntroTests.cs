using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.IO.Compression;
using System.Text.Json;

namespace BioRand.RE7.Tests;

public class SkipIntroTests {
    private const string IntroMoviesMod = "no_intro_movies.zip";
    private const string CarDriveMod = "no_cardrive_intro.zip";

    private static readonly string[] EditorNoiseFields = ["DebugID", "TestObb"];

    private static readonly string[] IntroMoviePaths = [
        SkipIntroMoviesModifier.BootFlowScenePath,
        SkipIntroMoviesModifier.MainMenuScenePath,
        .. SkipIntroMoviesModifier.SplashPrefabPaths,
    ];

    private static RandomizerConfiguration Configuration(bool introMovies, bool carDrive) {
        var configuration = new RandomizerConfiguration();
        configuration[SkipIntroMoviesModifier.ConfigKey] = introMovies;
        configuration[SkipCarDriveIntroModifier.ConfigKey] = carDrive;
        return configuration;
    }

    private static void Apply(Type modifier, Re7RandomizerGenerator generator)
        => ((Modifier)Activator.CreateInstance(modifier, generator)!).Apply(generator, new RandomizerLogger());

    [Theory]
    [InlineData(SkipIntroMoviesModifier.ConfigKey)]
    [InlineData(SkipCarDriveIntroModifier.ConfigKey)]
    public void IntroOptions_AreSwitchesThatDefaultToOn(string option) {
        var definition = Re7RandomizerConfigurationDefinition.Create();
        var item = Assert.Single(definition.AllItems, item => item.Id == option);

        Assert.Equal("switch", item.Type);
        Assert.Equal(true, item.Default);
        Assert.True(definition.GetDefault().GetValueOrDefault<bool>(option));
        using var profile = JsonDocument.Parse(EmbeddedData.GetFile("default-profile.json"));
        Assert.True(profile.RootElement.GetProperty(option).GetBoolean());
    }

    [Fact]
    public void IntroOptions_NeedNoREFramework() {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            foreach (var item in Re7RandomizerConfigurationDefinition.Create().AllItems) {
                if (item.Type == "switch")
                    config[item.Id!] = false;
            }

            config["allow-dlc-items"] = false;
            config["random-starting-inventory-size-ethan"] = "12";
            config["random-starting-inventory-size-mia"] = "12";
            config[SkipIntroMoviesModifier.ConfigKey] = true;
            config[SkipCarDriveIntroModifier.ConfigKey] = true;
        });
        using var generator = TestGenerator.CreateWithoutGame(configuration);

        Assert.False(generator.IsREFrameworkRequired());
    }

    [Fact]
    public void IntroModifiers_WriteNothingWhenTheirOptionIsOff() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(introMovies: false, carDrive: false));

        Apply(typeof(SkipIntroMoviesModifier), generator);
        Apply(typeof(SkipCarDriveIntroModifier), generator);

        Assert.Empty(generator.GetOutputFilesSnapshot());
        Assert.Empty(generator.GetAdditionalOutputFilesSnapshot());
    }

    [Theory]
    [InlineData(typeof(SkipIntroMoviesModifier), true, false, "bootflow.scn")]
    [InlineData(typeof(SkipCarDriveIntroModifier), false, true, "chapter1.scn")]
    public void IntroModifiers_ReadTheirFileOnlyWhenTheirOptionIsOn(
        Type modifier, bool introMovies, bool carDrive, string file) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(introMovies, carDrive));

        var exception = Assert.Throws<RandomizerUserException>(() => Apply(modifier, generator));

        Assert.Contains(file, exception.Message);
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void SkipIntroMovies_WritesTheSameScenesAsTheSkipIntroMoviesMod() {
        using var generator = TestGenerator.Create(Configuration(introMovies: true, carDrive: false));

        Apply(typeof(SkipIntroMoviesModifier), generator);

        var files = generator.GetOutputFilesSnapshot();
        Assert.Equal(IntroMoviePaths.Order(), files.Keys.Order());
        foreach (var path in IntroMoviePaths) {
            var mod = ReadModFile(IntroMoviesMod, path);
            Assert.Equal(Describe(path, mod), Describe(path, files[path]));
            Assert.Subset(Resources(path, mod).ToHashSet(), Resources(path, files[path]).ToHashSet());
        }
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void SkipIntroMovies_KeepsSceneResourcesAndDropsOnlySplashTextures() {
        using var generator = TestGenerator.Create(Configuration(introMovies: true, carDrive: false));
        var before = IntroMoviePaths.ToDictionary(path => path, path => Resources(path, generator.TryGetFile(path)!));

        Apply(typeof(SkipIntroMoviesModifier), generator);

        var files = generator.GetOutputFilesSnapshot();
        foreach (var path in new[] { SkipIntroMoviesModifier.BootFlowScenePath, SkipIntroMoviesModifier.MainMenuScenePath })
            Assert.Equal(before[path], Resources(path, files[path]));

        foreach (var path in SkipIntroMoviesModifier.SplashPrefabPaths) {
            var kept = Resources(path, files[path]);
            var removed = before[path].Where(resource => !kept.Contains(resource)).ToArray();
            Assert.NotEmpty(removed);
            Assert.All(removed, resource => Assert.EndsWith(".tex", resource));
        }
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void SkipCarDriveIntro_WritesTheSameSceneAsTheSkipCarDriveMod() {
        using var generator = TestGenerator.Create(Configuration(introMovies: false, carDrive: true));
        var path = SkipCarDriveIntroModifier.ChapterScenePath;

        Apply(typeof(SkipCarDriveIntroModifier), generator);

        var files = generator.GetOutputFilesSnapshot();
        Assert.Equal([path], files.Keys);
        var mod = ReadModFile(CarDriveMod, path);
        Assert.Equal(Describe(path, mod), Describe(path, files[path]));
        Assert.Equal(Resources(path, mod), Resources(path, files[path]));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void SkipCarDriveIntro_ChangesOneFolderAndOneResource() {
        using var generator = TestGenerator.Create(Configuration(introMovies: false, carDrive: true));
        var path = SkipCarDriveIntroModifier.ChapterScenePath;
        var before = generator.TryGetFile(path)!;

        Apply(typeof(SkipCarDriveIntroModifier), generator);

        var after = generator.GetOutputFilesSnapshot()[path];
        var changedLines = Describe(path, before).Zip(Describe(path, after)).Where(pair => pair.First != pair.Second).ToArray();
        var changed = Assert.Single(changedLines);
        Assert.Contains(SkipCarDriveIntroModifier.MovieScene, changed.First);
        Assert.Contains(SkipCarDriveIntroModifier.ArrivalScene, changed.Second);
        Assert.Equal(
            Resources(path, before).Select(resource =>
                resource == SkipCarDriveIntroModifier.MovieScene ? SkipCarDriveIntroModifier.ArrivalScene : resource),
            Resources(path, after));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void IntroOptions_PutTheirFilesIntoTheSeedPak() {
        using var result = RandomizerTest.RunState(config => {
            config[SkipIntroMoviesModifier.ConfigKey] = true;
            config[SkipCarDriveIntroModifier.ConfigKey] = true;
        });

        foreach (var path in IntroMoviePaths.Append(SkipCarDriveIntroModifier.ChapterScenePath))
            Assert.NotEqual(result.ReadBeforeBytes(path), result.ReadAfterBytes(path));
    }

    private static byte[] ReadModFile(string mod, string path) {
        var zipPath = Path.Combine(RepoHygieneTests.FindRepoRoot(), "assets", "mods", mod);
        using var archive = ZipFile.OpenRead(zipPath);
        var entry = Assert.Single(archive.Entries, entry =>
            entry.FullName.EndsWith(path, StringComparison.OrdinalIgnoreCase));
        using var stream = entry.Open();
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return data.ToArray();
    }

    private static bool IsScene(string path) => path.Contains(".scn.", StringComparison.Ordinal);

    private static List<string> Resources(string path, byte[] data)
        => IsScene(path)
            ? [.. new ScnFile(FileVersions.SceneFileVersion, data).Resources]
            : [.. new PfbFile(FileVersions.PfbFileVersion, data).Resources];

    private static List<string> Describe(string path, byte[] data) {
        var repository = EmbeddedData.RszTypeRepository;
        var root = IsScene(path)
            ? new ScnFile(FileVersions.SceneFileVersion, data).ReadScene(repository)
            : new PfbFile(FileVersions.PfbFileVersion, data).ReadScene(repository);
        var lines = new List<string>();
        Describe(lines, root, "");
        return lines;
    }

    private static void Describe(List<string> lines, IRszNode node, string path) {
        switch (node) {
            case RszScene scene:
                DescribeChildren(lines, scene.Children, path);
                break;
            case RszFolder folder:
                Describe(lines, folder.Settings, $"{path}/{folder.Name}/settings");
                DescribeChildren(lines, folder.Children, $"{path}/{folder.Name}");
                break;
            case RszGameObject gameObject:
                var objectPath = $"{path}/{gameObject.Name}";
                lines.Add($"{objectPath} guid={gameObject.Guid} prefab={gameObject.Prefab}");
                Describe(lines, gameObject.Settings, objectPath + "/settings");
                DescribeChildren(lines, gameObject.Components, objectPath + "/components");
                DescribeChildren(lines, gameObject.Children, objectPath);
                break;
            case RszObjectNode obj:
                lines.Add($"{path}: {obj.Type.Name}");
                for (var i = 0; i < obj.Children.Length; i++) {
                    var field = obj.Type.Fields[i].Name;
                    if (!EditorNoiseFields.Contains(field))
                        Describe(lines, obj.Children[i], $"{path}/{field}");
                }
                break;
            case RszArrayNode array:
                lines.Add($"{path}: [{array.Children.Length}]");
                DescribeChildren(lines, array.Children, path);
                break;
            case RszValueNode value:
                lines.Add($"{path}: {Convert.ToHexString(value.Data.Span)}");
                break;
            case RszResourceNode resource:
                lines.Add($"{path}: resource {resource.Value}");
                break;
            case RszStringNode text:
                lines.Add($"{path}: \"{text.Value}\"");
                break;
            case RszUserDataNode userData:
                lines.Add($"{path}: userdata {userData.Path}");
                break;
            case RszNullNode:
                lines.Add($"{path}: null");
                break;
            default:
                Assert.Fail($"Unhandled node type {node.GetType().Name}: {path}");
                break;
        }
    }

    private static void DescribeChildren<T>(List<string> lines, IReadOnlyList<T> children, string path)
        where T : IRszNode {
        for (var i = 0; i < children.Count; i++)
            Describe(lines, children[i], $"{path}[{i}]");
    }
}
