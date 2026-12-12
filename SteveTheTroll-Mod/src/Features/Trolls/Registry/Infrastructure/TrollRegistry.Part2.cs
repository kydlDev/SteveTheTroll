using System;
using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Presentation.Notifications;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

/// <summary>Part 2 of TrollRegistry (split out so the class stays under the size limit).</summary>
internal static partial class TrollRegistry
{
    private static string StatusOf(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf", 2d))
        {
            ModLog.Every("TrollRegistry.StatusOf", 2d, $"TrollRegistry.StatusOf(c={c})");
        }

        if (c.IsDead())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:37", 2d))
                {
                    ModLog.Every("TrollRegistry.StatusOf:27", 2d,
                        $"TrollRegistry.StatusOf: returns \"stevethetroll_status_dead\" (line 37) - inputs (c={c})");
                }

                return "stevethetroll_status_dead";
            }
        }

        MonsterAI ai = c.GetComponent<MonsterAI>();
        if (ai == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:51", 2d))
                {
                    ModLog.Every("TrollRegistry.StatusOf:33", 2d,
                        $"TrollRegistry.StatusOf: returns \"stevethetroll_status_unknown\" (line 51) - inputs (c={c})");
                }

                return "stevethetroll_status_unknown";
            }
        }

        if (ai.GetTargetCreature() != null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:65", 2d))
                {
                    ModLog.Every("TrollRegistry.StatusOf:38", 2d,
                        $"TrollRegistry.StatusOf: returns \"stevethetroll_status_fighting\" (line 65) - inputs " +
                        $"(c={c})");
                }

                return "stevethetroll_status_fighting";
            }
        }

        if (c.GetComponent<TrollArrival>() != null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:78", 2d))
                {
                    ModLog.Every("TrollRegistry.StatusOf:43", 2d,
                        $"TrollRegistry.StatusOf: returns \"stevethetroll_status_coming\" (line 78) - inputs (c={c})");
                }

                return "stevethetroll_status_coming";
            }
        }

        if (c.GetComponent<TrollFarmer>() != null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:91", 2d))
                {
                    ModLog.Every("TrollRegistry.StatusOf:48", 2d,
                        $"TrollRegistry.StatusOf: returns \"stevethetroll_status_farming\" (line 91) - inputs (c={c})");
                }

                return "stevethetroll_status_farming";
            }
        }

        {
            string statusOf = ai.GetFollowTarget() != null
                ? "stevethetroll_status_following"
                : "stevethetroll_status_staying";
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.StatusOf:105", 2d))
            {
                ModLog.Every("TrollRegistry.StatusOf:51", 2d,
                    $"TrollRegistry.StatusOf: returns {statusOf} (line 105)");
            }

            return statusOf;
        }
    }

    /// D-162 (user: "in the page where it says troll distance to bed, say hub when there are hubs"): the distance is to
    /// the troll's hub (named) when it has one, else to the bed.
    private static void SetDestination(TrollInfo t, Vector3 pos, HubInfo hub)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.SetDestination", 2d))
        {
            ModLog.Every("TrollRegistry.SetDestination", 2d,
                $"TrollRegistry.SetDestination(t={t}, pos={pos}, hub={hub})");
        }

        if (hub == null && ModSettings.HubsOn && Player.m_localPlayer != null)
        {
            // user 2026-11-04: once the first hub is built the Trolls tab says "from hub", never "from your bed" - also
            // for a troll the assignment rules leave without a hub (too far from every hub): the distance is then to
            // the nearest own hub
            float nearestDist;
            hub = HubRegistry.Nearest(Player.m_localPlayer.GetPlayerID(), pos, out nearestDist);
        }

        if (hub != null)
        {
            t.Dest = hub.Name;
            t.BedDistance =
                HubGeometry.FromEdge(hub.Pos, pos); // D-217: shown as the rules count it, from the hub's outer edge
        }
        else
        {
            t.Dest = "";
            t.BedDistance = BedDistance(pos);
        }
    }

    /// Metres from the local player's bed (spawn point), -1 without one.
    internal static float BedDistance(Vector3 pos)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.BedDistance", 2d))
        {
            ModLog.Every("TrollRegistry.BedDistance", 2d, $"TrollRegistry.BedDistance(pos={pos})");
        }

        PlayerProfile profile = Game.instance != null ? Game.instance.GetPlayerProfile() : null;
        if (profile == null || !profile.HaveCustomSpawnPoint())
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.BedDistance:159", 2d))
                {
                    ModLog.Every("TrollRegistry.BedDistance:85", 2d,
                        $"TrollRegistry.BedDistance: returns -1f (line 159) - inputs (pos={pos})");
                }

                return -1f;
            }
        }

        {
            float bedDistance = Vector3.Distance(pos, profile.GetCustomSpawnPoint());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.BedDistance:171", 2d))
            {
                ModLog.Every("TrollRegistry.BedDistance:88", 2d,
                    $"TrollRegistry.BedDistance: returns {bedDistance} (line 171)");
            }

            return bedDistance;
        }
    }

    /// D-044: the owner is told, the entry stays DeadKeepSeconds (status Dead), then it is removed everywhere (list,
    /// pending focus) and its name is free again.
    internal static void MarkDead(string id)
    {
        Load();
        TrollInfo t = Known.Find(k => k.Id == id);
        if (t == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.MarkDead:190", 2d))
                {
                    ModLog.Every("TrollRegistry.MarkDead:99", 2d,
                        $"TrollRegistry.MarkDead: returns (line 190) - inputs (id={id})");
                }

                return;
            }
        }

        t.Status = "stevethetroll_status_dead";
        t.Health = 0f;
        t.Loaded = false;
        t.LastSeenTicks = DateTime.UtcNow.Ticks;
        t.DiedTicks = t.LastSeenTicks;
        Save();
        string shown = t.Shown(k => Loc.T(k));
        Notify.Show(Loc.T("stevethetroll_troll_died", shown), Notify.Kind.Death);
        ModLog.Info("TrollRegistry: " + shown + " [" + id + "] died - removed in " + ModSettings.DeadKeepSeconds.Value +
                    " s");
    }

    /// D-177 - TEST RESET ONLY (stt.reset): drops living entries whose troll ZDO no longer exists in this world. Tests
    /// remove trolls without a death, so the list kept "living" ghosts. Not used in play: a multiplayer client does not
    /// know every ZDO and would drop real trolls. Expected outcome: how many entries were dropped.
    internal static int ForgetMissingForTests()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"TrollRegistry.ForgetMissingForTests: entered (tick {Environment.TickCount})");
        }

        Load();
        var all = new List<ZDO>();
        int index = 0;
        bool scanDone;
        do
        {
            scanDone = ZDOMan.instance.GetAllZDOsWithPrefabIterative(TrollTaming.TrollPrefab, all, ref index);
        }
        while (!scanDone);

        var alive = new HashSet<string>();
        foreach (ZDO z in all)
        {
            string id = z.GetString(IdKey);
            if (id.Length > 0)
            {
                alive.Add(id);
            }
        }

        int n = Known.RemoveAll(t => t.DiedTicks <= 0 && !alive.Contains(t.Id));
        if (n > 0)
        {
            Save();
        }

        {
            int forgetMissingForTests = n;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.ForgetMissingForTests:250", 2d))
            {
                ModLog.Every("TrollRegistry.ForgetMissingForTests:142", 2d,
                    $"TrollRegistry.ForgetMissingForTests: returns {forgetMissingForTests} (line 250)");
            }

            return forgetMissingForTests;
        }
    }

    private static int RemoveDead()
    {
        long keep = (long)(ModSettings.DeadKeepSeconds.Value * TimeSpan.TicksPerSecond), now = DateTime.UtcNow.Ticks;
        int removed = 0;
        for (int i = Known.Count - 1; i >= 0; i--)
        {
            TrollInfo t = Known[i];
            if (t.DiedTicks <= 0 || now - t.DiedTicks < keep)
            {
                continue;
            }

            TrollFlight.Untrack(FindLoaded(t.Id));
            Known.RemoveAt(i);
            PendingFocus.Remove(t.Id);
            removed++;
            ModLog.Info("TrollRegistry: " + t.Shown(null) + " [" + t.Id + "] removed (dead for " +
                        ModSettings.DeadKeepSeconds.Value + " s), name '" + t.Name + "' is free");
        }

        {
            int removeDead = removed;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.RemoveDead:282", 2d))
            {
                ModLog.Every("TrollRegistry.RemoveDead:165", 2d,
                    $"TrollRegistry.RemoveDead: returns {removeDead} (line 282)");
            }

            return removeDead;
        }
    }

    /// D-044: the name a newly tamed troll gets: "Steve N" with a club (log), "Spencer N" without; N = lowest free
    /// among living trolls.
    internal static string NameFor(Character troll)
    {
        Load();
        var names = new List<string>();
        foreach (TrollInfo t in Known)
        {
            if (t.Name.Length > 0)
            {
                names.Add(t.Name); // a dead troll's name is free once its entry is removed
            }
        }

        var h = troll as Humanoid;
        bool club = false;
        if (h != null)
        {
            foreach (ItemDrop.ItemData it in h.GetInventory().GetAllItems())
            {
                if (it.m_dropPrefab != null && it.m_dropPrefab.name.StartsWith("troll_log"))
                {
                    club = true;
                }
            }
        }

        string name = TamingRules.NextName(club ? "Steve" : "Spencer", names);
        ModLog.Verbose("TrollRegistry: name for " + TrollTaming.Tag(troll) + ": club " + club + ", taken [" +
                       string.Join(", ", names.ToArray()) + "] -> " + name);
        {
            string nameFor = name;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.NameFor:324", 2d))
            {
                ModLog.Every("TrollRegistry.NameFor:197", 2d,
                    $"TrollRegistry.NameFor: returns {nameFor} (line 324)");
            }

            return nameFor;
        }
    }

    // "name~Blunt=180,Chop=300~4;..." for the Trolls tab: each attack item's damage x the level and tamed factors, and
    // its AI interval.
    private static string AttacksOf(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.AttacksOf", 2d))
        {
            ModLog.Every("TrollRegistry.AttacksOf", 2d, $"TrollRegistry.AttacksOf(c={c})");
        }

        var h = c as Humanoid;
        var parts = new List<string>();
        if (h != null)
        {
            float factor = (1f + Math.Max(0, c.GetLevel() - 1) * 0.5f) * ModSettings.TamedDamageFactor.Value;
            foreach (ItemDrop.ItemData it in h.GetInventory().GetAllItems())
            {
                string part = AttackPart(it, factor);
                if (part != null)
                {
                    parts.Add(part);
                }
            }
        }

        string joined = string.Join(";", parts.ToArray());
        if (ModLog.DebugOn)
        {
            ModLog.Every("TrollRegistry.AttacksOf:242", 2d,
                $"TrollRegistry.AttacksOf: returns {joined} from {parts.Count} attack(s)");
        }

        return joined;
    }

    // One attack as "name~type=damage,...~interval"; null for an item without damage.
    private static string AttackPart(ItemDrop.ItemData it, float factor)
    {
        HitData.DamageTypes d = it.m_shared.m_damages;
        float[] v =
        {
            d.m_blunt, d.m_slash, d.m_pierce, d.m_chop, d.m_pickaxe, d.m_fire, d.m_frost, d.m_lightning, d.m_poison,
            d.m_spirit
        };
        var dmg = new List<string>();
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i] > 0f)
            {
                dmg.Add(DamageNames[i] + "=" + (v[i] * factor).ToString("0", CultureInfo.InvariantCulture));
            }
        }

        string part = null;
        if (dmg.Count > 0)
        {
            string name = Localization.instance != null
                ? Localization.instance.Localize(it.m_shared.m_name)
                : it.m_shared.m_name;
            part = name.Replace("~", "-").Replace(";", ",") + "~" + string.Join(",", dmg.ToArray()) + "~" +
                   it.m_shared.m_aiAttackInterval.ToString("0.#", CultureInfo.InvariantCulture);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.AttackPart:395", 2d))
        {
            ModLog.Every("TrollRegistry.AttackPart:395", 2d, $"TrollRegistry.AttackPart: returns {part} (line 395)");
        }

        return part;
    }

    private static string ResistsOf(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.ResistsOf", 2d))
        {
            ModLog.Every("TrollRegistry.ResistsOf", 2d, $"TrollRegistry.ResistsOf(c={c})");
        }

        HitData.DamageModifiers m = c.GetDamageModifiers();
        HitData.DamageModifier[] v =
        {
            m.m_blunt, m.m_slash, m.m_pierce, m.m_chop, m.m_pickaxe, m.m_fire, m.m_frost, m.m_lightning, m.m_poison,
            m.m_spirit
        };
        var parts = new List<string>();
        for (int i = 0; i < v.Length; i++)
        {
            parts.Add(DamageNames[i] + "=" + v[i]);
        }

        {
            string join = string.Join(",", parts.ToArray());
            if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.ResistsOf:425", 2d))
            {
                ModLog.Every("TrollRegistry.ResistsOf:259", 2d,
                    $"TrollRegistry.ResistsOf: returns {join} (line 425)");
            }

            return join;
        }
    }

    // The list belongs to the local player: (re)read it when the player changed (character switch).
    private static void Load()
    {
        Player p = Player.m_localPlayer;
        bool reload = p != null && _loadedFor != p.GetPlayerID();
        if (reload)
        {
            ReadProfile(p);
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.Load:0", 2d))
        {
            ModLog.Every("TrollRegistry.Load:0", 2d, $"TrollRegistry.Load: reload {reload} (tick {Environment.TickCount})");
        }
    }

    // Reads the player's troll list from the profile (a character switch).
    private static void ReadProfile(Player p)
    {
        _loadedFor = p.GetPlayerID();
        Known.Clear();
        PendingFocus.Clear();
        string data;
        int bad = p.m_customData.TryGetValue(DataKey, out data) ? DecodeLines(data) : 0;
        ModLog.Verbose("TrollRegistry: loaded " + Known.Count + " troll(s) of " + p.GetPlayerName() +
                       " from the profile" + (bad > 0 ? ", " + bad + " bad line(s) dropped" : ""));
        ModLog.Check("TrollRegistry: bad profile lines", bad, 0, 0, "");
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.ReadProfile:0", 2d))
        {
            ModLog.Every("TrollRegistry.ReadProfile:0", 2d, $"TrollRegistry.ReadProfile: bad {bad} - inputs (p={p})");
        }
    }

    // Decodes the profile lines into Known. Expected outcome: how many lines were bad.
    private static int DecodeLines(string data)
    {
        int bad = 0;
        foreach (string line in data.Split('\n'))
        {
            if (line.Length > 0 && !AddLine(line))
            {
                bad++;
            }
        }

        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.DecodeLines:479", 2d))
        {
            ModLog.Every("TrollRegistry.DecodeLines:479", 2d, $"TrollRegistry.DecodeLines: returns {bad} (line 479)");
        }

        return bad;
    }

    // One profile line into Known. Expected outcome: false when the line cannot be decoded.
    private static bool AddLine(string line)
    {
        var t = TrollInfo.Decode(line);
        if (t != null && t.Status == "stevethetroll_status_dead" && t.DiedTicks <= 0)
        {
            t.DiedTicks = Math.Max(1L, t.LastSeenTicks);
            ModLog.Info("TrollRegistry: " + t.Shown(null) + " [" + t.Id +
                        "] was dead without a death time (old entry) - removed with the next refresh");
        }

        if (t != null)
        {
            t.Loaded = false;
            Known.Add(t);
        }

        bool ok = t != null;
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.AddLine:505", 2d))
        {
            ModLog.Every("TrollRegistry.AddLine:505", 2d, $"TrollRegistry.AddLine: returns {ok} (line 505) - inputs (line={line})");
        }

        return ok;
    }

    private static void Save()
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.Save", 2d))
        {
            ModLog.Every("TrollRegistry.Save", 2d, $"TrollRegistry.Save: entered (tick {Environment.TickCount})");
        }

        Player p = Player.m_localPlayer;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollRegistry.Save:525", 2d))
                {
                    ModLog.Every("TrollRegistry.Save:316", 2d,
                        $"TrollRegistry.Save: returns (line 525) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        var lines = new List<string>(Known.Count);
        foreach (TrollInfo t in Known)
        {
            lines.Add(t.Encode());
        }

        p.m_customData[DataKey] = string.Join("\n", lines.ToArray());
    }

    // Harmony hook: src/Integrations/Harmony/TrollsRegistryPatches.cs, TrollRegistry_Death (MIGRATION_DECISIONS A5)
    internal static class Death
    {
        internal static void Postfix(Tameable __instance)
        {
            if (RuleLog.IsOn() && ModLog.IsDue("Death.Postfix", 2d))
            {
                ModLog.Every("Death.Postfix", 2d, $"Death.Postfix(__instance={__instance})");
            }

            Character c = __instance != null ? __instance.GetComponent<Character>() : null;
            if (c == null || !TrollTaming.IsTroll(c) || Player.m_localPlayer == null ||
                TrollTaming.Owner(c) != Player.m_localPlayer.GetPlayerID())
            {
                {
                    if (RuleLog.IsOn() && ModLog.IsDue("Death.Postfix:559", 2d))
                    {
                        ModLog.Every("Death.Postfix:338", 2d,
                            $"Death.Postfix: returns (line 559) - inputs (__instance={__instance})");
                    }

                    return;
                }
            }

            ZDO zdo = TrollTaming.Zdo(c);
            string id = zdo != null ? zdo.GetString(IdKey) : "";
            if (id.Length > 0)
            {
                MarkDead(id);
            }
        }
    }
}
