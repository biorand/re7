namespace BioRand.RE7.Metadata;

internal static class DlcGauntletWeapons {
    public static (string Name, int Damage, int Stun)[] GetAttacks(int weaponId) => weaponId switch {
        67 => [
            ("AttackHookR_Double", 180, 180), ("AttackHook_Double", 180, 180),
            ("AttackBodyblowR_Double", 180, 180), ("AttackUppercut_Double", 180, 180),
            ("Attack1ChargeBothHandsDouble", 350, 350), ("Attack2ChargeBothHandsDouble", 900, 900),
            ("AttackStraightV2_Double", 400, 400),
        ],
        61 => [
            ("AttackHookR", 100, 100), ("AttackHook_Reword", 150, 100),
            ("AttackUppercutR", 150, 150), ("AttackStraightV2_Reword", 300, 250),
            ("Attack1ChargeLeftReword", 150, 100), ("Attack2ChargeLeftReword", 300, 200),
            ("Attack3ChargeLeftReword", 450, 300),
        ],
        62 => [
            ("AttackHookR", 110, 110), ("AttackHook_Gauntlet", 160, 160),
            ("AttackUppercutR", 160, 160), ("AttackStraightV2_Gauntlet", 350, 350),
            ("Attack1ChargeLeft", 250, 250), ("Attack2ChargeLeft", 450, 450),
            ("Attack3ChargeLeft", 700, 700),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(weaponId)),
    };

    public static string GetModel(int weaponId) => weaponId switch {
        61 or 62 => "wp1600",
        67 => "wp1620",
        _ => throw new ArgumentOutOfRangeException(nameof(weaponId)),
    };
}
