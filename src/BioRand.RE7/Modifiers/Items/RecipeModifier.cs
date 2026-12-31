using BioRand.RE7.Services;
using app;
using System.Collections.Immutable;
using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.Recipe)]
internal class RecipeModifier : Modifier {
    internal const string AddNewRecipesConfigKey = "recipes-add-new";
    internal const string RandomizationModeConfigKey = "recipes-randomization-mode";
    internal const string AllowStabilizersAndSteroidsConfigKey = "recipes-allow-stabilizers-and-steroids";
    internal const string RandomItemQuantitiesConfigKey = "recipes-random-item-quantities";
    internal const string CountMinConfigKey = "recipes-count-min";
    internal const string CountMaxConfigKey = "recipes-count-max";
    internal const string NewMinConfigKey = "recipes-new-min";
    internal const string NewMaxConfigKey = "recipes-new-max";

    private readonly IReeRandomizerContext _context;

    public RecipeModifier(IReeRandomizerContext context) {
        _context = context;
    }

    public const int MaxRecipeCount = 20;

    private const string RandomizerKey = "modifier/recipes";

    internal static readonly string DictionaryCombineDataPath =
        "prefab/item/dictionarycombinedata.user".UserFile();

    private static readonly string ItemCombineDataPath = "prefab/item/itemcombinedata.user".UserFile();

    private static readonly ItemDefinitionRepository _itemDefinitions = ItemDefinitionRepository.Default;
    private List<Recipe> _originalRecipes = new();
    private List<DictionaryCombineData.Data> _originalDictCombineData = new();

    private static void LogRecipeState(RandomizerLogger logger, List<Recipe> recipes,
        List<DictionaryCombineData.Data> dict, bool beforeModifications) {
        var adjective = beforeModifications ? "Original" : "Modded";
        logger.Push($"{adjective} crafting recipes");

        foreach (var recipe in recipes) {
            logger.LogLine(recipe.Format());
        }

        logger.Pop();

        logger.Push($"{adjective} crafting dictionary");
        foreach (var itemId in dict.Select(d => _itemDefinitions.FromId(d.ItemDataID)?.Name).Choose()) {
            logger.LogLine(itemId);
        }

        logger.Pop();
    }

    public override void LogState(RandomizerLogger logger) {
        var context = _context;
        _originalRecipes = context.DeserializeUserFile<ItemCombineData>(ItemCombineDataPath)._Datas;
        _originalDictCombineData = context
            .DeserializeUserFile<DictionaryCombineData>(DictionaryCombineDataPath)._Datas;
        LogRecipeState(logger, _originalRecipes, _originalDictCombineData, beforeModifications: true);
    }

