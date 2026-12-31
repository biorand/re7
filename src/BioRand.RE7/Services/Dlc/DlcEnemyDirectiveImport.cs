using BioRand.RE7.Extensions;
using IntelOrca.Biohazard.BioRand.REE.Extensions;
using IntelOrca.Biohazard.REE.Rsz;
using System.Numerics;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcEnemyDirectiveImport(IReeRandomizerContext context) {
    private const string HolderField = "DirectivesHolder";
    private const string DefaultDirectiveField = "holder.defaultDirective";
    private const string UnitsField = "holder.Units";

    internal static readonly Vector2 RushHeight = new(-1, 1);

    internal sealed record CloseRangeRusher(EnemyID EnemyId, string ThinkType, string SourceHolder, string SourcePrefix, string TargetRoot, float RushReach, float? RushSeconds = null) {
        public Vector2 RushRange => new(0, RushReach);

        public string Holder => TargetRoot + "DirectivesHolder.user";

        public string Directive(string source) {
            var name = Path.GetFileName(source);
            if (!name.StartsWith(SourcePrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Directive '{source}' is not named after {SourcePrefix}.");
            return TargetRoot + name[SourcePrefix.Length..];
        }
    }

    internal static readonly IReadOnlyList<CloseRangeRusher> Rushers = [
        new(EnemyID.Em4210, "app.CH8Em4200Think",
            "CH8/Prefab/Character/Enemy/Em4200/parameter/directive/em4210/CH8Em4210DirectivesHolder.user",
            "CH8Em4210", "BioRand/Enemy/Em4210/", 5),
        new(EnemyID.Em4400, "app.CH8Em4400Think",
            "CH8/Prefab/Character/Enemy/Em4400/parameter/directives/Em4400DirectivesHolder.user",
            "CH8Em4400", "BioRand/Enemy/Em4400/", 30, 4),
    ];

    internal static CloseRangeRusher? RusherFor(EnemyID enemyId) =>
        Rushers.FirstOrDefault(rusher => rusher.EnemyId == enemyId);

    internal static RszGameObject UseCampaignDirective(RszGameObject template, DlcEnemyDefinition enemy) {
        var rusher = RusherFor(enemy.EnemyId);
        if (rusher == null)
            return template;

        var think = template.FindComponent(rusher.ThinkType)
            ?? throw new InvalidDataException($"DLC enemy '{enemy.UnitAlias}' has no {rusher.ThinkType}.");
        var holder = think.Get<RszUserDataNode>(HolderField);
        return template.AddOrUpdateComponent(think.Set(HolderField, new RszUserDataNode(holder.Type, rusher.Holder)));
    }

    public void Apply() {
        foreach (var rusher in Rushers)
            Apply(rusher);
    }

    private void Apply(CloseRangeRusher rusher) {
        var sources = new List<string>();
        Copy(rusher.SourceHolder, rusher.Holder, holder => {
            var fields = Enumerable
                .Range(0, holder.Get<RszArrayNode>(UnitsField).Children.Length)
                .Select(index => $"{UnitsField}[{index}].Directive")
                .Prepend(DefaultDirectiveField);
            foreach (var field in fields) {
                var directive = holder.Get<RszUserDataNode>(field);
                sources.Add(directive.Path!);
                holder = holder.Set(field, new RszUserDataNode(directive.Type, rusher.Directive(directive.Path!)));
            }
            return holder;
        });
        foreach (var source in sources.Distinct(StringComparer.OrdinalIgnoreCase)) {
            Copy(source, rusher.Directive(source), directive => {
                directive = directive
                    .Set("rush.rangeOverIn", rusher.RushRange)
                    .Set("rush.heightLowHigh", RushHeight);
                return rusher.RushSeconds is { } seconds ? directive.Set("rush.continueTime", seconds) : directive;
            });
        }
    }

    private void Copy(string source, string target, Func<RszObjectNode, RszObjectNode> change) {
        var data = context.TryGetFile(source.ToLowerInvariant().UserFile())
            ?? throw new InvalidDataException($"The baseline holds no {source}.");
        var path = target.ToLowerInvariant().UserFile();
        context.SetFile(path, data);
        context.ModifyUserFile(path, change);
    }
}
