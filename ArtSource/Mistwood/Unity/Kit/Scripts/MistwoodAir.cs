// Lanternwake - MistwoodAir
// What hangs in Mistwood's air, and how your eyes take it: dust in the sunlight, fireflies after dusk (many more in the Mire),
// golden petals under the two old trees, light shafts between the trees, and eyes that take a moment to get used to a dark
// room or bright daylight. Everything is one small draw call each, made for your own camera, and off while you are indoors
// or away from the island. Looks only, so nothing here is networked.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(800)]
public class MistwoodAir : MonoBehaviour
{
    [Serializable] public struct Tree { public float x, y, z, size; }

    [Tooltip("The trees that drop golden petals, on the island's own map (unity_pack.py).")]
    [SerializeField] private Tree[] golden = Array.Empty<Tree>();
    [Tooltip("The Mire: x, z and how far round it the fireflies are thick (m).")]
    [SerializeField] private Vector3 mire;
    [SerializeField] private Material motes, shafts;
    [Tooltip("How strong the light shafts are. 0 = none.")]
    [SerializeField, Range(0f, 2f)] private float shaftStrength = 0.34f;
    [Tooltip("How much brighter you see indoors and at night once your eyes are used to it (in camera stops). 0 = off.")]
    [SerializeField, Range(0f, 1.5f)] private float eyes = 0.35f;

    private const int Squares = 900;
    private static readonly int BoxId = Shader.PropertyToID("_Box"), MiddleId = Shader.PropertyToID("_Middle"), StrengthId = Shader.PropertyToID("_Strength"), ReachId = Shader.PropertyToID("_Reach"), NightId = Shader.PropertyToID("_MistNight");
    private Mesh cloud, screen;
    private Material dust, flies, sun;
    private Material[] petals = Array.Empty<Material>();
    private Volume volume;
    private VolumeProfile profile;
    private ColorAdjustments colour;
    private float used;

    public void Fill(Tree[] trees, Vector3 bog, Material m, Material s) { golden = trees; mire = bog; motes = m; shafts = s; }

