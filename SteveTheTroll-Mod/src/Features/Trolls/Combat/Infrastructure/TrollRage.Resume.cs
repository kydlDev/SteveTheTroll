// TrollRage.Resume.cs - D-240 (user 2026-12-11): what the troll did before the rage, and putting it back ...

using KydlCore.Common;
using SteveTheTroll.Features.Trolls.Farming.Infrastructure;
using SteveTheTroll.Features.Trolls.Home.Infrastructure;
using SteveTheTroll.Features.Trolls.Taming.Infrastructure;
using UnityEngine;

namespace SteveTheTroll.Features.Trolls.Combat.Infrastructure;

/// <summary>D-240 (user 2026-12-11): what the troll did before the rage, and putting it back afterwards.</summary>
internal sealed partial class TrollRage
{
    private bool _farmAutoBefore;

    /// D-240: the farming job it had when the rage began (focus item, centre, automatic or ordered).
    private bool _farmBefore;

    private Vector3 _farmCentreBefore;

    private string _farmFocusBefore = "";

    /// D-240: the follow order the troll had when the rage began; put back when it calms down.
    private GameObject _followBefore;

    /// The rage begins: remember the follow order and the farming job the troll has right now.
    private void NoteBefore(Character troll)
    {
        MonsterAI before = troll.GetComponent<MonsterAI>();
        _followBefore = before != null ? before.GetFollowTarget() : null;
        TrollFarmer farm = troll.GetComponent<TrollFarmer>();
        if (farm != null)
        {
            _farmBefore = true;
            _farmAutoBefore = farm.Auto;
            _farmFocusBefore = farm.Focus;
            _farmCentreBefore = farm.Centre;
        }

        ModLog.Verbose("TrollRage.NoteBefore: " + TrollTaming.Tag(this) + " follow " + (_followBefore != null) +
                       ", farming " + _farmBefore + " (focus '" + _farmFocusBefore + "')");
    }

    /// D-240 (user 2026-12-11): after the rage the troll goes on with what it did before - a follow order is put back
    /// (farming, guarding and the walk back resume by themselves: the rage only paused them).
    private void ResumeBefore(MonsterAI ai)
    {
        bool followLost = _followBefore != null && ai != null && ai.GetFollowTarget() == null;
        bool noWork = GetComponent<TrollFarmer>() == null && GetComponent<TrollArrival>() == null;
        bool noFollow = ai != null && ai.GetFollowTarget() == null && !followLost;
        bool farmLost = _farmBefore && noWork && noFollow;
        ModLog.Verbose("TrollRage.ResumeBefore: " + TrollTaming.Tag(this) + " follow before the rage " +
                       (_followBefore != null) + ", lost " + followLost + "; farming before " + _farmBefore +
                       ", lost " + farmLost);
        if (followLost)
        {
            ai.SetFollowTarget(_followBefore);
            TrollFollowTimeout.Touch(GetComponent<Character>());
            ModLog.Info("TrollRage: " + TrollTaming.Tag(this) + " follows again after the rage");
        }

        if (farmLost)
        {
            TrollFarmer farmer = gameObject.AddComponent<TrollFarmer>();
            farmer.Setup(_farmFocusBefore, _farmCentreBefore, _farmAutoBefore);
            ModLog.Info("TrollRage: " + TrollTaming.Tag(this) + " goes back to farming (focus '" +
                        _farmFocusBefore + "') after the rage");
        }
    }
}
