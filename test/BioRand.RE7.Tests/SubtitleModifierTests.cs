using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Messages;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class SubtitleModifierTests {
    private static readonly string[] UiAndItemMessagePaths = [
        "message/ui_item_mes.msg".MessageFile(),
        "message/ui_menu_mes.msg".MessageFile(),
        "message/ui_hud_mes.msg".MessageFile(),
        "message/ui_option_mes.msg".MessageFile(),
        "message/ui_common_mes.msg".MessageFile(),
        "message/ui_map_mes.msg".MessageFile(),
        "message/ui_file_mes.msg".MessageFile(),
    ];

    [Fact]
    public void SplitFixedTokens_PreservesTimingPageAndRefTags() {
        const string text = "<TIME 0,3.2><TIME 3.5,5.4>Line one.<PAGE>\r\nLine two.<PAGE>\r\n<REF c00_em2050_1500_0200>";

        var parts = SubtitleModifier.SplitFixedTokens(text);

        Assert.Equal(text, string.Concat(parts));
        Assert.Equal(
            ["<TIME 0,3.2>", "<TIME 3.5,5.4>", "<PAGE>\r\n", "<PAGE>\r\n", "<REF c00_em2050_1500_0200>"],
            parts.Where((_, i) => i % 2 == 1));
        Assert.Equal(
            ["Line one.", "Line two."],
            parts.Where((x, i) => i % 2 == 0 && x != ""));
    }

    [Fact]
    public void CollectRuns_SkipsRejectedAndEmptyTimingEntries() {
        var builder = new MsgFile.Builder();
        builder.Messages.Add(Message("c00_em2050_0100", "<TIME 0,1.2>Hey baby!"));
        builder.Messages.Add(Message("c00_em2050_0200", "<TIME 0,3>"));
        builder.Messages.Add(Message("c31_em3350_0010", "<REF c31_em3350_0010_3200>"));
        builder.Messages.Add(Message("c00_em2050_0300", "<COLOR FF0000>#Rejected#</COLOR> unused"));

        var runs = SubtitleModifier.CollectRuns([("a.msg", builder)]);

        var run = Assert.Single(runs);
        Assert.Equal("Hey baby!", run.Text);
        Assert.Equal(2, run.Part);
    }

    [Fact]
    public void ApplyRuns_PreservesTimingPageRefAndCrc() {
        var builder = new MsgFile.Builder();
        var message = new Msg { Name = "c00_em2050_0100", Crc = 1234 };
        message.Values.Add(new MsgValue(LanguageId.English, "<TIME 0,3><TIME 3.5,5>One.<PAGE>\r\nTwo.<PAGE>\r\n<REF c00_ref>"));
        message.Values.Add(new MsgValue(LanguageId.French, "<TIME 0,3><TIME 3.5,5>Un, deux."));
        builder.Messages.Add(message);

        var runs = SubtitleModifier.CollectRuns([("a.msg", builder)]);
        SubtitleModifier.ApplyRuns([("a.msg", builder)], runs.Select(r => r with { Text = r.Text.ToUpperInvariant() }));

        Assert.Equal(1234, message.Crc);
        Assert.Equal(
            ["<TIME 0,3><TIME 3.5,5>ONE.<PAGE>\r\nTWO.<PAGE>\r\n<REF c00_ref>", "<TIME 0,3><TIME 3.5,5>UN, DEUX."],
            message.Values.Select(v => v.Text));
        Assert.Equal([LanguageId.English, LanguageId.French], message.Values.Select(v => v.Language));
    }

    [Fact]
    public void Decide_KeepsEachLanguagePoolSeparateAndRepeatableForSeed() {
        var english = Enumerable.Range(0, 100).Select(i => Run(i, $"en-{new string('a', 1 + (i % 30))}", LanguageId.English));
        var french = Enumerable.Range(0, 100).Select(i => Run(i, $"fr-{new string('b', 1 + (i % 30))}", LanguageId.French));
        var runs = english.Concat(french).ToArray();

        Func<string, Rng> rngA = KeyedRng(12345);
        Func<string, Rng> rngB = KeyedRng(67890);

        var first = SubtitleModifier.Decide(runs, rngA);
        var second = SubtitleModifier.Decide(runs, rngA);
        var different = SubtitleModifier.Decide(runs, rngB);

        Assert.Equal(first.Select(r => r.Text), second.Select(r => r.Text));
        Assert.NotEqual(first.Select(r => r.Text), different.Select(r => r.Text));

        foreach (var language in new[] { LanguageId.English, LanguageId.French }) {
            Assert.Equal(
                runs.Where(r => r.Language == language).Select(r => r.Text).Order(StringComparer.Ordinal),
                first.Where(r => r.Language == language).Select(r => r.Text).Order(StringComparer.Ordinal));
        }

        var originalBySlot = runs.ToDictionary(r => (r.Path, r.Message, r.Slot, r.Language, r.Part), r => r.Text);
        var moved = first.Count(r => r.Text != originalBySlot[(r.Path, r.Message, r.Slot, r.Language, r.Part)]);
        Assert.True(moved > runs.Length / 2, $"Expected most lines to move, but only {moved}/{runs.Length} changed.");
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void SubtitleModifier_DisabledByDefault_LeavesDialogFilesUntouched() {
        var defaultConfig = Re7RandomizerConfigurationDefinition.Create().GetDefault();
        Assert.False(defaultConfig.GetValueOrDefault(SubtitleModifier.ConfigKey, true));

        using var result = RandomizerTest.RunState();

        Assert.Contains("Shuffle dialog subtitles: False", result.Randomizer.GetLogFile("input_ethan.log") ?? "");
        Assert.DoesNotContain("line(s) shuffled", result.ProcessLog);
        foreach (var path in SubtitleModifier.DialogMessagePaths) {
            if (path.EndsWith("ch01_scenario_mes.msg.17", StringComparison.OrdinalIgnoreCase))
                continue;
            Assert.False(result.WasFileModified(path), $"Expected '{path}' to remain unmodified when shuffle-subtitles is disabled.");
        }
    }

    [Fact, Trait("Category", "RequiresPak")]
    public void SubtitleModifier_ShufflesDialogSubtitlesDeterministicallyWithinEachLanguage_AndLeavesUiAndItemTextUntouched() {
        const int seedA = 13579;
        const int seedB = 24680;

        using var baseline = RandomizerTest.RunState(
            config => { config[SubtitleModifier.ConfigKey] = false; },
            seed: seedA);
        using var first = RandomizerTest.RunState(
            config => { config[SubtitleModifier.ConfigKey] = true; },
            seed: seedA);
        using var second = RandomizerTest.RunState(
            config => { config[SubtitleModifier.ConfigKey] = true; },
            seed: seedA);
        using var otherSeed = RandomizerTest.RunState(
            config => { config[SubtitleModifier.ConfigKey] = true; },
            seed: seedB);

        foreach (var path in SubtitleModifier.DialogMessagePaths) {
            Assert.True(first.WasFileModified(path), $"Expected dialog file '{path}' to be modified.");
            Assert.Equal(first.ReadAfterBytes(path), second.ReadAfterBytes(path));
            Assert.NotEqual(first.ReadAfterBytes(path), baseline.ReadAfterBytes(path));
            Assert.NotEqual(first.ReadAfterBytes(path), otherSeed.ReadAfterBytes(path));
        }

        var beforeFiles = SubtitleModifier.DialogMessagePaths
            .Select(path => (path, baseline.ReadAfterMsgFile(path).ToBuilder()))
            .ToList();
        var afterFiles = SubtitleModifier.DialogMessagePaths
            .Select(path => (path, first.ReadAfterMsgFile(path).ToBuilder()))
            .ToList();

        var beforeRuns = SubtitleModifier.CollectRuns(beforeFiles);
        var afterRuns = SubtitleModifier.CollectRuns(afterFiles);
        Assert.Equal(beforeRuns.Length, afterRuns.Length);

        var languages = beforeRuns.Select(r => r.Language).Distinct().Order().ToArray();
        Assert.Contains(LanguageId.English, languages);
        Assert.Contains(LanguageId.Japanese, languages);
        Assert.Contains(LanguageId.French, languages);

        foreach (var language in languages) {
            var beforeTexts = beforeRuns.Where(r => r.Language == language).Select(r => r.Text).Order(StringComparer.Ordinal).ToArray();
            var afterTexts = afterRuns.Where(r => r.Language == language).Select(r => r.Text).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(beforeTexts, afterTexts);

            var moved = beforeRuns
                .Where(r => r.Language == language)
                .Zip(afterRuns.Where(r => r.Language == language), (a, b) => a.Text != b.Text)
                .Count(changed => changed);
            Assert.True(moved > beforeTexts.Length / 2,
                $"Expected most {language} subtitle runs to move, but only {moved}/{beforeTexts.Length} changed.");
        }

        for (var f = 0; f < beforeFiles.Count; f++) {
            var beforeMessages = beforeFiles[f].Item2.Messages;
            var afterMessages = afterFiles[f].Item2.Messages;
            Assert.Equal(beforeMessages.Count, afterMessages.Count);

            for (var m = 0; m < beforeMessages.Count; m++) {
                Assert.Equal(beforeMessages[m].Guid, afterMessages[m].Guid);
                Assert.Equal(beforeMessages[m].Crc, afterMessages[m].Crc);
                for (var s = 0; s < beforeMessages[m].Values.Count; s++) {
                    var beforeTokens = SubtitleModifier.SplitFixedTokens(beforeMessages[m].Values[s].Text ?? "")
                        .Where((_, idx) => idx % 2 == 1);
                    var afterTokens = SubtitleModifier.SplitFixedTokens(afterMessages[m].Values[s].Text ?? "")
                        .Where((_, idx) => idx % 2 == 1);
                    Assert.Equal(beforeTokens, afterTokens);
                }
            }
        }

        foreach (var path in UiAndItemMessagePaths) {
            Assert.Equal(baseline.ReadAfterBytes(path), first.ReadAfterBytes(path));
        }

        var extraModifiedMsgFiles = first.ChangedFiles.Keys
            .Where(path => path.EndsWith(".msg.17", StringComparison.OrdinalIgnoreCase))
            .Except(baseline.ChangedFiles.Keys, StringComparer.OrdinalIgnoreCase)
            .Except(SubtitleModifier.DialogMessagePaths, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Assert.Empty(extraModifiedMsgFiles);
    }

    private static Func<string, Rng> KeyedRng(int seed)
        => key => new Rng(unchecked(seed + key.Aggregate(0, (h, c) => h * 31 + c)));

    private static SubtitleModifier.SubtitleRun Run(int message, string text, LanguageId language)
        => new("a.msg", message, 0, language, 0, text);

    private static Msg Message(string name, string english) {
        var message = new Msg { Name = name, Guid = Guid.Empty };
        message.Values.Add(new MsgValue(LanguageId.Japanese, ""));
        message.Values.Add(new MsgValue(LanguageId.English, english));
        return message;
    }
}
