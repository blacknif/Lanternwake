// Lanternwake - MeshIsland
// An island made in Blender instead of Unity Terrain (Mistwood onwards). Knows how high its ground is and what it is made
// of anywhere, so the crew map, the sea sounds and footsteps work the same as on the Shallows' terrains.
using System.Collections.Generic;
using UnityEngine;

public class MeshIsland : MonoBehaviour
{
    [Tooltip("Ground height every 4 m, 257 x 257, from the south-west corner (unity_pack.py).")]
    [SerializeField] private TextAsset heights;
    [Tooltip("What the ground is made of every metre, 1025 x 1025: 0 grass, 1 dirt or beach, 2 rock or cobbles.")]
    [SerializeField] private TextAsset kinds;

    [Tooltip("How high the river and the lake stand, every metre, 1025 x 1025: (height + 5) x 1000, 0 = dry. Only the land has this.")]
    [SerializeField] private TextAsset water;

    private const int Side = 257, Fine = 1025;
    private const float Step = 4f, Half = 512f;

    private static readonly List<MeshIsland> all = new List<MeshIsland>();
    /// <summary>Every Blender-made island in the scene right now.</summary>
    public static IReadOnlyList<MeshIsland> All => all;

    private float[] ground;
    private byte[] made;
    private ushort[] wet;

    public void Fill(TextAsset h, TextAsset k, TextAsset w = null) { heights = h; kinds = k; water = w; }

    private void OnEnable()
    {
        if (heights != null && ground == null)
        {
            ground = new float[Side * Side];
            System.Buffer.BlockCopy(heights.bytes, 0, ground, 0, Mathf.Min(heights.bytes.Length, ground.Length * 4));
        }
        if (kinds != null && made == null) made = kinds.bytes;
        if (water != null && wet == null)
        {
            wet = new ushort[Fine * Fine];
            System.Buffer.BlockCopy(water.bytes, 0, wet, 0, Mathf.Min(water.bytes.Length, wet.Length * 2));
        }
        all.Add(this);
    }

    private void OnDisable() => all.Remove(this);

    /// <summary>The square (world space) this island's data covers.</summary>
    public Rect Area => new Rect(transform.position.x - Half, transform.position.z - Half, Half * 2f, Half * 2f);

    /// <summary>Ground height (world space) under a spot. False outside the island's square.</summary>
    public bool TryHeight(float x, float z, out float height)
    {
        height = 0f;
        float u = (x - transform.position.x + Half) / Step, v = (z - transform.position.z + Half) / Step;
        if (ground == null || u < 0f || v < 0f || u >= Side - 1 || v >= Side - 1) return false;
        int i = (int)u, j = (int)v; u -= i; v -= j;
        float a = Mathf.Lerp(ground[j * Side + i], ground[j * Side + i + 1], u), b = Mathf.Lerp(ground[(j + 1) * Side + i], ground[(j + 1) * Side + i + 1], u);
        height = Mathf.Lerp(a, b, v) + transform.position.y;
        return true;
    }

    /// <summary>The surface of a river or lake here (world space), if there is one. Ocean.GetHeight asks this, so swimming,
    /// breath, splashes and the underwater view all work inland without knowing about it.</summary>
    public static bool TryWater(float x, float z, out float height)
    {
        height = 0f;
        for (int n = 0; n < all.Count; n++)
        {
            MeshIsland isle = all[n];
            if (isle.wet == null) continue;
            float u = x - isle.transform.position.x + Half, v = z - isle.transform.position.z + Half;
            if (u < 0f || v < 0f || u >= Fine - 1 || v >= Fine - 1) continue;
            int i = (int)u, j = (int)v; u -= i; v -= j;
            // Between four corners, counting only the wet ones, so the surface doesn't dive at the bank.
            float sum = 0f, share = 0f;
            for (int c = 0; c < 4; c++)
            {
                ushort w = isle.wet[(j + (c >> 1)) * Fine + i + (c & 1)];
                if (w == 0) continue;
                float s = ((c & 1) == 1 ? u : 1f - u) * (c > 1 ? v : 1f - v) + 0.0001f;
                sum += (w * 0.001f - 5f) * s; share += s;
            }
            if (share < 0.05f) continue;
            height = sum / share + isle.transform.position.y;
            return true;
        }
        return false;
    }

    /// <summary>What the ground is made of at a spot, for footsteps and bullet impacts.</summary>
    public SurfaceKind KindAt(Vector3 at)
    {
        int i = Mathf.RoundToInt(at.x - transform.position.x + Half), j = Mathf.RoundToInt(at.z - transform.position.z + Half);
        if (made == null || i < 0 || j < 0 || i >= Fine || j >= Fine || j * Fine + i >= made.Length) return SurfaceKind.Sand;
        switch (made[j * Fine + i]) { case 0: return SurfaceKind.Grass; case 1: return SurfaceKind.Sand; default: return SurfaceKind.Rock; }
    }
}
