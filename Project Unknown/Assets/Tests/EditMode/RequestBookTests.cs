// Lanternwake - RequestBookTests
// EditMode tests for the shopkeeper's order rules (RequestBook). Run: Window → General → Test Runner → EditMode → Run All.
using System.Collections.Generic;
using NUnit.Framework;

public class RequestBookTests
{
    private static List<RequestPoolEntry> Pool() => new List<RequestPoolEntry>
    {
        new RequestPoolEntry("GlassFloat", 2), new RequestPoolEntry("Bottle", 2),
        new RequestPoolEntry("PearlClam", 2), new RequestPoolEntry("Compass", 1),
    };

    [Test]
    public void Generate_ReturnsRequestedCountWithoutDuplicateItems()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            List<Request> open = RequestBook.Generate(seed, 2, Pool(), 10);
            Assert.AreEqual(2, open.Count);
            Assert.AreNotEqual(open[0].ItemId, open[1].ItemId);
        }
    }

    [Test]
    public void Generate_RespectsMaxCount()
    {
        var pool = new List<RequestPoolEntry> { new RequestPoolEntry("Compass", 1) };
        for (int seed = 0; seed < 20; seed++)
            Assert.AreEqual(1, RequestBook.Generate(seed, 2, pool, 10)[0].Count);
        foreach (Request r in RequestBook.Generate(3, 4, Pool(), 10))
            Assert.That(r.Count, Is.InRange(1, 2));
    }

    [Test]
    public void Generate_SameSeedSameResult()
    {
        List<Request> a = RequestBook.Generate(42, 2, Pool(), 10), b = RequestBook.Generate(42, 2, Pool(), 10);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].ItemId, b[i].ItemId);
            Assert.AreEqual(a[i].Count, b[i].Count);
        }
    }

    [Test]
    public void Generate_NeverMoreThanThePool()
    {
        Assert.AreEqual(4, RequestBook.Generate(1, 9, Pool(), 10).Count);
    }

    [Test]
    public void Fulfil_PaysBonusAndCompletes()
    {
        var open = new List<Request> { new Request { ItemId = "GlassFloat", Count = 2, Bonus = 10 } };
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "GlassFloat", "GlassFloat" }));
        Assert.IsTrue(open[0].Done);
        Assert.IsTrue(RequestBook.AllDone(open));
    }

    [Test]
    public void Fulfil_PartialDoesNotPayButKeepsProgress()
    {
        var open = new List<Request> { new Request { ItemId = "GlassFloat", Count = 2, Bonus = 10 } };
        Assert.AreEqual(0, RequestBook.Fulfil(open, new[] { "GlassFloat" }));
        Assert.AreEqual(1, open[0].Progress);
        Assert.IsFalse(RequestBook.AllDone(open));
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "GlassFloat" }));   // a later sale finishes it
    }

    [Test]
    public void Fulfil_DonePaysOnceAndExtrasCountForNothing()
    {
        var open = new List<Request> { new Request { ItemId = "Compass", Count = 1, Bonus = 10 } };
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "Compass", "Compass", "Bottle" }));
        Assert.AreEqual(0, RequestBook.Fulfil(open, new[] { "Compass" }));
        Assert.AreEqual(1, open[0].Progress);
    }
}
