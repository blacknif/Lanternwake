// Lanternwake - SpeakerIcon
// The "someone's talking" speaker: a loudspeaker and three sound waves, drawn in code once (white, tinted where used),
// so there's no art to set up. The waves are separate pictures of the same size, stacked on the speaker, so each can
// pulse on its own: Wave(t, i) gives every wave's brightness at time t, one after another moving outward.
// Name tags (WorldSticker) and the HUD's who's-talking list use it.
using UnityEngine;

public static class SpeakerIcon
{
    public const int Waves = 3;
    private const int Size = 64;

    private static Texture2D body;
    private static readonly Texture2D[] waves = new Texture2D[Waves];
    private static Sprite bodySprite;
    private static readonly Sprite[] waveSprites = new Sprite[Waves];

    public static Texture2D Body => body != null ? body : body = Draw("Speaker Body", InBody);
    public static Texture2D WaveTexture(int i) => waves[i] != null ? waves[i] : waves[i] = Draw($"Speaker Wave {i}", (u, v) => InWave(u, v, i));
    public static Sprite BodySprite => bodySprite != null ? bodySprite : bodySprite = ToSprite(Body);
    public static Sprite WaveSprite(int i) => waveSprites[i] != null ? waveSprites[i] : waveSprites[i] = ToSprite(WaveTexture(i));

    /// <summary>How bright wave i is at this moment (0.25..1): a pulse rolling outward about twice a second.</summary>
    public static float Wave(float time, int i) => 0.25f + 0.75f * Mathf.Clamp01(Mathf.Sin(time * 8f - i * 1.2f));

    // ============ The shapes (u, v from -1 to 1, speaker facing right) ============
    private static bool InBody(float u, float v)
    {
        if (u >= -0.85f && u <= -0.5f && Mathf.Abs(v) <= 0.24f) return true;           // the box at the back
        if (u < -0.5f || u > -0.12f) return false;                                     // the cone, widening forward
        float half = Mathf.Lerp(0.24f, 0.62f, (u + 0.5f) / 0.38f);
        return Mathf.Abs(v) <= half;
    }

    private static bool InWave(float u, float v, int i)
    {
        float x = u + 0.12f;                                    // arcs round the cone's mouth
        if (x <= 0f) return false;
        float r = Mathf.Sqrt(x * x + v * v), mid = 0.3f + 0.24f * i;
        if (Mathf.Abs(r - mid) > 0.065f) return false;
        return Mathf.Abs(Mathf.Atan2(v, x)) < Mathf.Deg2Rad * (48f - 4f * i);
    }

    // White shape, soft edges (4×4 samples a pixel).
    private static Texture2D Draw(string name, System.Func<float, float, bool> inside)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float u = (x + (sx + 0.5f) / 4f) / Size * 2f - 1f, v = (y + (sy + 0.5f) / 4f) / Size * 2f - 1f;
                        if (inside(u, v)) hits++;
                    }
                px[y * Size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    private static Sprite ToSprite(Texture2D tex) => Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
}
