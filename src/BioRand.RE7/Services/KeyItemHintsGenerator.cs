using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using BioRand.RE7.Graph;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed record KeyItemHint(
    int RouteOrder,
    string ItemName,
    string ItemId,
    int Count,
    string PickupName,
    string RegionName,
    string SceneFile,
    Guid Guid,
    float X,
    float Y,
    float Z);

internal static class KeyItemHintsGenerator {
    public static string RenderHtml(IEnumerable<KeyItemHint> hints, int seed)
        => RenderHtml(new WalkthroughContent(
            seed,
            [.. hints],
            [],
            [],
            [],
            []));

    internal static string RenderHtml(WalkthroughContent content) {
        var orderedHints = content.KeyItemHints
            .OrderBy(hint => hint.RouteOrder)
            .ThenBy(hint => hint.RegionName, StringComparer.Ordinal)
            .ThenBy(hint => hint.ItemName, StringComparer.Ordinal)
            .ThenBy(hint => hint.SceneFile, StringComparer.Ordinal)
            .ThenBy(hint => hint.Guid)
            .Select((hint, index) => new NumberedHint(index + 1, hint))
            .ToArray();

        var mappedHints = orderedHints
            .Select(numbered => KeyItemMapRepository.TryGetLocation(numbered.Hint.Guid, out var location)
                ? new MappedHint(numbered, location)
                : null)
            .Where(mapped => mapped != null)
            .Cast<MappedHint>()
            .ToArray();
        var unmappedHints = orderedHints
            .Where(numbered => !KeyItemMapRepository.TryGetLocation(numbered.Hint.Guid, out _))
            .ToArray();

        var builder = new StringBuilder();
        AppendDocumentStart(builder, content, orderedHints.Length);

        if (orderedHints.Length != 0) {
            builder.Append("<div id=\"key-items\">\n");
            foreach (var mapGroup in mappedHints
                         .GroupBy(mapped => mapped.Location.MapId, StringComparer.OrdinalIgnoreCase)
                         .Select(group => new {
                             Map = GetMap(group.Key),
                             Hints = group.OrderBy(mapped => mapped.Numbered.Number).ToArray(),
                         })
                         .OrderBy(group => group.Hints.Min(mapped => mapped.Numbered.Number))
                         .ThenBy(group => group.Map.Order)) {
                AppendMap(builder, mapGroup.Map, mapGroup.Hints);
            }

            if (unmappedHints.Length != 0)
                AppendUnmappedLocations(builder, unmappedHints);
            builder.Append("</div>\n");
        }

        if (!content.StartingInventories.IsDefaultOrEmpty)
            AppendStartingInventories(builder, content.StartingInventories);

        if (!content.WeaponPlacements.IsDefaultOrEmpty)
            AppendWeaponPlacements(builder, content.WeaponPlacements);

        if (!content.WeaponStatRolls.IsDefaultOrEmpty)
            AppendWeaponStatRolls(builder, content.WeaponStatRolls);

        if (!content.BossHealths.IsDefaultOrEmpty)
            AppendBossHealths(builder, content.BossHealths);

        if (orderedHints.Length != 0) {
            builder.Append("<footer>Floor-plan imagery: <a href=\"https://www.evilresource.com/resident-evil-7/maps\">Evil Resource</a>. Markers identify the pickup room; placement data remains available under each entry.</footer>\n");
        }

        builder.Append("</main>\n</body>\n</html>\n");
        return builder.ToString().ReplaceLineEndings("\n");
    }

