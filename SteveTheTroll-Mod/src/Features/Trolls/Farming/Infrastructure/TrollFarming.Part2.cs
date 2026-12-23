// TrollFarming.Part2.cs - Part 2 of TrollFarming (split out so the class stays under the size limit)

using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Trolls.Combat.Domain;
using SteveTheTroll.Features.Trolls.Taming.Domain;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Farming.Infrastructure;

/// <summary>Part 2 of TrollFarming (split out so the class stays under the size limit).</summary>
internal static partial class TrollFarming
{
    private static readonly FieldInfo HitAreas = AccessTools.Field(typeof(MineRock5), "m_hitAreas");

    private const int MostKnown = 20000;

    // The source data of a networked object (null = not a farm source), cached per object.
    internal static FarmSourceCache Source(ZNetView v)
    {
        if (RuleLog.Due("TrollFarming.Source", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Source", RuleLog.StatusSeconds, $"TrollFarming.Source(v={v})");
        }

        int id = v.GetInstanceID();
        FarmSourceCache c;
        if (!Known.TryGetValue(id, out c))
        {
            c = Classify(v, id);
        }

        if (RuleLog.Due("TrollFarming.Source:259", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Source:259", RuleLog.StatusSeconds,
                $"TrollFarming.Source: returns {c} - inputs (v={v})");
        }

        return c;
    }

    // First sight of a source: tree, log, rock or other destructible gets a cache, anything else is remembered as null.
    private static FarmSourceCache Classify(ZNetView v, int id)
    {
        GameObject g = v.gameObject;
        (bool tree, bool log, bool rock) = SourceKind(g);
        if (Known.Count > MostKnown)
        {
            Known.Clear();
        }

        FarmSourceCache c = null;
        if (tree || log || rock || g.GetComponent<Destructible>() != null)
        {
            c = g.GetComponent<FarmSourceCache>();
            if (c == null)
            {
                c = g.AddComponent<FarmSourceCache>();
            }

            c.Collider = Biggest(g);
            c.IsTree = tree;
            c.PrefabName = Utils.GetPrefabName(g);
            c.MinTier = FarmTiers.MinTier(g);
            c.Young = !log && !rock && TamingRules.IsYoungGrowth(c.PrefabName);
            float height = c.Collider != null ? c.Collider.bounds.size.y : 0f;
            c.Tier = TamingRules.Tier(log, rock, tree, height, MinOtherHeight);
        }

        Known[id] = c;
        return RuleLog.Decision("TrollFarming.Classify:297", c);
    }

    /// Which kind of source an object is: a standing tree, a lying log, a rock.
    private static (bool Tree, bool Log, bool Rock) SourceKind(GameObject g)
    {
        bool tree = g.GetComponent<TreeBase>() != null;
        bool log = g.GetComponent<TreeLog>() != null;
        bool rock = g.GetComponent<MineRock5>() != null || g.GetComponent<MineRock>() != null;
        return RuleLog.Decision("TrollFarming.SourceKind", (tree, log, rock));
    }

    /// D-082 (TEST-035: Steve 4 circled a silver vein - the game said 'Minerock hit has no collider or invalid hit
    /// area'): for a MineRock5 (veins, big rocks) the nearest hit area that still has health, else null (then the
    /// source's biggest collider is used).
    internal static Collider LiveArea(GameObject source, Vector3 from)
    {
        if (RuleLog.Due("TrollFarming.LiveArea", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveArea", RuleLog.StatusSeconds,
                $"TrollFarming.LiveArea(source={source}, from={from})");
        }

        MineRock5 mr = source != null ? source.GetComponentInParent<MineRock5>() : null;
        IList list = mr != null && HitAreas != null ? HitAreas.GetValue(mr) as IList : null;
        Collider best = null;
        if (list != null)
        {
            float bestD = float.MaxValue;
            foreach (object a in list)
            {
                Collider col = LiveCollider(a);
                if (col != null && (col.bounds.center - from).sqrMagnitude < bestD)
                {
                    bestD = (col.bounds.center - from).sqrMagnitude;
                    best = col;
                }
            }
        }

        if (RuleLog.Due("TrollFarming.LiveArea:332", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveArea:332", RuleLog.StatusSeconds,
                $"TrollFarming.LiveArea: returns {best} - inputs (source={source}, from={from})");
        }

        return best;
    }

    // The collider of a rock's hit area when it is enabled and the area still has health; else null.
    private static Collider LiveCollider(object a)
    {
        Collider col = null;
        if (a != null)
        {
            Type t = a.GetType();
            FieldInfo colField = AccessTools.Field(t, "m_collider");
            FieldInfo hpField = AccessTools.Field(t, "m_health");
            Collider c = colField != null ? colField.GetValue(a) as Collider : null;
            float hp = hpField != null ? (float)hpField.GetValue(a) : 1f;
            if (c != null && c.enabled && hp > 0f)
            {
                col = c;
            }
        }

        if (RuleLog.Due("TrollFarming.LiveCollider:357", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.LiveCollider:357", RuleLog.StatusSeconds,
                $"TrollFarming.LiveCollider: returns {col} - inputs (a={a})");
        }

        return col;
    }

    internal static Collider Biggest(GameObject g)
    {
        if (RuleLog.Due("TrollFarming.Biggest", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Biggest", RuleLog.StatusSeconds, $"TrollFarming.Biggest(g={g})");
        }

        Collider best = null;
        float size = -1f;
        foreach (Collider col in g.GetComponentsInChildren<Collider>())
        {
            if (col == null || col.isTrigger)
            {
                continue;
            }

            float sz = col.bounds.size.sqrMagnitude;
            if (sz > size)
            {
                size = sz;
                best = col;
            }
        }

        Collider biggestResult = best;
        if (RuleLog.Due("TrollFarming.Biggest:392", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollFarming.Biggest:392", RuleLog.StatusSeconds,
                $"TrollFarming.Biggest: returns {biggestResult}");
        }

        return biggestResult;
    }

    /// D-084 performance: one farm-source candidate near a troll (gathered once per search, then filtered per goal /
    /// range).
    internal record struct Candidate
    {
        internal GameObject G;
        internal FarmSourceCache Src;
        internal Vector3 Pos;
    }

    // ---- Long range (user 2026-10-31: "increase troll search for material (long range) at 500 m, keep the immediate
    // search at 20 m") ---- The loaded objects (Instances) only reach as far as the loaded area; beyond it the search
    // walks the game's ZDO list (every object this session knows about, in zones that need not be loaded) and returns
    // the POSITION of the nearest source: the troll walks there, the zone loads around it, and the normal search takes
    // over.
    internal record struct FarInfo
    {
        internal bool IsSource;
        internal bool IsYoung;
        internal string Name;
        internal int NeedTier;
    }
}
