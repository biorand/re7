using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Messages;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.Subtitle)]
internal sealed partial class SubtitleModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "shuffle-subtitles";

    internal static readonly ImmutableArray<string> DialogMessagePaths = [
        "message/ch00_scenario_mes.msg".MessageFile(),
        "message/ch01_scenario_mes.msg".MessageFile(),
        "message/ch03_scenario_mes.msg".MessageFile(),
        "message/ch04_scenario_mes.msg".MessageFile(),
        "message/common_scenario_mes.msg".MessageFile(),
    ];

    private const string RejectedMarker = "#Rejected#";
    private const int BucketCount = 20;
    private const int MinBucketSize = 16;

    internal sealed record SubtitleRun(string Path, int Message, int Slot, LanguageId Language, int Part, string Text);

    [GeneratedRegex(@"(<TIME [^>]*>|<[0-9.]+,[0-9.]+>|<PAGE>(?:\r?\n)?|<REF [^>]*>)")]
    private static partial Regex FixedToken();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex AnyTag();

    private bool Enabled => context.GetConfigOption(ConfigKey, false);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Shuffle dialog subtitles: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled)
            return;

        var files = LoadMessageFiles(context);
        var shuffled = Decide(CollectRuns(files), key => context.GetRng(key));
        ApplyRuns(files, shuffled);
        foreach (var (path, builder) in files)
            context.SetMsgFile(path, builder.Build());

        LogSummary(logger, shuffled);
    }

    internal static string[] SplitFixedTokens(string text) => FixedToken().Split(text);

    internal static ImmutableArray<SubtitleRun> CollectRuns(IEnumerable<(string Path, MsgFile.Builder Builder)> files) {
        var runs = ImmutableArray.CreateBuilder<SubtitleRun>();
        foreach (var (path, builder) in files) {
            for (var i = 0; i < builder.Messages.Count; i++) {
                var message = builder.Messages[i];
                if (IsShuffleable(message))
                    runs.AddRange(RunsOf(path, i, message));
            }
        }
        return runs.ToImmutable();
    }

    internal static ImmutableArray<SubtitleRun> Decide(IReadOnlyList<SubtitleRun> runs, Func<string, Rng> rngOf) {
        var result = ImmutableArray.CreateBuilder<SubtitleRun>(runs.Count);
        foreach (var pool in runs.GroupBy(r => r.Language).OrderBy(g => g.Key)) {
            var buckets = BuildLengthBuckets([.. pool.OrderBy(r => Weight(r.Text))]);
            for (var b = 0; b < buckets.Count; b++)
                result.AddRange(ShuffleBucket(buckets[b], rngOf($"subtitles/{pool.Key}/{b}")));
        }
        return result.ToImmutable();
    }

    internal static void ApplyRuns(IEnumerable<(string Path, MsgFile.Builder Builder)> files, IEnumerable<SubtitleRun> runs) {
        var builders = files.ToDictionary(x => x.Path, x => x.Builder, StringComparer.OrdinalIgnoreCase);
        foreach (var value in runs.GroupBy(r => (r.Path, r.Message, r.Slot))) {
            var message = builders[value.Key.Path].Messages[value.Key.Message];
            var original = message.Values[value.Key.Slot];
            var parts = SplitFixedTokens(original.Text ?? "");
            foreach (var run in value)
                parts[run.Part] = run.Text;
            message.Values[value.Key.Slot] = new MsgValue(original.Language, string.Concat(parts));
        }
    }

    private static List<(string Path, MsgFile.Builder Builder)> LoadMessageFiles(IReeRandomizerContext context)
        => DialogMessagePaths
            .Where(path => context.TryGetFile(path) != null)
            .Select(path => (path, context.GetMsgFile(path).ToBuilder()))
            .ToList();

    private static bool IsShuffleable(Msg message)
        => !(message[LanguageId.English] ?? "").Contains(RejectedMarker, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<SubtitleRun> RunsOf(string path, int index, Msg message) {
        for (var slot = 0; slot < message.Values.Count; slot++) {
            var value = message.Values[slot];
            var text = value.Text ?? "";
            if (text.Contains(RejectedMarker, StringComparison.OrdinalIgnoreCase))
                continue;

            var parts = SplitFixedTokens(text);
            for (var p = 0; p < parts.Length; p += 2) {
                if (Weight(parts[p]) != 0)
                    yield return new SubtitleRun(path, index, slot, value.Language, p, parts[p]);
            }
        }
    }

    private static int Weight(string text) => AnyTag().Replace(text, "").Count(char.IsLetterOrDigit);

    private static List<List<SubtitleRun>> BuildLengthBuckets(List<SubtitleRun> sorted) {
        var bucketSize = Math.Max(1, sorted.Count / BucketCount);
        var buckets = sorted.Chunk(bucketSize).Select(x => x.ToList()).ToList();
        for (var i = buckets.Count - 1; i >= 1; i--) {
            if (buckets[i].Count < MinBucketSize) {
                buckets[i - 1].AddRange(buckets[i]);
                buckets.RemoveAt(i);
            }
        }
        return buckets;
    }

    private static IEnumerable<SubtitleRun> ShuffleBucket(List<SubtitleRun> bucket, Rng rng) {
        var texts = bucket.Select(r => r.Text).Shuffle(rng);
        return bucket.Zip(texts, (run, text) => run with { Text = text });
    }

    private static void LogSummary(RandomizerLogger logger, ImmutableArray<SubtitleRun> runs) {
        logger.Push("Subtitles");
        foreach (var pool in runs.GroupBy(r => r.Language).OrderBy(x => x.Key))
            logger.LogLine(pool.Key, $"{pool.Count()} line(s) shuffled");
        logger.Pop();
    }
}
