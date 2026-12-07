// Lanternwake - RequestBook
// The rules for the shopkeeper's orders ("2 Glass Floats, +10 Sea Glass"), in plain C# with no Unity or networking so
// they can be unit-tested (Assets/Tests/EditMode). ShopRequests (Economy) runs them on the host. Items are their ids
// (ItemData file names), because this assembly can't see the game's own classes.
using System;
using System.Collections.Generic;

/// <summary>An item the shop may ask for, and at most how many at once.</summary>
public sealed class RequestPoolEntry
{
    public string ItemId;
    public int MaxCount;

    public RequestPoolEntry(string itemId, int maxCount) { ItemId = itemId; MaxCount = maxCount; }
}

/// <summary>One order: bring Count of ItemId, Progress so far today, Bonus paid once it's complete.</summary>
public sealed class Request
{
    public string ItemId;
    public int Count;
    public int Progress;
    public int Bonus;

    public bool Done => Progress >= Count;
}

public static class RequestBook
{
    /// <summary>Count orders for different items, each for 1..MaxCount of it. The same seed always gives the same
    /// orders (the host uses the day and how many lots were finished that day).</summary>
    public static List<Request> Generate(int seed, int count, IReadOnlyList<RequestPoolEntry> pool, int bonus)
    {
        var rng = new Random(seed);
        var choices = new List<RequestPoolEntry>();
        var seen = new HashSet<string>();
        foreach (RequestPoolEntry e in pool)
            if (e != null && !string.IsNullOrEmpty(e.ItemId) && e.MaxCount >= 1 && seen.Add(e.ItemId)) choices.Add(e);   // never the same item twice

        // Shuffle (Fisher–Yates), then take the first few.
        for (int i = choices.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (choices[i], choices[j]) = (choices[j], choices[i]);
        }
        var open = new List<Request>();
        for (int i = 0; i < Math.Min(count, choices.Count); i++)
            open.Add(new Request { ItemId = choices[i].ItemId, Count = rng.Next(1, choices[i].MaxCount + 1), Bonus = bonus });
        return open;
    }

    /// <summary>Counts what was just sold against the open orders (each item fills at most one order, extras count for
    /// nothing). Returns the bonus for the orders this sale completed; a half-done order pays nothing yet.</summary>
    public static int Fulfil(IList<Request> open, IEnumerable<string> sold)
    {
        int bonus = 0;
        foreach (string id in sold)
        {
            foreach (Request r in open)
            {
                if (r.Done || r.ItemId != id) continue;
                r.Progress++;
                if (r.Done) bonus += r.Bonus;
                break;
            }
        }
        return bonus;
    }

    /// <summary>True when there are orders and every one is complete (time for new ones).</summary>
    public static bool AllDone(IList<Request> open)
    {
        if (open.Count == 0) return false;
        foreach (Request r in open) if (!r.Done) return false;
        return true;
    }
}
