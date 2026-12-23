// TargetSelectionTests.cs - 2026-12-12 (test quality G14: TargetSelection.cs coverage 62.5 %): the search ORDER of ...

using System;
using System.Collections.Generic;
using KydlCore.Core;
using SteveTheTroll.Features.Trolls.Farming.Domain;

namespace SteveTheTroll.Tests.Unit;

/// <summary>
///     2026-12-12 (test quality G14: TargetSelection.cs coverage 62.5 %): the search ORDER of a farming troll (D-051 /
///     D-058 / D-170) - every range from the smallest, and in each range every goal in the focus order; the first range
///     / goal the finder accepts wins - and the hit's text.
/// </summary>
public class TargetSelectionTests
{
    private static readonly float[] Ranges = { 10f, 30f, 60f };
    private static readonly string[] Goals = { "focus", "log", "tree" };

    [Test]
    public void FirstHit_NothingFound_IsIgnoredWithTheReason()
    {
        OperationResponse<SelectionHit> r = TargetSelection.FirstHit(Ranges, Goals, (_, _) => false);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Status, Is.EqualTo(ResponseStatus.Ignored));
            Assert.That(r.Reason, Is.EqualTo(TargetSelection.NothingFound));
        }
    }

    [Test]
    public void FirstHit_FirstRangeAndGoal_WinsWithoutAskingFurther()
    {
        var asked = new List<string>();
        OperationResponse<SelectionHit> r = TargetSelection.FirstHit(Ranges, Goals, (range, goal) =>
        {
            asked.Add(range + "/" + goal);
            return true;
        });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Value.RangeIndex, Is.EqualTo(0));
            Assert.That(r.Value.GoalIndex, Is.EqualTo(0));
            Assert.That(asked, Is.EqualTo(new[] { "10/focus" }));
        }
    }

    [Test]
    public void FirstHit_AGoalInTheSmallRange_BeatsTheFocusGoalInABiggerRange()
    {
        OperationResponse<SelectionHit> r =
            TargetSelection.FirstHit(Ranges, Goals, (range, goal) => (range <= 10f && goal == "tree") || range > 10f);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.IsSuccess, Is.True);
            Assert.That(r.Value.RangeIndex, Is.EqualTo(0));
            Assert.That(r.Value.GoalIndex, Is.EqualTo(2));
        }
    }

    [Test]
    public void FirstHit_WalksRangesInOrderAndGoalsInOrderInsideARange()
    {
        var asked = new List<string>();
        OperationResponse<SelectionHit> r = TargetSelection.FirstHit(Ranges, Goals, (range, goal) =>
        {
            asked.Add(range + "/" + goal);
            return Math.Abs(range - 30f) < 0.01f && goal == "log";
        });
        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.Value.RangeIndex, Is.EqualTo(1));
            Assert.That(r.Value.GoalIndex, Is.EqualTo(1));
            Assert.That(asked, Is.EqualTo(new[] { "10/focus", "10/log", "10/tree", "30/focus", "30/log" }));
        }
    }

    [Test]
    public void FirstHit_MissingArguments_Fail()
    {
        Assert.That(TargetSelection.FirstHit(null, Goals, (_, _) => true).Status,
            Is.EqualTo(ResponseStatus.Failed));
        Assert.That(TargetSelection.FirstHit(Ranges, (string[])null, (_, _) => true).Status,
            Is.EqualTo(ResponseStatus.Failed));
        Assert.That(TargetSelection.FirstHit(Ranges, Goals, null).Status, Is.EqualTo(ResponseStatus.Failed));
    }

    [Test]
    public void FirstHit_EmptyLists_FindNothing()
    {
        Assert.That(TargetSelection.FirstHit(new float[0], Goals, (_, _) => true).Status,
            Is.EqualTo(ResponseStatus.Ignored));
        Assert.That(TargetSelection.FirstHit(Ranges, new string[0], (_, _) => true).Status,
            Is.EqualTo(ResponseStatus.Ignored));
    }

    [Test]
    public void SelectionHit_ToString_NamesRangeAndGoal()
    {
        Assert.That(new SelectionHit(2, 1).ToString(), Is.EqualTo("range #2, goal #1"));
    }
}
