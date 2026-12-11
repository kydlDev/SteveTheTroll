using System;
using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using SteveTheTroll.Configuration;
using SteveTheTroll.Core;
using SteveTheTroll.Features.Costume.Infrastructure;
using SteveTheTroll.Features.Slippers.Infrastructure;
using SteveTheTroll.Features.Trolls.Registry.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Taming.Infrastructure;

/// <summary>
///     T-008a (D-037 / D-038): the game's Troll gets the game's own Tameable (copied from the Wolf: effects,
///     commandable = E follow / stay), with the taming time from ModSettings. Food taming stays off for trolls:
///     TrollTamingPatch replaces Tameable.TamingUpdate for them. Owner = the player who tamed the troll, saved in the
///     troll's ZDO (player id + name).
/// </summary>
internal static class TrollTaming
{
    public const string TrollPrefab = "Troll";
    private const string DonorPrefab = "Wolf";
    public const string OwnerKey = "stt_owner";
    public const string OwnerNameKey = "stt_owner_name";

    private const int TrollCacheLimit = 4096;
    private static readonly Dictionary<int, KeyValuePair<float, string>> Tags = new();

    private static readonly AccessTools.FieldRef<VisEquipment, int> UtilityHash =
        AccessTools.FieldRefAccess<VisEquipment, int>("m_currentUtilityItemHash");

    private static readonly AccessTools.FieldRef<Character, ZNetView> CharView =
        AccessTools.FieldRefAccess<Character, ZNetView>("m_nview");

    private static readonly List<Character> Trolls = new();

    /// <summary>
    ///     Tameable's private network view: null until Tameable.Awake ran. Null here when the game has no such field
    ///     (then GetText is called as before).
    /// </summary>
    private static readonly AccessTools.FieldRef<Tameable, ZNetView> TameableView =
        AccessTools.Field(typeof(Tameable), "m_nview") != null
            ? AccessTools.FieldRefAccess<Tameable, ZNetView>("m_nview")
            : null;

    /// Expected outcome: subscribed to the vanilla prefab event (returns that the handler is queued).
    private static bool _tameableDone;

    private static readonly Dictionary<int, bool> TrollById = new();

    /// The ONE place for "what is this troll called": its Tameable text (Steve 1), else the object name. Used by
    /// messages, orders and Tag.
    internal static string ShownName(Component any)
    {
        Tameable t = any != null ? any.GetComponent<Tameable>() : null;
        string n = "";
        // D-148: Tameable.GetText throws a NullReferenceException while the troll is still in Character.Awake (the log
        // lines of the max-health patch run there); that exception aborted the troll's Awake - Steve 1 loaded without
        // his club and stood still (test run 011447). Never throw out of a name lookup. 2026-11-07: the exception is
        // AVOIDED, not caught - GetText reads Tameable.m_nview, which Tameable.Awake sets; until then the name is
        // empty. (A caught NRE still lands in the log and fails GameProbe's common.no-null-reference rule: run
        // agent24-rebuild2, a troll rebuilt from its ZDO.) The catch stays as a safety net only.
        bool ready = t != null && (TameableView == null || TameableView(t) != null);
        try
        {
            n = ready ? t.GetText() : "";
        }
        catch (NullReferenceException e)
        {
            ModLog.Warn(
                $"TrollTaming: Tameable.GetText threw {e.GetType().FullName}: {e.Message} (the troll is still in " +
                $"Awake) - using an empty name");
            n = "";
        }

        {
            string shownName = string.IsNullOrEmpty(n) ? any != null ? any.gameObject.name : "?" : n;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.ShownName:61", 2d))
            {
                ModLog.Every("TrollTaming.ShownName:61", 2d,
                    $"TrollTaming.ShownName: returns {shownName} (line 61)");
            }

            return shownName;
        }
    }

    /// D-145: how a troll is named in every log line: "Steve 1 [00c789c2d10d]" - its shown name and its permanent id
    /// (given at taming, TrollRegistry.IdOf), so two trolls with the same name stay apart and one id can be followed
    /// through the whole log. Read-only (never writes the id); cached for 5 s.
    internal static string Tag(Component any)
    {
        if (any == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Tag:70", 2d))
                {
                    ModLog.Every("TrollTaming.Tag:70", 2d,
                        $"TrollTaming.Tag: returns \"?\" (line 70) - inputs (any={any})");
                }

                return "?";
            }
        }

