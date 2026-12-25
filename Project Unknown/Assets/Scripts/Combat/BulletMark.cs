// Lanternwake - BulletMark
// The hole a bullet leaves in wood or stone. It stays 2 minutes, fades over its last seconds, and there are never more than
// 100: the oldest makes room. Every PC flies its own copy of each shot with the same spread, so the crew sees the same marks.
// A mark sits on what was hit, so it rides along with the boat or a door. Looks only, reused from the EffectPool.
using System.Collections.Generic;
using UnityEngine;

public class BulletMark : MonoBehaviour
{
    private const float Seconds = 120f, FadeSeconds = 6f, Width = 0.12f;
    private const int Most = 100;

    private static readonly List<BulletMark> marks = new List<BulletMark>();   // oldest first
    private static readonly int ColourId = Shader.PropertyToID("_BaseColor");
    private static readonly Mesh[] pictures = new Mesh[4];                     // the four pictures on FX_Marks: wood, wood, stone, stone
    private static Material material;
    private static MaterialPropertyBlock fading;

    private MeshRenderer look;
    private MeshFilter shape;
    private float gone;
    private bool faded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => marks.Clear();

    public static void Leave(bool wood, Vector3 at, Vector3 normal, float size, Transform on)
    {
        marks.RemoveAll(m => m == null || !m.gameObject.activeSelf);   // gone with what they were on, or out of time
        if (marks.Count >= Most) { EffectPool.Release(marks[0].gameObject); marks.RemoveAt(0); }

        // Wood splits along its grain, which nearly always runs up and down or along a plank: only a little turned. Stone any way.
        Vector3 up = Mathf.Abs(normal.y) > 0.9f ? (on != null ? on.forward : Vector3.forward) : Vector3.up;
        Quaternion turn = Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0f, 0f, wood ? Random.Range(-10f, 10f) : Random.Range(0f, 360f));
        GameObject go = EffectPool.Get("Bullet Mark", Make, at + normal * 0.004f, turn);
        go.transform.localScale = Vector3.one * (Width * size * Random.Range(0.85f, 1.15f));
        // On something stretched it would be drawn slanted, so it goes on the nearest thing above that isn't.
        while (on != null && !Even(on.lossyScale)) on = on.parent;
        if (on != null) go.transform.SetParent(on, true);

        var mark = go.GetComponent<BulletMark>();
        mark.shape.sharedMesh = Picture((wood ? 0 : 2) + Random.Range(0, 2));
        mark.look.SetPropertyBlock(null);
        mark.faded = false;
        mark.gone = Time.time + Seconds;
        marks.Add(mark);
    }

    private static bool Even(Vector3 s) => Mathf.Abs(s.x - s.y) < 0.01f * Mathf.Abs(s.x) && Mathf.Abs(s.x - s.z) < 0.01f * Mathf.Abs(s.x) && s.x > 0f;

    private void Update()
    {
        float left = gone - Time.time;
        if (left > FadeSeconds) return;
        if (left <= 0f) { if (!faded) { faded = true; EffectPool.Release(gameObject); } return; }
        fading ??= new MaterialPropertyBlock();
        fading.SetColor(ColourId, new Color(1f, 1f, 1f, left / FadeSeconds));
        look.SetPropertyBlock(fading);
    }

    private static GameObject Make()
    {
        var go = new GameObject("Bullet Mark");
        var mark = go.AddComponent<BulletMark>();
        mark.shape = go.AddComponent<MeshFilter>();
        mark.look = go.AddComponent<MeshRenderer>();
        if (material == null) material = Resources.Load<Material>("Effects/BulletMark");
        mark.look.sharedMaterial = material;
        mark.look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // A flat square showing one of the four pictures, facing back along -Z like Unity's own Quad.
    private static Mesh Picture(int i)
    {
        if (pictures[i] != null) return pictures[i];
        float u = i % 2 * 0.5f, v = i < 2 ? 0.5f : 0f;
        var m = new Mesh { name = "Bullet Mark " + i, hideFlags = HideFlags.DontSave };
        m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        m.uv = new[] { new Vector2(u, v), new Vector2(u + 0.5f, v), new Vector2(u, v + 0.5f), new Vector2(u + 0.5f, v + 0.5f) };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        m.tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        return pictures[i] = m;
    }
}
