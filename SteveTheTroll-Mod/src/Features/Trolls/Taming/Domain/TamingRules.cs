using System;
using System.Collections.Generic;
using SteveTheTroll.Core;

namespace SteveTheTroll.Features.Trolls.Taming.Domain;

/// <summary>
///     T-008a pure taming rules (no game types; unit-tested). D-037 / D-038: a wild troll is tamed after TameSeconds while
///     a slipper wearer is
///     within TameRange; it fights normally meanwhile. A wearer whose OWN tamed troll is within OwnTrollRange cannot tame
///     another one:
///     that troll is called to the wearer instead. Distances in metres; a negative distance means "none / unknown".
/// </summary>
internal static class TamingRules
{
    // HitData.DamageModifier values in 1.0.20 (Cecil): Normal 0, Resistant 1, Weak 2, Immune 3, Ignore 4, VeryResistant 5, VeryWeak 6,
    // SlightlyResistant 7, SlightlyWeak 8.
    public const int ModResistant = 1;

    /// D-059: a tamed troll's farm hits count as this tool tier (any tree / rock / vein of the game needs less).
    public const int TamedToolTier = 100;

    // D-050 source tiers: 0 = fallen logs and ore rocks, 1 = standing trees, 2 = anything else (stumps, saplings). -1 = not farmed.
    public const int TierLog = 0, TierTree = 1, TierOther = 2, TierNone = -1;
    private const float TierStep = 1000f;

