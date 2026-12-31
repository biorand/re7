using Enums.app;
using IntelOrca.Biohazard.REE.Messages;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Commands;

internal static class ItemDefinitionGenerator {
    public const string FileName = "item_definitions.json";

    private const string BaseItemPrefix = "natives/stm/prefab/item/";
    private const string Ch8ItemPrefix = "natives/stm/ch8/prefab/item/";
    private const string Ch9ItemPrefix = "natives/stm/ch9/prefab/item/";
    private const string BaseMessagePrefix = "natives/stm/message/";
    private const string Ch8MessagePrefix = "natives/stm/ch8/message/";

    private static readonly HashSet<string> UnlockableItemIds = new(StringComparer.Ordinal) {
        "UnlimitedAmmo",
        "EasyBoots",
        "Handgun_Albert_Reward",
        "BookDefence01",
        "BookDefence02",
        "AlphaGrass",
        "CircularSaw",
        "CoinOld",
    };

    public static List<ItemDefinition> Generate(
        IPakFile pak,
        bool includeDlc = false,
        IReadOnlyList<ItemDefinition>? existingDefinitions = null,
        PakList? pakList = null,
        RszTypeRepository? rszRepository = null) {
        pakList ??= EmbeddedData.PakList;
        rszRepository ??= EmbeddedData.RszTypeRepository;
        existingDefinitions ??= LoadExistingDefinitions();

        var existingTags = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var definition in existingDefinitions) {
            if (!string.IsNullOrEmpty(definition.Tags)) {
                existingTags.TryAdd(definition.Id, definition.Tags);
            }
        }

        var messageFiles = LoadMessageFiles(pak, pakList, includeDlc);
        var basePaths = pakList.Entries
            .Where(path => path.StartsWith(BaseItemPrefix, StringComparison.OrdinalIgnoreCase) &&
                           path.Contains(".user", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        var result = new List<ItemDefinition>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var seenSourceFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in basePaths) {
            var itemSettings = ReadItemSettings(pak, rszRepository, path);
            if (itemSettings == null)
                continue;

            seenSourceFiles.Add(Path.GetFileName(path));
            foreach (var item in itemSettings._Settings) {
                existingTags.TryGetValue(item.ItemDataID, out var tags);
                result.Add(CreateDefinition(item, path, messageFiles, tags ?? "", selectable: null));
                seenIds.Add(item.ItemDataID);
            }
        }

        foreach (var existing in existingDefinitions) {
            if (existing.Selectable == false)
                continue;
            if (seenIds.Contains(existing.Id))
                continue;
            if (string.IsNullOrEmpty(existing.SourceUserFile) || seenSourceFiles.Contains(existing.SourceUserFile))
                continue;

            result.Add(existing);
            seenIds.Add(existing.Id);
        }

        if (includeDlc) {
            var dlcPaths = pakList.Entries
                .Where(path => (path.StartsWith(Ch8ItemPrefix, StringComparison.OrdinalIgnoreCase) ||
                                path.StartsWith(Ch9ItemPrefix, StringComparison.OrdinalIgnoreCase)) &&
                               path.Contains(".user", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            foreach (var path in dlcPaths) {
                var itemSettings = ReadItemSettings(pak, rszRepository, path);
                if (itemSettings == null)
                    continue;

                foreach (var item in itemSettings._Settings) {
                    if (!seenIds.Add(item.ItemDataID))
                        continue;

                    existingTags.TryGetValue(item.ItemDataID, out var tags);
                    result.Add(CreateDefinition(item, path, messageFiles, tags ?? "", selectable: false));
                }
            }
        }

        return [.. result.OrderBy(it => it.Id, StringComparer.InvariantCulture)];
    }

    public static string GenerateJson(
        IPakFile pak,
        bool includeDlc = false,
        IReadOnlyList<ItemDefinition>? existingDefinitions = null,
        PakList? pakList = null,
        RszTypeRepository? rszRepository = null)
        => DataGenJson.Serialize(Generate(pak, includeDlc, existingDefinitions, pakList, rszRepository));

    internal static IReadOnlyList<ItemDefinition> LoadExistingDefinitions(string? existingJsonPath = null) {
        string? json = null;
        if (existingJsonPath != null && File.Exists(existingJsonPath)) {
            json = File.ReadAllText(existingJsonPath, Encoding.UTF8);
        } else if (EmbeddedData.TryGetFile(FileName) is { } embeddedBytes) {
            json = Encoding.UTF8.GetString(embeddedBytes).TrimStart('\uFEFF');
        }

        if (json == null)
            return [];

        return json.DeserializeJson<List<ItemDefinition>>();
    }

    private static ItemDefinition CreateDefinition(
        app.ItemData item,
        string path,
        List<MsgFile> messageFiles,
        string tags,
        bool? selectable) {
        return new ItemDefinition {
            Id = item.ItemDataID,
            Tags = tags,
            Name = FindMessageByGuid(messageFiles, item.NameMsg)?.RemoveControlCharacters().Replace("\"", ""),
            CategoryType = item.Category,
            Size = item.SlotSize,
            MaxStack = item.MaxStackNum,
            Dlc = ResolveDlcType(path),
            WeaponId = EnumExtensions.ParseOrNull<WeaponID>(item.ItemDataID),
            CanStoreInItemBox = item.CanStoreItembox,
            DeveloperComment = item._Comment.RemoveControlCharacters(),
            IsUnlockable = UnlockableItemIds.Contains(item.ItemDataID),
            SourceUserFile = Path.GetFileName(path),
            Selectable = selectable,
        };
    }

    private static DlcType? ResolveDlcType(string path) {
        var dlc = DlcTypeExtensions.FromPakFileName(path);
        if (dlc != null)
            return dlc;

        return path.Contains("_emd", StringComparison.OrdinalIgnoreCase)
            ? DlcType.EthanMustDie
            : null;
    }

    private static app.ItemSettings? ReadItemSettings(IPakFile pak, RszTypeRepository rszRepository, string path) {
        var data = pak.GetEntryData(path);
        if (data == null)
            return null;

        try {
            var userFile = new UserFile(data);
            var objects = userFile.GetObjects(rszRepository);
            if (objects.Length == 0 || objects[0].Type.Name != "app.ItemSettings")
                return null;

            return RszSerializer.Deserialize<app.ItemSettings>(objects[0]);
        }
        catch {
            return null;
        }
    }

    private static List<MsgFile> LoadMessageFiles(IPakFile pak, PakList pakList, bool includeDlc) {
        var paths = pakList.Entries
            .Where(path => (path.StartsWith(BaseMessagePrefix, StringComparison.OrdinalIgnoreCase) ||
                            (includeDlc && path.StartsWith(Ch8MessagePrefix, StringComparison.OrdinalIgnoreCase))) &&
                           path.Contains(".msg", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal);

        var messages = new List<MsgFile>();
        foreach (var path in paths) {
            var data = pak.GetEntryData(path);
            if (data != null) {
                messages.Add(new MsgFile(data));
            }
        }

        return messages;
    }

    private static string? FindMessageByGuid(List<MsgFile> messageFiles, Guid guid) {
        if (guid == Guid.Empty)
            return null;

        foreach (var msgFile in messageFiles) {
            var message = msgFile.FindMessage(guid);
            if (message != null) {
                return message.Values
                    .Where(v => v.Language == LanguageId.English)
                    .Select(v => v.Text)
                    .FirstOrDefault();
            }
        }

        return null;
    }
}
