// Lanternwake - StillWaters
// Real mirror pictures for Mistwood's still water: the Mire, the mirror pool in Keeper's Ring, the lake, wells and troughs
// (BasinWater) when you stand beside one, and the sea along the shore. Once a frame it draws the world a second time, upside down as the water would show it, into a picture half the
// size of the screen (no grass, no shadows, no fog). The water shaders read that picture. Only the water nearest to you gets
// one, only while it is on screen, and never on Low quality. Everywhere else the water mirrors the sky, as it always did.
// Looks only, so nothing here is networked.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[ExecuteAlways, DefaultExecutionOrder(900)]      // after the fog and the underwater view have set their values for this frame
public class StillWaters : MonoBehaviour
{
    [Serializable] public struct Water { public float x0, x1, z0, z1, y; }

    [Tooltip("The still waters on the island's own map (unity_pack.py): the Mire first, then the mirror pool and the lake.")]
    [SerializeField] private Water[] waters = Array.Empty<Water>();
    [Tooltip("How far from the water's edge the mirror still works (m).")]
    [SerializeField, Range(10f, 200f)] private float range = 70f;
    [Tooltip("The same for wells, troughs and the fountain: they are small, so only from close by (m).")]
    [SerializeField, Range(2f, 40f)] private float basinRange = 12f;
    [Tooltip("The size of the mirror picture, compared to the screen.")]
    [SerializeField, Range(0.25f, 1f)] private float size = 0.5f;
    [Tooltip("The number of the simple renderer in PC_RPAsset's Renderer List (Build Mistwood adds it). It has no fog, contact shadows or underwater pass.")]
    [SerializeField] private int rendererNumber = 1;
    [Tooltip("How far the mirror sees (m). Shorter is faster.")]
    [SerializeField, Range(80f, 1200f)] private float sees = 420f;
    [Tooltip("Mirror the shore in the sea too.")]
    [SerializeField] private bool sea = true;

    /// <summary>The camera that draws the mirror picture. InstancedField gives it trees and bushes, but no grass.</summary>
    public static Camera Mirror { get; private set; }
    /// <summary>What the mirror camera can see. (Its own view planes are bent to start at the water, so they can't be asked.)</summary>
    public static Matrix4x4 MirrorView { get; private set; }

    private static readonly int PictureId = Shader.PropertyToID("_PlanarReflectionTexture"), BlendId = Shader.PropertyToID("_PlannerReflectionBlend"), HeightId = Shader.PropertyToID("_MistMirrorHeight"),
        BogId = Shader.PropertyToID("_MistBog"), OriginId = Shader.PropertyToID("_MistOrigin"), UnderId = Shader.PropertyToID("_LW_UnderwaterActive"), FogId = Shader.PropertyToID("_LW_FogAmount");
    private RenderTexture picture;
    private float shown, height = float.NaN;
    private readonly Plane[] view = new Plane[6];
    private readonly System.Collections.Generic.List<Renderer> surfaces = new System.Collections.Generic.List<Renderer>();     // the water itself, which must not hide what it mirrors

    public void Fill(Water[] w, int renderer) { waters = w; rendererNumber = renderer; Tell(); }

    private void OnEnable() => Tell();

    private void OnDisable()
    {
        Shader.SetGlobalFloat(BlendId, 1f);
        if (Mirror != null) { if (Application.isPlaying) Destroy(Mirror.gameObject); else DestroyImmediate(Mirror.gameObject); }
        if (picture != null) { picture.Release(); if (Application.isPlaying) Destroy(picture); else DestroyImmediate(picture); }
        Mirror = null; picture = null; shown = 0f; height = float.NaN;
    }

    // Where the island and the bog are, for the ground and the grass: they turn to peat moss near the bog's water.
    private void Tell()
    {
        Vector3 at = transform.position;
        Shader.SetGlobalVector(OriginId, at);
        if (waters.Length == 0) return;
        Water b = waters[0];
        Shader.SetGlobalVector(BogId, new Vector4((b.x0 + b.x1) * 0.5f, (b.z0 + b.z1) * 0.5f, Mathf.Max(b.x1 - b.x0, b.z1 - b.z0) * 0.5f + 14f, b.y + at.y));
    }