        int key = any.gameObject.GetInstanceID();
        KeyValuePair<float, string> e;
        if (Tags.TryGetValue(key, out e) && Time.time - e.Key < 5f)
        {
            {
                string value = e.Value;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Tag:77", 2d))
                {
                    ModLog.Every("TrollTaming.Tag:77", 2d, $"TrollTaming.Tag: returns {value} (line 77)");
                }

                return value;
            }
        }

        string tag = any.gameObject.name;
        ZDO z = null;
        try
        {
            z = Zdo(any.GetComponent<Character>());
        }
        catch (NullReferenceException ex)
        {
            // D-148: not ready yet (Awake)
            ModLog.Warn(
                $"TrollTaming: Zdo lookup threw {ex.GetType().FullName}: {ex.Message} (the troll is not ready yet) - " +
                $"no id in the tag");
        }

        string shown = ShownName(any);
        string id = z != null ? z.GetString(TrollRegistry.IdKey) : "";
        if (shown.Length > 0 || id.Length > 0)
        {
            tag = (shown.Length > 0 ? shown : tag) + (id.Length > 0 ? " [" + id + "]" : "");
        }

        if (Tags.Count > 300)
        {
            Tags.Clear();
        }

        if (id.Length > 0)
        {
            Tags[key] = new KeyValuePair<float, string>(Time.time,
                tag); // D-148: an unready troll (no id yet) is not cached
        }

