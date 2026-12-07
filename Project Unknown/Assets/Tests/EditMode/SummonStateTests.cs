// Lanternwake - SummonStateTests
// EditMode tests for summoning Old Snapjaw (SummonState). Run: Window → General → Test Runner → EditMode → Run All.
using System.Collections.Generic;
using NUnit.Framework;

public class SummonStateTests
{
    private static SummonState AllIn()
    {
        var s = new SummonState();
        for (int i = 0; i < SummonState.Pillars; i++) s.Place(i, 3 - i);
        return s;
    }

    [Test]
    public void Place_FillsPillarAndKey()
    {
        var s = new SummonState();
        Assert.IsTrue(s.Place(1, 2));
        Assert.AreEqual(2, s.KeyOnPillar(1));
        Assert.IsTrue(s.IsKeyPlaced(2));
        Assert.AreEqual(1, s.Filled);
    }

    [Test]
    public void Place_RejectsOccupiedPillar()
    {
        var s = new SummonState();
        s.Place(0, 0);
        Assert.IsFalse(s.Place(0, 1));
        Assert.AreEqual(0, s.KeyOnPillar(0));
    }

    [Test]
    public void Place_RejectsAlreadyPlacedKey()
    {
        var s = new SummonState();
        s.Place(0, 0);
        Assert.IsFalse(s.Place(1, 0));
        Assert.AreEqual(-1, s.KeyOnPillar(1));
    }

    [Test]
    public void Place_RejectsOutOfRange()
    {
        var s = new SummonState();
        Assert.IsFalse(s.Place(4, 0));
        Assert.IsFalse(s.Place(0, -1));
    }

    [Test]
    public void AllPlaced_OnlyWhenFourPillarsFilled()
    {
        var s = new SummonState();
        for (int i = 0; i < 3; i++) { s.Place(i, i); Assert.IsFalse(s.AllPlaced); }
        s.Place(3, 3);
        Assert.IsTrue(s.AllPlaced);
    }

    [Test]
    public void TryBeginFight_OnlyOnceWhenAllPlaced()
    {
        var s = new SummonState();
        s.Place(0, 0);
        Assert.IsFalse(s.TryBeginFight());
        s = AllIn();
        Assert.IsTrue(s.TryBeginFight());
        Assert.IsFalse(s.TryBeginFight());
    }

    [Test]
    public void OnFightLost_KeepsPlacementsAndAllowsResummon()
    {
        SummonState s = AllIn();
        s.TryBeginFight();
        s.OnFightLost();
        Assert.IsTrue(s.AllPlaced);
        Assert.IsTrue(s.TryBeginFight());
    }

    [Test]
    public void OnDefeated_StopsEverything()
    {
        SummonState s = AllIn();
        s.TryBeginFight();
        s.OnDefeated();
        Assert.IsTrue(s.Defeated);
        Assert.IsFalse(s.TryBeginFight());
    }

    [Test]
    public void Flags_RoundTrip()
    {
        var s = new SummonState();
        s.Place(0, 2);
        s.Place(3, 1);
        var flags = new List<string>(s.ToFlags());
        SummonState back = SummonState.FromFlags(flags.Contains);
        Assert.AreEqual(2, back.KeyOnPillar(0));
        Assert.AreEqual(1, back.KeyOnPillar(3));
        Assert.AreEqual(-1, back.KeyOnPillar(1));
        Assert.IsFalse(back.Defeated);
        Assert.IsFalse(back.Active);

        s.OnDefeated();
        Assert.IsTrue(SummonState.FromFlags(new List<string>(s.ToFlags()).Contains).Defeated);
    }
}
