using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Scenes;
using BioRand.RE7.Services;
using Enums.app;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using ReplacementData =
    (string Id, int Quantity, int Coins, System.Collections.Immutable.ImmutableArray<string> ValidItemIDs);

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.BirdCage)]
internal class BirdCageModifier : Modifier {
    internal const string RandomMagnumConfigKey = "random-bird-cage-magnum";
    internal const string RandomDrugsAndPowerCoinsConfigKey = "random-bird-cage-drugs-coins";

    private readonly IReeRandomizerContext _context;

    public BirdCageModifier(IReeRandomizerContext context) {
        _context = context;
    }

    private const string RandomizerKey = "modifier/bird-cage";

    private readonly List<string> _birdCageScnFiles =[
        "environment/scene/chapter3/c03_trailerhouse.scn",
        "leveldesign/itemset/chapter3/mainhouse_hall/hard.scn",
        "environment/scene/chapter4/c04_cottage.scn",
        "leveldesign/itemset/chapter4/shipoutside/hard.scn",
    ];

    public static readonly List<Guid> Guids =[
        new("87007bf8-48b7-052c-1065-2fcb385ee0a4"),
        new("7bd613f5-b8fb-01bc-0cac-80f3c19b60cc"),
        new("7ee83c9f-e776-0e37-0030-ef6c7b7928a0"),
        new("4fcc3365-45cb-0da5-3cd2-544fd3319b14"),
        new("f244e480-71ce-0179-3f29-f5aef5d572b7"),
        new("473357f4-4397-03f0-3666-e22b9480bcd7"),
        new("59cba3ca-5e50-48e8-b1ed-c3801bb964d3"),
        new("eb642b44-ea23-42c5-9308-eb8791401d0f"),
        new("eba4e638-5fb3-47ac-a561-5a8a87163ce4"),
        new("73297c81-9232-086a-2322-7f32bcbb0e68"),
        new("79dc7b86-d066-058b-3037-204aa7216c9b"),
    ];

    private static readonly Guid MadhouseScorpionKeyBirdCageGuid = new("c5f2b3fd-0732-468a-b8d6-017a8f1f20f2");

    private readonly Regex _birdCageRegex = new("^sm.*CoinBox((?!Interact).)*$", RegexOptions.Compiled);
    private static readonly ItemDefinitionRepository Items = ItemDefinitionRepository.Default;
    private static readonly string[] DefaultInsertItems = ["Coin", "CoinOld"];

    internal record BirdCageReplacement {
        public bool Enabled { get; init; }
        public string ItemId { get; init; } = "";
        public int MinAmount { get; init; }
        public int MaxAmount { get; init; }
        public int CoinsMin { get; init; }
        public int CoinsMax { get; init; }
        public ImmutableArray<string> InputItemIds { get; init; }
        public string? Comment { get; init; }

        public BirdCageReplacement() { }
    }

    private sealed class BirdCageReplacementPicker {
        private readonly ImmutableList<BirdCageReplacement> _replacements;
        private readonly HashSet<string> _selectedItemIds = new(StringComparer.OrdinalIgnoreCase);

        public BirdCageReplacementPicker(ImmutableList<BirdCageReplacement> replacements) {
            _replacements = replacements;
        }

        public bool TryGetReplacement(Rng rng, ItemRandomizer itemRandomizer, out ReplacementData result) {
            if (_replacements.Count == 0) {
                result = default;
                return false;
            }

            var candidates = _replacements
                .Where(replacement => !_selectedItemIds.Contains(replacement.ItemId))
                .ToList();
            var weaponSafeCandidates = candidates
                .Where(replacement => !IsAlreadyPlacedWeapon(replacement, itemRandomizer))
                .ToList();

            if (weaponSafeCandidates.Count > 0) {
                candidates = weaponSafeCandidates;
            } else if (candidates.Count == 0) {
                candidates = _replacements
                    .Where(replacement => !IsAlreadyPlacedWeapon(replacement, itemRandomizer))
                    .ToList();
            }

            if (candidates.Count == 0) {
                candidates = _replacements.ToList();
            }

            var replacement = rng.Next(candidates);
            var itemId = replacement.ItemId;
            _selectedItemIds.Add(itemId);
            itemRandomizer.MarkItemPlaced(itemId);
            result = (replacement.ItemId, rng.NextInclusive(replacement.MinAmount, replacement.MaxAmount),
                rng.NextInclusive(replacement.CoinsMin, replacement.CoinsMax), replacement.InputItemIds);
            return true;
        }

        private static bool IsAlreadyPlacedWeapon(BirdCageReplacement replacement, ItemRandomizer itemRandomizer) {
            var itemId = replacement.ItemId;
            return Items.FromId(itemId)?.IsWeapon == true && itemRandomizer.IsItemPlaced(itemId);
        }
    }