    public override void Apply(RandomizerLogger logger) {
        var context = _context;
        var debug = context.DebugRecipes;
        if (debug.Enabled) {
            ApplyDebugRecipes(debug, logger);
            return;
        }
        var addNewRecipes = context.GetConfigOption<bool>(AddNewRecipesConfigKey);

        if (!addNewRecipes) {
            return;
        }

        var mode = context.GetConfigOption<string>(RandomizationModeConfigKey);
        var rng = context.GetRng(RandomizerKey);
        if (mode == "No crafting") {
            logger.LogLine("User chose to disable crafting entirely. Removing all recipes now.");
            AddRecipes(context, [], clear: true);
            RebuildDictionary(context, []);
            return;
        }

        var csv = context.GetService<DynamicData>().GetData(DynamicDataName.Recipes) ??
                  throw new Exception("Unable to get recipe data");
        var recipes = Csv.Deserialize<RecipeModel>(csv)
            .Where(r => r.Enabled)
            .Where(r => IsValidRecipe(r, logger))
            .ToImmutableList();

        var recipePool = (mode switch{
            "Easy" => recipes.Where(r => r.Pool == RecipePool.Easy),
            "Balanced" => recipes.Where(r => r.Pool == RecipePool.Balanced),
            "Chaos" => recipes.Where(r => r.Pool == RecipePool.Chaos),
            "Crazy" => recipes.Where(r => r.Pool == RecipePool.Crazy),
            _ => throw new ArgumentException($"Invalid recipe randomization mode '{mode}' supplied!")
        }).ToList();

        if (!context.GetConfigOption<bool>(AllowStabilizersAndSteroidsConfigKey)) {
            recipePool.RemoveAll(recipe => _itemDefinitions.NameToId(recipe.OutputItem) is "Depressant" or "Stimulant");
        }

        var alwaysAdded = recipes
            .Where(r => r.Pool == RecipePool.AlwaysEnabled)
            .Select(r => CreateRecipe(r, rng))
            .ToList();

        var addedRecipes = new List<Recipe>();
        var minRecipeAmount = context.GetConfigOption<int>(NewMinConfigKey);
        var maxRecipeAmount = context.GetConfigOption<int>(NewMaxConfigKey);
        var amount = rng.Next(minRecipeAmount, maxRecipeAmount + 1);

        var toBeAdded = recipePool
            .OrderBy(_ => rng.Next())
            .Take(amount)
            .Select(r => CreateRecipe(r, rng))
            .ToList();

        if (context.GetConfigOption<bool>(RandomItemQuantitiesConfigKey)) {
            var minQuantity = context.GetConfigOption<double>(CountMinConfigKey);
            var maxQuantity = context.GetConfigOption<double>(CountMaxConfigKey);

            double Scale() => Math.Round(rng.NextDouble(minQuantity, maxQuantity), 1);

            foreach (var r in toBeAdded) {
                var src1 = r.SrcItemNum1;
                var src2 = r.SrcItemNum2;
                var result = r.ResultItemNum;

                r.SrcItemNum1 = Math.Max(1, (int)Math.Round(src1 * Scale()));
                r.SrcItemNum2 = Math.Max(1, (int)Math.Round(src2 * Scale()));
                r.ResultItemNum = ClampRecipeResultNum(r.ResultItemID, (int)Math.Round(result * Scale()));
            }
        }

        addedRecipes.AddRange(toBeAdded);
        AddRecipes(context, addedRecipes.Concat(alwaysAdded).ToList(), clear: false);

        var newDict = RebuildDictionary(context, alwaysAdded.Concat(addedRecipes).ToList());

        LogRecipeState(logger, addedRecipes, newDict, beforeModifications: false);
    }

    private void ApplyDebugRecipes(DebugRecipeTable table, RandomizerLogger logger) {
        var files = _context;
        var recipes = files.DeserializeUserFile<ItemCombineData>(ItemCombineDataPath);
        var dictionary = files.DeserializeUserFile<DictionaryCombineData>(DictionaryCombineDataPath);
        table.ValidateItems(recipes._Datas);
        var unavailableItems = table.Entries
            .SelectMany(entry => new[] { entry.Recipe.SrcItemID1, entry.Recipe.SrcItemID2, entry.Recipe.ResultItemID })
            .Where(id => !DlcContent.IsItemAllowed(_context, id))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (unavailableItems.Length != 0)
            throw new IntelOrca.Biohazard.BioRand.RandomizerUserException($"Debug Recipes contains DLC items unavailable in Base Game Only mode: {string.Join(", ", unavailableItems)}.");

        recipes._Datas = table.Entries.Select(x => x.Recipe).ToList();
        dictionary._Datas = table.VisibleResultIds.Select(id => new DictionaryCombineData.Data { ItemDataID = id }).ToList();
        files.ModifyUserFile<ItemCombineData>(ItemCombineDataPath, _ => recipes);
        files.ModifyUserFile<DictionaryCombineData>(DictionaryCombineDataPath, _ => dictionary);
        _context.AddLogFile("debug-recipes.csv", table.SourceCsv);
        logger.LogLine($"Debug Recipes: exact table mode ({recipes._Datas.Count} recipes, {dictionary._Datas.Count} visible result items). Normal recipe options are bypassed.");
        LogRecipeState(logger, recipes._Datas, dictionary._Datas, beforeModifications: false);
    }