    private static void AppendDocumentStart(StringBuilder builder, WalkthroughContent content, int keyItemCount) {
        var seed = content.Seed.ToString(CultureInfo.InvariantCulture);
        builder.Append("""
                       <!DOCTYPE html>
                       <html lang="en">
                       <head>
                       <meta charset="utf-8">
                       <meta name="viewport" content="width=device-width, initial-scale=1">
                       <title>BioRand RE7 - Seed Walkthrough &amp; Key Item Spoiler Maps</title>
                       <style>
                       :root { color-scheme: dark; }
                       * { box-sizing: border-box; }
                       body { margin: 0; background: #101114; color: #ece8de; font-family: "Segoe UI", Arial, sans-serif; }
                       main { width: min(72rem, 100%); margin: 0 auto; padding: 2rem 1rem 4rem; }
                       header { margin-bottom: 1.5rem; }
                       h1 { margin: 0; font-size: clamp(1.6rem, 4vw, 2.4rem); font-weight: 600; }
                       h2 { margin: 0 0 1rem; font-size: 1.35rem; font-weight: 600; }
                       p { color: #b9b4a9; }
                       .section-nav { display: flex; flex-wrap: wrap; gap: .5rem 1.25rem; margin: 1rem 0 0; padding: .6rem .85rem; background: #191b20; border: 1px solid #34363d; border-radius: .35rem; font-size: .92rem; }
                       .section-nav a { color: #e4bd70; text-decoration: none; }
                       .section-nav a:hover, .section-nav a:focus-visible { text-decoration: underline; }
                       .map-section { margin: 0 0 2rem; padding: 1rem; background: #191b20; border: 1px solid #34363d; border-radius: .55rem; }
                       .map-frame { position: relative; margin: 0 auto 1rem; background: #f8f8f5; overflow: hidden; border-radius: .3rem; }
                       .map-frame img { display: block; width: 100%; height: auto; }
                       .map-marker { position: absolute; display: grid; place-items: center; width: 2rem; height: 2rem; transform: translate(-50%, -50%); border: 2px solid #fff; border-radius: 50%; background: #b8191f; color: #fff; font-size: .92rem; font-weight: 700; text-decoration: none; box-shadow: 0 2px 7px #000b; }
                       .map-marker:hover, .map-marker:focus-visible { z-index: 2; background: #e52b32; outline: 3px solid #f4c451; outline-offset: 2px; }
                       .legend { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 20rem), 1fr)); gap: .75rem; margin: 0; padding: 0; list-style: none; }
                       .legend li { display: grid; grid-template-columns: 2rem 1fr; gap: .65rem; align-items: start; padding: .75rem; background: #22242a; border-radius: .35rem; }
                       .legend-number { display: grid; place-items: center; width: 2rem; height: 2rem; border-radius: 50%; background: #b8191f; color: #fff; font-weight: 700; }
                       .item-name { display: block; font-weight: 600; }
                       .room-name { display: block; margin-top: .15rem; color: #ddd6c8; }
                       .pickup-name, .route-order { display: block; margin-top: .15rem; color: #aaa599; font-size: .9rem; }
                       .approximate { display: inline-block; margin-top: .35rem; padding: .1rem .4rem; border-radius: .2rem; background: #5b451e; color: #ffe1a3; font-size: .8rem; }
                       details { margin-top: .45rem; color: #aaa599; font-size: .82rem; }
                       details div { margin-top: .35rem; overflow-wrap: anywhere; }
                       code { color: #c9d1ff; }
                       .map-credit { margin: .8rem 0 0; font-size: .8rem; text-align: right; }
                       a { color: #e4bd70; }
                       .route-fallback { display: grid; gap: .65rem; }
                       .route-region { position: relative; padding: .8rem .8rem .8rem 3rem; background: #22242a; border-radius: .35rem; }
                       .route-region::before { content: ""; position: absolute; left: 1.25rem; top: 0; bottom: 0; width: 2px; background: #63656d; }
                       .route-region::after { content: ""; position: absolute; left: .87rem; top: 1.05rem; width: .8rem; height: .8rem; border-radius: 50%; background: #b8191f; border: 2px solid #fff; }
                       .walkthrough-group { margin: .55rem 0 0; padding: .6rem .75rem; background: #22242a; border: 1px solid #34363d; border-radius: .35rem; color: #ece8de; font-size: .95rem; }
                       .walkthrough-group > summary { cursor: pointer; font-weight: 600; color: #ece8de; }
                       .walkthrough-group > summary span { margin-left: .45rem; color: #aaa599; font-weight: 400; font-size: .85rem; }
                       .entry-list { display: grid; gap: .45rem; margin: .65rem 0 0; padding: 0; list-style: none; }
                       .entry-list li { padding: .55rem .7rem; background: #191b20; border: 1px solid #2c2e35; border-radius: .3rem; }
                       .entry-row { display: flex; flex-wrap: wrap; justify-content: space-between; gap: .25rem 1rem; align-items: baseline; }
                       .entry-title { font-weight: 600; color: #ece8de; }
                       .entry-value { color: #ddd6c8; font-variant-numeric: tabular-nums; }
                       .entry-meta { display: block; margin-top: .2rem; color: #aaa599; font-size: .88rem; }
                       footer { margin-top: 2.5rem; color: #88857e; font-size: .82rem; text-align: center; }
                       @media print {
                           body { background: #fff; color: #111; }
                           main { width: 100%; padding: 0; }
                           .section-nav { display: none; }
                           .map-section { break-inside: avoid; background: #fff; border-color: #bbb; }
                           .legend li, .route-region, .walkthrough-group, .entry-list li { background: #f2f2f2; border-color: #ccc; }
                           .item-name, .room-name, .walkthrough-group, .walkthrough-group > summary, .entry-title, .entry-value { color: #111; }
                           .pickup-name, .route-order, .entry-meta, details, p, footer { color: #444; }
                       }
                       </style>
                       </head>
                       <body>
                       <main>
                       """);
        builder.Append($"<header><h1>BioRand RE7 &mdash; Key Item Spoiler Maps (Seed {seed})</h1>");
        var summaryParts = new List<string>();
        if (keyItemCount != 0)
            summaryParts.Add($"{keyItemCount} randomized progression pickups");
        if (!content.StartingInventories.IsDefaultOrEmpty)
            summaryParts.Add($"{content.StartingInventories.Length} starting inventories");
        if (!content.WeaponPlacements.IsDefaultOrEmpty)
            summaryParts.Add($"{content.WeaponPlacements.Length} weapon placements");
        if (!content.WeaponStatRolls.IsDefaultOrEmpty)
            summaryParts.Add($"{content.WeaponStatRolls.Length} weapon stat rolls");
        if (!content.BossHealths.IsDefaultOrEmpty)
            summaryParts.Add($"{content.BossHealths.Length} boss health pools");

        if (summaryParts.Count != 0) {
            builder.Append($"<p>Seed walkthrough: {Encode(string.Join(", ", summaryParts))}.</p>");
        }

        var navLinks = new List<(string Id, string Label)>();
        if (keyItemCount != 0)
            navLinks.Add(("key-items", "Key items"));
        if (!content.StartingInventories.IsDefaultOrEmpty)
            navLinks.Add(("starting-inventory", "Starting inventory"));
        if (!content.WeaponPlacements.IsDefaultOrEmpty)
            navLinks.Add(("weapon-placements", "Weapon placements"));
        if (!content.WeaponStatRolls.IsDefaultOrEmpty)
            navLinks.Add(("weapon-stats", "Weapon stat rolls"));
        if (!content.BossHealths.IsDefaultOrEmpty)
            navLinks.Add(("boss-health", "Boss health"));

        if (navLinks.Count > 1) {
            builder.Append("<nav class=\"section-nav\" aria-label=\"Walkthrough sections\">");
            foreach (var (id, label) in navLinks) {
                builder.Append($"<a href=\"#{id}\">{Encode(label)}</a>");
            }
            builder.Append("</nav>");
        }

        builder.Append("</header>\n");
    }

