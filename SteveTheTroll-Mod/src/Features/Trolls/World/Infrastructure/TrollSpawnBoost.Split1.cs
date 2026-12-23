// TrollSpawnBoost.Split1.cs - Size split of TrollSpawnBoost (PROJECT_RULES 7): the members of TrollSpawnBoost.cs ...

using System.Globalization;
using System;
using KydlCore.Common;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SteveTheTroll.Features.Trolls.World.Infrastructure;

// Size split of TrollSpawnBoost (PROJECT_RULES 7): the members of TrollSpawnBoost.cs that did not fit the 500-line
// limit, unchanged.
internal static partial class TrollSpawnBoost
{
    // Harmony hook: src/Integrations/Harmony/TrollsWorldPatches.cs, TrollSpawnBoost_LogForBoosted (MIGRATION_DECISIONS
    // A5)
    internal static class LogForBoosted
    {
        internal static void Prefix(Humanoid __instance)
        {
            if (TrollTaming.IsTroll(__instance))
            {
                Apply(__instance);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Prefix:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.Prefix:0", RuleLog.StatusSeconds,
                    $"LogForBoosted.Prefix: done - inputs (__instance={__instance})");
            }
        }

        // Gives the troll its item set: the stored one, or the one of a boosted spawn; nothing when it has none.
        private static void Apply(Humanoid inst)
        {
            ZDO zdo = TrollTaming.Zdo(inst);
            string want = StoredSet(zdo);
            bool boosted = false;
            if (want.Length == 0)
            {
                want = TakePending(inst, out boosted);
            }

            if (want.Length > 0)
            {
                Restrict(inst, zdo, want, boosted);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Apply:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.Apply:0", RuleLog.StatusSeconds,
                    $"LogForBoosted.Apply: done - set '{want}', boosted {boosted} - inputs (inst={inst})");
            }
        }

        // The set stored in the ZDO; a Steve tamed before D-063 has none: his name says he had the log.
        private static string StoredSet(ZDO zdo)
        {
            string want = zdo != null ? zdo.GetString(SetKey) : "";
            if (want.Length == 0 && zdo != null && zdo.GetString(ZDOVars.s_tamedName).StartsWith("Steve", StringComparison.Ordinal))
            {
                want = LogSet;
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.StoredSet:513", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.StoredSet:513", RuleLog.StatusSeconds,
                    $"LogForBoosted.StoredSet: returns '{want}' - inputs (zdo={zdo})");
            }

            return want;
        }

        // A troll that spawned at a boosted spawn point takes the pending boost: its set ("" when none).
        private static string TakePending(Humanoid inst, out bool boosted)
        {
            string want = "";
            boosted = false;
            if (Pending.Count > 0)
            {
                Pending.RemoveAll(p => Time.time - p.Value > PendingSeconds);
                int hit = Pending.FindIndex(p =>
                    Vector3.Distance(p.Key, inst.transform.position) <= PendingMatchMetres);
                if (hit >= 0)
                {
                    Pending.RemoveAt(hit);
                    // D-121: no set power -> the club (Log); set power -> 50 % Unarmed / 50 % Log
                    bool setOn = Player.m_localPlayer != null && TrollTaming.TrollLimit(Player.m_localPlayer) > 1;
                    want = BreakRules.BoostedSet(setOn, Random.value);
                    boosted = true;
                    ModLog.Verbose("TrollSpawnBoost: boosted spawn, set power " + setOn + " -> item set " + want);
                }
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.TakePending:542", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.TakePending:542", RuleLog.StatusSeconds,
                    $"LogForBoosted.TakePending: returns '{want}' - boosted {boosted} - inputs " +
                    $"(inst={inst})");
            }

            return want;
        }

        // The troll keeps only the wanted item set (this instance only), remembers it in the ZDO and, for a boosted
        // spawn, gets its star level.
        private static void Restrict(Humanoid inst, ZDO zdo, string want, bool boosted)
        {
            Humanoid.ItemSet[] sets = inst.m_randomSets;
            Humanoid.ItemSet[] keep = sets != null
                ? Array.FindAll(sets, s => s != null && s.m_name == want)
                : new Humanoid.ItemSet[0];
            if (keep.Length == 0)
            {
                ModLog.Warn("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " has no '" + want + "' item set (" +
                            (sets != null ? sets.Length : 0) + " set(s)) - spawns as usual");
            }
            else
            {
                inst.m_randomSets = keep; // the prefab keeps its array
                StoreSet(inst, zdo, want, boosted);
            }

            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.Restrict:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.Restrict:0", RuleLog.StatusSeconds,
                    $"LogForBoosted.Restrict: done - kept {keep.Length} set(s) - inputs (inst={inst}, want={want})");
            }
        }

        // The wanted set is stored in the ZDO and, for a boosted spawn, the troll gets its star level.
        private static void StoreSet(Humanoid inst, ZDO zdo, string want, bool boosted)
        {
            if (zdo != null && zdo.GetString(SetKey) != want &&
                (boosted || inst.GetComponent<ZNetView>().IsOwner()))
            {
                zdo.Set(SetKey, want);
            }

            if (boosted)
            {
                int stars = TamingRules.BoostedStars(Random.value); // D-068: 50 % none, 25 % one, 25 % two stars
                int before = inst.GetLevel();
                inst.SetLevel(stars + 1);
                ModLog.Info("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " boosted spawn level " + before +
                            " -> " + (stars + 1) + " (" + stars + " star(s))");
            }

            ModLog.Info("TrollSpawnBoost: " + TrollTaming.Tag(inst) + " at " +
                        inst.transform.position.ToString("F0", CultureInfo.InvariantCulture) + " gets the " + want + " set (" +
                        (boosted ? "boosted spawn" : "kept from its ZDO") + ")");
            if (RuleLog.IsOn() && ModLog.IsDue("LogForBoosted.StoreSet:0", RuleLog.StatusSeconds))
            {
                ModLog.Every("LogForBoosted.StoreSet:0", RuleLog.StatusSeconds,
                    $"LogForBoosted.StoreSet: done - boosted {boosted} - inputs (inst={inst}, want={want})");
            }
        }
    }
}