    private static List<DictionaryCombineData.Data> RebuildDictionary(IReeRandomizerContext context, List<Recipe> newRecipes) {
        var result = new List<DictionaryCombineData.Data>();
        context.ModifyUserFile<DictionaryCombineData>(
            DictionaryCombineDataPath,
            root => {
                root._Datas = newRecipes
                    .Select(recipe => recipe.ResultItemID)
                    .Distinct(StringComparer.Ordinal)
                    .Take(MaxRecipeCount)
                    .Select(id => new DictionaryCombineData.Data { ItemDataID = id })
                    .ToList();
                result = root._Datas;
                return root;
            });
        return result;
    }

    private static Recipe CreateRecipe(RecipeModel model, Rng rng) {
        var resultItemId = _itemDefinitions.NameToId(model.OutputItem);
        return new(){
            _Comment = model.Comment,
            DataID = model.OutputItem,
            SrcItemID1 = _itemDefinitions.NameToId(model.Item1),
            SrcItemNum1 = rng.NextInclusive(model.Count1_Min, model.Count1_Max),
            SrcItemID2 = _itemDefinitions.NameToId(model.Item2),
            SrcItemNum2 = rng.NextInclusive(model.Count2_Min, model.Count2_Max),
            ResultItemID = resultItemId,
            ResultItemNum = ClampRecipeResultNum(
                resultItemId,
                rng.NextInclusive(model.OutputCount_Min, model.OutputCount_Max)),
            EnableFlag = Guid.Empty,
            IsTutorialTarget = false,
            IsTrophyTarget = false,
        };
    }

    private bool IsValidRecipe(RecipeModel recipe, RandomizerLogger logger) {
        var valid = recipe.Count1_Min > 0
                    && recipe.Count1_Max > 0
                    && recipe.Count1_Min <= recipe.Count1_Max
                    && recipe.Count2_Min > 0
                    && recipe.Count2_Max > 0
                    && recipe.Count2_Min <= recipe.Count2_Max
                    && recipe.OutputCount_Min > 0
                    && recipe.OutputCount_Max > 0
                    && recipe.OutputCount_Min <= recipe.OutputCount_Max
                    && _itemDefinitions.NameToItemMap.ContainsKey(recipe.Item1)
                    && _itemDefinitions.NameToItemMap.ContainsKey(recipe.Item2)
                    && _itemDefinitions.NameToItemMap.ContainsKey(recipe.OutputItem);

        if (!valid) {
            logger.LogLine("Skipping bad CSV recipe! Please report this. Recipe: " + recipe);
        } else if (new[] { recipe.Item1, recipe.Item2, recipe.OutputItem }
                   .Any(name => !DlcContent.IsItemAllowed(_context, _itemDefinitions.NameToId(name)))) {
            logger.LogLine("Skipping DLC recipe in Base Game Only mode: " + recipe);
            return false;
        }

        return valid;
    }

    private static int ClampRecipeResultNum(string? itemId, int count) {
        var result = Math.Max(1, count);
        return itemId != null && _itemDefinitions.FromId(itemId) is { MaxStack: > 0 } definition
            ? Math.Min(result, definition.MaxStack)
            : result;
    }

    private static void AddRecipes(IReeRandomizerContext context, List<Recipe> recipes, bool clear) {
        context.ModifyUserFile<ItemCombineData>(ItemCombineDataPath, root => {
            if (clear) {
                root._Datas.Clear();
            }

            root._Datas.PrependValues(recipes);
            return root;
        });
    }

    internal enum RecipePool {
        AlwaysEnabled,
        Easy,
        Balanced,
        Chaos,
        Crazy
    }

    internal sealed class RecipeModel {
        public bool Enabled { get; init; }
        public RecipePool Pool { get; init; }
        public int Count1_Min { get; init; }
        public int Count1_Max { get; init; }
        public string Item1 { get; init; } = "";
        public int Count2_Min { get; init; }
        public int Count2_Max { get; init; }
        public string Item2 { get; init; } = "";
        public int OutputCount_Min { get; init; }
        public int OutputCount_Max { get; init; }
        public string OutputItem { get; init; } = "";
        public string Comment { get; init; } = "";

        public override string ToString()
            =>
                $"[{Count1_Min}-{Count1_Max}]x {Item1} + [{Count2_Min}-{Count2_Max}]x {Item2} -> [{OutputCount_Min}-{OutputCount_Max}]x {OutputItem} ({Pool})";
    }
}
