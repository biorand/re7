using System.Numerics;
using BioRand.RE7.Graph;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

internal static class KeyItemCarrierSafety {
    public static bool IsReviewed(ItemPlacement placement) {
        if (KeyItemSupplyLocations.IsReviewed(placement))
            return true;

        var guid = placement.IsExtra ? ExtraPlacementModifier.GetGeneratedItemGuid(placement) : placement.Guid;
        return KeyItemRouteData.Default.ReviewedCarriers.TryGetValue(guid, out var carrier) &&
               carrier.Extra == placement.IsExtra &&
               placement.SceneFile.Equals($"natives/stm/{carrier.Scene}.scn.20", StringComparison.OrdinalIgnoreCase) &&
               (!carrier.Extra || Vector3.DistanceSquared(placement.Position, carrier.Position) < 0.000001f);
    }
}
