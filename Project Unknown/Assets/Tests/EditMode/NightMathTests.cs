// Lanternwake - NightMathTests
// EditMode tests for the night rules (NightMath). Run: Window → General → Test Runner → EditMode → Run All.
using NUnit.Framework;

public class NightMathTests
{
    [Test]
    public void Factor_IsZeroByDay()
    {
        Assert.AreEqual(0f, NightMath.Factor(12f));
        Assert.AreEqual(0f, NightMath.Factor(6f));
        Assert.AreEqual(0f, NightMath.Factor(17.9f));
    }

    [Test]
    public void Factor_IsOneAtNight()
    {
        Assert.AreEqual(1f, NightMath.Factor(22f));
        Assert.AreEqual(1f, NightMath.Factor(2f));
        Assert.AreEqual(1f, NightMath.Factor(20f));
        Assert.AreEqual(1f, NightMath.Factor(0f));
    }

    [Test]
    public void Factor_RampsAtDuskAndDawn()
    {
        Assert.AreEqual(0.5f, NightMath.Factor(19f), 1e-4f);
        Assert.AreEqual(0.5f, NightMath.Factor(5.5f), 1e-4f);
    }

    [Test]
    public void Factor_WrapsAround()
    {
        Assert.AreEqual(NightMath.Factor(22f), NightMath.Factor(46f), 1e-4f);
    }

    [Test]
    public void ExtraEels_IsCappedAndZeroByDay()
    {
        Assert.AreEqual(2, NightMath.ExtraEels(1f, 2));
        Assert.AreEqual(0, NightMath.ExtraEels(0f, 2));
        Assert.AreEqual(1, NightMath.ExtraEels(0.5f, 2));
        Assert.AreEqual(2, NightMath.ExtraEels(5f, 2));
        Assert.AreEqual(0, NightMath.ExtraEels(1f, 0));
    }

    [Test]
    public void FogMultiplier_StaysWithinOneToOnePointFive()
    {
        Assert.AreEqual(1f, NightMath.FogMultiplier(0f));
        Assert.AreEqual(1.5f, NightMath.FogMultiplier(1f));
        Assert.AreEqual(1.5f, NightMath.FogMultiplier(3f));
        Assert.AreEqual(1f, NightMath.FogMultiplier(-1f));
    }
}
