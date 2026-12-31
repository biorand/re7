using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Package;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class SeedReproducibilityTests {
    private const int Seed = 895914;

    [Fact]
    public void Generate_AllOptionsSeedTwice_ProducesIdenticalOutputs() {
        var configJson = CreateAllOptionsConfiguration().ToJson();

        var output1 = Generate(configJson, Seed);
        var output2 = Generate(configJson, Seed);

        Assert.Equal(output1.Instructions, output2.Instructions);
        Assert.Equal(output1.RequiredUserTags, output2.RequiredUserTags);
        Assert.Equal(["1-patch", "2-fluffy", "4-key-hints"], output1.Assets.Select(a => a.Key));
        Assert.Equal(output1.Assets.Select(a => (a.Key, a.Title, a.Description, a.FileName)),
            output2.Assets.Select(a => (a.Key, a.Title, a.Description, a.FileName)));

        var patch1 = output1.Assets.Single(a => a.Key == "1-patch").Data;
        var patch2 = output2.Assets.Single(a => a.Key == "1-patch").Data;
        AssertZipEntriesIdentical("1-patch", patch1, patch2);
        AssertPaksIdentical(patch1, patch2);
        AssertLogsPresentAndIdentical(patch1, patch2);

        var fluffy1 = output1.Assets.Single(a => a.Key == "2-fluffy").Data;
        var fluffy2 = output2.Assets.Single(a => a.Key == "2-fluffy").Data;
        AssertZipEntriesIdentical("2-fluffy", fluffy1, fluffy2);
        AssertFluffyArchiveHasExpectedContents(fluffy1);

        var hints1 = output1.Assets.Single(a => a.Key == "4-key-hints");
        var hints2 = output2.Assets.Single(a => a.Key == "4-key-hints");
        Assert.Equal($"biorand-re7-{Seed}-key-items.html", hints1.FileName);
        Assert.NotEmpty(hints1.Data);
        Assert.Equal(hints1.Data, hints2.Data);
    }

    private static RandomizerOutput Generate(string configJson, int seed) {
        var input = new RandomizerInput {
            Seed = seed,
            UserName = "reproducibility-test",
            ProfileName = "All Options",
            ProfileAuthor = "xUnit",
            ProfileDescription = "Whole-seed reproducibility check.",
            Configuration = RandomizerConfiguration.FromJson(configJson),
        };
        var options = new RandomizerOptions { GameInputPath = RandomizerTest.InputPakPath };
        var generator = new Re7Randomizer()
            .CreateGeneratorAsync(input, options, new DummyRandomizerProgress()).GetAwaiter().GetResult();
        using var disposable = (IDisposable)generator;
        return generator.GenerateAsync().GetAwaiter().GetResult();
    }

    private static RandomizerConfiguration CreateAllOptionsConfiguration() {
        var config = Re7RandomizerConfigurationDefinition.Create().GetDefault();

        config["debug-download-data"] = false;
        config["debug-download-reframework-nightly"] = false;
        config[DlcContent.BaseGameOnlyConfigKey] = false;
        config["allow-bonus-items"] = true;
        config["allow-dlc-items"] = true;
        config[DlcCampaignWeapons.ConfigKey] = BaselineHasDlcCampaignWeapons();

        config["pause-inventory"] = true;
        config["skip-cutscenes"] = true;

        config["player-random-max-health"] = true;
        config["player-random-reload-speed"] = true;
        config["player-random-psychostimulants"] = true;

        config["random-enemies"] = true;
        config["extra-enemy-amount"] = 0.5;
        config["enemy-multiplier"] = 1.5;
        config["enemy-pack-max-size"] = 2;
        config["enemy-force-targeting-probability"] = 0.25;
        config["random-enemy-speed"] = true;
        config["random-enemy-damage"] = true;
        config["random-enemy-drops"] = true;
        config["boss-random-health"] = true;
        config["enemy-random-health"] = true;
        foreach (var drop in ItemDrops.HighValueDrops) {
            config[$"enemy-drop-valuable-{drop}"] = true;
        }

        config["random-items"] = true;
        config["random-key-item-locations"] = true;
        config["replace-madhouse-tapes"] = true;
        config["replace-weapons"] = true;
        config["random-bird-cage-magnum"] = true;
        config["random-bird-cage-drugs-coins"] = true;
        config["additional-items"] = true;
        config["additional-wooden-crates"] = true;
        config["additional-wooden-crates-fakes"] = true;
        foreach (var drop in ItemDrops.HighValueDrops) {
            config[$"item-drop-valuable-{drop}"] = true;
        }

        config["random-starting-inventory-ethan"] = true;
        config["random-starting-inventory-mia"] = true;
        config["random-starting-inventory-additional-gun-ethan"] = true;
        config["random-starting-inventory-additional-gun-mia"] = true;
        config["random-starting-inventory-vhs"] = true;
        config["random-starting-inventory-skills-ethan"] = true;
        config["random-starting-inventory-skills-mia"] = true;
        config["random-starting-inventory-size-ethan"] = "16";
        config["random-starting-inventory-size-mia"] = "16";

        config["recipes-add-new"] = true;
        config["recipes-unlock-from-start"] = true;
        config["recipes-allow-stabilizers-and-steroids"] = true;
        config["recipes-random-item-quantities"] = true;

        config["weapon-mod-damage"] = true;
        config["weapon-mod-ammo-capacity"] = true;
        config["weapon-mod-reload-speed"] = true;
        foreach (var stat in WeaponModifier.GunStatRandomizations) {
            config[stat.ToggleConfigId] = true;
        }

        config["random-events"] = true;

        return config;
    }

    private static bool BaselineHasDlcCampaignWeapons() {
        using var pak = new PatchedPakFile(RandomizerTest.InputPakPath);
        return DlcCampaignWeapons.BaselineAssetPaths.All(path => pak.GetEntryData(path) != null);
    }

    private static void AssertZipEntriesIdentical(string label, byte[] zip1Bytes, byte[] zip2Bytes) {
        using var zip1 = zip1Bytes.Unzip();
        using var zip2 = zip2Bytes.Unzip();

        var names1 = zip1.Entries.Select(e => e.FullName).ToArray();
        var names2 = zip2.Entries.Select(e => e.FullName).ToArray();
        Assert.Equal(names1, names2);

        var differing = new List<string>();
        foreach (var name in names1) {
            var data1 = zip1.GetEntry(name)!.GetBytes();
            var data2 = zip2.GetEntry(name)!.GetBytes();
            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) {
                var text1 = NormalizeLibraryLogHeader(Encoding.UTF8.GetString(data1));
                var text2 = NormalizeLibraryLogHeader(Encoding.UTF8.GetString(data2));
                if (text1 != text2) {
                    var lines1 = text1.Split('\n');
                    var lines2 = text2.Split('\n');
                    var firstDiff = Enumerable.Range(0, Math.Min(lines1.Length, lines2.Length))
                        .FirstOrDefault(i => lines1[i] != lines2[i], -1);
                    var detail = firstDiff >= 0
                        ? $"line {firstDiff + 1}: [{lines1[firstDiff].TrimEnd('\r')}] vs [{lines2[firstDiff].TrimEnd('\r')}]"
                        : $"line count {lines1.Length} vs {lines2.Length}";
                    differing.Add($"{name} ({detail})");
                }
            } else if (!data1.AsSpan().SequenceEqual(data2)) {
                differing.Add(name);
            }
        }

        Assert.True(differing.Count == 0,
            $"{label} has {differing.Count} differing entries: {string.Join(", ", differing)}");
    }

    private static void AssertPaksIdentical(byte[] patch1Bytes, byte[] patch2Bytes) {
        using var zip1 = patch1Bytes.Unzip();
        using var zip2 = patch2Bytes.Unzip();

        var paks1 = zip1.Entries
            .Where(e => e.FullName.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.FullName)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var paks2 = zip2.Entries
            .Where(e => e.FullName.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.FullName)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Contains("re_chunk_000.pak.patch_001.pak", paks1);
        Assert.Equal(paks1, paks2);

        foreach (var pakName in paks1) {
            var bytes1 = zip1.GetEntry(pakName)!.GetBytes();
            var bytes2 = zip2.GetEntry(pakName)!.GetBytes();
            using var pak1 = new PakFile(bytes1);
            using var pak2 = new PakFile(bytes2);
            Assert.Equal(pak1.FileHashes.Order().ToArray(), pak2.FileHashes.Order().ToArray());
            Assert.True(bytes1.AsSpan().SequenceEqual(bytes2), $"PAK bytes differ: {pakName}");
        }
    }

    private static void AssertLogsPresentAndIdentical(byte[] patch1Bytes, byte[] patch2Bytes) {
        using var zip1 = patch1Bytes.Unzip();
        using var zip2 = patch2Bytes.Unzip();

        var logs1 = zip1.Entries
            .Where(e => e.FullName.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.FullName)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var logs2 = zip2.Entries
            .Where(e => e.FullName.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.FullName)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Contains("input_ethan.log", logs1);
        Assert.Contains("process_ethan.log", logs1);
        Assert.Contains("output_ethan.log", logs1);
        Assert.Contains("flags_ethan.log", logs1);
        Assert.Equal(logs1, logs2);

        foreach (var logName in logs1) {
            var bytes1 = zip1.GetEntry(logName)!.GetBytes();
            var bytes2 = zip2.GetEntry(logName)!.GetBytes();
            if (logName.Equals("flags_ethan.log", StringComparison.OrdinalIgnoreCase)) {
                Assert.Equal(bytes1, bytes2);
                continue;
            }

            var text1 = NormalizeLibraryLogHeader(Encoding.UTF8.GetString(bytes1));
            var text2 = NormalizeLibraryLogHeader(Encoding.UTF8.GetString(bytes2));
            Assert.Equal(text1, text2);
        }
    }

    private static void AssertFluffyArchiveHasExpectedContents(byte[] fluffyBytes) {
        using var zip = fluffyBytes.Unzip();
        Assert.NotNull(zip.GetEntry("modinfo.ini"));
        Assert.NotNull(zip.GetEntry("pic.jpg"));
        Assert.Contains(zip.Entries, e => e.FullName.StartsWith("natives/", StringComparison.Ordinal));
    }

    private static string NormalizeLibraryLogHeader(string log)
        => Regex.Replace(log, @"^Generated at \d{2}/\d{2}/\d{4} \d{2}:\d{2}:\d{2}(\r?)$", "Generated at <timestamp>$1", RegexOptions.Multiline);
}
