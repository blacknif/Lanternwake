// Lanternwake - RequestBook
// The rules for the shopkeeper's orders ("2 Glass Floats, +50 Sea Glass"), in plain C# with no Unity or networking so
// they can be unit-tested (Assets/Tests/EditMode). ShopRequests (Economy) runs them on the host. Items are their ids
// (ItemData file names), because this assembly can't see the game's own classes.
// Since 8 Dec the board offers a few orders and the crew accepts up to a limit; only accepted orders count what's
// brought in, and the bonus grows with the order's size.
using System;
using System.Collections.Generic;

/// <summary>An item the shop may ask for, and at most how many at once.</summary>
public sealed class RequestPoolEntry
{
    public string ItemId;
    public int MaxCount;

    public RequestPoolEntry(string itemId, int maxCount) { ItemId = itemId; MaxCount = maxCount; }
}

/// <summary>One order: bring Count of ItemId, Progress so far, Bonus paid once it's complete, Accepted by the crew.</summary>
public sealed class Request
{
    public string ItemId;
    public int Count;
    public int Progress;
    public int Bonus;
    public bool Accepted;

    public bool Done => Progress >= Count;
}

public static class RequestBook
{
    /// <summary>Count orders for different items, each for 1..MaxCount of it, paying bonusPerItem for every item asked
    /// (2 asked = twice the bonus). Items in exclude (already on the board) are left out. The same seed always gives the
    /// same orders (the host uses the day and how many refills that day).</summary>
    public static List<Request> Generate(int seed, int count, IReadOnlyList<RequestPoolEntry> pool, int bonusPerItem,
                                         ICollection<string> exclude = null)
    {
        var rng = new Random(seed);
        var choices = new List<RequestPoolEntry>();
        var seen = new HashSet<string>();
        if (exclude != null) foreach (string id in exclude) seen.Add(id);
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
        {
            int n = rng.Next(1, choices[i].MaxCount + 1);
            open.Add(new Request { ItemId = choices[i].ItemId, Count = n, Bonus = bonusPerItem * n });
        }
        return open;
    }

    /// <summary>Tops the board back up to target orders with new ones for items not already on it.</summary>
    public static void Refill(List<Request> open, int target, int seed, IReadOnlyList<RequestPoolEntry> pool, int bonusPerItem)
    {
        if (open.Count >= target) return;
        var onBoard = new List<string>();
        foreach (Request r in open) onBoard.Add(r.ItemId);
        open.AddRange(Generate(seed, target - open.Count, pool, bonusPerItem, onBoard));
    }

    /// <summary>How many orders the crew has taken and not finished yet.</summary>
    public static int AcceptedCount(IList<Request> open)
    {
        int n = 0;
        foreach (Request r in open) if (r.Accepted && !r.Done) n++;
        return n;
    }

    /// <summary>The crew may take this order: it's on offer and they hold fewer than maxAccepted.</summary>
    public static bool CanAccept(IList<Request> open, int index, int maxAccepted) =>
        index >= 0 && index < open.Count && !open[index].Accepted && !open[index].Done && AcceptedCount(open) < maxAccepted;

    /// <summary>Dawn: orders nobody took (and finished ones) go; accepted ones stay until they're done.</summary>
    public static void DropUntaken(List<Request> open) => open.RemoveAll(r => !r.Accepted || r.Done);

    /// <summary>Counts what was just brought in against the accepted orders (each item fills at most one order, extras
    /// count for nothing). Returns the bonus for the orders this completed; a half-done order pays nothing yet.</summary>
    public static int Fulfil(IList<Request> open, IEnumerable<string> sold)
    {
        int bonus = 0;
        foreach (string id in sold)
        {
            foreach (Request r in open)
            {
                if (!r.Accepted || r.Done || r.ItemId != id) continue;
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
