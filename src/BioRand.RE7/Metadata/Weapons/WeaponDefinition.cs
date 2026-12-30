using Enums.app;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BioRand.RE7.Metadata;

public sealed class WeaponDefinition {
    [Key] public required WeaponID WeaponId { get; set; }

    public string Id { get; set; } = "";
    public string? Name { get; set; } = null;
    public bool IsGun { get; set; }
    public Dictionary<string, WeaponDamageStats> Damage { get; set; } = new();
    public bool IsInventoryWeapon { get; set; }
    public int? MaxLoadNum { get; set; }
    public bool? IsLoadNumInfinity { get; set; }
    public bool? IsBulletStackNumInfinity { get; set; }
    public float? Range { get; set; }
    public List<ItemID>? BulletItemIDs { get; set; }
    public Enums.app.CharacterDefine.Type UserType { get; set; }
    public string Mesh { get; set; } = "";
    public string Material { get; set; } = "";

    public List<string>? AdaptiveTriggerUserDataPaths { get; set; } = new();
    public List<string> RcolPaths { get; set; } = new();
    public List<string>? MotlistPaths { get; set; }
    public string? PrefabPath { get; set; } = "";
    public string? UserParamsPath { get; set; } = "";
    public bool? Selectable { get; set; }

    [JsonIgnore] public bool IsSelectable => Selectable ?? true;

    public override string ToString()
        => $"{Name ?? WeaponId.ToString()} ({Id})";
}

public sealed class WeaponDamageStats {
    public int Damage { get; set; }
    public int Stun { get; set; }

    public override string ToString()
        => $"{Damage} Dmg / {Stun} Stun";
}