    // Without a picture the water must fall back to the sky, also before anything here has run.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    private static void SkyOnly() => Shader.SetGlobalFloat(BlendId, 1f);

    private void LateUpdate()
    {
        Tell();
        if (!Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam != null) Reflect(cam, Time.deltaTime);
    }

    /// <summary>Draws this frame's mirror picture for a camera, if there is still water near it.</summary>
    public void Reflect(Camera cam, float seconds)
    {
        float want = Nearest(cam);
        // From one water to another: the old picture fades out before the next one fades in, so nothing jumps.
        if (!float.IsNaN(want) && (float.IsNaN(height) || shown <= 0f)) height = want;
        shown = Mathf.MoveTowards(shown, !float.IsNaN(want) && Mathf.Approximately(want, height) ? 1f : 0f, seconds * 4f);
        Shader.SetGlobalFloat(BlendId, 1f - shown);
        if (shown <= 0f) { height = float.NaN; return; }
        if (cam.transform.position.y < height + 0.05f) { shown = 0f; Shader.SetGlobalFloat(BlendId, 1f); return; }
        Shader.SetGlobalFloat(HeightId, height);
        Draw(cam);
    }

    private float Nearest(Camera cam)
    {
        if (GameSettings.Quality == 0) return float.NaN;
        Vector3 eye = cam.transform.position, at = transform.position;
        GeometryUtility.CalculateFrustumPlanes(cam, view);
        float best = range, found = float.NaN;
        foreach (Water w in waters)
        {
            var box = new Bounds(new Vector3((w.x0 + w.x1) * 0.5f, w.y, (w.z0 + w.z1) * 0.5f) + at, new Vector3(w.x1 - w.x0, 0.1f, w.z1 - w.z0));
            if (eye.y < box.center.y + 0.05f || eye.y > box.center.y + 45f) continue;
            float away = Mathf.Sqrt(box.SqrDistance(eye));
            if (away >= best || !GeometryUtility.TestPlanesAABB(view, box)) continue;
            best = away; found = box.center.y;
        }
        // A well or a trough beside you comes first: you are looking into it.
        float close = Mathf.Min(basinRange, best);
        foreach (BasinWater b in BasinWater.All)
        {
            if (b == null || b.Surface == null || eye.y < b.Level + 0.05f || !GeometryUtility.TestPlanesAABB(view, b.Surface.bounds)) continue;
            float away = Mathf.Sqrt(b.Surface.bounds.SqrDistance(eye));
            if (away < close) { close = away; found = b.Level; }
        }
        // The sea: only round the island, and only from low down, where you would see something in it.
        if (sea && float.IsNaN(found) && Mathf.Abs(eye.x - at.x) < 620f && Mathf.Abs(eye.z - at.z) < 620f && eye.y > at.y + 0.3f && eye.y < at.y + 14f) found = at.y;
        return found;
    }

    private void FindSurfaces()
    {
        surfaces.Clear();
        Transform mine = transform.Find("Water");
        if (mine != null) surfaces.AddRange(mine.GetComponentsInChildren<Renderer>(true));
        foreach (OceanSurface s in FindObjectsByType<OceanSurface>()) if (s.TryGetComponent(out Renderer r)) surfaces.Add(r);
    }

