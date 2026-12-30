using BioRand.RE7.Extensions;
using IntelOrca.Biohazard.BioRand.REE.Extensions;
using IntelOrca.Biohazard.REE.Rsz;
using System.Buffers.Binary;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcEnemyAttackImport(IReeRandomizerContext context) {
    internal const int MaxHitDamage = 400;
    internal const int MaxBlastDamage = 100;
    internal const uint QuickDeath = 1u << 20;

    private const string AttackType = "app.Collision.AttackUserData";
    private const string DamageField = "Damage";
    private const string EffectField = "Attribute1";

    internal sealed record CappedAttacker(
        EnemyID EnemyId, string SourceColliders, int MaxDamage = MaxHitDamage, string? SourcePrefab = null) {
        public string Colliders => CampaignCopy(SourceColliders);
        public string? Prefab => SourcePrefab == null ? null : CampaignCopy(SourcePrefab);
        public string SourceReference => SourcePrefab ?? SourceColliders;
        public string Reference => Prefab ?? Colliders;

        private string CampaignCopy(string source) => $"BioRand/Enemy/{EnemyId}/{Path.GetFileName(source)}";
    }

    internal static readonly ImmutableArray<CappedAttacker> CappedAttackers = [
        new(EnemyID.Em4400, "CH8/Collision/Collider/Enemy/em4400/em4400.rcol"),
        new(EnemyID.Em4450, "CH8/Collision/Collider/Enemy/em4450/em4450ExplosionAttack.rcol", MaxBlastDamage,
            "CH8/Prefab/Character/Enemy/Em4450/Em4450Explosion.pfb"),
        new(EnemyID.Em4600, "CH8/Collision/Collider/Enemy/em4600/em4600.rcol"),
        new(EnemyID.Em7500, "CH9/Collision/Collider/Enemy/em7500/em7500.rcol"),
    ];

    internal static RszGameObject UseCappedAttacks(RszGameObject template, DlcEnemyDefinition enemy) {
        var attacker = CappedAttackers.FirstOrDefault(attacker => attacker.EnemyId == enemy.EnemyId);
        if (attacker == null)
            return template;

        var redirected = false;
        template = template.Visit(node => Redirect(node, attacker.SourceReference, attacker.Reference, ref redirected));
        return redirected
            ? template
            : throw new InvalidDataException($"DLC enemy '{enemy.UnitAlias}' does not use {attacker.SourceReference}.");
    }

    private static IRszNode Redirect(IRszNode node, string source, string target, ref bool redirected) {
        if (node is not RszResourceNode resource
            || !string.Equals(resource.Value, source, StringComparison.OrdinalIgnoreCase))
            return node;
        redirected = true;
        return new RszResourceNode(target);
    }

    internal static ImmutableArray<RszObjectNode> ReadAttacks(byte[] colliders, RszTypeRepository types) {
        var attacks = ImmutableArray.CreateBuilder<RszObjectNode>();
        foreach (var root in RcolUserData.Read(colliders, types).Objects) {
            root.Visit(node => {
                if (node is RszObjectNode { Type.Name: AttackType } attack)
                    attacks.Add(attack);
                return node;
            });
        }
        return attacks.ToImmutable();
    }

    public void Apply() {
        foreach (var attacker in CappedAttackers) {
            var source = context.TryGetFile(attacker.SourceColliders.ToLowerInvariant().RcolFile())
                ?? throw new InvalidDataException($"The baseline holds no {attacker.SourceColliders}.");
            context.SetFile(attacker.Colliders.ToLowerInvariant().RcolFile(), CapAttacks(source, context.TypeRepository, attacker.MaxDamage));
            if (attacker is { SourcePrefab: { } sourcePrefab, Prefab: { } prefab })
                CopyPrefab(attacker, sourcePrefab, prefab);
        }
    }

    private void CopyPrefab(CappedAttacker attacker, string source, string target) {
        var builder = context.GetPfbFile(PrefabFile(source)).ToBuilder(context.TypeRepository);
        var redirected = false;
        builder.Scene = builder.Scene.Visit(node =>
            Redirect(node, attacker.SourceColliders, attacker.Colliders, ref redirected));
        if (!redirected)
            throw new InvalidDataException($"{source} does not use {attacker.SourceColliders}.");
        context.SetPfbFile(PrefabFile(target), builder.RebuildResources().Build());
    }

    internal static string PrefabFile(string prefab)
        => $"{prefab.Of()}.{FileVersions.PfbFileVersion}".ToLowerInvariant();

    internal static byte[] CapAttacks(byte[] colliders, RszTypeRepository types, int maxDamage)
        => RcolUserData.Rewrite(colliders, types, node => node is RszObjectNode { Type.Name: AttackType } attack
            ? attack
                .Set(DamageField, Math.Min(attack.Get<int>(DamageField), maxDamage))
                .Set(EffectField, attack.Get<uint>(EffectField) & ~QuickDeath)
            : node);
}

internal static class RcolUserData {
    private const int UserDataOffsetField = 0x38;
    private const int UserDataEndField = 0x40;

    internal static RszFile.Builder Read(byte[] colliders, RszTypeRepository types)
        => new RszFile(colliders.AsMemory(GetRange(colliders))).ToBuilder(types);

    internal static byte[] Rewrite(byte[] colliders, RszTypeRepository types, Func<IRszNode, IRszNode> change) {
        var range = GetRange(colliders);
        var userData = Read(colliders, types);
        userData.Objects = [.. userData.Objects.Select(root => (RszObjectNode)root.Visit(change))];
        var rebuilt = userData.Build().Data;
        var original = colliders.AsSpan(range);
        if (rebuilt.Length > original.Length || original[rebuilt.Length..].ContainsAnyExcept((byte)0))
            throw new InvalidDataException("The collider user data changed size.");

        var result = colliders.ToArray();
        rebuilt.CopyTo(result.AsMemory(range));
        return result;
    }

    private static Range GetRange(byte[] colliders)
        => ReadOffset(colliders, UserDataOffsetField)..ReadOffset(colliders, UserDataEndField);

    private static int ReadOffset(byte[] colliders, int field)
        => checked((int)BinaryPrimitives.ReadInt64LittleEndian(colliders.AsSpan(field)));
}