        {
            string tagResult = tag;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Tag:110", 2d))
            {
                ModLog.Every("TrollTaming.Tag:110", 2d, $"TrollTaming.Tag: returns {tagResult} (line 110)");
            }

            return tagResult;
        }
    }

    public static bool Install()
    {
        KyPrefabs.WhenVanillaAvailable(AddTameable);
        ModLog.Verbose("TrollTaming: waiting for vanilla prefabs to make '" + TrollPrefab + "' tameable");
        return true;
    }

    private static void AddTameable()
    {
        if (_tameableDone)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.AddTameable:127", 2d))
                {
                    ModLog.Every("TrollTaming.AddTameable:127", 2d,
                        $"TrollTaming.AddTameable: returns (line 127) (tick {Environment.TickCount})");
                }

                return;
            }
        }

        _tameableDone = true;
        GameObject troll = KyPrefabs.Get(TrollPrefab);
        GameObject donorGo = KyPrefabs.Get(DonorPrefab);
        Tameable donor = donorGo != null ? donorGo.GetComponent<Tameable>() : null;
        ModLog.Verbose("TrollTaming: prefabs troll " + (troll != null) + ", donor " + DonorPrefab + " " +
                       (donorGo != null) + " (Tameable " + (donor != null) + ")");
        if (troll == null)
        {
            ModLog.Error("TrollTaming: prefab '" + TrollPrefab + "' not found - no troll taming");
            return;
        }

        Tameable t = troll.GetComponent<Tameable>();
        bool existed = t != null;
        if (t == null)
        {
            t = troll.AddComponent<Tameable>();
        }

        if (donor != null)
        {
            // D-043: troll sounds only - the wolf's visual effects stay, its sounds (sfx_*) go, the troll's own idle
            // growl is added D-044: nothing of the wolf at all (its "fx_" prefabs carried the sounds too): the tamed
            // moment = the
            // troll's idle growl only;
            // follow / stay / pet / taming progress = no effect, the game's text message is enough (user)
            EffectList growl = troll.GetComponent<BaseAI>() != null ? troll.GetComponent<BaseAI>().m_idleSound : null;
            t.m_tamedEffect = TrollSounds(null, growl, "tamed");
            t.m_sootheEffect = new EffectList();
            t.m_petEffect = new EffectList();
            t.m_unSummonEffect = new EffectList();
        }
        else
        {
            ModLog.Warn("TrollTaming: no " + DonorPrefab + " Tameable to copy effects from - empty effects");
            t.m_tamedEffect = new EffectList();
            t.m_sootheEffect = new EffectList();
            t.m_petEffect = new EffectList();
            t.m_unSummonEffect = new EffectList();
        }

        t.m_tamingTime = ModSettings.TameSeconds.Value;
        t.m_commandable = true;
        t.m_startsTamed = false;
        t.m_fedDuration = 0f;
        ModLog.Info("TrollTaming: " + TrollPrefab + " tameable (component " + (existed ? "existed" : "added") +
                    ", taming " + t.m_tamingTime + " s, commandable " + t.m_commandable +
                    ", effects: troll growl when tamed, nothing on follow / stay / pet)");
        ModLog.Check("TrollTaming: troll taming time", t.m_tamingTime, ModSettings.TameSeconds.Value, 0.001, "s");
    }

    /// The donor's effects without its sounds (prefab names starting with "sfx"), plus the troll's growl. Expected
    /// outcome: a new list.
    private static EffectList TrollSounds(EffectList donor, EffectList growl, string what)
    {
        var list = new List<EffectList.EffectData>();
        int dropped = 0, added = 0;
        if (donor != null && donor.m_effectPrefabs != null)
        {
            foreach (EffectList.EffectData e in donor.m_effectPrefabs)
            {
                if (e == null || e.m_prefab == null)
                {
                    continue;
                }

                if (e.m_prefab.name.StartsWith("sfx", StringComparison.OrdinalIgnoreCase))
                {
                    dropped++;
                    continue;
                }

                list.Add(e);
            }
        }

        if (growl != null && growl.m_effectPrefabs != null)
        {
            foreach (EffectList.EffectData e in growl.m_effectPrefabs)
            {
                if (e != null && e.m_prefab != null)
                {
                    list.Add(e);
                    added++;
                }
            }
        }

        ModLog.Verbose("TrollTaming: " + what + " effect: " + list.Count + " part(s), wolf sounds removed " + dropped +
                       ", troll growl parts " + added);
        if (growl != null)
        {
            ModLog.CheckRange("TrollTaming: troll growl parts in the " + what + " effect", added, 1, 100, "");
        }

        {
            var trollSounds = new EffectList { m_effectPrefabs = list.ToArray() };
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.TrollSounds:222", 2d))
            {
                ModLog.Every("TrollTaming.TrollSounds:222", 2d,
                    $"TrollTaming.TrollSounds: returns {trollSounds} (line 222)");
            }

            return trollSounds;
        }
    }

    /// The troll's prefab is Troll (not Troll_Summoned or other mods' trolls).
    public static bool IsTroll(Component c)
    {
        if (c == null)
        {
            {
                bool isTroll = c != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.IsTroll:230", 2d))
                {
                    ModLog.Every("TrollTaming.IsTroll:230", 2d,
                        $"TrollTaming.IsTroll: returns {isTroll} (line 230)");
                }

                return isTroll;
            }
        }

        // Performance (user 2026-11-10, fps goal): Utils.GetPrefabName builds a new string on every call, and this
        // question is asked for every tamed character in several per-physics-step patches (speed, swimming, lava,
        // damage modifiers) and for every creature in the AI patches. An object's prefab never changes, so the answer
        // is remembered per GameObject (instance ids are not handed out twice in a session; the table is emptied at
        // TrollCacheLimit entries anyway)
        int id = c.gameObject.GetInstanceID();
        bool troll;
        if (!TrollById.TryGetValue(id, out troll))
        {
            if (TrollById.Count >= TrollCacheLimit)
            {
                ModLog.Verbose("TrollTaming: the is-a-troll table reached " + TrollById.Count +
                               " objects - emptied, it fills again as creatures are asked about");
                TrollById.Clear();
            }

            troll = Utils.GetPrefabName(c.gameObject) == TrollPrefab;
            TrollById[id] = troll;
        }

        {
            bool isTrollResult = troll;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.IsTroll:250", 2d))
            {
                ModLog.Every("TrollTaming.IsTroll:250", 2d, $"TrollTaming.IsTroll: returns {isTrollResult} (line 250)");
            }

            return isTrollResult;
        }
    }

    /// D-066 (TEST-029: Mouse 4 / Go farm right after E-follow - "got a follow order" again at once): the game keeps
    /// the follow order in the ZDO too (s_follow, the player's name) and puts it back; clearing it means clearing both.
    /// Owner of the ZDO only.
    public static void StopFollow(MonsterAI ai)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.StopFollow", 2d))
        {
            ModLog.Every("TrollTaming.StopFollow", 2d, $"TrollTaming.StopFollow(ai={ai})");
        }

        if (ai == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.StopFollow:263", 2d))
                {
                    ModLog.Every("TrollTaming.StopFollow:263", 2d,
                        $"TrollTaming.StopFollow: returns (line 263) - inputs (ai={ai})");
                }

                return;
            }
        }

        ai.SetFollowTarget(null);
        ZNetView view = ai.GetComponent<ZNetView>();
        if (view != null && view.IsValid() && view.IsOwner())
        {
            view.GetZDO().Set(ZDOVars.s_follow, "");
        }
    }

    /// The character's ZDO (null when not networked yet).
    public static ZDO Zdo(Character c)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Zdo", 2d))
        {
            ModLog.Every("TrollTaming.Zdo", 2d, $"TrollTaming.Zdo(c={c})");
        }

        ZNetView nview = c != null ? CharView(c) : null;
        {
            ZDO zdoResult = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Zdo:279", 2d))
            {
                ModLog.Every("TrollTaming.Zdo:279", 2d, $"TrollTaming.Zdo: returns {zdoResult} (line 279)");
            }

            return zdoResult;
        }
    }

    /// Player id of the troll's owner (0 = none).
    public static long Owner(Character troll)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Owner", 2d))
        {
            ModLog.Every("TrollTaming.Owner", 2d, $"TrollTaming.Owner(troll={troll})");
        }

        ZDO zdo = Zdo(troll);
        {
            long ownerResult = zdo != null ? zdo.GetLong(OwnerKey) : 0L;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Owner:287", 2d))
            {
                ModLog.Every("TrollTaming.Owner:287", 2d, $"TrollTaming.Owner: returns {ownerResult} (line 287)");
            }

            return ownerResult;
        }
    }

    /// Expected outcome: the troll's ZDO names the player as owner (returns that check).
    public static bool SetOwner(Character troll, Player player)
    {
        ZDO zdo = Zdo(troll);
        if (zdo == null || player == null)
        {
            ModLog.Warn(
                "TrollTaming: cannot set the owner (zdo " + (zdo != null) + ", player " + (player != null) + ")");
            {
                bool setOwner = zdo != null && player != null;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.SetOwner:298", 2d))
                {
                    ModLog.Every("TrollTaming.SetOwner:298", 2d,
                        $"TrollTaming.SetOwner: returns {setOwner} (line 298)");
                }

                return setOwner;
            }
        }

        zdo.Set(OwnerKey, player.GetPlayerID());
        zdo.Set(OwnerNameKey, player.GetPlayerName());
        ModLog.Verbose("TrollTaming: " + Tag(troll) + " owner = " + player.GetPlayerName() + " (" +
                       player.GetPlayerID() + ")");
        {
            bool result = zdo.GetLong(OwnerKey) == player.GetPlayerID();
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.SetOwner:305", 2d))
            {
                ModLog.Every("TrollTaming.SetOwner:305", 2d,
                    $"TrollTaming.SetOwner: returns {result} (line 305)");
            }

            return result;
        }
    }

    /// The player wears the slippers (any player: VisEquipment carries the synced utility hash).
    public static bool Wears(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Wears", 2d))
        {
            ModLog.Every("TrollTaming.Wears", 2d, $"TrollTaming.Wears(p={p})");
        }

        bool ready = p != null && SlipperItem.Hash != 0 && ModSettings.On;
        if (!ready)
        {
            {
                bool wearsResult = ready;
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Wears:315", 2d))
                {
                    ModLog.Every("TrollTaming.Wears:315", 2d, $"TrollTaming.Wears: returns {wearsResult} (line 315)");
                }

                return wearsResult;
            }
        }

        VisEquipment vis = p.GetComponent<VisEquipment>();
        {
            bool wearsValue = vis != null && UtilityHash(vis) == SlipperItem.Hash;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.Wears:319", 2d))
            {
                ModLog.Every("TrollTaming.Wears:319", 2d, $"TrollTaming.Wears: returns {wearsValue} (line 319)");
            }

            return wearsValue;
        }
    }

    /// Nearest slipper wearer to pos (any distance; null if none) and its distance in metres (-1 if none).
    public static Player NearestWearer(Vector3 pos, out float distance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.NearestWearer", 2d))
        {
            ModLog.Every("TrollTaming.NearestWearer", 2d, $"TrollTaming.NearestWearer(pos={pos})");
        }

        Player best = null;
        distance = -1f;
        foreach (Player p in Player.GetAllPlayers())
        {
            if (p == null || p.IsDead() || !Wears(p))
            {
                continue;
            }

            float d = Vector3.Distance(pos, p.transform.position);
            if (best == null || d < distance)
            {
                best = p;
                distance = d;
            }
        }

        {
            Player nearestWearer = best;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.NearestWearer:343", 2d))
            {
                ModLog.Every("TrollTaming.NearestWearer:343", 2d,
                    $"TrollTaming.NearestWearer: returns {nearestWearer} (line 343)");
            }

            return nearestWearer;
        }
    }

    /// D-076: how many of the player's own tamed trolls are loaded within range metres of the player.
    public static int OwnTrollCount(Player p, float range)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTrollCount", 2d))
        {
            ModLog.Every("TrollTaming.OwnTrollCount", 2d, $"TrollTaming.OwnTrollCount(p={p}, range={range})");
        }

        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTrollCount:352", 2d))
                {
                    ModLog.Every("TrollTaming.OwnTrollCount:352", 2d,
                        $"TrollTaming.OwnTrollCount: returns 0 (line 352) - inputs (p={p}, range={range})");
                }

                return 0;
            }
        }

        long id = p.GetPlayerID();
        int n = 0;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsDead() && c.IsTamed() && IsTroll(c) && Owner(c) == id &&
                Vector3.Distance(p.transform.position, c.transform.position) <= range)
            {
                n++;
            }
        }

        {
            int ownTrollCount = n;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTrollCount:366", 2d))
            {
                ModLog.Every("TrollTaming.OwnTrollCount:366", 2d,
                    $"TrollTaming.OwnTrollCount: returns {ownTrollCount} (line 366)");
            }

            return ownTrollCount;
        }
    }

    /// D-076: own tamed trolls a wearer may have: 1, or CostumeItems.SetTrollLimit (5) while the set effect "Steve The
    /// Troll" is on.
    public static int TrollLimit(Player p)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.TrollLimit", 2d))
        {
            ModLog.Every("TrollTaming.TrollLimit", 2d, $"TrollTaming.TrollLimit(p={p})");
        }

        int h = CostumeItems.SetEffectHash;
        return p != null && h != 0 && p.GetSEMan() != null && p.GetSEMan().HaveStatusEffect(h)
            ? CostumeItems.SetTrollLimit
            : 1;
    }

    /// The player's own tamed troll among the loaded characters, nearest to the player (null if none loaded); distance
    /// in metres (-1).
    public static Character OwnTroll(Player p, out float distance)
    {
        if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTroll", 2d))
        {
            ModLog.Every("TrollTaming.OwnTroll", 2d, $"TrollTaming.OwnTroll(p={p})");
        }

        Character best = null;
        distance = -1f;
        if (p == null)
        {
            {
                if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTroll:387", 2d))
                {
                    ModLog.Every("TrollTaming.OwnTroll:387", 2d,
                        $"TrollTaming.OwnTroll: returns null (line 387) - inputs (p={p})");
                }

                return null;
            }
        }

        long id = p.GetPlayerID();
        Trolls.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c != null && !c.IsDead() && c.IsTamed() && IsTroll(c) && Owner(c) == id)
            {
                Trolls.Add(c);
            }
        }

        foreach (Character c in Trolls)
        {
            float d = Vector3.Distance(p.transform.position, c.transform.position);
            if (best == null || d < distance)
            {
                best = c;
                distance = d;
            }
        }

        {
            Character ownTroll = best;
            if (RuleLog.IsOn() && ModLog.IsDue("TrollTaming.OwnTroll:410", 2d))
            {
                ModLog.Every("TrollTaming.OwnTroll:410", 2d,
                    $"TrollTaming.OwnTroll: returns {ownTroll} (line 410)");
            }

            return ownTroll;
        }
    }
}