    private bool RandomizeBirdCageContent(BirdCageReplacementPicker replacementPicker, Rng rng, BirdCage birdCage,
        ItemRandomizer itemRandomizer) {
        if (!replacementPicker.TryGetReplacement(rng, itemRandomizer, out var replacement))
            return false;

        var (Id, Quantity, Coins, ValidItemIDs) = replacement;
        birdCage.Item.ItemDataID = Id;
        birdCage.Item.ItemStackNum = Quantity;
        birdCage.Item.SaveGUID = rng.NextGuid();
        birdCage.CoinCounter.CoinMax = Coins;

        if (!ValidItemIDs.SequenceEqual(DefaultInsertItems)) {
            birdCage.ItemSelectReaction.ReactionSettings.Clear();

            foreach (var id in ValidItemIDs) {
                birdCage.ItemSelectReaction.ReactionSettings.Add(new app.ItemSelectReaction.ReactionSetting(){
                    ItemID = id,
                    StateName = "InsertCoin",
                    Result = Enums.app.ItemSelectReaction.Result.Success,
                });
            }

            birdCage.ItemSelectReaction.Enabled = true;
        }

        return true;
    }

    internal static ImmutableList<BirdCageReplacement> ReadPool(IReeRandomizerContext context, byte[] csv)
        => Csv.Deserialize<BirdCageReplacement>(csv)
            .Where(b => b.Enabled)
            .Where(b => DlcContent.IsItemAllowed(context, b.ItemId)
                && b.InputItemIds.All(id => DlcContent.IsItemAllowed(context, id)))
            .Where(b => DlcContent.IsRegistryEntrySelectable(context, b.ItemId))
            .Where(b => !b.ItemId.Equals(GoldenCrowbarInventoryImport.ItemId, StringComparison.OrdinalIgnoreCase)
                || DlcImports.ImportsGoldenCrowbar(context))
            .ToImmutableList();

    public override void Apply(RandomizerLogger logger) {
        var context = _context;
        var csv = context.GetService<DynamicData>().GetData(DynamicDataName.BirdCages) ??
                  throw new Exception("Unable to get bird cage data");
        var replacements = ReadPool(context, csv);

        var randomizeMagnum = context.GetConfigOption<bool>(RandomMagnumConfigKey);
        var randomizeDrugsAndPowerCoins = context.GetConfigOption<bool>(RandomDrugsAndPowerCoinsConfigKey);
        var preserveItemModels = context.GetConfigOption<bool>(ItemModifier.PreserveItemModelsConfigKey);
        var rng = context.GetRng(RandomizerKey);
        var replacementPicker = new BirdCageReplacementPicker(replacements);
        foreach (var file in _birdCageScnFiles) {
            logger.Push(file);
            var path = file.SceneFile();
            var session = context.Scenes().Open(path);
            var changedBirdCages = new List<BirdCage>();

            session.Scene.VisitGameObjects(gameObject => {
                if (IsBirdCage(gameObject)) {
                    if (gameObject.Guid == MadhouseScorpionKeyBirdCageGuid)
                        return;

                    var birdCage = new BirdCage(context, path, gameObject, preserveItemModels);

                    var isMagnum = birdCage.Item.ItemDataID == ItemID.Magnum.ToString();
                    if ((isMagnum && randomizeMagnum) || (!isMagnum && randomizeDrugsAndPowerCoins)) {
                        var (beforeItemCount, beforeItemId, beforeCoinCounter) =
                            (birdCage.Item.ItemStackNum, birdCage.Item.ItemDataID, birdCage.CoinCounter.CoinMax);
                        var beforeName = Items.FromId(beforeItemId)!.Name;

                        if (!RandomizeBirdCageContent(replacementPicker, rng, birdCage, context.GetService<ItemRandomizer>())) {
                            logger.LogLine(
                                $"Skipped {beforeItemCount}x {beforeName} bird cage reward because no enabled replacements are available.");
                            return;
                        }

                        changedBirdCages.Add(birdCage);
                        var afterItem = Items.FromId(birdCage.Item.ItemDataID);
                        var afterName = afterItem?.Name ?? birdCage.Item.ItemDataID;

                        if (afterItem?.IsWeapon == true) {
                            var position = gameObject.FindComponent<GeneratedViaTransform>()?.Position ?? default;
                            context.GetService<WalkthroughService>().RecordWeaponPlacement(
                                path,
                                birdCage.ContainerGuid,
                                AreaDefinitionRepository.Default.GetChapter(path) ?? 0,
                                afterItem.Id,
                                afterName,
                                "Bird cage",
                                $"{birdCage.CoinCounter.CoinMax} antique coins",
                                position.X,
                                position.Y,
                                position.Z);
                        }

                        logger.LogLine(
                            $"Replaced {beforeItemCount}x {beforeName} that cost {beforeCoinCounter} antique coins in bird cage with " +
                            $"{birdCage.Item.ItemStackNum}x {afterName} that costs {birdCage.CoinCounter.CoinMax} antique coins");
                    }
                }
            });

            if (changedBirdCages.Count > 0) {
                session.Edit(scene => {
                    foreach (var birdCage in changedBirdCages) {
                        scene = birdCage.ApplyToScene(scene, context);
                    }
                    return scene;
                });
            }

            logger.Pop();
        }
    }

