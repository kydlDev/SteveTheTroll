// TrollRegistry.Split1.cs - Troll Registry

using System;
using System.Collections.Generic;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Hubs.Infrastructure;
using SteveTheTroll.Features.Trolls.Backpack.Infrastructure;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using SteveTheTroll.Ui;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Registry.Infrastructure;

// Size split of TrollRegistry (PROJECT_RULES 7): the members of TrollRegistry.cs that did not fit the 500-line limit,
// unchanged.
internal static partial class TrollRegistry
{
    // A tamed troll without a name gets one (D-047: never "Troll"), by its owner's game only.
    private static void NameIfUnnamed(Character c, TrollInfo t, string id)
    {
        if (t.Name.Length == 0 && c.GetComponent<ZNetView>() != null && c.GetComponent<ZNetView>().IsOwner() &&
            c.GetComponent<Tameable>() != null)
        {
            string n = NameFor(c);
            c.GetComponent<Tameable>().SetText(n);
            ModLog.Info("TrollRegistry: unnamed tamed troll [" + id + "] named '" + n + "' (D-047: never 'Troll')");
        }

        if (RuleLog.Due("TrollRegistry.NameIfUnnamed:0", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.NameIfUnnamed:0", RuleLog.StatusSeconds,
                $"TrollRegistry.NameIfUnnamed: done - inputs (c={c}, id={id}, name={t.Name})");
        }
    }


    private static void Read(Character c, TrollInfo t)
    {
        ZDO zdo = TrollTaming.Zdo(c);
        ZNetView view = c.GetComponent<ZNetView>();
        string pending;
        if (PendingFocus.TryGetValue(t.Id, out pending) && view != null && view.IsOwner())
        {
            zdo.Set(FocusKey, pending);
            PendingFocus.Remove(t.Id);
            ModLog.Info("TrollRegistry: pending focus '" + pending + "' written to " + TrollTaming.Tag(c));
        }

        Tameable tame = c.GetComponent<Tameable>();
        t.Loaded = true;
        t.Name = tame != null ? tame.GetText() ?? "" : "";
        t.Status = StatusOf(c);
        t.Focus = zdo != null ? zdo.GetString(FocusKey, t.Focus) : t.Focus;
        t.Farming = TrollFarming.Farming(c);
        float now = Time.time;
        if (ScanDue(SlowAt, t.Id, now, SlowSeconds))
        {
            SlowAt[t.Id] = now;
            t.Attacks = TrollCombatFacts.AttacksOf(c);
            t.Resists = TrollCombatFacts.ResistsOf(c);
        }

        t.Health = c.GetHealth();
        t.MaxHealth = c.GetMaxHealth();
        t.Stars = Math.Max(0, c.GetLevel() - 1);
        t.DamageFactor = ModSettings.TamedDamageFactor.Value;
        Vector3 pos = c.transform.position;
        t.X = pos.x;
        t.Y = pos.y;
        t.Z = pos.z;
        TrollDestination.SetDestination(t, pos, HubRegistry.For(c));
        if (BiomeDue(t, pos))
        {
            t.Biome = BiomeAt(pos); // D-126: the focus drop-down's biome items
            BiomeFrom[t.Id] = pos;
        }

        if (ScanDue(PackAt, t.Id, now, BackpackSeconds))
        {
            PackAt[t.Id] = now;
            BackpackStore.Fill(zdo, out t.BackpackUsed, out t.BackpackSlots); // D-096
        }

        t.LastSeenTicks = KyClock.UtcNow.UtcTicks;
    }


    // A slow scan (attacks / resists, backpack) is due when forced, or `period` seconds after its last run, and there
    // is time left in this refresh's budget. Expected outcome: true when forced.
    private static bool ScanDue(Dictionary<string, float> lastAt, string id, float now, float period)
    {
        bool due = _forceRead || ((!lastAt.TryGetValue(id, out float last) || now - last >= period) && HasBudget());
        if (RuleLog.Due("TrollRegistry.ScanDue:565", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.ScanDue:565", RuleLog.StatusSeconds,
                $"TrollRegistry.ScanDue: returns {due} - id {id}");
        }

        return due;
    }


    // The biome (D-126, the focus drop-down's biome items) is re-read when forced, empty, or the troll moved more than
    // BiomeMoveMeters since the last read - and there is budget left.
    private static bool BiomeDue(TrollInfo t, Vector3 pos)
    {
        bool moved = !BiomeFrom.TryGetValue(t.Id, out Vector3 from) ||
                     (pos - from).sqrMagnitude > BiomeMoveMeters * BiomeMoveMeters;
        bool due = _forceRead || ((t.Biome.Length == 0 || moved) && HasBudget());
        if (RuleLog.Due("TrollRegistry.BiomeDue:580", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.BiomeDue:580", RuleLog.StatusSeconds,
                $"TrollRegistry.BiomeDue: returns {due} - id {t.Id}");
        }

        return due;
    }


    private static bool HasBudget()
    {
        bool has = !ScanBudget.OutOfTime(RefreshClock.Elapsed.TotalMilliseconds, HeavyBudgetMs);
        if (RuleLog.Due("TrollRegistry.HasBudget:591", RuleLog.StatusSeconds))
        {
            RuleLog.Every("TrollRegistry.HasBudget:591", RuleLog.StatusSeconds,
                $"TrollRegistry.HasBudget: returns {has}");
        }

        return has;
    }
}