    private static void AppendMap(
        StringBuilder builder,
        KeyItemMapDefinition map,
        IReadOnlyList<MappedHint> hints) {
        var imageData = Convert.ToBase64String(EmbeddedData.GetFile($"key_item_maps/{map.FileName}"));
        builder.Append("<section class=\"map-section\">\n");
        builder.Append($"<h2>{Encode(map.Title)}</h2>\n");
        builder.Append($"<div class=\"map-frame\" style=\"width:min(100%, {map.Width}px)\">\n");
        builder.Append($"<img src=\"data:image/gif;base64,{imageData}\" width=\"{map.Width}\" height=\"{map.Height}\" alt=\"{Encode(map.Title)} floor plan\">\n");

        foreach (var markerGroup in hints.GroupBy(hint => (hint.Location.X, hint.Location.Y))) {
            var markers = markerGroup.ToArray();
            for (var index = 0; index < markers.Length; index++) {
                var mapped = markers[index];
                var (offsetX, offsetY) = GetMarkerOffset(index, markers.Length);
                var left = (mapped.Location.X / map.Width * 100).ToString("0.###", CultureInfo.InvariantCulture);
                var top = (mapped.Location.Y / map.Height * 100).ToString("0.###", CultureInfo.InvariantCulture);
                var itemName = FormatItemName(mapped.Numbered.Hint);
                builder.Append($"<a class=\"map-marker\" href=\"#key-{mapped.Numbered.Number}\" ");
                builder.Append($"style=\"left:calc({left}% + {offsetX}px);top:calc({top}% + {offsetY}px)\" ");
                builder.Append($"aria-label=\"{Encode(itemName)} in {Encode(mapped.Location.RoomName)}\">{mapped.Numbered.Number}</a>\n");
            }
        }

        builder.Append("</div>\n<ol class=\"legend\">\n");
        foreach (var mapped in hints)
            AppendLegendItem(builder, mapped.Numbered, mapped.Location);
        builder.Append("</ol>\n");
        builder.Append($"<p class=\"map-credit\"><a href=\"{Encode(map.SourceUrl)}\">Floor-plan source</a></p>\n");
        builder.Append("</section>\n");
    }