    private bool IsBirdCage(RszGameObject gameObject) {
        return gameObject.Name.StartsWith("sm", StringComparison.OrdinalIgnoreCase)
               && gameObject.Name.Contains("CoinBox", StringComparison.OrdinalIgnoreCase)
               && !gameObject.Name.Contains("Interact", StringComparison.OrdinalIgnoreCase)
               && _birdCageRegex.IsMatch(gameObject.Name);
    }
}

internal class BirdCage {
    public IReeRandomizerContext Context { get; }
    public string PakPath { get; }
    public bool PreserveItemModels { get; }
    public Guid ContainerGuid { get; }

    public app.Item Item { get; }
    public app.ItemSelectReaction ItemSelectReaction { get; }
    public app.CoinCounter CoinCounter { get; }

    public BirdCage(IReeRandomizerContext context, string path, RszGameObject container, bool preserveItemModels) {
        Context = context;
        PakPath = path;
        PreserveItemModels = preserveItemModels;
        ContainerGuid = container.Guid;

        var gimmick = container.Children.First(child => child.Name.EndsWith("_Gimmick"));
        ItemSelectReaction = gimmick.FindComponent<app.ItemSelectReaction>()!;
        CoinCounter = gimmick.FindComponent<app.CoinCounter>()!;

        Item = container.Children
            .Single(child => child.FindComponent<app.Item>() != null)
            .FindComponent<app.Item>()!;
    }

    public RszScene ApplyToScene(RszScene scene, IReeRandomizerContext context) {
        var container = scene.FindGameObject(go => go.Guid == ContainerGuid)!;

        var gimmick = container.Children
            .First(child => child.Name.EndsWith("_Gimmick"));

        var itemHolder = container.Children
            .First(child => child.FindComponent<app.Item>() != null);

        var newGimmick = gimmick
            .AddOrUpdateComponent(ItemSelectReaction)
            .AddOrUpdateComponent(CoinCounter);

        var newItemHolder = itemHolder
            .AddOrUpdateComponent(Item);
        if (DlcCampaignWeapons.Contains(Item.ItemDataID)) {
            newItemHolder = context.GetService<TemplateService>().RebindDlcPickup(newItemHolder,
                itemHolder.FindComponent<app.Item>()!.ItemDataID, Item.ItemDataID);
        }

        var hasBirthdaySkillVisuals = BirthdaySkillVisuals.TryGetResources(Item.ItemDataID, out var skillVisuals);
        if (hasBirthdaySkillVisuals) {
            BirthdaySkillVisuals.CopyRequiredFiles(context, Item.ItemDataID);
        }

        if (!PreserveItemModels) {
            var mesh = newItemHolder.FindComponent("via.render.Mesh")!;
            if (hasBirthdaySkillVisuals) {
                mesh = mesh
                    .Set("Mesh", new RszResourceNode(skillVisuals.Mesh))
                    .Set("Material", new RszResourceNode(skillVisuals.Material));

                newItemHolder = newItemHolder.AddOrUpdateComponent(mesh);
                newItemHolder = BirthdaySkillVisuals.ApplyRotationCorrection(newItemHolder);
            } else if (DlcCampaignWeapons.Contains(Item.ItemDataID)) {
                var definition = WeaponDefinitionRepository.Default.FromWeaponId(
                    ItemDefinitionRepository.Default.FromId(Item.ItemDataID)!.WeaponId!.Value);
                mesh = mesh.Set("Mesh", new RszResourceNode(definition.Mesh))
                    .Set("Material", new RszResourceNode(definition.Material));
                newItemHolder = newItemHolder.AddOrUpdateComponent(mesh);
            } else if (Item.ItemDataID == GoldenCrowbarInventoryImport.ItemId) {
                mesh = mesh
                    .Set("Mesh", new RszResourceNode(GoldenCrowbarInventoryImport.MeshPath))
                    .Set("Material", new RszResourceNode(GoldenCrowbarInventoryImport.MaterialPath));
                newItemHolder = newItemHolder.AddOrUpdateComponent(mesh);
            } else {
                var newItem = context.GetService<ItemPlacementService>().FromId(Item.ItemDataID)
                    .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.Mesh) && !string.IsNullOrWhiteSpace(x.Material));

                if (newItem != null) {
                    mesh = mesh
                        .Set("Mesh", new RszResourceNode(newItem.Mesh))
                        .Set("Material", new RszResourceNode(newItem.Material));

                    newItemHolder = newItemHolder.AddOrUpdateComponent(mesh);
                }
            }
        }

        container = container.AddOrUpdateChild(newGimmick);
        container = container.AddOrUpdateChild(newItemHolder);
        return scene.UpdateGameObject(container);
    }
}
