using BioRand.RE7.Modifiers;
using BioRand.RE7.Graph;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public partial class RandomizerKeyItemLocationBehaviorTests {
    private static readonly Dictionary<Guid, string[]> PhysicalPickupRequirements = new() {
        [new("2ba97ef9-e5f3-4a38-a1d9-995339ee0880")] = ["SerumMaterialA", "SerumMaterialB"],
        [new("03ed4c90-b901-4682-9122-86d0ac85ca14")] = ["SerumMaterialA", "SerumMaterialB"],
        [new("7d20bf5a-f0c7-46a4-a9cb-3708865dd8ff")] = ["EvOpener"],
        [new("465c8c4e-d712-4a0d-8e73-22ae4813e505")] = ["EvOpener"],
        [new("3e851c14-f5f9-448e-a1ce-a71ee63b7d04")] = ["EvOpener", "SpareKey"],
        [new("1b5bb0d4-21a1-47f7-bc66-27e605101293")] = ["EvOpener", "SpareKey"],
        [new("aa17f690-8061-4e89-8d36-9652c940901b")] = ["SilhouettePazzlePieceOldHouse"],
        [new("fda3f315-c1c9-484c-a1a2-3ac0158249f6")] = ["SilhouettePazzlePieceOldHouse"],
        [new("9224c905-8e2c-4d6b-8eee-40c26ba468f0")] = ["Crank"],
        [new("4f286575-08b7-4e3e-8e03-0e191cd888d7")] = ["Crank"],
        [new("c3ca528d-7208-4bf9-bcaf-79bb5309deda")] = ["Crank"],
        [new("ea6086fa-a847-4dd0-86d0-effd55fade49")] = ["SilhouettePazzlePiece"],
        [new("48cfd500-3c51-44db-aa06-6fdcbfbe40b3")] = ["SilhouettePazzlePiece"],
        [new("3f8bea82-d7c0-4868-babc-f3de7266e2e2")] = ["SilhouettePazzlePiece"],
        [new("f3ce63cd-3db3-4dfa-a9a9-1c4beecf6602")] = ["SilhouettePazzlePiece"],
        [new("54c7a657-2d7e-448d-b767-c04fdf4ec3bc")] = [],
        [new("323c9f2e-4660-4650-8f21-4fdecdecace0")] = [],
        [new("ee1ddf5f-6a3e-4a53-b27d-ca2ac20dbbaa")] = [],
        [new("d87bf384-39f3-d2ee-41e9-2f2124140a37")] = ["FloorDoorKey"],
        [new("401dbfaa-3469-0702-1c9a-d74a7d185216")] = ["EntranceHallKey"],
        [new("7a0710fd-6939-02b3-1a5b-229ce8cf7e77")] = ["EntranceHallKey"],
        [new("71417782-8c02-4be1-88d2-735fc79e7940")] = ["EntranceHallKey"],
        [new("49d012b8-66cf-7c47-440e-6d41c40dd75c")] = ["EntranceHallKey"],
        [new("0da28012-ad6a-0da5-1f0a-cacd2c677ed3")] = ["EntranceHallKey", "PendulumClock"],
        [new("62f86528-44f6-0adf-0a70-bdf505111bb7")] = ["SilhouettePazzlePiece"],
        [new("5ed27b77-dc51-d228-4875-66abf42ecfb5")] = ["WorkroomKey"],
        [new("c3af1930-0d59-a26c-458b-04d7a8ee0f0f")] = ["3CrestKeyA", "3CrestKeyB", "3CrestKeyC"],
        [new("a0151085-587f-ac99-474c-30c12a8ce080")] = ["3CrestKeyA", "3CrestKeyB", "3CrestKeyC"],
        [new("41a59cb8-7613-4d4b-a530-58aebfe0e1c8")] = ["3CrestKeyA", "3CrestKeyB", "3CrestKeyC"],
        [new("a3f59645-063b-41a5-a86a-6e5b8c507a88")] = ["SilhouettePazzlePieceOldHouse"],
        [new("4415c5c8-4096-9536-4f5e-ddc2cdf657be")] = ["SilhouettePazzlePieceOldHouse"],
        [new("a5b09aa7-83dc-2764-4347-1ed98d4297d2")] = ["TalismanKey", "Lantern"],
        [new("f29dd369-30b8-52c6-4d65-3f8ebf01190e")] = ["TalismanKey"],
        [new("15114d15-56af-468e-ab53-154e305e0ad1")] = ["SerumMaterialA", "SerumMaterialB"],
        [new("f8cb1cae-ef77-2370-44b2-4d6da9affc26")] = ["SerumMaterialA", "SerumMaterialB"],
    };

    private static readonly Dictionary<string, string[]> VanillaPickupRequirements = new() {
        ["ChainCutter"] = [],
        ["HandAxe"] = ["ChainCutter"],
        ["Fuse"] = ["ChainCutter", "HandAxe"],
        ["FloorDoorKey"] = [],
        ["EthanCarKey"] = ["FloorDoorKey"],
        ["EntranceHallKey"] = ["EthanCarKey"],
        ["PendulumClock"] = ["EntranceHallKey"],
        ["3CrestKeyA"] = ["EntranceHallKey"],
        ["3CrestKeyB"] = ["PendulumClock"],
        ["SilhouettePazzlePiece"] = ["EntranceHallKey"],
        ["MorgueKey"] = ["SilhouettePazzlePiece"],
        ["WorkroomKey"] = ["SilhouettePazzlePiece"],
        ["3CrestKeyC"] = ["WorkroomKey"],
        ["SilhouettePazzlePieceOldHouse"] = ["3CrestKeyA", "3CrestKeyB", "3CrestKeyC"],
        ["Crank"] = ["SilhouettePazzlePieceOldHouse"],
        ["TalismanKey"] = ["Crank"],
        ["Lantern"] = ["TalismanKey"],
        ["SerumMaterialA"] = ["Lantern"],
        ["MasterKey"] = ["SerumMaterialA"],
        ["LucasCardKey"] = ["MasterKey"],
        ["LucasCardKey2"] = ["MasterKey"],
        ["Battery"] = ["LucasCardKey", "LucasCardKey2"],
        ["SerumMaterialB"] = ["Battery"],
        ["EvOpener"] = ["SerumMaterialA", "SerumMaterialB"],
        ["SpareKey"] = ["EvOpener"],
        ["FuseCh4"] = ["EvOpener"],
        ["EvCable"] = ["EvOpener", "SpareKey"],
        ["SerumTypeE"] = ["EvCable", "FuseCh4"],
    };

    [Fact]
    public void KeyItemLocations_EveryEligibleCarrierHasIndependentPhysicalRequirements() {
        var eligible = KeyItemLocationModifier.GetRouteTargetsForTesting(_defaultRun.Result.Randomizer);
        Assert.Equal(PhysicalPickupRequirements.Keys.Order(), eligible.Select(target => target.TargetGuid).Order());
    }

    [Fact]
    public void KeyItemLocations_NewOrMovedCsvPickupsNeedReviewBeforeCarryingKeys() {
        var placement = new ItemPlacement {
            Id = "", IsExtra = true, Enabled = true, Chapter = 3,
            Guid = new("49d012b8-66cf-7c47-440e-6d41c40dd75c"),
            SceneFile = MainHouseHallScenePath, PosX = -8.54f, PosY = 0.4f, PosZ = 1.13f,
        };
        Assert.True(KeyItemCarrierSafety.IsReviewed(placement));
        placement.PosY = -10;
        Assert.False(KeyItemCarrierSafety.IsReviewed(placement));
        placement.PosY = 0.4f;
        placement.SceneFile = ShipSickBayScenePath;
        Assert.False(KeyItemCarrierSafety.IsReviewed(placement));
        placement.SceneFile = MainHouseHallScenePath;
        placement.Guid = new("d37a3d66-9279-4d14-a055-0b275c28fa94");
        Assert.False(KeyItemCarrierSafety.IsReviewed(placement));
    }

    [Fact]
    public void KeyItemLocations_MainHallCubbyCannotHideProgressionInsideGeometry() {
        var eligible = KeyItemLocationModifier.GetRouteTargetsForTesting(_defaultRun.Result.Randomizer);
        Assert.DoesNotContain(eligible, target =>
            target.TargetGuid == new Guid("1ca1024c-bc24-0e14-4d97-693fd5d03651"));
    }

    [Fact]
    public void KeyItemLocations_Chapter1KeyItemsHaveModeledPhasesAndRemainPreserved() {
        var data = KeyItemRouteData.Default;
        var chainCutter = data.KeyItems.Single(rule => rule.Id == "ChainCutter");
        var handAxe = data.KeyItems.Single(rule => rule.Id == "HandAxe");
        var fuse = data.KeyItems.Single(rule => rule.Id == "Fuse");

        Assert.Equal(0, chainCutter.EarliestSafePhase);
        Assert.Equal(1, handAxe.EarliestSafePhase);
        Assert.Equal(2, fuse.EarliestSafePhase);
        Assert.Contains("ChainCutter", data.PreservedVanillaKeyItemIds);
        Assert.Contains("HandAxe", data.PreservedVanillaKeyItemIds);
        Assert.Contains("Fuse", data.PreservedVanillaKeyItemIds);

        var placements = _defaultRun.Result.ItemPlacementService.MainGamePlacements
            .Where(placement => placement.Chapter == 1 && placement.Enabled && placement.Dlc == null)
            .ToList();
        foreach (var placement in placements) {
            Assert.False(KeyItemLocationModifier.CanPlaceKeyItemInPlacementForTesting(placement, "ChainCutter"));
            Assert.False(KeyItemLocationModifier.CanPlaceKeyItemInPlacementForTesting(placement, "HandAxe"));
            Assert.False(KeyItemLocationModifier.CanPlaceKeyItemInPlacementForTesting(placement, "Fuse"));
        }
    }

    [Fact]
    public void KeyItemLocations_Chapter1RouteGraphRejectsUnsafeRoomsAndEnforcesPhaseFloors() {
        var data = KeyItemRouteData.Default;
        var graph = new KeyItemRouteGraph(data.KeyItems, data);
        var chainCutterMask = data.RouteMasksByKeyId["ChainCutter"];
        var handAxeMask = data.RouteMasksByKeyId["HandAxe"];
        var fuseMask = data.RouteMasksByKeyId["Fuse"];

        ItemReplacementTarget MakeTarget(string scene, Guid guid, string id = "RemedyM")
            => new(new ItemPlacement {
                Chapter = 1,
                Enabled = true,
                Guid = guid,
                Id = id,
                SceneFile = scene,
            }, null, guid, id);

        var excludedTargets = new[] {
            MakeTarget("natives/stm/environment/scene/chapter1/c01_3f.scn.20", new("dacc5045-1fea-4f8c-a0ab-7f6eec0bc69e")),
            MakeTarget("natives/stm/leveldesign/itemset/chapter1/hard.scn.20", new("c3c19064-7b8a-4190-8ad3-98b284a0e947")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_bathroom01.scn.20", new("54075834-9cc5-4dd1-a2e4-3484edadda93")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_2f.scn.20", new("63ebd00b-3ef7-4613-a81d-746d7bb80b83")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_living01.scn.20", new("11111111-1111-1111-1111-111111111111")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_b1c.scn.20", new("22222222-2222-2222-2222-222222222222")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_b1g.scn.20", new("33333333-3333-3333-3333-333333333333")),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_b1f.scn.20", new("8bc66e64-5444-4fc1-9dff-22492ba794e8"), "ChainCutter"),
            MakeTarget("natives/stm/environment/scene/chapter1/c01_corridor01.scn.20", new("12d42d0d-fd9b-404f-91d8-53d56f6f57e6"), "ChainCutter"),
        };
        foreach (var target in excludedTargets) {
            Assert.Null(graph.GetRouteTarget(target));
        }

        var preCellTarget = graph.GetRouteTarget(
            MakeTarget("natives/stm/environment/scene/chapter1/c01_b1d.scn.20", new("44444444-4444-4444-4444-444444444444")));
        Assert.NotNull(preCellTarget);
        Assert.Equal(chainCutterMask, preCellTarget.GroupMask);

        var storeroomTarget = graph.GetRouteTarget(
            MakeTarget("natives/stm/environment/scene/chapter1/c01_storeroom01.scn.20", new("55555555-5555-5555-5555-555555555555")));
        Assert.NotNull(storeroomTarget);
        Assert.Equal(handAxeMask, storeroomTarget.GroupMask);
        Assert.Equal(0, storeroomTarget.GroupMask & fuseMask);
    }

    [Fact]
    public void KeyItemLocations_MainHouseAndShipPreservedKeyItemsHaveModeledPhasesAndRemainPreserved() {
        var data = KeyItemRouteData.Default;
        var expectedPhases = new Dictionary<string, int> {
            ["EntranceHallKey"] = 6,
            ["Lantern"] = 13,
            ["LucasCardKey"] = 15,
            ["LucasCardKey2"] = 15,
            ["Candle_Lighted"] = 18,
            ["SerumComplete"] = 19,
            ["FuseCh4"] = 21,
        };

        foreach (var (itemId, expectedPhase) in expectedPhases) {
            var rule = data.KeyItems.Single(entry => entry.Id == itemId);
            Assert.Equal(expectedPhase, rule.EarliestSafePhase);
            Assert.Contains(itemId, data.PreservedVanillaKeyItemIds);
        }

        var placements = _defaultRun.Result.ItemPlacementService.MainGamePlacements
            .Where(placement => placement.Chapter is 3 or 4 && placement.Enabled && placement.Dlc == null)
            .ToList();
        foreach (var placement in placements) {
            foreach (var itemId in expectedPhases.Keys) {
                Assert.False(KeyItemLocationModifier.CanPlaceKeyItemInPlacementForTesting(placement, itemId));
            }
        }
    }

    [Fact]
    public void KeyItemLocations_MainHouseAndShipRouteGraphEnforcesPhaseFloorsForPreservedKeyItems() {
        var data = KeyItemRouteData.Default;
        var graph = new KeyItemRouteGraph(data.KeyItems, data);

        int Mask(string id) => data.RouteMasksByKeyId[id];
        ItemReplacementTarget MakeTarget(int chapter, string scene, Guid guid, string id = "RemedyM")
            => new(new ItemPlacement {
                Chapter = chapter,
                Enabled = true,
                Guid = guid,
                Id = id,
                SceneFile = scene,
            }, null, guid, id);

        var pantryTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_mainhouse1fpantry.scn.20", new("54c7a657-2d7e-448d-b767-c04fdf4ec3bc")));
        Assert.NotNull(pantryTarget);
        Assert.Equal(0, pantryTarget.GroupMask & Mask("EntranceHallKey"));

        var garageTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_mainhouse1fgarage.scn.20", new("11111111-2222-3333-4444-555555555555")));
        Assert.NotNull(garageTarget);
        Assert.Equal(Mask("EntranceHallKey"), garageTarget.GroupMask);

        var outhouseTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_oldhouse1fbridgewc01.scn.20", new("9224c905-8e2c-4d6b-8eee-40c26ba468f0")));
        Assert.NotNull(outhouseTarget);
        Assert.Equal(0, outhouseTarget.GroupMask & Mask("Lantern"));

        var greenhouseTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_gh1flowerroom01.scn.20", new("f29dd369-30b8-52c6-4d65-3f8ebf01190e")));
        Assert.NotNull(greenhouseTarget);
        Assert.NotEqual(0, greenhouseTarget.GroupMask & Mask("Lantern"));

        var studyTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_oldhouse2fstudy01.scn.20", new("a5b09aa7-83dc-2764-4347-1ed98d4297d2")));
        Assert.NotNull(studyTarget);
        Assert.Equal(0, studyTarget.GroupMask & (Mask("LucasCardKey") | Mask("LucasCardKey2") | Mask("Candle_Lighted")));

        var snakeRoomTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_mainhouse2fbedroom.scn.20", new("22222222-3333-4444-5555-666666666666")));
        Assert.NotNull(snakeRoomTarget);
        Assert.NotEqual(0, snakeRoomTarget.GroupMask & Mask("LucasCardKey"));
        Assert.NotEqual(0, snakeRoomTarget.GroupMask & Mask("LucasCardKey2"));
        Assert.Equal(0, snakeRoomTarget.GroupMask & Mask("Candle_Lighted"));

        var atticKeycardTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/leveldesign/itemset/chapter3/mainhouse_west/mainhouse_west.scn.20",
                new("896dd0bb-f3ee-41bf-b4a0-0b28e99da94c"), "LucasCardKey"));
        Assert.NotNull(atticKeycardTarget);
        Assert.Equal(0, atticKeycardTarget.GroupMask & (Mask("LucasCardKey") | Mask("LucasCardKey2")));

        var barnTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_cowshed1f.scn.20", new("33333333-4444-5555-6666-777777777777")));
        Assert.NotNull(barnTarget);
        Assert.Equal(0, barnTarget.GroupMask & Mask("Candle_Lighted"));

        Assert.Null(graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_leftarea1fpuzzleroom1.scn.20",
                new("05606c7e-3669-497e-8196-561faefb95e5"), "Candle_Lighted")));

        var monitorRoomTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_leftarea1fmonitorroom.scn.20", new("44444444-5555-6666-7777-888888888888")));
        Assert.NotNull(monitorRoomTarget);
        Assert.Equal(0, monitorRoomTarget.GroupMask & Mask("SerumComplete"));

        Assert.Null(graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_boat1fbridge02.scn.20", new("55555555-6666-7777-8888-999999999999"))));

        var boatHouseTarget = graph.GetRouteTarget(
            MakeTarget(3, "natives/stm/environment/scene/chapter3/c03_boat1fentrance01.scn.20", new("66666666-7777-8888-9999-aaaaaaaaaaaa")));
        Assert.NotNull(boatHouseTarget);
        Assert.NotEqual(0, boatHouseTarget.GroupMask & Mask("SerumComplete"));

        var ship4fTarget = graph.GetRouteTarget(
            MakeTarget(4, "natives/stm/environment/scene/chapter4/c04_ship4fbridge.scn.20", new("2ba97ef9-e5f3-4a38-a1d9-995339ee0880")));
        Assert.NotNull(ship4fTarget);
        Assert.Equal(0, ship4fTarget.GroupMask & Mask("FuseCh4"));

        var shipControlRoomTarget = graph.GetRouteTarget(
            MakeTarget(4, "natives/stm/environment/scene/chapter4/c04_ship3felectricdistributionroom.scn.20", new("7d20bf5a-f0c7-46a4-a9cb-3708865dd8ff")));
        Assert.NotNull(shipControlRoomTarget);
        Assert.NotEqual(0, shipControlRoomTarget.GroupMask & Mask("FuseCh4"));
    }

    [Trait("Category", "RequiresPak")]
    public class SerializedSeeds {
        [Theory]
        [InlineData(895914, false, "Normal")]
        [InlineData(895914, true, "Main House")]
        [InlineData(895914, true, "Wrecked Ship")]
        [InlineData(776198, false, "Main House")]
        [InlineData(703757, true, "Normal")]
        [InlineData(35825, true, "Main House")]
        [InlineData(16, false, "Normal")]
        [InlineData(100583, true, "Normal")]
        [InlineData(305655, false, "Normal")]
        [InlineData(736361, true, "Normal")]
        [InlineData(866537, true, "Normal")]
        [InlineData(999477, false, "Normal")]
        public void KeyItemLocations_SerializedSeedHasNoPhysicalAccessCycles(int seed, bool extras, string start) {
            using var result = RandomizerTest.RunState(config => {
                config["random-key-item-locations"] = true;
                config["random-items"] = true;
                config["additional-items"] = extras;
                config["additional-wooden-crates"] = extras;
                config["replace-weapons"] = true;
                config["start-chapter"] = start;
            }, seed);
            AssertPhysicalProgression(result);
        }
    }

    internal static void AssertPhysicalProgression(RandomizerRunResult result) {
        var relocated = GetChangedPlacements(result)
            .Where(change => VanillaPickupRequirements.ContainsKey(change.AfterId))
            .ToDictionary(change => change.AfterId);
        var pending = new Dictionary<string, string[]>(VanillaPickupRequirements);
        foreach (var (id, change) in relocated) {
            var guid = GetTargetGuid(change.Placement);
            Assert.True(PhysicalPickupRequirements.ContainsKey(guid), $"Unreviewed carrier for {id}: {guid}");
            pending[id] = PhysicalPickupRequirements[guid];
            var item = GetItem(result.ReadAfterScene(change.Placement.SceneFile), guid);
            Assert.True(item.Enabled);
            Assert.True(item.ItemStackNum > 0);
            Assert.True(item._DifficultItemNumSetting.EasyNum > 0);
            Assert.True(item._DifficultItemNumSetting.HardNum > 0);
        }
        foreach (var placement in result.ItemPlacementService.MainGamePlacements.Where(placement =>
                     !placement.IsExtra && placement.Enabled && !string.IsNullOrEmpty(placement.Id) &&
                     pending.ContainsKey(placement.Id) &&
                     !relocated.ContainsKey(placement.Id))) {
            var before = GetItemOrNull(result.ReadBeforeScene(placement.SceneFile), placement.Guid);
            if (before == null) continue;
            var after = GetItemOrNull(result.ReadAfterScene(placement.SceneFile), placement.Guid);
            Assert.NotNull(after);
            Assert.Equal(before.ItemDataID, after.ItemDataID);
            Assert.Equal(before.SaveGUID, after.SaveGUID);
        }
        var acquired = new HashSet<string>();
        while (pending.Count > 0) {
            var accessible = pending.Where(pair => pair.Value.All(acquired.Contains)).Select(pair => pair.Key).ToArray();
            Assert.True(accessible.Length > 0,
                "Unreachable progression items: " + string.Join("; ", pending.Select(pair =>
                    $"{pair.Key} needs {string.Join(", ", pair.Value.Where(key => !acquired.Contains(key)))}")));
            foreach (var key in accessible) {
                acquired.Add(key);
                pending.Remove(key);
            }
        }
    }
}