    private static void AppendLegendItem(
        StringBuilder builder,
        NumberedHint numbered,
        KeyItemMapLocation location) {
        var hint = numbered.Hint;
        var position = FormatPosition(hint.X, hint.Y, hint.Z);
        builder.Append($"<li id=\"key-{numbered.Number}\"><span class=\"legend-number\">{numbered.Number}</span><div>");
        builder.Append($"<span class=\"item-name\">{Encode(FormatItemName(hint))}</span>");
        builder.Append($"<span class=\"room-name\">{Encode(location.RoomName)}</span>");
        builder.Append($"<span class=\"pickup-name\">Pickup: {Encode(hint.PickupName)}</span>");
        builder.Append($"<span class=\"route-order\">Route sphere {hint.RouteOrder}</span>");
        if (location.IsApproximate)
            builder.Append("<span class=\"approximate\">Approximate floor; exact room unavailable</span>");
        builder.Append("<details><summary>Placement data</summary><div>");
        builder.Append($"<code>{Encode(hint.SceneFile)}</code><br>");
        builder.Append($"World position: {position}<br><code>{hint.Guid:D}</code>");
        builder.Append("</div></details></div></li>\n");
    }

    private static void AppendUnmappedLocations(StringBuilder builder, IReadOnlyList<NumberedHint> hints) {
        builder.Append("<section class=\"map-section\">\n<h2>Other route locations</h2>\n");
        builder.Append("<p>No calibrated floor plan is available for these pickup scenes. They remain plotted along the route so the spoiler never omits a key item.</p>\n");
        builder.Append("<div class=\"route-fallback\">\n");
        foreach (var numbered in hints) {
            var hint = numbered.Hint;
            builder.Append("<div class=\"route-region\">");
            builder.Append($"<span class=\"item-name\">{numbered.Number}. {Encode(FormatItemName(hint))}</span>");
            builder.Append($"<span class=\"room-name\">{Encode(hint.RegionName)}</span>");
            builder.Append($"<span class=\"pickup-name\">Pickup: {Encode(hint.PickupName)}</span>");
            builder.Append($"<details><summary>Placement data</summary><div><code>{Encode(hint.SceneFile)}</code><br>");
            builder.Append($"World position: {FormatPosition(hint.X, hint.Y, hint.Z)}<br><code>{hint.Guid:D}</code></div></details>");
            builder.Append("</div>\n");
        }

        builder.Append("</div>\n</section>\n");
    }

    private static void AppendStartingInventories(
        StringBuilder builder,
        ImmutableArray<WalkthroughCharacterInventory> inventories) {
        builder.Append("<section class=\"map-section\" id=\"starting-inventory\">\n");
        builder.Append("<h2>Starting inventory</h2>\n");
        builder.Append("<p>Configured starting loadouts for each campaign character.</p>\n");
        foreach (var inventory in inventories) {
            builder.Append($"<details class=\"walkthrough-group\"><summary>{Encode(inventory.Character)}<span>({inventory.Items.Length} items)</span></summary>\n");
            builder.Append("<ul class=\"entry-list\">\n");
            foreach (var item in inventory.Items) {
                var countText = item.Count > 1 ? $"x{FormatInt(item.Count)}" : "x1";
                builder.Append("<li><div class=\"entry-row\">");
                builder.Append($"<span class=\"entry-title\">{Encode(item.Name)}</span>");
                builder.Append($"<span class=\"entry-value\">{Encode(countText)}</span>");
                builder.Append("</div></li>\n");
            }
            builder.Append("</ul>\n</details>\n");
        }
        builder.Append("</section>\n");
    }

    private static void AppendWeaponPlacements(
        StringBuilder builder,
        ImmutableArray<WalkthroughWeaponPlacement> placements) {
        builder.Append("<section class=\"map-section\" id=\"weapon-placements\">\n");
        builder.Append("<h2>Weapon placements</h2>\n");
        builder.Append("<p>Weapons placed in the world by this seed, grouped by chapter.</p>\n");
        foreach (var chapterGroup in placements.GroupBy(p => p.Chapter)) {
            var chapterLabel = chapterGroup.Key > 0
                ? $"Chapter {chapterGroup.Key.ToString(CultureInfo.InvariantCulture)}"
                : "Other locations";
            var items = chapterGroup.ToArray();
            builder.Append($"<details class=\"walkthrough-group\"><summary>{Encode(chapterLabel)}<span>({items.Length} weapons)</span></summary>\n");
            builder.Append("<ul class=\"entry-list\">\n");
            foreach (var placement in items) {
                builder.Append("<li><div class=\"entry-row\">");
                builder.Append($"<span class=\"entry-title\">{Encode(placement.WeaponName)}</span>");
                builder.Append($"<span class=\"entry-value\">{Encode(placement.Source)}</span>");
                builder.Append("</div>");
                var meta = string.IsNullOrWhiteSpace(placement.Detail)
                    ? placement.Location
                    : $"{placement.Location} - {placement.Detail}";
                builder.Append($"<span class=\"entry-meta\">{Encode(meta)}</span>");
                builder.Append("<details><summary>Placement data</summary><div>");
                builder.Append($"<code>{Encode(placement.SceneFile)}</code><br>");
                builder.Append($"World position: {FormatPosition(placement.X, placement.Y, placement.Z)}<br>");
                builder.Append($"<code>{placement.Guid:D}</code>");
                builder.Append("</div></details></li>\n");
            }
            builder.Append("</ul>\n</details>\n");
        }
        builder.Append("</section>\n");
    }

