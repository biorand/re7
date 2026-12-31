using BioRand.RE7;
using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Models;

[DebuggerDisplay("{GuidOrAuto}")]
public class ItemPlacement {
    public bool IsExtra { get; set; }
    public string? Comment { get; set; } = "";
    public ImmutableArray<string> Tags { get; set; } = [];
    public required string Id { get; set; }

    public bool Enabled { get; set; }
    public int StackNum { get; set; }
    public int EasyNum { get; set; } = -1;
    public int HardNum { get; set; } = -1;

    public Difficulty? Difficulty { get; set; }

    public int Chapter { get; set; }

    public float PosX { get; set; }
    public float PosY { get; set; }
    public float PosZ { get; set; }
    public float RotX { get; set; }
    public float RotY { get; set; }
    public float RotZ { get; set; }
    public float RotW { get; set; }

    [Key] public Guid Guid { get; set; }

    public Guid SaveGuid { get; set; }
    public string GameObjectName { get; set; } = "";
    public string SceneFile { get; set; } = "";
    public string Mesh { get; set; } = "";
    public string Material { get; set; } = "";
    public DlcType? Dlc { get; set; }

    public Guid GuidOrAuto => Guid == default ? $"item_{Id}".GetGuidHash() : Guid;
    public SerializablePosition Position => new(PosX, PosY, PosZ);

    public SerializableRotation Rotation => HasZeroRotation
        ? new SerializableRotation(0, 0, 0, 1)
        : new SerializableRotation(RotX, RotY, RotZ, RotW);

    public EulerAngles Euler => new(Rotation);

    public const string ExcludeTag = "exclude";

    private bool HasZeroRotation => RotX == 0 && RotY == 0 && RotZ == 0 && RotW == 0;
}