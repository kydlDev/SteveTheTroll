// TamingRules.cs - T-008a pure taming rules (no game types; unit-tested). D-037 / D-038: a wild troll is ...

using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Taming.Domain;

/// <summary>
///     T-008a pure taming rules (no game types; unit-tested). D-037 / D-038: a wild troll is tamed after TameSeconds
///     while a slipper wearer is within TameRange; it fights normally meanwhile. A wearer whose OWN tamed troll is
///     within OwnTrollRange cannot tame another one: that troll is called to the wearer instead. Distances in metres; a
///     negative distance means "none / unknown".
/// </summary>
internal static partial class TamingRules
{
    private const float EvenOdds = 0.5f;
    private const int ToolEight = 8;
    private const int ToolSeven = 7;
    private const int ToolSix = 6;
    private const int ToolTwo = 2;
    private const int TamedWithSet = 5;

    // HitData.DamageModifier values in 1.0.20 (Cecil): Normal 0, Resistant 1, Weak 2, Immune 3, Ignore 4, VeryResistant
    // 5, VeryWeak 6, SlightlyResistant 7, SlightlyWeak 8.
    internal const int ModResistant = 1;

    /// D-059: a tamed troll's farm hits count as this tool tier (any tree / rock / vein of the game needs less).
    internal const int TamedToolTier = 100;

    // D-050 source tiers: 0 = fallen logs and ore rocks, 1 = standing trees, 2 = anything else (stumps, saplings). -1 =
    // not farmed.
    internal const int TierLog = 0;
    internal const int TierTree = 1;
    internal const int TierOther = 2;
    internal const int TierNone = -1;
    private const float TierStep = 1000f;

