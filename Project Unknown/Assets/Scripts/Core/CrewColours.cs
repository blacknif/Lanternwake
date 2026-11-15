// Lanternwake - CrewColours
// The four crew colours in one place: coat/beret tint, name-tag colour and main-menu swatch for each slot.
// Slot 0 = Default: the Keeper exactly as designed in VRoid (no tint), with a cream name tag.
using UnityEngine;

public static class CrewColours
{
    public const int Count = 4;
    public const int Default = 0;

    public static readonly string[] Names = { "Default", "Yellow", "Green", "Red" };

    // Coat + beret tint. Index 0 is never used for tinting (Default keeps the Keeper's own colours).
    // Yellow is the game's lantern amber.
    public static readonly Color[] Tint = { Color.white, Hex(0xF5A623), Hex(0x5FBF6A), Hex(0xE0503F) };

    // Name-tag text colour. Default = cream (#F4EFE4), the UI's text colour.
    public static readonly Color[] Tag = { Hex(0xF4EFE4), Hex(0xF5A623), Hex(0x5FBF6A), Hex(0xE0503F) };

    // Main-menu swatch. Default shows the Keeper's own blue jacket.
    public static readonly Color[] Swatch = { Hex(0x2A7FBB), Hex(0xF5A623), Hex(0x5FBF6A), Hex(0xE0503F) };

    /// <summary>A safe slot number: anything unknown (e.g. -1 = not decided yet) counts as Default.</summary>
    public static int Clamp(int slot) => slot >= 0 && slot < Count ? slot : Default;

    private static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
}
