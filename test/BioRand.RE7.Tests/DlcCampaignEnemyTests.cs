using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE.Extensions;
using IntelOrca.Biohazard.REE.Rsz;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class DlcCampaignEnemyTests {
    private const string MoldedRuleInclude = "Molded MoldedBlade MoldedQuick";
    private const string MoldedRuleExclude = "MoldedFat Mia* Jack* Marge* Eveline* FlyingBug Insect*";

    [Theory]
    [InlineData(EnemyID.Em4210, "app.CH8Em4200ActionController", "app.CH8EnemySpawnInfoOptionEm4200", EnemyID.Em4200, true)]
    [InlineData(EnemyID.Em4600, "app.CH8Em4000ActionController", "app.CH8EnemySpawnInfoOptionEm4000", EnemyID.Em4000, true)]
    [InlineData(EnemyID.Em4400, "app.CH8Em4400ActionController", "app.CH8EnemySpawnInfoOptionEm4400", EnemyID.Em4200, true)]
    [InlineData(EnemyID.Em4460, "app.CH8Em4460ActionController", "app.CH8EnemySpawnInfoOptionEm4460", EnemyID.Em4100, true)]
    [InlineData(EnemyID.Em4470, "app.CH8Em4460ActionController", "app.CH8EnemySpawnInfoOptionEm4460", EnemyID.Em4100, true)]
    [InlineData(EnemyID.Em7800, "app.CH9Em7800ActionController", "app.CH9EnemySpawnInfoOptionEm7800", EnemyID.Em4100, true)]
    [InlineData(EnemyID.Em7900, "app.CH9Em7900ActionController", "app.CH9EnemySpawnInfoOptionEm7900", EnemyID.Em4200, true)]
    public void FirstWave_MapsAliasToComponentFamily(
        EnemyID id, string actionController, string spawnOption, EnemyID spawnInfoDonor, bool fightsInCampaign) {
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == id);

        Assert.Equal(id.ToString(), enemy.UnitAlias);
        Assert.Equal(actionController, enemy.ActionControllerType);
        Assert.Equal(spawnOption, enemy.SpawnOptionType);
        Assert.Equal(spawnInfoDonor, enemy.SpawnInfoDonor);
        Assert.Equal(fightsInCampaign ? DlcSupportStatus.Certified : DlcSupportStatus.Experimental, enemy.Support);
        Assert.Same(enemy, EnemyDefinitions.Instance.FromId(id));
    }

    [Fact]
    public void Selectable_IsEveryEnemyThatFightsInTheCampaign() {
        Assert.Equal(
            [EnemyID.Em4210, EnemyID.Em4400, EnemyID.Em4450, EnemyID.Em4460, EnemyID.Em4470, EnemyID.Em4600, EnemyID.Em7500, EnemyID.Em7700, EnemyID.Em7700Blade, EnemyID.Em7800, EnemyID.Em7900],
            DlcEnemies.Selectable.Select(enemy => enemy.EnemyId));
    }

    [Fact]
    public void Registry_ListsEveryDlcEnemyWithItsSupport() {
        var registry = DlcCompatibilityRegistry.Default;

        Assert.Equal(
            DlcEnemies.All.Select(enemy => (enemy.Id, enemy.DlcType, enemy.Support)),
            registry.Enemies.Select(entry => (entry.Id, entry.Dlc, entry.SupportStatus)));
        Assert.Equal(
            DlcEnemies.Selectable.Select(enemy => enemy.Id),
            registry.GetSelectableEnemies().Select(entry => entry.Id));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Archives_RaiseTheHeapsForDlcEnemies(bool baseGameOnly, bool dlcEnemies, bool expected) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly, dlcEnemies));

        var output = TestArchives.Build(generator);

        foreach (var bytes in new[] { output.Patch, output.Fluffy }) {
            using var zip = new ZipArchive(new MemoryStream(bytes));
            var entry = zip.GetEntry(RuntimeArgs.Path);
            Assert.Equal(expected, entry != null);
            if (entry == null)
                continue;

            using var reader = new StreamReader(entry.Open(), Encoding.Unicode, detectEncodingFromByteOrderMarks: false);
            Assert.Equal("/DefaultMemorySize:1073741824\n/ResourceMemorySize:1610612736\n", reader.ReadToEnd());
        }
    }

    [Fact]
    public void CampaignDefinitions_HoldNoDlcCampaignEnemy() {
        Assert.DoesNotContain(EnemyDefinitions.Instance.All, enemy => enemy is DlcEnemyDefinition);
        Assert.DoesNotContain(EnemyDefinitions.Instance.Randomizable, enemy => enemy is DlcEnemyDefinition);
    }

    [Fact]
    public void DiscoveredEnemiesAndBosses_AreNeverAllowed() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: false, dlcEnemies: true));

        var unselectable = DlcEnemies.All.Where(enemy => !enemy.IsSelectable).ToArray();

        Assert.Contains(unselectable, enemy => enemy.EnemyId == EnemyID.Em4500);
        Assert.All(unselectable, enemy => Assert.False(((IEnemyDefinition)enemy).IsAllowed(generator)));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void FirstWave_NeedsTheOptionAndDlcContent(bool baseGameOnly, bool dlcEnemies, bool expected) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly, dlcEnemies));

        Assert.All(DlcEnemies.Selectable, enemy => Assert.Equal(expected, ((IEnemyDefinition)enemy).IsAllowed(generator)));
        Assert.Equal(expected ? DlcEnemies.Selectable.Length : 0, DlcEnemies.GetSelectable(generator).Length);
    }

    [Fact]
    public void Option_IsOffByDefault() {
        var defaults = Re7RandomizerConfigurationDefinition.Create().GetDefault();

        Assert.False(defaults.GetValueOrDefault(DlcEnemies.ConfigKey, true));
        Assert.All(DlcEnemies.Selectable, enemy =>
            Assert.Equal(0.5, defaults.GetValueOrDefault(EnemyModifier.GetRatioConfigKey(enemy), 0.0)));
    }

    [Theory]
    [InlineData(EnemyID.Em4210, false)]
    [InlineData(EnemyID.Em4600, true)]
    [InlineData(EnemyID.Em7800, true)]
    [InlineData(EnemyID.Em7900, false)]
    public void PlacementRules_TreatADlcEnemyAsItsCampaignCounterpart(EnemyID id, bool fitsOrdinaryMoldedSlot) {
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == id);

        Assert.Equal(fitsOrdinaryMoldedSlot, new EnemyPlacementRule("", MoldedRuleInclude, MoldedRuleExclude).AllowsReplacement(enemy));
        Assert.True(new EnemyPlacementRule("", MoldedRuleInclude + " MoldedFat", "Mia* Jack*").AllowsReplacement(enemy));
        Assert.False(new EnemyPlacementRule("preserve nodup", "", "").AllowsReplacement(enemy));
        Assert.False(new EnemyPlacementRule("", "FlyingBug InsectHive InsectSwarm", "Molded*").AllowsReplacement(enemy));
    }

    [Theory]
    [InlineData("app.CH8EnemySpawnInfoOptionEm4000")]
    [InlineData("app.CH8EnemySpawnInfoOptionEm4200")]
    [InlineData("app.CH9EnemySpawnInfoOptionEm7800")]
    [InlineData("app.CH9EnemySpawnInfoOptionEm7900")]
    public void Bake_AppearsThroughTheGeneratorWithDefaultStates(string optionType) {
        var option = EmbeddedData.RszTypeRepository.Create(optionType)
            .Set("ThinkSet.IsAppear", false)
            .Set("ThinkSet.IsUseGenerator", false)
            .Set("ThinkSet.AppearSet.AppearType", 31)
            .Set("ThinkSet.StateSet.ThinkState", 1)
            .Set("WayPointName", "Church_Wonder00");
        if (optionType.EndsWith("Em4000", StringComparison.Ordinal))
            option = option.Set("isEscape", true).Set("isUseContaminationEffect", true).Set("SpawnAreaID", 3);

        var baked = DlcEnemySpawnOption.Bake(option);

        Assert.True(baked.Get<bool>("ThinkSet.IsAppear"));
        Assert.True(baked.Get<bool>("ThinkSet.IsUseGenerator"));
        Assert.Equal(0, baked.Get<int>("ThinkSet.AppearSet.AppearType"));
        Assert.Equal(0, baked.Get<int>("ThinkSet.StateSet.ThinkState"));
        Assert.Equal("", baked.Get<string>("WayPointName"));
        Assert.True(baked.Get<bool>("IsForceTargetingToPlayer"));
        if (optionType.EndsWith("Em4000", StringComparison.Ordinal)) {
            Assert.False(baked.Get<bool>("isEscape"));
            Assert.False(baked.Get<bool>("isUseContaminationEffect"));
            Assert.Equal(0, baked.Get<int>("SpawnAreaID"));
        }
    }

    [Theory]
    [InlineData(false, false, new string[0])]
    [InlineData(false, true, new[] { "BioRand_CH8SystemObject", "BioRand_CH9SystemObject" })]
    [InlineData(true, true, new string[0])]
    public void SystemObjects_FollowTheSelectableDlcs(bool baseGameOnly, bool dlcEnemies, string[] expected) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly, dlcEnemies));

        Assert.Equal(expected, DlcEnemySystemObjectImport.GetHosts(generator).Select(host => host.Name));
        Assert.Equal(
            expected.Length != 0 ? ["DLC enemy assets", "DLC enemy directives", "DLC enemy attacks", "DLC enemy system objects"] : [],
            DlcImports.GetSteps(generator).Select(step => step.Name).Where(name => name.StartsWith("DLC enemy", StringComparison.Ordinal)));
    }

    [Fact]
    public void AssetManifest_ListsEachGameFileOnce() {
        var paths = DlcEnemies.RequiredAssetPaths;

        Assert.Equal(806, paths.Length);
        Assert.Equal(paths.Length, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(paths, path => Assert.Matches(@"^natives/stm/[a-z0-9_/\-]+\.[a-z0-9]+\.\d+(\.stm)?$", path));
    }

    [Fact]
    public void AssetImport_NamesTheSetupOptionWhenTheBaselineLacksTheManifest() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly: false, dlcEnemies: true));

        var exception = Assert.Throws<RandomizerUserException>(() => new DlcEnemyAssetImport(generator).Apply());

        Assert.Contains(DlcBaselineAssets.SetupRequirement, exception.Message);
        Assert.Contains(DlcEnemies.BaselineAssetPaths[0], exception.Message);
    }

    [Fact]
    public void SystemObjects_CopyOnlyTheSingletonsEnemyCodeReads() {
        var components = DlcEnemySystemObjectImport.Hosts.SelectMany(host => host.Components).ToArray();

        Assert.Equal(
            [
                "app.AI.CH8AIWorldBlackBoard", "app.CH8BattleRankManager", "app.CH8GameRankManager", "app.CH8Telemetry",
                "app.CH8VrManager", "app.AI.CH9AIWorldBlackBoard", "app.vr.CH9VrManager", "app.CH9CountManager",
            ],
            components);
        Assert.Contains("natives/stm/ch8/leveldesign/vr/ch8vrsettingdata.user.2", DlcEnemies.RequiredAssetPaths);
        Assert.Contains("natives/stm/ch9/leveldesign/vr/ch9vrsettingdata.user.2", DlcEnemies.RequiredAssetPaths);
        Assert.Equal(2, DlcEnemySystemObjectImport.Hosts.Select(host => host.Guid).Distinct().Count());
    }

    [Theory, Trait("Category", "RequiresPak")]
    [InlineData(EnemyID.Em4210)]
    [InlineData(EnemyID.Em4400)]
    [InlineData(EnemyID.Em4450)]
    [InlineData(EnemyID.Em4460)]
    [InlineData(EnemyID.Em4470)]
    [InlineData(EnemyID.Em4600)]
    [InlineData(EnemyID.Em7500)]
    [InlineData(EnemyID.Em7700)]
    [InlineData(EnemyID.Em7700Blade)]
    [InlineData(EnemyID.Em7800)]
    [InlineData(EnemyID.Em7900)]
    public void Templates_ComeFromTheDlcScenesInCampaignShape(EnemyID id) {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == id);
        var templates = generator.GetService<DlcEnemyTemplateService>();

        var template = templates.GetEnemyTemplate(enemy);
        var spawnInfo = templates.GetSpawnInfoTemplate(enemy);

        Assert.Equal("Enemy", template.Settings.Get<string>("Tag"));
        Assert.NotNull(template.FindComponent(enemy.ActionControllerType));
        Assert.NotNull(template.FindComponent("app.EnemyRankManager"));
        Assert.Equal(enemy.UnitAlias, template.Name);
        Assert.Equal(id.ToString(), spawnInfo.FindComponent<app.EnemySpawnInfo>()!.UnitAlias);
        Assert.NotNull(spawnInfo.FindComponent("app.EnemySave"));
        var rank = spawnInfo.FindComponent<app.EnemySpawnInfo>()!.specifiedRankParameter!;
        Assert.Equal(["", "", ""], [rank.SpecifiedDirectivesName, rank.SpecifiedResistParameterName, rank.SpecifiedSlipParameterName]);
        var options = spawnInfo.Components.Where(DlcEnemySpawnOption.IsSpawnInfoOption).Select(option => option.Type.Name);
        Assert.Equal(
            enemy.DlcType == DlcType.EndOfZoe
                ? [enemy.SpawnOptionType!, "app.EnemySpawnInfoOptionDLC"]
                : [enemy.SpawnOptionType!],
            options);
        var option = spawnInfo.FindComponent(enemy.SpawnOptionType!)!;
        if (option.Type.FindFieldIndex("ThinkSet") != -1) {
            Assert.True(option.Get<bool>("ThinkSet.IsAppear"));
            Assert.Equal(0, option.Get<int>("ThinkSet.AppearSet.AppearType"));
        }
        Assert.Same(template, templates.GetEnemyTemplate(enemy));

        var grapples = template.FindComponent(enemy.GrappleType)!.Get<RszArrayNode>("Params").Children.Cast<RszObjectNode>().ToArray();
        Assert.NotEmpty(grapples);
        foreach (var grapple in grapples) {
            var pair = enemy.CampaignGrapples[grapple.Get<string>("Name")];
            var enemySide = grapple.Get<RszResourceNode>("EnemyJack.Path").Value!;
            Assert.Equal(enemy.KeepsOwnGrappleMotion, enemySide != DlcEnemyGrapple.EnemyPrefab(pair));
            Assert.Equal(enemy.KeepsOwnGrappleMotion, enemySide.StartsWith(enemy.ChapterPrefix, StringComparison.Ordinal));
            Assert.Equal(DlcEnemyGrapple.PlayerPrefab(pair), grapple.Get<RszResourceNode>("PlayerJack.Path").Value);
            Assert.NotNull(generator.TryGetFile($"natives/stm/{enemySide}.17".ToLowerInvariant()));
            Assert.NotNull(generator.TryGetFile($"natives/stm/{DlcEnemyGrapple.PlayerPrefab(pair)}.17".ToLowerInvariant()));
        }
    }

    [Theory]
    [InlineData("app.CH9Em7800Think", "app.Think")]
    [InlineData("app.Em4100Think", "app.Think")]
    [InlineData("app.AI.CH9AIVisionSensor", "app.AI.AIVisionSensor")]
    [InlineData("app.MotionManager", "app.MotionManager")]
    [InlineData("via.motion.Motion", "via.motion.Motion")]
    public void AwakeRole_IgnoresTheEnemyAndItsDlc(string type, string role)
        => Assert.Equal(role, DlcEnemyAwakeOrder.GetRole(EmbeddedData.RszTypeRepository.Create(type)));

    [Theory, Trait("Category", "RequiresPak")]
    [InlineData(EnemyID.Em7500)]
    [InlineData(EnemyID.Em7700)]
    [InlineData(EnemyID.Em7700Blade)]
    [InlineData(EnemyID.Em7800)]
    [InlineData(EnemyID.Em7900)]
    public void EndOfZoeEnemies_WakeInCampaignOrder(EnemyID id) {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == id);
        var campaign = generator.GetService<TemplateService>().GetEnemyTemplate(enemy.SpawnInfoDonor.ToString())
            .Components.Select(DlcEnemyAwakeOrder.GetRole).ToArray();

        var template = generator.GetService<DlcEnemyTemplateService>().GetEnemyTemplate(enemy)
            .Components.Select(DlcEnemyAwakeOrder.GetRole).ToArray();

        Assert.Equal(campaign.Intersect(template), template.Intersect(campaign));
        Assert.True(Array.IndexOf(template, "app.MotionManager") < Array.IndexOf(template, "app.ActionController"));
        Assert.True(Array.IndexOf(template, "app.ActionController") < Array.IndexOf(template, "app.Think"));
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void Fumer_CarriesTheCampaignBladeUnderItsOwnController() {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var fumer = DlcEnemies.All.Single(enemy => enemy.EnemyId == EnemyID.Em4600);

        var blade = generator.GetService<DlcEnemyTemplateService>().GetEnemyTemplate(fumer)
            .Children.OfType<RszGameObject>().Single(child => child.Name == "Em4000Blade");

        Assert.NotNull(blade.FindComponent("app.CH8Em4000BladeController"));
        var mesh = blade.FindComponent("via.render.Mesh")!;
        Assert.Equal("Character/Enemy/em4000/em4050/em4050.mesh", mesh.Get<RszResourceNode>("Mesh").Value);
        Assert.Equal("Character/Enemy/em4000/em4050/em4050.mdf2", mesh.Get<RszResourceNode>("Material").Value);
        Assert.DoesNotContain(DlcEnemies.RequiredAssetPaths, path => path.Contains("/em4050/", StringComparison.Ordinal));
    }

    [Theory, Trait("Category", "RequiresPak")]
    [InlineData(EnemyID.Em4210, 1, 5)]
    [InlineData(EnemyID.Em4400, 11, 30)]
    public void Rusher_ChargesWithinItsReachOnItsOwnFloor(EnemyID enemyId, int directiveCount, float reach) {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == enemyId);
        var rusher = DlcEnemyDirectiveImport.RusherFor(enemyId)!;

        new DlcEnemyDirectiveImport(generator).Apply();

        var think = generator.GetService<DlcEnemyTemplateService>().GetEnemyTemplate(enemy).FindComponent(rusher.ThinkType)!;
        Assert.Equal(rusher.Holder, think.Get<RszUserDataNode>("DirectivesHolder").Path);
        var directives = new List<string>();
        generator.ModifyUserFile(rusher.Holder.UserFile(), holder => {
            directives.Add(holder.Get<RszUserDataNode>("holder.defaultDirective").Path!);
            var units = holder.Get<RszArrayNode>("holder.Units").Children.Length;
            directives.AddRange(Enumerable.Range(0, units).Select(index => holder.Get<RszUserDataNode>($"holder.Units[{index}].Directive").Path!));
            return holder;
        });
        Assert.Equal(directiveCount, directives.Distinct().Count());
        Assert.All(directives, directive => {
            Assert.StartsWith(rusher.TargetRoot, directive);
            generator.ModifyUserFile(directive.UserFile(), node => {
                Assert.Equal(new Vector2(0, reach), node.Get<Vector2>("rush.rangeOverIn"));
                Assert.Equal(new Vector2(-1, 1), node.Get<Vector2>("rush.heightLowHigh"));
                Assert.True(node.Get<bool>("rush.isUse"));
                return node;
            });
        });
        Assert.DoesNotContain(generator.GetOutputFilesSnapshot().Keys, path => path.Contains("/ch8/", StringComparison.Ordinal));
    }

    [Theory, Trait("Category", "RequiresPak")]
    [InlineData(EnemyID.Em4400, 10000, true, 400)]
    [InlineData(EnemyID.Em4450, 750, false, 100)]
    [InlineData(EnemyID.Em4600, 1500, false, 400)]
    [InlineData(EnemyID.Em7500, 1000, true, 400)]
    public void CappedAttacker_CannotKillFromFullHealthInOneHit(
        EnemyID enemyId, int originalDamage, bool originalQuickDeath, int maxDamage) {
        const int fullHealth = 1000;
        const int hardestRankDamageRate = 2;
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var enemy = DlcEnemies.All.Single(enemy => enemy.EnemyId == enemyId);
        var attacker = DlcEnemyAttackImport.CappedAttackers.Single(attacker => attacker.EnemyId == enemyId);
        var source = generator.TryGetFile(attacker.SourceColliders.ToLowerInvariant().RcolFile())!;

        var before = DlcEnemyAttackImport.ReadAttacks(source, generator.TypeRepository);
        new DlcEnemyAttackImport(generator).Apply();

        var after = DlcEnemyAttackImport.ReadAttacks(
            generator.TryGetFile(attacker.Colliders.ToLowerInvariant().RcolFile())!, generator.TypeRepository);
        Assert.Equal(originalDamage, before.Max(attack => attack.Get<int>("Damage")));
        Assert.Equal(originalQuickDeath, before.Any(HasQuickDeath));
        Assert.Equal(before.Select(attack => Math.Min(attack.Get<int>("Damage"), maxDamage)), after.Select(attack => attack.Get<int>("Damage")));
        Assert.DoesNotContain(after, HasQuickDeath);
        Assert.All(after, attack => Assert.True(attack.Get<int>("Damage") * hardestRankDamageRate < fullHealth));
        Assert.Equal(source, generator.TryGetFile(attacker.SourceColliders.ToLowerInvariant().RcolFile()));
        Assert.Equal(source, RcolUserData.Rewrite(source, generator.TypeRepository, node => node));

        var resources = new List<string>();
        generator.GetService<DlcEnemyTemplateService>().GetEnemyTemplate(enemy).Visit(node => {
            if (node is RszResourceNode { Value: { } path })
                resources.Add(path);
            return node;
        });
        Assert.Contains(attacker.Reference, resources);
        Assert.DoesNotContain(attacker.SourceReference, resources, StringComparer.OrdinalIgnoreCase);

        static bool HasQuickDeath(RszObjectNode attack)
            => (attack.Get<uint>("Attribute1") & DlcEnemyAttackImport.QuickDeath) != 0;
    }

    [Theory, Trait("Category", "RequiresPak")]
    [InlineData(EnemyID.Em4460)]
    [InlineData(EnemyID.Em4470)]
    public void EggSac_WakesFromAnySideAndHatchesALittleCrawler(EnemyID id) {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var sac = DlcEnemies.All.Single(enemy => enemy.EnemyId == id);
        var templates = generator.GetService<DlcEnemyTemplateService>();

        var spawnInfo = templates.GetSpawnInfoTemplate(sac);

        var option = spawnInfo.FindComponent(sac.SpawnOptionType!)!;
        var hatchling = Assert.Single(spawnInfo.Children.OfType<RszGameObject>());
        Assert.Equal(option.Get<Guid>("OptionSpawnInfo"), hatchling.Guid);
        Assert.Equal(360f, option.Get<float>("playerSearch.angle"));
        Assert.Equal(8f, option.Get<float>("playerSearch.distance"));
        var hatchlingInfo = hatchling.FindComponent("app.CH8EnemySpawnInfo")!;
        Assert.Equal("Em4450", hatchlingInfo.Get<string>("UnitAlias"));
        Assert.False(hatchlingInfo.Get<bool>("IsPermitDelayGenerate"));
        Assert.Null(hatchling.FindComponent("app.EnemySpawnInfo"));
        Assert.Equal(0, hatchling.FindComponent("app.CH8EnemySpawnInfoOptionEm4450")!.Get<int>("ThinkSet.AppearSet.AppearType"));
        Assert.Equal(4, templates.GetEnemyTemplate(sac).FindComponent("app.CH8Em4460ActionWithMotion")!.Get<int>("babySpawnMax"));
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void SelectableEnemies_FindTheirPathOnTheirOwnFloor() {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        var templates = generator.GetService<DlcEnemyTemplateService>();

        Assert.All(DlcEnemies.Selectable, enemy => {
            if (templates.GetEnemyTemplate(enemy).FindComponent("via.navigation.NavigationSurface") is { } surface)
                Assert.InRange(surface.Get<float>("UnderSearchLength"), 0f, 5f);
        });
    }

    [Fact]
    public void SelectableEnemies_GrappleThroughCampaignPairsOnly() {
        Assert.All(DlcEnemies.Selectable, enemy => {
            Assert.NotEmpty(enemy.CampaignGrapples);
            Assert.All(enemy.CampaignGrapples.Values, pair => Assert.Matches("^Em4[012]00/grapple/[A-Za-z]+$", pair));
        });
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void Seed_PutsDlcEnemiesOnMoldedSlotsWithOneHostObjectPerDlc() {
        static void Configure(RandomizerConfiguration config) {
            config[DlcEnemies.ConfigKey] = true;
            config["random-enemies"] = true;
            foreach (var enemy in EnemyDefinitions.Instance.Randomizable)
                config[EnemyModifier.GetRatioConfigKey(enemy)] = 0.0;
        }

        if (!BaselineHoldsEnemyAssets()) {
            var failure = Assert.ThrowsAny<Exception>(() => RandomizerTest.RunState(Configure).Dispose());
            Assert.Contains(DlcBaselineAssets.SetupRequirement, failure.ToString());
            return;
        }

        using var result = RandomizerTest.RunState(Configure);

        var campaign = result.ReadAfterScene(DlcEnemySystemObjectImport.CampaignScene);
        var selectableDlcs = DlcEnemies.Selectable.Select(enemy => enemy.DlcType).ToHashSet();
        foreach (var host in DlcEnemySystemObjectImport.Hosts.Where(host => selectableDlcs.Contains(host.Dlc))) {
            var gameObject = campaign.FindGameObject(host.Guid);
            Assert.NotNull(gameObject);
            Assert.Equal(host.Name, gameObject.Name);
            Assert.Equal(["via.Transform", .. host.Components], gameObject.Components.Select(component => component.Type.Name));
            Assert.All(gameObject.Components.Skip(1), component => Assert.True(component.Get<bool>("Enabled")));
            Assert.Empty(gameObject.Children);
            Assert.DoesNotContain(host.SourceScene, result.ChangedFiles.Keys, StringComparer.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(result.ChangedFiles.Keys, path =>
            path.Contains("/ch8/", StringComparison.OrdinalIgnoreCase) || path.Contains("/ch9/", StringComparison.OrdinalIgnoreCase));

        var aliases = DlcEnemies.Selectable.Select(enemy => enemy.UnitAlias).ToHashSet();
        var seen = new HashSet<string>();
        foreach (var (path, _) in result.ChangedFiles.Where(file => file.Key.EndsWith(".scn.20", StringComparison.Ordinal))) {
            result.ReadAfterScene(path).VisitGameObjects(gameObject => {
                var spawnInfo = gameObject.FindComponent<app.EnemySpawnInfo>();
                if (spawnInfo == null || !aliases.Contains(spawnInfo.UnitAlias))
                    return;

                seen.Add(spawnInfo.UnitAlias);
                var enemy = DlcEnemies.All.Single(enemy => enemy.UnitAlias == spawnInfo.UnitAlias);
                Assert.NotNull(gameObject.FindComponent(enemy.SpawnOptionType!));
                Assert.Equal(1, gameObject.Components.Count(component => component.Type.Name.Contains("SpawnInfoOptionEm", StringComparison.Ordinal)));
            });
        }

        Assert.DoesNotContain(result.AdditionalAssetFiles.Keys, path => DlcEnemies.RequiredAssetPaths.Contains(path));
        Assert.Subset(aliases, seen);
        Assert.InRange(seen.Count, aliases.Count - 1, aliases.Count);
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void Seed_WithoutTheOption_HoldsNoDlcEnemyOrHostObject() {
        using var result = RandomizerTest.RunState(config => config["random-enemies"] = true);

        Assert.DoesNotContain(DlcEnemySystemObjectImport.CampaignScene, result.ChangedFiles.Keys, StringComparer.OrdinalIgnoreCase);
        var aliases = DlcEnemies.All.Select(enemy => enemy.UnitAlias).ToHashSet();
        foreach (var (path, _) in result.ChangedFiles.Where(file => file.Key.EndsWith(".scn.20", StringComparison.Ordinal))) {
            result.ReadAfterScene(path).VisitGameObjects(gameObject => {
                var spawnInfo = gameObject.FindComponent<app.EnemySpawnInfo>();
                Assert.False(spawnInfo != null && aliases.Contains(spawnInfo.UnitAlias));
            });
        }
    }

    private static bool BaselineHoldsEnemyAssets() {
        using var generator = TestGenerator.Create(Configuration(baseGameOnly: false, dlcEnemies: true));
        return DlcEnemies.BaselineAssetPaths.All(path => generator.TryGetFile(path) != null);
    }

    private static RandomizerConfiguration Configuration(bool baseGameOnly, bool dlcEnemies)
        => RandomizerTest.CreateFeatureTestConfiguration(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
            config[DlcEnemies.ConfigKey] = dlcEnemies;
        });
}