    private void OnEnable()
    {
        if (motes == null || shafts == null) return;
        var dice = new System.Random(5); var at = new Vector3[Squares * 4]; var own = new Vector4[Squares * 4]; var use = new int[Squares * 6];
        for (int i = 0; i < Squares; i++)
        {
            var d = new Vector4((float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble(), (float)dice.NextDouble());
            for (int c = 0; c < 4; c++) { at[i * 4 + c] = new Vector3((c & 1) * 2 - 1, (c >> 1) * 2 - 1, 0f); own[i * 4 + c] = d; }
            int[] order = { 0, 1, 2, 2, 1, 3 };
            for (int k = 0; k < 6; k++) use[i * 6 + k] = i * 4 + order[k];
        }
        cloud = new Mesh { name = "Motes", hideFlags = HideFlags.HideAndDontSave, vertices = at }; cloud.SetUVs(0, own); cloud.triangles = use;
        screen = new Mesh { name = "Whole screen", hideFlags = HideFlags.HideAndDontSave, vertices = new[] { new Vector3(-1, -1), new Vector3(3, -1), new Vector3(-1, 3) }, triangles = new[] { 0, 1, 2 } };
        dust = new Material(motes); flies = new Material(motes); sun = new Material(shafts);
        petals = new Material[golden.Length];
        for (int i = 0; i < petals.Length; i++)
        {
            petals[i] = new Material(motes); Tree t = golden[i];
            petals[i].SetVector(BoxId, new Vector4(t.size * 2.6f, t.size * 1.35f, t.size * 2.6f, 2f));
        }
        profile = ScriptableObject.CreateInstance<VolumeProfile>(); colour = profile.Add<ColorAdjustments>(); colour.postExposure.Override(0f);
        volume = new GameObject("Eyes") { hideFlags = HideFlags.DontSave }.AddComponent<Volume>();
        volume.transform.SetParent(transform, false); volume.isGlobal = true; volume.priority = 50f; volume.sharedProfile = profile; volume.enabled = false;      // below the underwater look (100)
    }

    private void OnDisable()
    {
        foreach (UnityEngine.Object o in new UnityEngine.Object[] { cloud, screen, dust, flies, sun, profile, volume != null ? volume.gameObject : null }) Drop(o);
        foreach (Material m in petals) Drop(m);
        petals = Array.Empty<Material>(); cloud = null;
        static void Drop(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null && cloud != null) Show(cam, Time.deltaTime);
    }

    /// <summary>Draws the air for one camera this frame.</summary>
    public void Show(Camera cam, float seconds)
    {
        Vector3 eye = cam.transform.position, at = eye - transform.position;
        bool here = Mathf.Abs(at.x) < 520f && Mathf.Abs(at.z) < 520f;
        float inside = RoomLoader.Indoors, night = Shader.GetGlobalFloat(NightId);
        Eyes(here ? Mathf.Max(inside, night * 0.6f) : 0f, seconds);
        float out_ = 1f - inside;
        if (!here || out_ < 0.02f) return;

        if (night < 0.9f) Cloud(dust, new Vector4(15f, 7f, 15f, 0f), eye, (1f - night) * out_, cam);
        // By day the Mire keeps a few: it is dim in there. The rest of the island only has them at night.
        float bog = Mathf.InverseLerp(mire.z, mire.z * 0.6f, Vector2.Distance(new Vector2(at.x, at.z), new Vector2(mire.x, mire.y))) * Mathf.InverseLerp(26f, 14f, at.y);
        float many = Mathf.Max(night * 0.16f, bog * Mathf.Lerp(0.14f, 0.55f, night)) * out_;
        if (many > 0.005f) Cloud(flies, new Vector4(46f, 5f, 46f, 1f), eye - Vector3.up * 0.4f, many, cam);
        for (int i = 0; i < petals.Length; i++)
        {
            Vector3 tree = transform.position + new Vector3(golden[i].x, golden[i].y + golden[i].size * 0.66f, golden[i].z);
            if ((tree - eye).sqrMagnitude < 90f * 90f) Cloud(petals[i], petals[i].GetVector(BoxId), tree, 0.32f * out_, cam);
        }

        // Only when you look more or less towards the sun: with it behind you there is nothing to see and no reason to pay for it.
        Light day = RenderSettings.sun; float towards = day != null ? Mathf.InverseLerp(-0.25f, 0.25f, Vector3.Dot(cam.transform.forward, -day.transform.forward)) : 1f;
        float shine = shaftStrength * (1f - night) * out_ * towards;
        if (shine > 0.01f && GameSettings.Quality > 0)
        {
            sun.SetFloat(StrengthId, shine * 0.42f); sun.SetFloat(ReachId, 45f);
            Graphics.RenderMesh(new RenderParams(sun) { camera = cam, worldBounds = new Bounds(eye, Vector3.one * 500f) }, screen, 0, Matrix4x4.identity);
        }
    }

    private void Cloud(Material m, Vector4 box, Vector3 middle, float share, Camera cam)
    {
        m.SetVector(BoxId, box); m.SetVector(MiddleId, new Vector4(middle.x, middle.y, middle.z, share));
        Graphics.RenderMesh(new RenderParams(m) { camera = cam, worldBounds = new Bounds(middle, (Vector3)box * 1.2f) }, cloud, 0, Matrix4x4.identity);
    }

    // Eyes open up slowly in the dark and close quickly in the light: step outside and it is a little too bright for a moment.
    private void Eyes(float dark, float seconds)
    {
        used = Mathf.MoveTowards(used, dark, seconds * (dark > used ? 0.45f : 0.9f));
        if (volume == null) return;
        volume.enabled = used > 0.005f && eyes > 0f;
        colour.postExposure.value = used * eyes;
    }
}