    /// Decision for a WILD troll: wearerDistance = nearest slipper wearer (or -1), ownTrollDistance = that wearer's own
    /// tamed troll from the wearer (or -1). Expected outcome: CountDown only with a wearer in range and no own troll
    /// near; CallOwnTroll when one blocks.
    internal static Step DecideWild(float wearerDistance, float tameRange, float ownTrollDistance, float ownTrollRange)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"TamingRules.DecideWild(wearerDistance={wearerDistance}, tameRange={tameRange}, " +
                $"ownTrollDistance={ownTrollDistance}, ownTrollRange={ownTrollRange})");
        }

        if (wearerDistance < 0f || wearerDistance > tameRange)
        {
            const Step nothing = Step.Nothing;
            if (RuleLog.IsOn())
            {
                RuleLog.Verbose($"TamingRules.DecideWild: returns {nothing}");
            }

            return nothing;
        }

        bool blocked = ownTrollDistance >= 0f && ownTrollDistance <= ownTrollRange;
        Step decideWild = blocked ? Step.CallOwnTroll : Step.CountDown;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.DecideWild: returns {decideWild}");
        }

        return decideWild;
    }

    /// D-076: as DecideWild, with a troll limit: ownNear = the wearer's own tamed trolls within OwnTrollRange, limit =
    /// how many it may have (1, or 5 with the full costume set). Expected outcome: CountDown while ownNear is below the
    /// limit, else Nothing (D-084: no own troll is called to follow any more).
    internal static Step DecideWildLimit(float wearerDistance, float tameRange, int ownNear, int limit)
    {
        if (RuleLog.Due("TamingRules.DecideWildLimit", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.DecideWildLimit", RuleLog.StatusSeconds,
                $"TamingRules.DecideWildLimit(wearerDistance={wearerDistance}, tameRange={tameRange}, " +
                $"ownNear={ownNear}, limit={limit})");
        }

        if (wearerDistance < 0f || wearerDistance > tameRange)
        {
            const Step nothing = Step.Nothing;
            if (RuleLog.Due("TamingRules.DecideWildLimit:48", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.DecideWildLimit:48", RuleLog.StatusSeconds,
                    $"TamingRules.DecideWildLimit: returns {nothing}");
            }

            return nothing;
        }

        int cap = limit < 1 ? 1 : limit;
        return ownNear >= cap
            ? Step.Nothing
            : Step.CountDown; // D-084: at the limit the wild troll is left alone (no follow call)
    }

    /// D-084 boosted troll spawns around the wearer's bed: the game's max spawned for a zone within BedRadius of the
    /// bed. 0 = no boost (vanilla rates and limits): slippers with 0 or 1 tamed troll(s) in total -> 2; the whole set
    /// (3 pieces + slippers) with at most 5 tamed trolls in total -> 6. Expected outcome: the cap (2 / 6) or 0.
    internal static int SpawnCap(bool slippers, bool fullSet, int tamedTotal, float zoneToBed, float bedRadius)
    {
        if (RuleLog.Due("TamingRules.SpawnCap", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.SpawnCap", RuleLog.StatusSeconds,
                $"TamingRules.SpawnCap(slippers={slippers}, fullSet={fullSet}, tamedTotal={tamedTotal}, " +
                $"zoneToBed={zoneToBed}, bedRadius={bedRadius})");
        }

        if (!slippers || zoneToBed < 0f || zoneToBed > bedRadius)
        {
            if (RuleLog.Due("TamingRules.SpawnCap:64", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.SpawnCap:64", RuleLog.StatusSeconds,
                    $"TamingRules.SpawnCap: returns 0 - inputs (slippers={slippers}, " +
                    $"fullSet={fullSet}, tamedTotal={tamedTotal}, zoneToBed={zoneToBed}, " +
                    $"bedRadius={bedRadius})");
            }

            return 0;
        }

        if (fullSet && tamedTotal <= TamedWithSet)
        {
            if (RuleLog.Due("TamingRules.SpawnCap:69", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.SpawnCap:69", RuleLog.StatusSeconds,
                    $"TamingRules.SpawnCap: returns 6 - inputs (slippers={slippers}, " +
                    $"fullSet={fullSet}, tamedTotal={tamedTotal}, zoneToBed={zoneToBed}, " +
                    $"bedRadius={bedRadius})");
            }

            return ToolSix;
        }

        int spawnCap = tamedTotal <= 1 ? 2 : 0;
        if (RuleLog.Due("TamingRules.SpawnCap:72", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.SpawnCap:72", RuleLog.StatusSeconds, $"TamingRules.SpawnCap: returns {spawnCap}");
        }

        return spawnCap;
    }

    /// D-094 (user: "yes, but not closer than 200m"): a boosted troll may spawn at this flat distance from the bed -
    /// from minRadius to bedRadius, both inclusive. Expected outcome: false nearer the house, beyond the radius or with
    /// no bed (negative distance).
    internal static bool InSpawnRing(float toBed, float minRadius, float bedRadius)
    {
        if (RuleLog.Due("TamingRules.InSpawnRing", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.InSpawnRing", RuleLog.StatusSeconds,
                $"TamingRules.InSpawnRing(toBed={toBed}, minRadius={minRadius}, bedRadius={bedRadius})");
        }

        bool inSpawnRing = toBed >= 0f && toBed >= minRadius && toBed <= bedRadius;
        if (RuleLog.Due("TamingRules.InSpawnRing:80", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.InSpawnRing:80", RuleLog.StatusSeconds,
                $"TamingRules.InSpawnRing: returns {inSpawnRing}");
        }

        return inSpawnRing;
    }

    /// D-085: one more troll may spawn around the bed while the trolls counted there (wild + tamed) are fewer than the
    /// cap. Expected outcome: false at / over the cap or with no count yet (negative).
    internal static bool SpawnAllowed(int trollsAroundBed, int cap)
    {
        if (RuleLog.Due("TamingRules.SpawnAllowed", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.SpawnAllowed", RuleLog.StatusSeconds,
                $"TamingRules.SpawnAllowed(trollsAroundBed={trollsAroundBed}, cap={cap})");
        }

        bool spawnAllowed = trollsAroundBed >= 0 && trollsAroundBed < cap;
        if (RuleLog.Due("TamingRules.SpawnAllowed:88", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.SpawnAllowed:88", RuleLog.StatusSeconds,
                $"TamingRules.SpawnAllowed: returns {spawnAllowed}");
        }

        return spawnAllowed;
    }

    /// D-085: healing of a tamed troll near the bed for dt seconds (rate HP/s, never above the max). Expected outcome:
    /// the HP to add (0 or more).
    internal static float BedHeal(float health, float maxHealth, float rate, float dt)
    {
        if (RuleLog.Due("TamingRules.BedHeal", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BedHeal", RuleLog.StatusSeconds,
                $"TamingRules.BedHeal(health={health}, maxHealth={maxHealth}, rate={rate}, dt={dt})");
        }

        if (health <= 0f || health >= maxHealth || rate <= 0f || dt <= 0f)
        {
            if (RuleLog.Due("TamingRules.BedHeal:97", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.BedHeal:97", RuleLog.StatusSeconds,
                    $"TamingRules.BedHeal: returns 0f - inputs (health={health}, " +
                    $"maxHealth={maxHealth}, rate={rate}, dt={dt})");
            }

            return 0f;
        }

        float add = rate * dt;
        float bedHeal = add < maxHealth - health ? add : maxHealth - health;
        if (RuleLog.Due("TamingRules.BedHeal:101", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BedHeal:101", RuleLog.StatusSeconds,
                $"TamingRules.BedHeal: returns {bedHeal}");
        }

        return bedHeal;
    }

    /// Seconds left after one tick (never below 0).
    internal static float CountDown(float remaining, float dt)
    {
        if (RuleLog.Due("TamingRules.CountDown", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.CountDown", RuleLog.StatusSeconds, $"TamingRules.CountDown(remaining={remaining}, dt={dt})");
        }

        float left = remaining - (dt > 0f ? dt : 0f);
        float countDown = left > 0f ? left : 0f;
        if (RuleLog.Due("TamingRules.CountDown:109", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.CountDown:109", RuleLog.StatusSeconds,
                $"TamingRules.CountDown: returns {countDown}");
        }

        return countDown;
    }

    /// Taming done when no time is left.
    internal static bool Done(float remaining)
    {
        if (RuleLog.Due("TamingRules.Done", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.Done", RuleLog.StatusSeconds, $"TamingRules.Done(remaining={remaining})");
        }

        bool doneResult = remaining <= 0f;
        if (RuleLog.Due("TamingRules.Done:116", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.Done:116", RuleLog.StatusSeconds, $"TamingRules.Done: returns {doneResult}");
        }

        return doneResult;
    }

    /// D-042: a tamed troll is at least Resistant: Normal / Weak / VeryWeak / SlightlyWeak / SlightlyResistant become
    /// Resistant; Resistant, VeryResistant, Immune and Ignore stay. Unknown values stay as they are.
    internal static int AtLeastResistant(int modifier)
    {
        if (RuleLog.Due("TamingRules.AtLeastResistant", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.AtLeastResistant", RuleLog.StatusSeconds, $"TamingRules.AtLeastResistant(modifier={modifier})");
        }

        switch (modifier)
        {
            case 0:
            case ToolTwo:
            case ToolSix:
            case ToolSeven:
            case ToolEight:
            {
                const int modResistant = ModResistant;
                if (RuleLog.Due("TamingRules.AtLeastResistant:130", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TamingRules.AtLeastResistant:130", RuleLog.StatusSeconds,
                        $"TamingRules.AtLeastResistant: returns {modResistant}");
                }

                return modResistant;
            }
            default:
            {
                int atLeastResistant = modifier;
                if (RuleLog.Due("TamingRules.AtLeastResistant:131", RuleLog.StatusSeconds))
                {
                    RuleLog.Every("TamingRules.AtLeastResistant:131", RuleLog.StatusSeconds,
                        $"TamingRules.AtLeastResistant: returns {atLeastResistant}");
                }

                return atLeastResistant;
            }
        }
    }

    /// D-042: the troll defends its owner when the owner is hit within range (metres; a negative distance = unknown =
    /// no).
    internal static bool Defends(float trollToOwner, float range)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.Defends(trollToOwner={trollToOwner}, range={range})");
        }

        bool defendsResult = trollToOwner >= 0f && trollToOwner <= range;
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.Defends: returns {defendsResult}");
        }

        return defendsResult;
    }

    /// D-059 troll spawn boost: a spawn try at least every `seconds` (the game's interval when it is shorter; never
    /// below 1 s), each try with 100 % chance (BoostedChance). seconds &lt;= 0 = off (the game's values). The old
    /// x-factor (D-042 / D-052: interval 4000 s -> 800 s, chance 5 % -> 25 %) still meant about one troll per 53
    /// minutes.
    internal static float BoostedInterval(float interval, float seconds)
    {
        if (RuleLog.Due("TamingRules.BoostedInterval", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedInterval", RuleLog.StatusSeconds,
                $"TamingRules.BoostedInterval(interval={interval}, seconds={seconds})");
        }

        if (seconds <= 0f)
        {
            float boostedInterval = interval;
            if (RuleLog.Due("TamingRules.BoostedInterval:150", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.BoostedInterval:150", RuleLog.StatusSeconds,
                    $"TamingRules.BoostedInterval: returns {boostedInterval}");
            }

            return boostedInterval;
        }

        float v = seconds < 1f ? 1f : seconds;
        float boostedIntervalResult = interval < v ? interval : v;
        if (RuleLog.Due("TamingRules.BoostedInterval:154", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedInterval:154", RuleLog.StatusSeconds,
                $"TamingRules.BoostedInterval: returns {boostedIntervalResult}");
        }

        return boostedIntervalResult;
    }

    internal static float BoostedChance(float chancePercent, float seconds)
    {
        if (RuleLog.Due("TamingRules.BoostedChance", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedChance", RuleLog.StatusSeconds,
                $"TamingRules.BoostedChance(chancePercent={chancePercent}, seconds={seconds})");
        }

        float boostedChance = seconds <= 0f ? chancePercent : 100f;
        if (RuleLog.Due("TamingRules.BoostedChance:160", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedChance:160", RuleLog.StatusSeconds,
                $"TamingRules.BoostedChance: returns {boostedChance}");
        }

        return boostedChance;
    }

    /// D-059: what a farm hit of a tamed troll carries: the higher of chop / pickaxe in both (so trees, logs, rocks and
    /// ore veins all take the full damage). Expected outcome: (chop, pickaxe) both = max(chop, pickaxe).
    internal static float FarmDamage(float chop, float pickaxe)
    {
        if (RuleLog.Due("TamingRules.FarmDamage", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.FarmDamage", RuleLog.StatusSeconds, $"TamingRules.FarmDamage(chop={chop}, pickaxe={pickaxe})");
        }

        float farmDamage = chop > pickaxe ? chop : pickaxe;
        if (RuleLog.Due("TamingRules.FarmDamage:168", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.FarmDamage:168", RuleLog.StatusSeconds,
                $"TamingRules.FarmDamage: returns {farmDamage}");
        }

        return farmDamage;
    }

    /// D-068 (user: "25% for 1 star and 2 star (each) and 50% for 0 star"): stars of a boosted troll spawn from a roll
    /// 0 .. &lt; 1. The game's own roll: 10 % per extra level (about 9 % one star, 1 % two stars).
    internal static int BoostedStars(float roll)
    {
        if (RuleLog.Due("TamingRules.BoostedStars", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedStars", RuleLog.StatusSeconds, $"TamingRules.BoostedStars(roll={roll})");
        }

        if (roll < EvenOdds)
        {
            if (RuleLog.Due("TamingRules.BoostedStars:178", RuleLog.StatusSeconds))
            {
                RuleLog.Every("TamingRules.BoostedStars:178", RuleLog.StatusSeconds,
                    $"TamingRules.BoostedStars: returns 0 - inputs (roll={roll})");
            }

            return 0;
        }

        int boostedStars = roll < 0.75f ? 1 : 2;
        if (RuleLog.Due("TamingRules.BoostedStars:181", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.BoostedStars:181", RuleLog.StatusSeconds,
                $"TamingRules.BoostedStars: returns {boostedStars}");
        }

        return boostedStars;
    }

    /// D-065: a crowd (at least `crowd` attackers) gets the ground slams, at most every `cooldown` seconds (`sinceLast`
    /// &lt; 0
    /// = never slammed).
    internal static bool Slam(int attackers, int crowd, float sinceLast, float cooldown)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"TamingRules.Slam(attackers={attackers}, crowd={crowd}, sinceLast={sinceLast}, cooldown={cooldown})");
        }

        bool slam = attackers >= crowd && (sinceLast < 0f || sinceLast > cooldown);
        if (RuleLog.IsOn())
        {
            RuleLog.Verbose($"TamingRules.Slam: returns {slam}");
        }

        return slam;
    }

    /// T-008e: the troll defends its owner when the owner wears the slippers, or during a raid.
    internal static bool DefendsOwner(bool wears, bool raid)
    {
        if (RuleLog.Due("TamingRules.DefendsOwner", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.DefendsOwner", RuleLog.StatusSeconds, $"TamingRules.DefendsOwner(wears={wears}, raid={raid})");
        }

        bool defendsOwner = wears || raid;
        if (RuleLog.Due("TamingRules.DefendsOwner:195", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TamingRules.DefendsOwner:195", RuleLog.StatusSeconds,
                $"TamingRules.DefendsOwner: returns {defendsOwner}");
        }

        return defendsOwner;
    }
}
