using BioRand.RE7.Extensions;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Metadata;

internal static class DlcGrenadeWeapons {
    internal static ImmutableArray<string> RequiredAssetPaths { get; } = [.. System.Text.Encoding.UTF8
        .GetString(EmbeddedData.GetFile("dlc_grenade_assets.txt"))
        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)];

    internal static ImmutableArray<(string ItemId, string Model, string ManagerField)> Sources { get; } = [
        ("Grenadebomb", "wp3000_grenadebomb", "Throwable01Prefab"),
        ("Thermatebomb", "wp3010_thermatebomb", "Throwable02Prefab"),
        ("Stangrenadebomb", "wp3020_stangrenadebomb", "Throwable03Prefab"),
    ];

    internal static string ManagerPrefab(string root) => $"{root}/GrenadeShellManager.pfb";

    internal static void ExportShellManager(IReeRandomizerContext context, string root) {
        var source = context.GetScnFile("ch8/scenes/chapter8.scn".SceneFile()).ReadScene(context.TypeRepository);
        var original = source.GetGameObjects().Single(go => go.Components.Any(c => c.Type.Name == "app.CH8ShellManager"));
        var manager = original.WithName("BioRandGrenadeShellManager").WithPrefab("").WithChildren([])
            .WithComponents([.. original.Components.Where(c => c.Type.Name is "via.Transform" or "app.CH8ShellManager")])
            .CloneWithNewGuids("BioRandGrenadeShellManager".GetGuidHashSequence());
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        PfbFile.Builder? template = null;
        foreach (var (id, model, field) in Sources) {
            var reference = $"{root}/{id}/Shell.pfb";
            var collision = $"CH8/Collision/Collider/Weapon/{model[..6]}/{model}.rcol";
            var shell = context.GetPfbFile($"ch8/prefab/weapon/{model}/shell/{model}_shell.pfb".Of() + ".17")
                .ToBuilder(context.TypeRepository);
            if (!shell.Scene.GetGameObjects().SelectMany(go => go.Components).Any(c => c.Type.Name == "app.CH8Throwable"))
                throw new InvalidDataException($"Missing native throwable component: {id}");
            shell.Scene = shell.Scene.Visit(node => node is RszResourceNode r
                && string.Equals(r.Value, collision, StringComparison.OrdinalIgnoreCase)
                    ? new RszResourceNode($"{root}/{id}/Attack.rcol") : node);
            files.Add(reference.Of() + ".17", shell.RebuildResources().Build().Data.ToArray());
            files.Add($"{root}/{id}/Attack.rcol".RcolFile(), context.TryGetFile(collision.RcolFile())
                ?? throw new InvalidDataException($"Missing grenade collision: {collision}"));
            manager = manager.WithComponents([.. manager.Components.Select(c => c.Type.Name != "app.CH8ShellManager" ? c
                : c.Set(field + ".Path", new RszResourceNode(reference)).Set(field + ".Standby", true))]);
            template ??= shell;
        }
        template!.Scene = template.Scene.WithChildren([manager]);
        files.Add(ManagerPrefab(root).Of() + ".17", template.RebuildResources().Build().Data.ToArray());
        foreach (var (path, data) in files) context.SetFile(path, data);
    }
}