    private void Draw(Camera cam)
    {
        int wide = Mathf.Max(8, Mathf.RoundToInt(cam.pixelWidth * size)), high = Mathf.Max(8, Mathf.RoundToInt(cam.pixelHeight * size));
        if (picture == null || picture.width != wide || picture.height != high)
        {
            if (picture != null) { picture.Release(); if (Application.isPlaying) Destroy(picture); else DestroyImmediate(picture); }
            picture = new RenderTexture(wide, high, 24, RenderTextureFormat.DefaultHDR) { name = "Mistwood mirror", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }
        if (Mirror == null)
        {
            var go = new GameObject("Mirror Camera") { hideFlags = HideFlags.HideAndDontSave };
            Mirror = go.AddComponent<Camera>();
            Mirror.enabled = false;         // it only draws when it is asked to
            UniversalAdditionalCameraData extra = Mirror.GetUniversalAdditionalCameraData();
            extra.renderShadows = false; extra.renderPostProcessing = false; extra.requiresColorOption = CameraOverrideOption.Off; extra.requiresDepthOption = CameraOverrideOption.On;
            extra.antialiasing = AntialiasingMode.None; extra.SetRenderer(rendererNumber);
        }
        Mirror.CopyFrom(cam);               // position, lens, sky. The settings above live on the other component and stay
        Mirror.enabled = false; Mirror.targetTexture = picture; Mirror.rect = new Rect(0f, 0f, 1f, 1f); Mirror.useOcclusionCulling = false; Mirror.allowMSAA = false; Mirror.farClipPlane = sees;
        Mirror.cullingMask = cam.cullingMask & ~LayerMask.GetMask("UI", "ViewModel", "Water");

        // The world flipped at the water's surface, and nothing from below it: the near side of the lens is laid along the water.
        var flip = Matrix4x4.identity; flip.m11 = -1f; flip.m13 = 2f * height;
        Mirror.transform.position = flip.MultiplyPoint(cam.transform.position);
        Vector3 ahead = cam.transform.forward, up = cam.transform.up; ahead.y = -ahead.y; up.y = -up.y;
        Mirror.transform.rotation = Quaternion.LookRotation(ahead, -up);
        Mirror.worldToCameraMatrix = cam.worldToCameraMatrix * flip;
        Matrix4x4 lens = Matrix4x4.Perspective(cam.fieldOfView, cam.aspect, cam.nearClipPlane, sees), w = Mirror.worldToCameraMatrix;
        Vector3 on = w.MultiplyPoint(new Vector3(0f, height + 0.01f, 0f)), way = w.MultiplyVector(Vector3.up).normalized;
        Mirror.projectionMatrix = lens;
        Mirror.projectionMatrix = Mirror.CalculateObliqueMatrix(new Vector4(way.x, way.y, way.z, -Vector3.Dot(on, way)));
        MirrorView = lens * w; Mirror.cullingMatrix = MirrorView;

        float under = Shader.GetGlobalFloat(UnderId), fog = Shader.GetGlobalFloat(FogId), detail = QualitySettings.lodBias;
        if (surfaces.Count == 0 || surfaces[0] == null) FindSurfaces();
        try
        {
            foreach (Renderer r in surfaces) if (r != null) r.forceRenderingOff = true;
            foreach (BasinWater b in BasinWater.All) if (b != null && b.Surface != null) b.Surface.forceRenderingOff = true;
            Shader.SetGlobalFloat(UnderId, 0f); Shader.SetGlobalFloat(FogId, 0f);       // the mirrored eye is under water, which would switch the murk on
            Shader.SetGlobalFloat(BlendId, 1f);                                          // no mirror inside the mirror
            QualitySettings.lodBias = detail * 0.5f;
            GL.invertCulling = true;                                                     // flipped, every front is a back
            RenderPipeline.SubmitRenderRequest(Mirror, new UniversalRenderPipeline.SingleCameraRequest { destination = picture });
        }
        finally
        {
            foreach (Renderer r in surfaces) if (r != null) r.forceRenderingOff = false;
            foreach (BasinWater b in BasinWater.All) if (b != null && b.Surface != null) b.Surface.forceRenderingOff = false;
            GL.invertCulling = false; QualitySettings.lodBias = detail;
            Shader.SetGlobalFloat(UnderId, under); Shader.SetGlobalFloat(FogId, fog); Shader.SetGlobalFloat(BlendId, 1f - shown);
        }
        Shader.SetGlobalTexture(PictureId, picture);
    }
}
