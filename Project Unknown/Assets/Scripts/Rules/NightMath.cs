// Lanternwake - NightMath
// How "night" the hour is, and what that does, in plain C# (unit-tested in Assets/Tests/EditMode). Night fades in
// 18:00–20:00, is full 20:00–05:00 and fades out 05:00–06:00. At night the points of interest get a few extra eels
// (CreatureSpawner's Night Extra) and the fog is thicker (FogLayer); kept mild on purpose.
using System;

public static class NightMath
{
    public const float DuskStart = 18f, NightStart = 20f, NightEnd = 5f, DawnEnd = 6f;

    /// <summary>0 by day, 1 at night, in between at dusk and dawn. hour = 0..24.</summary>
    public static float Factor(float hour)
    {
        hour = ((hour % 24f) + 24f) % 24f;
        if (hour >= NightStart || hour < NightEnd) return 1f;
        if (hour >= DuskStart) return (hour - DuskStart) / (NightStart - DuskStart);
        if (hour < DawnEnd) return 1f - (hour - NightEnd) / (DawnEnd - NightEnd);
        return 0f;
    }

    /// <summary>Extra creatures for a spawner that allows up to `cap` at night (0 by day, all of them at full night).</summary>
    public static int ExtraEels(float factor, int cap)
    {
        if (cap <= 0) return 0;
        factor = Math.Max(0f, Math.Min(1f, factor));
        return Math.Min(cap, (int)Math.Round(cap * factor, MidpointRounding.AwayFromZero));
    }

    /// <summary>How much thicker the fog is: 1 by day, up to 1.5 at full night.</summary>
    public static float FogMultiplier(float factor) => 1f + 0.5f * Math.Max(0f, Math.Min(1f, factor));
}