    private static void AppendWeaponStatRolls(
        StringBuilder builder,
        ImmutableArray<WalkthroughWeaponStatRoll> rolls) {
        builder.Append("<section class=\"map-section\" id=\"weapon-stats\">\n");
        builder.Append("<h2>Weapon stat rolls</h2>\n");
        builder.Append("<p>Randomized weapon multipliers rolled for this seed.</p>\n");
        builder.Append($"<details class=\"walkthrough-group\"><summary>All modified weapons<span>({rolls.Length} weapons)</span></summary>\n");
        builder.Append("<ul class=\"entry-list\">\n");
        foreach (var roll in rolls) {
            builder.Append("<li><div class=\"entry-row\">");
            builder.Append($"<span class=\"entry-title\">{Encode(roll.WeaponName)}</span>");
            builder.Append($"<span class=\"entry-value\">{Encode(roll.Summary)}</span>");
            builder.Append("</div></li>\n");
        }
        builder.Append("</ul>\n</details>\n");
        builder.Append("</section>\n");
    }

    private static void AppendBossHealths(
        StringBuilder builder,
        ImmutableArray<WalkthroughBossHealthGroup> bosses) {
        builder.Append("<section class=\"map-section\" id=\"boss-health\">\n");
        builder.Append("<h2>Boss health</h2>\n");
        builder.Append("<p>Randomized boss HP values rolled for this seed.</p>\n");
        foreach (var boss in bosses) {
            builder.Append($"<details class=\"walkthrough-group\"><summary>{Encode(boss.BossName)}<span>({boss.Parts.Length} {(boss.Parts.Length == 1 ? "value" : "parts")})</span></summary>\n");
            builder.Append("<ul class=\"entry-list\">\n");
            foreach (var part in boss.Parts) {
                var rolledHp = FormatInt((int)Math.Round(part.Health));
                var baseHp = FormatInt((int)Math.Round(part.BaseHealth));
                builder.Append("<li><div class=\"entry-row\">");
                builder.Append($"<span class=\"entry-title\">{Encode(part.PartLabel)}</span>");
                builder.Append($"<span class=\"entry-value\">{Encode($"{rolledHp} HP")}</span>");
                builder.Append("</div>");
                builder.Append($"<span class=\"entry-meta\">{Encode($"Base: {baseHp} HP")}</span>");
                builder.Append("</li>\n");
            }
            builder.Append("</ul>\n</details>\n");
        }
        builder.Append("</section>\n");
    }

    private static KeyItemMapDefinition GetMap(string mapId) {
        if (!KeyItemMapRepository.TryGetMap(mapId, out var map))
            throw new InvalidOperationException($"Key item map '{mapId}' is not defined.");
        return map;
    }

    private static (int X, int Y) GetMarkerOffset(int index, int count) {
        if (count <= 1)
            return (0, 0);

        const double radius = 17;
        var angle = (Math.PI * 2 * index / count) - (Math.PI / 2);
        return ((int)Math.Round(Math.Cos(angle) * radius), (int)Math.Round(Math.Sin(angle) * radius));
    }

    private static string FormatItemName(KeyItemHint hint)
        => hint.Count == 1 ? hint.ItemName : $"{hint.ItemName} x{hint.Count}";

    private static string FormatPosition(float x, float y, float z)
        => string.Join(", ",
            x.ToString("0.###", CultureInfo.InvariantCulture),
            y.ToString("0.###", CultureInfo.InvariantCulture),
            z.ToString("0.###", CultureInfo.InvariantCulture));

    private static string FormatInt(int value)
        => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Encode(string value)
        => WebUtility.HtmlEncode(value);

    private sealed record NumberedHint(int Number, KeyItemHint Hint);

    private sealed record MappedHint(NumberedHint Numbered, KeyItemMapLocation Location);
}
