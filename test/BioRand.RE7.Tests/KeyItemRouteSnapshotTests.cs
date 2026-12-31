using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using System.Globalization;
using BioRand.RE7.Graph;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class KeyItemRouteSnapshotTests {
    private static readonly int[] SnapshotSeeds = [35825, 895914, 776198, 703757, 736361, 16];

    private static readonly Dictionary<int, string[]> ExpectedRoutesBySeed = new() {
        [35825] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House dissection room route: Processing Area / B1 / Jack 2 :: natives/stm/environment/scene/chapter3/c03_rightareab1ffreezer.scn.20 [[-0.458, -7.806, 14.908]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House east side and processing area: Processing Area / B1 / Electricity Room / Four-Legged Moldeds :: natives/stm/environment/scene/chapter3/c03_rightareab1fstorageroom1.scn.20 [[-19.70368, -4.279036, -2.475724]]",
            "[KEY ITEM ROUTE] Battery -> Old House Stone Statuette pickup: Chapter 3 / Old House :: natives/stm/leveldesign/itemset/chapter3/oldhouse/oldhouse.scn.20 [[-53.63349, -3.918695, 75.36659]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Main House / 2F / Bathroom :: natives/stm/environment/scene/chapter3/c03_mainhouse2fbath.scn.20 [[-0.0001142213, 0.316, -0.3542]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House after garage before shadow puzzle: Chapter 3 / Main House West :: natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-24.82907, -4.166566, -3.427066]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-42.59233, -2.495482, 107.7364]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Underground Tunnel / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1funderfloor01.scn.20 [[2.186, -4.376, 87.344]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[69.97965, 30.21197, 27.94349]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Captain's Cabin :: natives/stm/environment/scene/chapter4/c04_ship4fcabina.scn.20 [[61.494, 35.892, 23.791]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Chapter 4 / Ship 4F :: natives/stm/leveldesign/itemset/chapter4/ship4f/ship4f.scn.20 [[59.93045, 35.82273, 22.82039]]",
            "[KEY ITEM ROUTE] Car Key -> Main House west side before hatch: Main House / 1F / Dining Room / Kitchen :: natives/stm/environment/scene/chapter3/c03_mainhouse1fldk.scn.20 [[21.11776, 0.5390167, 6.891929]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[0, 0, 0]]",
        ],
        [895914] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House east side and processing area: Processing Area / B1 / Electricity Room / Four-Legged Moldeds :: natives/stm/environment/scene/chapter3/c03_rightareab1fstorageroom1.scn.20 [[-19.70368, -4.279036, -2.475724]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House dissection room route: Processing Area / B1 / Morgue / Dissection Room Key :: natives/stm/environment/scene/chapter3/c03_rightareab1fmorgue.scn.20 [[0.2424889, 0.05796432, 0.7885046]]",
            "[KEY ITEM ROUTE] Battery -> Old House after Lantern door: Old House / 2F / Moldy study room :: natives/stm/environment/scene/chapter3/c03_oldhouse2fstudy01.scn.20 [[-15.902, 1.857, 78.863]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[-8.54, 0.4, 1.13]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House after garage before shadow puzzle: Main House / 2F / Bathroom :: natives/stm/environment/scene/chapter3/c03_mainhouse2fbath.scn.20 [[-0.0001142213, 0.316, -0.3542]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-33.03138, -5.802011, 6.169001]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-40.96558, -1.960753, 106.2549]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Hole Area / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1fhole01.scn.20 [[-3.400401, -2.328546, 87.49411]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Main House dissection room route: Processing Area / B1 / Jack 2 :: natives/stm/environment/scene/chapter3/c03_rightareab1ffreezer.scn.20 [[-0.458, -7.806, 14.908]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[71.35155, 30.25129, 24.12247]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[74.61298, 36.58625, 24.50033]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Captain's Cabin :: natives/stm/environment/scene/chapter4/c04_ship4fcabina.scn.20 [[61.494, 35.892, 23.791]]",
            "[KEY ITEM ROUTE] Car Key -> Main House west side before hatch: Main House / 1F / Pantry / Hatch :: natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20 [[9.514553, 1.323398, 9.589417]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
        ],
        [776198] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House east side and processing area: Processing Area / B1 / Electricity Room / Four-Legged Moldeds :: natives/stm/environment/scene/chapter3/c03_rightareab1fstorageroom1.scn.20 [[-19.70368, -4.279036, -2.475724]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Battery -> Yard and trailer: Main House / 1F / Terrace :: natives/stm/environment/scene/chapter3/c03_mainhousoutsideterrace1f.scn.20 [[21.86, 0, 14.738]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Main House / 2F / Bathroom :: natives/stm/environment/scene/chapter3/c03_mainhouse2fbath.scn.20 [[-0.0001142213, 0.316, -0.3542]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House after garage before shadow puzzle: Chapter 3 / Main House West :: natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-33.32859, -5.752736, -3.624534]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-40.96558, -1.960753, 106.2549]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Underground Tunnel / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1funderfloor01.scn.20 [[2.186, -4.376, 87.344]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Main House dissection room route: Processing Area / B1 / Morgue / Dissection Room Key :: natives/stm/environment/scene/chapter3/c03_rightareab1fmorgue.scn.20 [[0.2424889, 0.05796432, 0.7885046]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[69.97965, 30.21197, 27.94349]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[74.61298, 36.58625, 24.50033]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Captain's Cabin :: natives/stm/environment/scene/chapter4/c04_ship4fcabina.scn.20 [[61.494, 35.892, 23.791]]",
            "[KEY ITEM ROUTE] Car Key -> Main House west side before hatch: Main House / 1F / Pantry / Hatch :: natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20 [[9.514553, 1.323398, 9.589417]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
        ],
        [703757] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House east side and processing area: Processing Area / B1 / Electricity Room / Four-Legged Moldeds :: natives/stm/environment/scene/chapter3/c03_rightareab1fstorageroom1.scn.20 [[-19.70368, -4.279036, -2.475724]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House dissection room route: Processing Area / B1 / Morgue / Dissection Room Key :: natives/stm/environment/scene/chapter3/c03_rightareab1fmorgue.scn.20 [[0.2424889, 0.05796432, 0.7885046]]",
            "[KEY ITEM ROUTE] Battery -> Old House before Stone Statuette shadow puzzle: Old House / 1F / Entrance :: natives/stm/environment/scene/chapter3/c03_oldhouse1fentrance01.scn.20 [[-19.923, -1.745, 74.867]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Chapter 3 / Main House West :: natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[-8.54, 0.4, 1.13]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-33.32859, -5.752736, -3.624534]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-40.96558, -1.960753, 106.2549]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Underground Tunnel / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1funderfloor01.scn.20 [[2.186, -4.376, 87.344]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Yard and trailer: Main House / 1F / Terrace :: natives/stm/environment/scene/chapter3/c03_mainhousoutsideterrace1f.scn.20 [[21.86, 0, 14.738]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[71.35155, 30.25129, 24.12247]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[74.61298, 36.58625, 24.50033]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Captain's Cabin :: natives/stm/environment/scene/chapter4/c04_ship4fcabina.scn.20 [[61.494, 35.892, 23.791]]",
            "[KEY ITEM ROUTE] Car Key -> Main House west side before hatch: Main House / 1F / Pantry / Hatch :: natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20 [[9.54421, 0.4469466, 10.36634]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
        ],
        [736361] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House dissection room route: Processing Area / B1 / Morgue / Dissection Room Key :: natives/stm/environment/scene/chapter3/c03_rightareab1fmorgue.scn.20 [[0.2424889, 0.05796432, 0.7885046]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House dissection room route: Processing Area / B1 / Jack 2 :: natives/stm/environment/scene/chapter3/c03_rightareab1ffreezer.scn.20 [[-0.458, -7.806, 14.908]]",
            "[KEY ITEM ROUTE] Battery -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[-8.54, 0.4, 1.13]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Chapter 3 / Main House West :: natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House after garage before shadow puzzle: Main House / 2F / Bathroom :: natives/stm/environment/scene/chapter3/c03_mainhouse2fbath.scn.20 [[-0.0001142213, 0.316, -0.3542]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-33.32859, -5.752736, -3.624534]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-40.96558, -1.960753, 106.2549]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Underground Tunnel / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1funderfloor01.scn.20 [[2.186, -4.376, 87.344]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Yard and trailer: Main House / 1F / Terrace :: natives/stm/environment/scene/chapter3/c03_mainhousoutsideterrace1f.scn.20 [[21.86, 0, 14.738]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[71.35155, 30.25129, 24.12247]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Captain's Cabin :: natives/stm/environment/scene/chapter4/c04_ship4fcabina.scn.20 [[61.494, 35.892, 23.791]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[74.61298, 36.58625, 24.50033]]",
            "[KEY ITEM ROUTE] Car Key -> Main House crawlspace after hatch: Main House / 1F / Pantry / Hatch :: natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20 [[10.2, -1.2, 11.05]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
        ],
        [16] = [
            "[KEY ITEM ROUTE] White Dog's Head -> Main House east side and processing area: Processing Area / B1 / Electricity Room / Four-Legged Moldeds :: natives/stm/environment/scene/chapter3/c03_rightareab1fstorageroom1.scn.20 [[-19.70368, -4.279036, -2.475724]]",
            "[KEY ITEM ROUTE] Blue Dog's Head -> Main House dissection room route: Processing Area / B1 / Morgue / Dissection Room Key :: natives/stm/environment/scene/chapter3/c03_rightareab1fmorgue.scn.20 [[0.2424889, 0.05796432, 0.7885046]]",
            "[KEY ITEM ROUTE] Battery -> Old House before Stone Statuette shadow puzzle: Old House / 1F / Entrance :: natives/stm/environment/scene/chapter3/c03_oldhouse1fentrance01.scn.20 [[-19.923, -1.745, 74.867]]",
            "[KEY ITEM ROUTE] Clock Pendulum -> Main House after garage before shadow puzzle: Main House / 2F / Bathroom :: natives/stm/environment/scene/chapter3/c03_mainhouse2fbath.scn.20 [[-0.0001142213, 0.316, -0.3542]]",
            "[KEY ITEM ROUTE] Scorpion Key -> Main House clock-pendulum reward: Main House / 1F / Living Room / Pendulum :: natives/stm/environment/scene/chapter3/c03_mainhouse1fliving.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Dissection Room Key -> Main House east side and processing area: Processing Area / B1 / Molded Creation Room / Bath tubs :: natives/stm/environment/scene/chapter3/c03_rightareab1fmoldedcreationroom.scn.20 [[-24.82907, -4.166566, -3.427066]]",
            "[KEY ITEM ROUTE] Crow Key -> Old House after Crank bridges: Old House / 1F / Bridges / Toilet :: natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20 [[-40.96558, -1.960753, 106.2549]]",
            "[KEY ITEM ROUTE] Crank -> Old House after Stone Statuette shadow puzzle: Old House / 1F / Hole Area / Crank :: natives/stm/environment/scene/chapter3/c03_oldhouse1fhole01.scn.20 [[-3.400401, -2.328546, 87.49411]]",
            "[KEY ITEM ROUTE] Stone Statuette -> Main House after garage before shadow puzzle: Chapter 3 / Main House West :: natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20 [[0, 0, 0]]",
            "[KEY ITEM ROUTE] Power Cable -> Wrecked Ship after Corrosive access: Wrecked Ship / 3F / Sick Bay :: natives/stm/environment/scene/chapter4/c04_ship3finfirmary.scn.20 [[71.35155, 30.25129, 24.12247]]",
            "[KEY ITEM ROUTE] Lug Wrench -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[74.61298, 36.58625, 24.50033]]",
            "[KEY ITEM ROUTE] Corrosive -> Wrecked Ship before elevator hatch: Wrecked Ship / 4F / Bridge :: natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20 [[66.80187, 35.73818, 32.79239]]",
            "[KEY ITEM ROUTE] Car Key -> Main House west side before hatch: Main House / 1F / Pantry / Hatch :: natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20 [[9.514553, 1.323398, 9.589417]]",
            "[KEY ITEM ROUTE] Wooden Statuette -> Main House after garage before shadow puzzle: Main House / Main Hall :: natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20 [[-8.54, 0.4, 1.13]]",
        ],
    };

    [Fact]
    public void RoutePlanner_ProducesUnchangedKeyItemRouteLinesForFixedSeeds() {
        var targets = LoadOfflineEligibleTargets();
        Assert.Equal(35, targets.Count);

        var planner = new KeyItemRoutePlanner();
        var previousCulture = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            foreach (var seed in SnapshotSeeds) {
                var logger = new RandomizerLogger();
                var planSet = planner.CreateReplacementPlans(logger, new Rng(seed), targets);
                Assert.NotNull(planSet);

                var routeLines = logger.Output
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .Where(line => line.Contains("[KEY ITEM ROUTE]", StringComparison.Ordinal))
                    .ToArray();

                Assert.Equal(ExpectedRoutesBySeed[seed], routeLines);
            }
        } finally {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void RouteData_LoadsEmbeddedRulesGraphAndCarrierSafety() {
        var data = KeyItemRouteData.Default;
        Assert.Equal(30, data.KeyItems.Length);
        Assert.Equal(16, data.PreservedVanillaKeyItemIds.Count);
        Assert.Equal(29, data.Rooms.Length);
        Assert.Equal(28, data.Edges.Length);
        Assert.Equal(17, data.ReviewedCarriers.Count);
        Assert.Equal(19, data.LevelFsmAcquisitionFlagsByItemId.Count);

        var diagram = KeyItemLocationModifier.GenerateRouteGraphDiagram();
        Assert.Equal(29, diagram.Nodes.Length);
        Assert.Equal(28, diagram.Edges.Length);

        var mermaid = KeyItemLocationModifier.GenerateRouteGraphMermaid();
        Assert.Contains("Guest House before Mia cell chain", mermaid);
        Assert.Contains("Final E-Necrotoxin use", mermaid);
    }

    [Fact]
    public void CarrierSafety_ValidatesReviewedEntriesFromData() {
        var validExtra = new ItemPlacement {
            Id = "",
            IsExtra = true,
            Enabled = true,
            Chapter = 3,
            Guid = new("49d012b8-66cf-7c47-440e-6d41c40dd75c"),
            SceneFile = "natives/stm/environment/scene/chapter3/c03_mainhousehall.scn.20",
            PosX = -8.54f,
            PosY = 0.4f,
            PosZ = 1.13f,
        };
        Assert.True(KeyItemCarrierSafety.IsReviewed(validExtra));

        validExtra.PosY = -10f;
        Assert.False(KeyItemCarrierSafety.IsReviewed(validExtra));

        var validNative = new ItemPlacement {
            Id = "3CrestKeyA",
            IsExtra = false,
            Enabled = true,
            Chapter = 3,
            Guid = new("401dbfaa-3469-0702-1c9a-d74a7d185216"),
            SceneFile = "natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20",
        };
        Assert.True(KeyItemCarrierSafety.IsReviewed(validNative));
    }

    private static List<ItemReplacementTarget> LoadOfflineEligibleTargets() {
        var data = KeyItemRouteData.Default;
        var placements = BioRand.RE7.Metadata.Csv.Deserialize<ItemPlacement>(EmbeddedData.GetFile("item_placements.csv"))
            .Concat(KeyItemSupplyLocations.CreatePlacements())
            .Where(x => x.Dlc == null);
        var eligibleScenePaths = AreaDefinitionRepository.Default.All
            .Where(area => area.Dlc == null)
            .Select(area => area.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var birdCageGuids = BirdCageModifier.Guids.ToHashSet();
        var supportedIds = data.KeyItems
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var targets = new List<ItemReplacementTarget>();
        foreach (var placement in placements) {
            var isSupportedKey = supportedIds.Contains(placement.Id);
            if (!eligibleScenePaths.Contains(placement.SceneFile)
                || !placement.Enabled
                || placement.Difficulty != null
                || placement.Tags.Contains(ItemPlacement.ExcludeTag)
                || birdCageGuids.Contains(placement.Guid)
                || !KeyItemCarrierSafety.IsReviewed(placement)) {
                continue;
            }

            if (isSupportedKey && data.PreservedVanillaKeyItemIds.Contains(placement.Id))
                continue;

            if (placement.IsExtra) {
                if (!ExtraPlacementModifier.IsPlainExtraItemPlacement(placement))
                    continue;
                var extraDef = string.IsNullOrWhiteSpace(placement.Id)
                    ? null
                    : ItemDefinitionRepository.Default.FromId(placement.Id);
                targets.Add(new ItemReplacementTarget(
                    placement,
                    extraDef,
                    ExtraPlacementModifier.GetGeneratedItemGuid(placement),
                    extraDef?.Name ?? "Extra item"));
                continue;
            }

            if (string.IsNullOrWhiteSpace(placement.Id))
                continue;
            var def = ItemDefinitionRepository.Default.FromId(placement.Id);
            if (def == null)
                continue;
            if (!isSupportedKey && !KeyItemLocationModifier.IsPlainRandomItemTarget(def))
                continue;

            targets.Add(new ItemReplacementTarget(placement, def, placement.Guid, def.Name ?? def.Id));
        }

        return targets
            .OrderBy(target => target.Placement.SceneFile, StringComparer.OrdinalIgnoreCase)
            .ThenBy(target => target.LocationKey.X)
            .ThenBy(target => target.LocationKey.Y)
            .ThenBy(target => target.LocationKey.Z)
            .ThenBy(target => target.TargetGuid.ToString("D"), StringComparer.OrdinalIgnoreCase)
            .DistinctBy(target => target.LocationKey)
            .ToList();
    }
}
