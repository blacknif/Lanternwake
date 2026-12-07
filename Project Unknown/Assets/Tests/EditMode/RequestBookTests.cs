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
        var open = new List<Request> { new Request { ItemId = "GlassFloat", Count = 2, Bonus = 10, Accepted = true } };
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "GlassFloat", "GlassFloat" }));
        Assert.IsTrue(open[0].Done);
        Assert.IsTrue(RequestBook.AllDone(open));
    }

    [Test]
    public void Fulfil_PartialDoesNotPayButKeepsProgress()
    {
        var open = new List<Request> { new Request { ItemId = "GlassFloat", Count = 2, Bonus = 10, Accepted = true } };
        Assert.AreEqual(0, RequestBook.Fulfil(open, new[] { "GlassFloat" }));
        Assert.AreEqual(1, open[0].Progress);
        Assert.IsFalse(RequestBook.AllDone(open));
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "GlassFloat" }));   // a later sale finishes it
    }

    [Test]
    public void Fulfil_DonePaysOnceAndExtrasCountForNothing()
    {
        var open = new List<Request> { new Request { ItemId = "Compass", Count = 1, Bonus = 10, Accepted = true } };
        Assert.AreEqual(10, RequestBook.Fulfil(open, new[] { "Compass", "Compass", "Bottle" }));
        Assert.AreEqual(0, RequestBook.Fulfil(open, new[] { "Compass" }));
        Assert.AreEqual(1, open[0].Progress);
    }

    [Test]
    public void Generate_BonusGrowsWithCount()
    {
        foreach (Request r in RequestBook.Generate(5, 4, Pool(), 25))
            Assert.AreEqual(25 * r.Count, r.Bonus);
    }

    [Test]
    public void Fulfil_IgnoresOrdersNobodyAccepted()
    {
        var open = new List<Request> { new Request { ItemId = "Bottle", Count = 1, Bonus = 10 } };
        Assert.AreEqual(0, RequestBook.Fulfil(open, new[] { "Bottle" }));
        Assert.AreEqual(0, open[0].Progress);
    }

    [Test]
    public void Refill_TopsUpWithoutRepeatingItems()
    {
        var open = new List<Request> { new Request { ItemId = "Compass", Count = 1, Accepted = true } };
        RequestBook.Refill(open, 4, 7, Pool(), 25);
        Assert.AreEqual(4, open.Count);
        var ids = new HashSet<string>();
        foreach (Request r in open) Assert.IsTrue(ids.Add(r.ItemId), "same item twice: " + r.ItemId);
        Assert.AreEqual("Compass", open[0].ItemId);   // what was there stays first
    }

    [Test]
    public void CanAccept_StopsAtTheLimit()
    {
        var open = RequestBook.Generate(1, 4, Pool(), 25);
        Assert.IsTrue(RequestBook.CanAccept(open, 0, 2));
        open[0].Accepted = true;
        open[1].Accepted = true;
        Assert.IsFalse(RequestBook.CanAccept(open, 2, 2));
        Assert.IsFalse(RequestBook.CanAccept(open, 0, 2));   // already taken
        open[1].Progress = open[1].Count;                     // a finished one no longer counts toward the limit
        Assert.IsTrue(RequestBook.CanAccept(open, 2, 2));
    }

    [Test]
    public void DropUntaken_KeepsOnlyUnfinishedAccepted()
    {
        var open = new List<Request>
        {
            new Request { ItemId = "A", Count = 1 },
            new Request { ItemId = "B", Count = 2, Accepted = true, Progress = 1 },
            new Request { ItemId = "C", Count = 1, Accepted = true, Progress = 1 },
        };
        RequestBook.DropUntaken(open);
        Assert.AreEqual(1, open.Count);
        Assert.AreEqual("B", open[0].ItemId);
    }
}
