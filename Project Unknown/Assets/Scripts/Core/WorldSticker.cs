// Lanternwake - WorldSticker
// A label in the world in the HUD's "sticker" look (24 Nov): rounded, a navy outline with a thicker navy base, a cream
// or coloured face, an optional Sea Glass gem, and a few words in TT Trailers. Price tags, the sell sign, name tags and
// the shopkeeper's lines use it. It's a tiny world-space uGUI canvas (in-world signs are uGUI); the rounded shape and
// the gem are drawn in code once, so there's no art to set up. It sizes itself to its text, can turn to face the
// camera, fades, and gives a small pop when its text changes.
// Kept out of the sea fog (8 Dec): the Sea Fog full-screen pass runs after see-through things are drawn and fogs each
// pixel by the depth behind it. A sticker writes no depth, so the fog saw the sky behind a name tag and painted thick
// fog over it (tags vanished in Driftwood's haze and out in the Fog). Every sticker now marks its pixels with stencil
// bit FogStencilBit, and LanternwakeSeaFog.shader skips marked pixels (its renderer feature needs Bind Depth-Stencil).
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorldSticker : MonoBehaviour
{
    public enum Facing { Fixed, Upright, Camera }

    private static readonly Color Navy = new Color32(0x0F, 0x1B, 0x26, 0xFF);
    private const float FontSize = 40f;              // canvas units; the whole sticker is scaled to the height asked for
    private const float Outline = 4f, BaseDepth = 7f, Corner = 24f;
    private static Sprite rounded, gemSprite;

    private Facing facing;
    private CanvasGroup group;
    private RectTransform body;
    private Image face;
    private GameObject gem, speaker;
    private readonly Image[] speakerWaves = new Image[SpeakerIcon.Waves];
    private float speaking;
    private TextMeshProUGUI before, after;
    private float pop = 1f;
    private Vector3 restScale;
    private float sizeScale = 1f;

    /// <summary>Makes a sticker under parent. height = how tall its letters are (m). The sticker's middle sits on the
    /// parent's origin (move it with transform.localPosition).</summary>
    public static WorldSticker Create(Transform parent, string name, float height, Color faceColour, Color textColour,
                                      Facing facing = Facing.Upright)
    {
        var root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var sticker = root.AddComponent<WorldSticker>();
        sticker.Build(height, faceColour, textColour, facing);
        return sticker;
    }

    private void Build(float height, Color faceColour, Color textColour, Facing how)
    {
        facing = how;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        restScale = Vector3.one * (height / FontSize);
        transform.localScale = restScale;
        ((RectTransform)transform).sizeDelta = Vector2.zero;

        // The body: a row (words, gem, words) that grows to fit; the shapes behind it fill it and ignore the row.
        var bodyGo = new GameObject("Body", typeof(RectTransform));
        bodyGo.transform.SetParent(transform, false);
        body = (RectTransform)bodyGo.transform;
        var row = bodyGo.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset((int)(Outline + 16), (int)(Outline + 16), (int)(Outline + 4), (int)(Outline + 4));
        row.spacing = 10f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        var fit = bodyGo.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Shape("Back", Navy, new Vector2(0f, -BaseDepth), Vector2.zero, 1f);                          // outline + base
        face = Shape("Face", faceColour, new Vector2(Outline, Outline), new Vector2(-Outline, -Outline), Corner / (Corner - Outline));

        BuildSpeaker(textColour);
        before = Words("Before", textColour);
        gem = new GameObject("Gem", typeof(RectTransform));
        gem.transform.SetParent(body, false);
        var gemImage = gem.AddComponent<Image>();
        gemImage.sprite = GemSprite;
        gemImage.raycastTarget = false;
        var gemSize = gem.AddComponent<LayoutElement>();
        gemSize.preferredWidth = gemSize.preferredHeight = 34f;
        gem.SetActive(false);
        after = Words("Text", textColour);
        KeepOutOfFog();
    }

    // ============ Kept out of the sea fog (see the top) ============
    public const int FogStencilBit = 64;   // a high bit: uGUI masks use the low ones
    // Drawn after the sea (Ocean_Shallows is see-through, writes no depth and draws at 3002): at the default UI queue
    // (3000) the sea was drawn afterwards and painted over any sticker with water behind it. Walls and hulls in front
    // still hide a sticker, since it still tests depth.
    public const int AfterWaterQueue = 3100;
    private static Material fogProofUi;
    private static readonly Dictionary<Material, Material> fogProofText = new Dictionary<Material, Material>();

    private static void MarkStencil(Material m)
    {
        m.SetFloat("_Stencil", FogStencilBit);
        m.SetFloat("_StencilComp", 8f);        // Always
        m.SetFloat("_StencilOp", 2f);          // Replace
        m.SetFloat("_StencilReadMask", 255f);
        m.SetFloat("_StencilWriteMask", FogStencilBit);
        m.EnableKeyword("UNITY_UI_ALPHACLIP"); // the clear corners of a shape don't mark (no unfogged halo)
        m.renderQueue = AfterWaterQueue;
    }

    private void KeepOutOfFog()
    {
        if (fogProofUi == null)
        {
            fogProofUi = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "Sticker UI (fog-proof)" };
            MarkStencil(fogProofUi);
        }
        foreach (Graphic g in GetComponentsInChildren<Graphic>(true))
        {
            if (g is TMP_Text text)
            {
                Material source = text.fontSharedMaterial;
                if (source == null) continue;
                if (!fogProofText.TryGetValue(source, out Material proof) || proof == null)
                {
                    proof = new Material(source) { name = source.name + " (fog-proof)" };
                    MarkStencil(proof);
                    fogProofText[source] = proof;
                }
                text.fontSharedMaterial = proof;
            }
            else g.material = fogProofUi;
        }
    }

    // The talking speaker, in front of the words (hidden until Speaking > 0): the loudspeaker with its waves on top.
    private void BuildSpeaker(Color colour)
    {
        speaker = new GameObject("Speaker", typeof(RectTransform));
        speaker.transform.SetParent(body, false);
        var size = speaker.AddComponent<LayoutElement>();
        size.preferredWidth = size.preferredHeight = 40f;
        Layer(speaker.transform, "Body", SpeakerIcon.BodySprite, colour);
        for (int i = 0; i < SpeakerIcon.Waves; i++) speakerWaves[i] = Layer(speaker.transform, $"Wave{i}", SpeakerIcon.WaveSprite(i), colour);
        speaker.SetActive(false);
    }

    private static Image Layer(Transform parent, string name, Sprite sprite, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>0..1: shows a speaker with pulsing sound waves in front of the words (a crewmate talking).</summary>
    public float Speaking
    {
        get => speaking;
        set
        {
            speaking = value;
            bool show = value > 0.01f;
            if (speaker.activeSelf != show) speaker.SetActive(show);
        }
    }

    private Image Shape(string name, Color colour, Vector2 offsetMin, Vector2 offsetMax, float cornerScale)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(body, false);
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var image = go.AddComponent<Image>();
        image.sprite = Rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = cornerScale;   // the face's corners a little tighter, so the outline stays even
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI Words(string name, Color colour)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(body, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        WorldFonts.Use(text);
        text.fontSize = FontSize;
        text.color = colour;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "";
        go.SetActive(false);
        return text;
    }

    /// <summary>The words (and an optional gem in front of them; words before the gem too, e.g. a place name).</summary>
    public void Set(string text, bool withGem = false, string beforeGem = null)
    {
        bool changed = after.text != (text ?? "") || gem.activeSelf != withGem || before.text != (beforeGem ?? "");
        after.text = text ?? "";
        after.gameObject.SetActive(!string.IsNullOrEmpty(after.text));
        before.text = beforeGem ?? "";
        before.gameObject.SetActive(!string.IsNullOrEmpty(before.text));
        gem.SetActive(withGem);
        if (changed) pop = 0f;
    }

    public void SetColours(Color faceColour, Color textColour)
    {
        face.color = faceColour;
        after.color = before.color = textColour;
        foreach (Image layer in speaker.GetComponentsInChildren<Image>(true)) layer.color = textColour;
    }

    /// <summary>Extra size on top of its own (1 = normal): a crewmate's name tag swells while they talk.</summary>
    public float SizeScale
    {
        get => sizeScale;
        set { sizeScale = value; if (pop >= 1f) transform.localScale = restScale * sizeScale; }
    }

    /// <summary>0 = invisible, 1 = solid (fading name tags, the shopkeeper's line).</summary>
    public float Alpha { get => group.alpha; set => group.alpha = value; }

    private void LateUpdate()
    {
        if (speaker.activeSelf)
            for (int i = 0; i < speakerWaves.Length; i++)
            {
                Color c = speakerWaves[i].color;
                c.a = speaking * SpeakerIcon.Wave(Time.time, i);
                speakerWaves[i].color = c;
            }
        // A small pop when the words change: up a little past full size and back.
        if (pop < 1f)
        {
            pop = Mathf.Min(1f, pop + Time.deltaTime / 0.22f);
            float s = 1f + 0.18f * Mathf.Sin(pop * Mathf.PI) * (1f - pop * 0.5f);
            transform.localScale = restScale * (s * sizeScale);
        }
        if (facing == Facing.Fixed) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        // Readable from the camera: a canvas faces you when its forward points away from you.
        Vector3 away = transform.position - cam.transform.position;
        if (facing == Facing.Upright) away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away);
    }

    // ============ The shapes, drawn once ============
    // A white rounded square, sliced so it stretches to any size with the same round corners (tinted per layer).
    private static Sprite Rounded
    {
        get
        {
            if (rounded != null) return rounded;
            const int size = 64;
            const float r = 24f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Sticker Rounded", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Distance outside the rounded square (negative inside), for a soft one-pixel edge.
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - r), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - r), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - r;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                    SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
            return rounded;
        }
    }

    // The Sea Glass gem, like the HUD's: a teal diamond with a navy edge and a white glint.
    private static Sprite GemSprite
    {
        get
        {
            if (gemSprite != null) return gemSprite;
            const int size = 64;
            Color teal = new Color32(0x4F, 0xC1, 0xB6, 0xFF), glint = Color.white;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Sticker Gem", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f - half) / half, v = (y + 0.5f - half) / half;   // -1..1
                    float d = Mathf.Abs(u) + Mathf.Abs(v);                              // a diamond: 1 at its edge
                    float shape = Mathf.Clamp01((0.98f - d) * half * 0.5f);
                    float inner = Mathf.Clamp01((0.68f - d) * half * 0.5f);              // inside the navy edge
                    Color c = Color.Lerp(Navy, teal, inner);
                    float g = Mathf.Clamp01((0.13f - Vector2.Distance(new Vector2(u, v), new Vector2(-0.2f, 0.22f))) * half * 0.5f);
                    c = Color.Lerp(c, glint, g * inner);
                    c.a = shape;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true, true);
            gemSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return gemSprite;
        }
    }
}
