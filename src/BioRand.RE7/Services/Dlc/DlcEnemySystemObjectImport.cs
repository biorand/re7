using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcEnemySystemObjectImport(IReeRandomizerContext context) {
    internal sealed record Host(
        DlcType Dlc,
        string SourceScene,
        string SourceObject,
        string Name,
        Guid Guid,
        ImmutableArray<string> Components);

    internal static readonly string CampaignScene = "scenes/chapter/chapter.scn".SceneFile();

    internal static readonly ImmutableArray<Host> Hosts = [
        new(DlcType.NotAHero,
            "ch8/scenes/chapter8.scn".SceneFile(),
            "CH8_SystemObject",
            "BioRand_CH8SystemObject",
            new Guid("b10a4d07-c8e0-4b58-9d01-000000000008"),
            ["app.AI.CH8AIWorldBlackBoard", "app.CH8BattleRankManager", "app.CH8GameRankManager", "app.CH8Telemetry", "app.CH8VrManager"]),
        new(DlcType.EndOfZoe,
            "ch9/scenes/chapter/chapter9.scn".SceneFile(),
            "CH9_SystemObject",
            "BioRand_CH9SystemObject",
            new Guid("b10a4d07-c8e0-4b58-9d01-000000000009"),
            ["app.AI.CH9AIWorldBlackBoard", "app.vr.CH9VrManager", "app.CH9CountManager"]),
    ];

    internal static ImmutableArray<Host> GetHosts(IReeRandomizerContext context) {
        var dlcs = DlcEnemies.GetSelectable(context).Select(enemy => enemy.DlcType).ToHashSet();
        return [.. Hosts.Where(host => dlcs.Contains(host.Dlc))];
    }

    public void Apply() {
        var hosts = GetHosts(context).Select(CreateHost).ToImmutableArray();
        if (hosts.IsEmpty)
            return;

        context.ModifyScnFile(CampaignScene, scene => {
            foreach (var host in hosts) {
                if (scene.FindGameObject(host.Guid) == null)
                    scene = scene.Add(host);
            }

            return scene;
        });
    }

    private RszGameObject CreateHost(Host host) {
        var data = context.TryGetFile(host.SourceScene) ?? throw new RandomizerUserException(
            $"DLC campaign enemies need a baseline built from an installation that contains every selected DLC. Missing: {host.SourceScene}");
        var source = new ScnFile(FileVersions.SceneFileVersion, data).ReadScene(context.TypeRepository)
            .FindGameObject(host.SourceObject)
            ?? throw new InvalidDataException($"{host.SourceScene} holds no {host.SourceObject}.");
        var components = source.Components
            .Where(component => component.Type.Name == "via.Transform" || host.Components.Contains(component.Type.Name))
            .ToImmutableArray();
        var missing = host.Components.Where(type => components.All(component => component.Type.Name != type)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException($"{host.SourceObject} lacks {string.Join(", ", missing)}.");

        return source
            .WithName(host.Name)
            .WithPrefab("")
            .WithGuid(host.Guid)
            .WithChildren([])
            .WithComponents(components);
    }
}
