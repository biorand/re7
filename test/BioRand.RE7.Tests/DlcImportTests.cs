using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public class DlcImportTests {
    private const string ImportTask = "Importing DLC content";
    private const string PatchTask = "Applying patches";

    [Fact]
    public void Steps_AreEmptyForABaseGameOnlySeed() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: true));

        Assert.Empty(DlcImports.GetSteps(generator));
    }

    [Fact]
    public void Steps_ImportBirthdaySkillsBeforeTheGoldenCrowbar() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: false));

        Assert.Equal(["Birthday skills", "Golden Crowbar"], DlcImports.GetSteps(generator).Select(step => step.Name));
    }

    [Fact]
    public void Steps_ImportDlcCampaignItemsWhenAllowDlcItemsIsEnabled() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: false, allowDlcItems: true, dlcWeapons: false));

        Assert.Equal(
            ["Birthday skills", "Golden Crowbar", "DLC campaign items"],
            DlcImports.GetSteps(generator).Select(step => step.Name));
    }

    [Fact]
    public void Steps_ImportDlcCampaignWeaponsLastWhenTheSeedEnablesThem() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: false, allowDlcItems: true, dlcWeapons: true));

        Assert.Equal(
            ["Birthday skills", "Golden Crowbar", "DLC campaign items", "DLC campaign weapons"],
            DlcImports.GetSteps(generator).Select(step => step.Name));
        Assert.DoesNotContain(
            typeof(Re7RandomizerGenerator).Assembly.GetTypes(),
            type => type.IsSubclassOf(typeof(Modifier)) && type.Name.StartsWith("DlcCampaignWeapon", StringComparison.Ordinal));
    }

    [Fact]
    public void Steps_IgnoreDlcCampaignWeaponsForABaseGameOnlySeed() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: true, allowDlcItems: true, dlcWeapons: true));

        Assert.Empty(DlcImports.GetSteps(generator));
    }

    [Fact]
    public void GenerateCampaigns_ImportsDlcContentBeforeThePatches() {
        var tasks = RunWithoutGame(Configuration(baseGameOnly: false));

        Assert.Equal([ImportTask], tasks);
    }

    [Fact]
    public void GenerateCampaigns_ImportsNothingForABaseGameOnlySeed() {
        var tasks = RunWithoutGame(Configuration(baseGameOnly: true));

        Assert.Equal([PatchTask], tasks);
    }

    private static RandomizerConfiguration Configuration(bool baseGameOnly, bool allowDlcItems = false, bool dlcWeapons = false)
        => RandomizerTest.CreateFeatureTestConfiguration(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
            config["allow-dlc-items"] = allowDlcItems;
            config[DlcCampaignWeapons.ConfigKey] = dlcWeapons;
        });

    private static List<string> RunWithoutGame(RandomizerConfiguration configuration) {
        var progress = new TaskRecorder();
        using var generator = new Re7RandomizerGenerator(
            new Re7Randomizer(),
            new RandomizerInput { Seed = TestGenerator.DefaultSeed, Configuration = configuration },
            new RandomizerOptions { GameInputPath = "" },
            progress);

        Assert.ThrowsAny<Exception>(generator.GenerateCampaigns);
        return progress.Tasks;
    }

    private sealed class TaskRecorder : IRandomizerProgress {
        public List<string> Tasks { get; } = [];

        public void RunTask(string text, Action cb) {
            Tasks.Add(text);
            cb();
        }
    }
}
