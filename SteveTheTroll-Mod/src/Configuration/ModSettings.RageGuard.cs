// ModSettings.RageGuard.cs - Rage rule of 2026-12-12 (user): a troll rages to protect its owner only when the owner ...

using KydlCore.Common;

namespace SteveTheTroll.Configuration;

/// <summary>
///     Rage rule of 2026-12-12 (user): a troll rages to protect its owner only when the owner is within RageOwnerRange
///     of the troll AND the enemy is within RageRange of the owner. An enemy within RageRange of the troll itself
///     always sends it into rage (self protection). Tunable: the F7 menu changes it while the game runs.
/// </summary>
internal static partial class ModSettings
{
    internal static readonly Tunable<float> RageOwnerRange = new("TrollTamed", "RageOwnerRange", 20f, 0f, 60f,
        "2026-12-12: a troll protects you only when it is within this many metres of you and an enemy is within " +
        "RageRange of you (an enemy within RageRange of the troll itself always sends it into rage). 0 = trolls do " +
        "not rage to protect you.");
}