    /// Decision for a WILD troll: wearerDistance = nearest slipper wearer (or -1), ownTrollDistance = that wearer's own tamed troll from
    /// the wearer (or -1). Expected outcome: CountDown only with a wearer in range and no own troll near; CallOwnTroll when one blocks.
    public static Step DecideWild(float wearerDistance, float tameRange, float ownTrollDistance, float ownTrollRange)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.DecideWild(wearerDistance={wearerDistance}, tameRange={tameRange}, ownTrollDistance={ownTrollDistance}, ownTrollRange={ownTrollRange})");
        if (wearerDistance < 0f || wearerDistance > tameRange)
        {
            { var returnedAt34 = Step.Nothing; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.DecideWild: returns {returnedAt34} (line 34)"); return returnedAt34; }
        }

        bool blocked = ownTrollDistance >= 0f && ownTrollDistance <= ownTrollRange;
        { var returnedAt38 = blocked ? Step.CallOwnTroll : Step.CountDown; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.DecideWild: returns {returnedAt38} (line 38)"); return returnedAt38; }
    }

    /// D-076: as DecideWild, with a troll limit: ownNear = the wearer's own tamed trolls within OwnTrollRange, limit = how many it may have
    /// (1, or 5 with the full costume set). Expected outcome: CountDown while ownNear is below the limit, else Nothing (D-084: no own troll is called to follow any more).
    public static Step DecideWildLimit(float wearerDistance, float tameRange, int ownNear, int limit)
    {
        if (RuleLog.Due("TamingRules.DecideWildLimit", 2d)) RuleLog.Every("TamingRules.DecideWildLimit", 2d, $"TamingRules.DecideWildLimit(wearerDistance={wearerDistance}, tameRange={tameRange}, ownNear={ownNear}, limit={limit})");
        if (wearerDistance < 0f || wearerDistance > tameRange)
        {
            { var returnedAt48 = Step.Nothing; if (RuleLog.Due("TamingRules.DecideWildLimit:48", 2d)) RuleLog.Every("TamingRules.DecideWildLimit:48", 2d, $"TamingRules.DecideWildLimit: returns {returnedAt48} (line 48)"); return returnedAt48; }
        }

        return ownNear >= (limit < 1 ? 1 : limit)
            ? Step.Nothing
            : Step.CountDown; // D-084: at the limit the wild troll is left alone (no follow call)
    }

    /// D-084 boosted troll spawns around the wearer's bed: the game's max spawned for a zone within BedRadius of the bed. 0 = no boost
    /// (vanilla rates and limits): slippers with 0 or 1 tamed troll(s) in total -> 2; the whole set (3 pieces + slippers) with at most
    /// 5 tamed trolls in total -> 6. Expected outcome: the cap (2 / 6) or 0.
    public static int SpawnCap(bool slippers, bool fullSet, int tamedTotal, float zoneToBed, float bedRadius)
    {
        if (RuleLog.Due("TamingRules.SpawnCap", 2d)) RuleLog.Every("TamingRules.SpawnCap", 2d, $"TamingRules.SpawnCap(slippers={slippers}, fullSet={fullSet}, tamedTotal={tamedTotal}, zoneToBed={zoneToBed}, bedRadius={bedRadius})");
        if (!slippers || zoneToBed < 0f || zoneToBed > bedRadius)
        {
            { if (RuleLog.Due("TamingRules.SpawnCap:64", 2d)) RuleLog.Every("TamingRules.SpawnCap:64", 2d, $"TamingRules.SpawnCap: returns 0 (line 64) - inputs (slippers={slippers}, fullSet={fullSet}, tamedTotal={tamedTotal}, zoneToBed={zoneToBed}, bedRadius={bedRadius})"); return 0; }
        }

        if (fullSet && tamedTotal <= 5)
        {
            { if (RuleLog.Due("TamingRules.SpawnCap:69", 2d)) RuleLog.Every("TamingRules.SpawnCap:69", 2d, $"TamingRules.SpawnCap: returns 6 (line 69) - inputs (slippers={slippers}, fullSet={fullSet}, tamedTotal={tamedTotal}, zoneToBed={zoneToBed}, bedRadius={bedRadius})"); return 6; }
        }

        { var returnedAt72 = tamedTotal <= 1 ? 2 : 0; if (RuleLog.Due("TamingRules.SpawnCap:72", 2d)) RuleLog.Every("TamingRules.SpawnCap:72", 2d, $"TamingRules.SpawnCap: returns {returnedAt72} (line 72)"); return returnedAt72; }
    }

    /// D-094 (user: "yes, but not closer than 200m"): a boosted troll may spawn at this flat distance from the bed - from minRadius to
    /// bedRadius, both inclusive. Expected outcome: false nearer the house, beyond the radius or with no bed (negative distance).
    public static bool InSpawnRing(float toBed, float minRadius, float bedRadius)
    {
        if (RuleLog.Due("TamingRules.InSpawnRing", 2d)) RuleLog.Every("TamingRules.InSpawnRing", 2d, $"TamingRules.InSpawnRing(toBed={toBed}, minRadius={minRadius}, bedRadius={bedRadius})");
        { var returnedAt80 = toBed >= 0f && toBed >= minRadius && toBed <= bedRadius; if (RuleLog.Due("TamingRules.InSpawnRing:80", 2d)) RuleLog.Every("TamingRules.InSpawnRing:80", 2d, $"TamingRules.InSpawnRing: returns {returnedAt80} (line 80)"); return returnedAt80; }
    }

    /// D-085: one more troll may spawn around the bed while the trolls counted there (wild + tamed) are fewer than the cap.
    /// Expected outcome: false at / over the cap or with no count yet (negative).
    public static bool SpawnAllowed(int trollsAroundBed, int cap)
    {
        if (RuleLog.Due("TamingRules.SpawnAllowed", 2d)) RuleLog.Every("TamingRules.SpawnAllowed", 2d, $"TamingRules.SpawnAllowed(trollsAroundBed={trollsAroundBed}, cap={cap})");
        { var returnedAt88 = trollsAroundBed >= 0 && trollsAroundBed < cap; if (RuleLog.Due("TamingRules.SpawnAllowed:88", 2d)) RuleLog.Every("TamingRules.SpawnAllowed:88", 2d, $"TamingRules.SpawnAllowed: returns {returnedAt88} (line 88)"); return returnedAt88; }
    }

    /// D-085: healing of a tamed troll near the bed for dt seconds (rate HP/s, never above the max). Expected outcome: the HP to add (0 or more).
    public static float BedHeal(float health, float maxHealth, float rate, float dt)
    {
        if (RuleLog.Due("TamingRules.BedHeal", 2d)) RuleLog.Every("TamingRules.BedHeal", 2d, $"TamingRules.BedHeal(health={health}, maxHealth={maxHealth}, rate={rate}, dt={dt})");
        if (health <= 0f || health >= maxHealth || rate <= 0f || dt <= 0f)
        {
            { if (RuleLog.Due("TamingRules.BedHeal:97", 2d)) RuleLog.Every("TamingRules.BedHeal:97", 2d, $"TamingRules.BedHeal: returns 0f (line 97) - inputs (health={health}, maxHealth={maxHealth}, rate={rate}, dt={dt})"); return 0f; }
        }

        float add = rate * dt;
        { var returnedAt101 = add < maxHealth - health ? add : maxHealth - health; if (RuleLog.Due("TamingRules.BedHeal:101", 2d)) RuleLog.Every("TamingRules.BedHeal:101", 2d, $"TamingRules.BedHeal: returns {returnedAt101} (line 101)"); return returnedAt101; }
    }

    /// Seconds left after one tick (never below 0).
    public static float CountDown(float remaining, float dt)
    {
        if (RuleLog.Due("TamingRules.CountDown", 2d)) RuleLog.Every("TamingRules.CountDown", 2d, $"TamingRules.CountDown(remaining={remaining}, dt={dt})");
        float left = remaining - (dt > 0f ? dt : 0f);
        { var returnedAt109 = left > 0f ? left : 0f; if (RuleLog.Due("TamingRules.CountDown:109", 2d)) RuleLog.Every("TamingRules.CountDown:109", 2d, $"TamingRules.CountDown: returns {returnedAt109} (line 109)"); return returnedAt109; }
    }

    /// Taming done when no time is left.
    public static bool Done(float remaining)
    {
        if (RuleLog.Due("TamingRules.Done", 2d)) RuleLog.Every("TamingRules.Done", 2d, $"TamingRules.Done(remaining={remaining})");
        { var returnedAt116 = remaining <= 0f; if (RuleLog.Due("TamingRules.Done:116", 2d)) RuleLog.Every("TamingRules.Done:116", 2d, $"TamingRules.Done: returns {returnedAt116} (line 116)"); return returnedAt116; }
    }

    /// D-042: a tamed troll is at least Resistant: Normal / Weak / VeryWeak / SlightlyWeak / SlightlyResistant become Resistant; Resistant,
    /// VeryResistant, Immune and Ignore stay. Unknown values stay as they are.
    public static int AtLeastResistant(int modifier)
    {
        if (RuleLog.Due("TamingRules.AtLeastResistant", 2d)) RuleLog.Every("TamingRules.AtLeastResistant", 2d, $"TamingRules.AtLeastResistant(modifier={modifier})");
        switch (modifier)
        {
            case 0:
            case 2:
            case 6:
            case 7:
            case 8: { var returnedAt130 = ModResistant; if (RuleLog.Due("TamingRules.AtLeastResistant:130", 2d)) RuleLog.Every("TamingRules.AtLeastResistant:130", 2d, $"TamingRules.AtLeastResistant: returns {returnedAt130} (line 130)"); return returnedAt130; }
            default: { var returnedAt131 = modifier; if (RuleLog.Due("TamingRules.AtLeastResistant:131", 2d)) RuleLog.Every("TamingRules.AtLeastResistant:131", 2d, $"TamingRules.AtLeastResistant: returns {returnedAt131} (line 131)"); return returnedAt131; }
        }
    }

    /// D-042: the troll defends its owner when the owner is hit within range (metres; a negative distance = unknown = no).
    public static bool Defends(float trollToOwner, float range)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Defends(trollToOwner={trollToOwner}, range={range})");
        { var returnedAt139 = trollToOwner >= 0f && trollToOwner <= range; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Defends: returns {returnedAt139} (line 139)"); return returnedAt139; }
    }

    /// D-059 troll spawn boost: a spawn try at least every `seconds` (the game's interval when it is shorter; never below 1 s), each try
    /// with 100 % chance (BoostedChance). seconds &lt;= 0 = off (the game's values). The old x-factor (D-042 / D-052: interval 4000 s ->
    /// 800 s, chance 5 % -> 25 %) still meant about one troll per 53 minutes.
    public static float BoostedInterval(float interval, float seconds)
    {
        if (RuleLog.Due("TamingRules.BoostedInterval", 2d)) RuleLog.Every("TamingRules.BoostedInterval", 2d, $"TamingRules.BoostedInterval(interval={interval}, seconds={seconds})");
        if (seconds <= 0f)
        {
            { var returnedAt150 = interval; if (RuleLog.Due("TamingRules.BoostedInterval:150", 2d)) RuleLog.Every("TamingRules.BoostedInterval:150", 2d, $"TamingRules.BoostedInterval: returns {returnedAt150} (line 150)"); return returnedAt150; }
        }

        float v = seconds < 1f ? 1f : seconds;
        { var returnedAt154 = interval < v ? interval : v; if (RuleLog.Due("TamingRules.BoostedInterval:154", 2d)) RuleLog.Every("TamingRules.BoostedInterval:154", 2d, $"TamingRules.BoostedInterval: returns {returnedAt154} (line 154)"); return returnedAt154; }
    }

    public static float BoostedChance(float chancePercent, float seconds)
    {
        if (RuleLog.Due("TamingRules.BoostedChance", 2d)) RuleLog.Every("TamingRules.BoostedChance", 2d, $"TamingRules.BoostedChance(chancePercent={chancePercent}, seconds={seconds})");
        { var returnedAt160 = seconds <= 0f ? chancePercent : 100f; if (RuleLog.Due("TamingRules.BoostedChance:160", 2d)) RuleLog.Every("TamingRules.BoostedChance:160", 2d, $"TamingRules.BoostedChance: returns {returnedAt160} (line 160)"); return returnedAt160; }
    }

    /// D-059: what a farm hit of a tamed troll carries: the higher of chop / pickaxe in both (so trees, logs, rocks and ore veins all take
    /// the full damage). Expected outcome: (chop, pickaxe) both = max(chop, pickaxe).
    public static float FarmDamage(float chop, float pickaxe)
    {
        if (RuleLog.Due("TamingRules.FarmDamage", 2d)) RuleLog.Every("TamingRules.FarmDamage", 2d, $"TamingRules.FarmDamage(chop={chop}, pickaxe={pickaxe})");
        { var returnedAt168 = chop > pickaxe ? chop : pickaxe; if (RuleLog.Due("TamingRules.FarmDamage:168", 2d)) RuleLog.Every("TamingRules.FarmDamage:168", 2d, $"TamingRules.FarmDamage: returns {returnedAt168} (line 168)"); return returnedAt168; }
    }

    /// D-068 (user: "25% for 1 star and 2 star (each) and 50% for 0 star"): stars of a boosted troll spawn from a roll 0 ..&lt; 1.
    /// The game's own roll: 10 % per extra level (about 9 % one star, 1 % two stars).
    public static int BoostedStars(float roll)
    {
        if (RuleLog.Due("TamingRules.BoostedStars", 2d)) RuleLog.Every("TamingRules.BoostedStars", 2d, $"TamingRules.BoostedStars(roll={roll})");
        if (roll < 0.5f)
        {
            { if (RuleLog.Due("TamingRules.BoostedStars:178", 2d)) RuleLog.Every("TamingRules.BoostedStars:178", 2d, $"TamingRules.BoostedStars: returns 0 (line 178) - inputs (roll={roll})"); return 0; }
        }

        { var returnedAt181 = roll < 0.75f ? 1 : 2; if (RuleLog.Due("TamingRules.BoostedStars:181", 2d)) RuleLog.Every("TamingRules.BoostedStars:181", 2d, $"TamingRules.BoostedStars: returns {returnedAt181} (line 181)"); return returnedAt181; }
    }

    /// D-065: a crowd (at least `crowd` attackers) gets the ground slams, at most every `cooldown` seconds (`sinceLast` &lt; 0 = never slammed).
    public static bool Slam(int attackers, int crowd, float sinceLast, float cooldown)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Slam(attackers={attackers}, crowd={crowd}, sinceLast={sinceLast}, cooldown={cooldown})");
        { var returnedAt188 = attackers >= crowd && (sinceLast < 0f || sinceLast > cooldown); if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Slam: returns {returnedAt188} (line 188)"); return returnedAt188; }
    }

    /// T-008e: the troll defends its owner when the owner wears the slippers, or during a raid.
    public static bool DefendsOwner(bool wears, bool raid)
    {
        if (RuleLog.Due("TamingRules.DefendsOwner", 2d)) RuleLog.Every("TamingRules.DefendsOwner", 2d, $"TamingRules.DefendsOwner(wears={wears}, raid={raid})");
        { var returnedAt195 = wears || raid; if (RuleLog.Due("TamingRules.DefendsOwner:195", 2d)) RuleLog.Every("TamingRules.DefendsOwner:195", 2d, $"TamingRules.DefendsOwner: returns {returnedAt195} (line 195)"); return returnedAt195; }
    }

    /// D-059: where on the segment a..b (x / z, metres) the point p is nearest, as 0..1 (0 for a zero-length segment).
    public static float SegmentT(float ax, float az, float bx, float bz, float px, float pz)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SegmentT(ax={ax}, az={az}, bx={bx}, bz={bz}, px={px}, pz={pz})");
        float dx = bx - ax, dz = bz - az, len2 = dx * dx + dz * dz;
        if (len2 < 1e-6f)
        {
            { if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SegmentT: returns 0f (line 205) - inputs (ax={ax}, az={az}, bx={bx}, bz={bz}, px={px}, pz={pz})"); return 0f; }
        }

        float t = ((px - ax) * dx + (pz - az) * dz) / len2;
        { var returnedAt209 = t < 0f ? 0f : t > 1f ? 1f : t; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SegmentT: returns {returnedAt209} (line 209)"); return returnedAt209; }
    }

    /// D-044: "Steve 1", "Spencer 2", ...: the lowest number of `baseName` not used by a living troll's name in `taken`.
    public static string NextName(string baseName, IEnumerable<string> taken)
    {
        if (RuleLog.Due("TamingRules.NextName", 2d)) RuleLog.Every("TamingRules.NextName", 2d, $"TamingRules.NextName(baseName={baseName}, taken={taken})");
        var used = new HashSet<string>();
        if (taken != null)
        {
            foreach (string t in taken)
            {
                if (t != null)
                {
                    used.Add(t);
                }
            }
        }

        for (int i = 1; i < 10000; i++)
        {
            string n = baseName + " " + i;
            if (!used.Contains(n))
            {
                { var returnedAt233 = n; if (RuleLog.Due("TamingRules.NextName:233", 2d)) RuleLog.Every("TamingRules.NextName:233", 2d, $"TamingRules.NextName: returns {returnedAt233} (line 233)"); return returnedAt233; }
            }
        }

        { var returnedAt237 = baseName; if (RuleLog.Due("TamingRules.NextName:237", 2d)) RuleLog.Every("TamingRules.NextName:237", 2d, $"TamingRules.NextName: returns {returnedAt237} (line 237)"); return returnedAt237; }
    }

    /// D-050 (user: "focus the fallen trees before going for trees that are still up"): a lower tier ALWAYS wins, distance (m) only decides
    /// inside a tier. Expected outcome: the score (lower = better), or MaxValue for TierNone.
    public static float SourceScore(int tier, float distance)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SourceScore(tier={tier}, distance={distance})");
        if (tier < 0)
        {
            { var returnedAt247 = float.MaxValue; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SourceScore: returns {returnedAt247} (line 247)"); return returnedAt247; }
        }

        { var returnedAt250 = tier * TierStep + (distance < 0f ? 0f : distance); if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.SourceScore: returns {returnedAt250} (line 250)"); return returnedAt250; }
    }

    /// D-050: "other" sources (Destructible stumps, saplings, bushes) only count when at least minHeight metres tall - bushes and ground
    /// debris made the troll slap the ground (TEST-021). Logs, rocks and trees always count.
    public static int Tier(bool log, bool rock, bool tree, float height, float minHeight)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Tier(log={log}, rock={rock}, tree={tree}, height={height}, minHeight={minHeight})");
        if (log || rock)
        {
            { var returnedAt260 = TierLog; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Tier: returns {returnedAt260} (line 260)"); return returnedAt260; }
        }

        if (tree)
        {
            { var returnedAt265 = TierTree; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Tier: returns {returnedAt265} (line 265)"); return returnedAt265; }
        }

        { var returnedAt268 = height >= minHeight ? TierOther : TierNone; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.Tier: returns {returnedAt268} (line 268)"); return returnedAt268; }
    }

    /// D-153 (user 2026-10-31: "make them not attack young trees / bushes in meadows / black forest"): saplings and bushes by prefab name - Bush01, Bush02_en, shrub_2, Beech_small1,
    /// FirTree_small, ...sapling... A yggdrasil shoot ("YggaShoot_small1") is NOT young growth: it is the top of the default priority. Expected outcome: false for blank names.
    public static bool IsYoungGrowth(string prefabName)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.IsYoungGrowth(prefabName={prefabName})");
        if (string.IsNullOrEmpty(prefabName))
        {
            { if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.IsYoungGrowth: returns false (line 278) - inputs (prefabName={prefabName})"); return false; }
        }

        if (prefabName.StartsWith("YggaShoot", StringComparison.OrdinalIgnoreCase))
        {
            { if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.IsYoungGrowth: returns false (line 283) - inputs (prefabName={prefabName})"); return false; }
        }

        return prefabName.StartsWith("Bush", StringComparison.OrdinalIgnoreCase)
               || prefabName.StartsWith("shrub", StringComparison.OrdinalIgnoreCase)
               || prefabName.IndexOf("_small", StringComparison.OrdinalIgnoreCase) >= 0
               || prefabName.IndexOf("sapling", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// Progress 0..100 % for logs (total &lt;= 0 counts as done).
    public static int Percent(float remaining, float total)
    {
        if (RuleLog.Due("TamingRules.Percent", 2d)) RuleLog.Every("TamingRules.Percent", 2d, $"TamingRules.Percent(remaining={remaining}, total={total})");
        if (total <= 0f)
        {
            { if (RuleLog.Due("TamingRules.Percent:298", 2d)) RuleLog.Every("TamingRules.Percent:298", 2d, $"TamingRules.Percent: returns 100 (line 298) - inputs (remaining={remaining}, total={total})"); return 100; }
        }

        float p = (1f - remaining / total) * 100f;
        if (p < 0f)
        {
            p = 0f;
        }

        if (p > 100f)
        {
            p = 100f;
        }

        { var returnedAt312 = (int)p; if (RuleLog.Due("TamingRules.Percent:312", 2d)) RuleLog.Every("TamingRules.Percent:312", 2d, $"TamingRules.Percent: returns {returnedAt312} (line 312)"); return returnedAt312; }
    }

    /// TEST-048 / TEST-049: adds the items of `found` to `into`, each once (`seen` is a scratch set, cleared here). Only `found` is
    /// checked - the caller keeps `found` disjoint from `into` (TrollZones: kept zones outside the game's near list). Expected outcome:
    /// how many were added (= into grew by exactly that much).
    internal static int AddDistinct<T>(List<T> into, List<T> found, HashSet<T> seen)
    {
        if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.AddDistinct(into={into}, found={found}, seen={seen})");
        if (into == null || found == null || seen == null)
        {
            { if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.AddDistinct: returns 0 (line 323) - inputs (into={into}, found={found}, seen={seen})"); return 0; }
        }

        seen.Clear();
        int before = into.Count;
        foreach (T x in found)
        {
            if (seen.Add(x))
            {
                into.Add(x);
            }
        }

        { var returnedAt336 = into.Count - before; if (RuleLog.IsOn()) RuleLog.Verbose($"TamingRules.AddDistinct: returns {returnedAt336} (line 336)"); return returnedAt336; }
    }

    /// D-111: the animator speed of a FREE tamed troll (the game has just put it back to 1): 1 becomes the factor. A freeze frame (the hit
    /// pause, speed below 0.01) and any other speed the game set stay as they are. Expected outcome: the speed to use.
    internal static float FreeAnimSpeed(float gameSpeed, float factor)
    {
        if (RuleLog.Due("TamingRules.FreeAnimSpeed", 2d)) RuleLog.Every("TamingRules.FreeAnimSpeed", 2d, $"TamingRules.FreeAnimSpeed(gameSpeed={gameSpeed}, factor={factor})");
        if (gameSpeed < 0.01f || factor <= 0f)
        {
            { var returnedAt346 = gameSpeed; if (RuleLog.Due("TamingRules.FreeAnimSpeed:346", 2d)) RuleLog.Every("TamingRules.FreeAnimSpeed:346", 2d, $"TamingRules.FreeAnimSpeed: returns {returnedAt346} (line 346)"); return returnedAt346; }
        }

        { var returnedAt349 = Math.Abs(gameSpeed - 1f) < 0.0001f ? factor : gameSpeed; if (RuleLog.Due("TamingRules.FreeAnimSpeed:349", 2d)) RuleLog.Every("TamingRules.FreeAnimSpeed:349", 2d, $"TamingRules.FreeAnimSpeed: returns {returnedAt349} (line 349)"); return returnedAt349; }
    }

    /// D-111: an attack clip's speed event (scale) for a tamed troll. Expected outcome: scale x factor (factor 0 or less = the clip's own scale).
    internal static float AttackAnimSpeed(float scale, float factor)
    {
        if (RuleLog.Due("TamingRules.AttackAnimSpeed", 2d)) RuleLog.Every("TamingRules.AttackAnimSpeed", 2d, $"TamingRules.AttackAnimSpeed(scale={scale}, factor={factor})");
        { var returnedAt356 = factor > 0f ? scale * factor : scale; if (RuleLog.Due("TamingRules.AttackAnimSpeed:356", 2d)) RuleLog.Every("TamingRules.AttackAnimSpeed:356", 2d, $"TamingRules.AttackAnimSpeed: returns {returnedAt356} (line 356)"); return returnedAt356; }
    }

    /// What a troll does in one taming tick.
    internal enum Step
    {
        Nothing,
        CountDown,
        CallOwnTroll
    }
}
