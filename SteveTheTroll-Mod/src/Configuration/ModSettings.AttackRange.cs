// ModSettings.AttackRange.cs - How far the attack key (Mouse 4) reaches, user 2026-12-12: 30 m, or 20 / 15 m if the ...

using BepInEx.Configuration;
using KydlCore.Common;
using SteveTheTroll.Core;

namespace SteveTheTroll.Configuration;

/// <summary>
///     How far the attack key (Mouse 4) reaches, user 2026-12-12: 30 m, or 20 / 15 m if the player prefers.
/// </summary>
internal enum AttackRangeLimit
{
    /// 30 m (default).
    Metres30,

    /// 20 m.
    Metres20,

    /// 15 m.
    Metres15
}

internal static partial class ModSettings
{
    private const float NearMetres = 20f;

    private const float FarMetres = 30f;

    /// [Trolls] AttackRange (F6): the longest distance from you to the creature you look at AND to the troll that gets
    /// the attack order.
    internal static ConfigEntry<AttackRangeLimit> AttackRange { get; set; }

    /// The attack key range in metres: 30 (default), 20 or 15.
    internal static float AttackRangeMetres
    {
        get
        {
            AttackRangeLimit limit = AttackRange == null ? AttackRangeLimit.Metres30 : AttackRange.Value;
            if (limit == AttackRangeLimit.Metres15)
            {
                return 15f;
            }

            return limit == AttackRangeLimit.Metres20 ? NearMetres : FarMetres;
        }
    }

    internal static void BindAttackRange(ConfigFile c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ModSettings.BindAttackRange", RuleLog.StatusSeconds, $"ModSettings.BindAttackRange(c={c})");
        }

        AttackRange = c.Bind("Trolls", "AttackRange", AttackRangeLimit.Metres30,
            "How far the attack key (Mouse 4) reaches: the creature you look at and the troll that gets the order " +
            "must both be this close to you. Metres30 (30 m), Metres20 (20 m) or Metres15 (15 m).");
    }
}
