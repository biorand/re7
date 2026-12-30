using IntelOrca.Biohazard.REE.Rsz;
using System.Numerics;

namespace BioRand.RE7;

internal static class RszFactory {
    private static RszTypeRepository Repository => EmbeddedData.RszTypeRepository;

    public static RszObjectNode CreateTransform(Vector3? position = null, Quaternion? rotation = null,
        Vector3? scale = null) {
        return Repository.Create("via.Transform")
            .Set("Position", position ?? Vector3.Zero)
            .Set("Rotation", rotation ?? Quaternion.Identity)
            .Set("Scale", scale ?? Vector3.One);
    }
}