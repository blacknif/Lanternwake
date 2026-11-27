// Lanternwake - WorldFonts
// The font for every text in the world (signs, price tags, the shopkeeper's lines, name tags): TT Trailers, the same
// family as the menus and HUD, instead of TextMeshPro's plain default. Lanternwake → UI → Make World Text Fonts makes
// the two font assets in Assets/Resources/Fonts once; texts switch to them by themselves when they start.
// (TT Trailers is a trial licence: fine for development, swap or buy before any public build — see the handover.)
using TMPro;
using UnityEngine;

public static class WorldFonts
{
    public const string BoldPath = "Fonts/LW World Bold SDF";         // under Assets/Resources
    public const string DemiBoldPath = "Fonts/LW World DemiBold SDF";

    private static TMP_FontAsset bold, demiBold;

    public static TMP_FontAsset Bold => bold != null ? bold : bold = Resources.Load<TMP_FontAsset>(BoldPath);
    public static TMP_FontAsset DemiBold => demiBold != null ? demiBold : demiBold = Resources.Load<TMP_FontAsset>(DemiBoldPath);

    /// <summary>Puts a world text on our font (Bold for signs and tags, DemiBold for longer lines). Does nothing if the
    /// font assets haven't been made yet, so texts just keep the default font.</summary>
    public static void Use(TMP_Text text, bool useBold = true)
    {
        if (text == null) return;
        TMP_FontAsset font = useBold ? Bold : DemiBold;
        if (font != null && text.font != font) text.font = font;
    }
}
