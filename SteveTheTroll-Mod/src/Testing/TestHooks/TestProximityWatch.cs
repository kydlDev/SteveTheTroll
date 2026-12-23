// TestProximityWatch.cs - D-178 (user 2026-11-05 01:29: "the problem with trolls walking into my character ...

using System.Collections.Generic;
using System.Globalization;
using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Contracts;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Testing.TestHooks;

/// <summary>
///     D-178 (user 2026-11-05 01:29: "the problem with trolls walking into my character during testing is back"; fix11
///     depot-full-builds-new: after unloading the troll went back to farming next to the player and TrollHold froze it
///     3 m away): TEST ONLY. Added to the local player by stt.reset; four times a second it logs (warning) every tamed
///     troll that comes within ContactMetres of the player, once per troll per 5 s, and counts them for
///     stt.trollContacts. A troll walking into the player while the player does not look at it logged nothing before.
/// </summary>
internal sealed class TestProximityWatch : MonoBehaviour
{
    private const float LogPause = 5f;
    private const float CheckPause = 0.25f;

    internal const float ContactMetres = 4f;
    private static readonly Dictionary<int, float> LastLog = new();
    private float _next;

    /// Contacts since the last stt.reset.
    internal static int Contacts { get; private set; }

    /// Closest troll distance since the last stt.reset (float.MaxValue = none came near).
    internal static float Closest { get; private set; } = float.MaxValue;

    /// A test that put a troll next to the player on purpose (stt.spawnTrollNear: hold-look, nohit-zone) expects
    /// contacts: they are counted but logged as info, not warnings. Cleared by stt.reset.
    internal static bool Expected { get; set; }

    private void Update()
    {
        if (Time.time < _next)
        {
            return;
        }

        _next = Time.time + CheckPause;
        Vector3 me = transform.position;
        foreach (Character c in Character.GetAllCharacters())
        {
            // T-217 O6 (manual test 00:50:02: 9 false "contact" warnings after the mount): the rider sits ON the ridden
            // troll, that is no contact
            if (c == null || c.IsDead() || !c.IsTamed() || !TrollTaming.IsTroll(c) || TrollRiding.Is(c))
            {
                continue;
            }

            Vector3 d = c.transform.position - me;
            d.y = 0f;
            float m = d.magnitude;
            if (m >= ContactMetres)
            {
                continue;
            }

            Closest = Mathf.Min(Closest, m);
            int id = c.GetInstanceID();
            float last;
            if (LastLog.TryGetValue(id, out last) && Time.time - last < LogPause)
            {
                continue;
            }

            LastLog[id] = Time.time;
            Contacts++;
            string contact = "TestProximityWatch: " + TrollTaming.Tag(c) + " is " + m.ToString("F1", CultureInfo.InvariantCulture) +
                             " m from the player (contact " + Contacts + " since stt.reset) at " +
                             c.transform.position.ToString("F0", CultureInfo.InvariantCulture);
            if (Expected)
            {
                ModLog.Info(contact + " (expected: the test put it there)");
            }
            else
            {
                ModLog.Warn(contact);
            }
        }
    }

    internal static void ResetCounts()
    {
        Expected = false;
        Contacts = 0;
        Closest = float.MaxValue;
        LastLog.Clear();
    }
}
