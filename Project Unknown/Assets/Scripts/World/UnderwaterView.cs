// Lanternwake - UnderwaterView
// Everything that makes being underwater look different. Put it on the Ocean.
// - The full-screen pass (Shaders/LanternwakeUnderwater, a Full Screen Pass Renderer Feature on PC_Renderer) does the
//   tint and murk per pixel, so a camera right at the waterline gets a clean split view. This script feeds it its
//   colours and switches it on whenever the camera is near or under the surface.
// - While the camera is fully under: a soft vignette, and the sea surface drawn from below (Ocean Underside pass).
// Watches whatever camera is drawing (Camera.main: first person now, the helm camera later).
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class UnderwaterView : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Colour the whole view is tinted with underwater.")]
    [SerializeField] private Color tint = new Color(0.55f, 0.85f, 0.85f);
    [Tooltip("The murk you can't see through. Darker = deeper-feeling water.")]
    [SerializeField] private Color murkColour = new Color(0.08f, 0.30f, 0.36f);
    [Tooltip("How thick the murk is. 0.07 = you can see about 25-30 m.")]
    [SerializeField, Min(0f)] private float murkDensity = 0.07f;
    [SerializeField, Range(0f, 1f)] private float vignette = 0.35f;
    [Tooltip("The full-screen pass runs while the camera is lower than this above the waves (m). Above it, it costs nothing.")]
    [SerializeField] private float activeAbove = 1.5f;
    [Tooltip("Assets/Shaders/LanternwakeOceanUnderside (\"Lanternwake/Ocean Underside\"). Drag it in so builds include it.")]
    [SerializeField] private Shader undersideShader;

    public static bool CameraUnderwater { get; private set; }

    private static readonly int ActiveId = Shader.PropertyToID("_LW_UnderwaterActive");
    private static readonly int TintId = Shader.PropertyToID("_LW_UnderwaterTint");
    private static readonly int MurkId = Shader.PropertyToID("_LW_UnderwaterMurk");
    private static readonly int InlandId = Shader.PropertyToID("_LW_InlandWater");
    private static readonly int DensityId = Shader.PropertyToID("_LW_UnderwaterDensity");

    private Volume volume;
    private bool under;
    private Camera underCamera;
    private bool savedPostProcessing;
    private MeshRenderer oceanRenderer;
    private Material undersideMaterial;
    private Material[] oceanMaterials;   // the ocean's own materials, put back when you surface

    private void Awake()
    {
        // Vignette as a URP post-processing volume, built here so there's no extra asset to set up.
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments colour = profile.Add<ColorAdjustments>(true);
        colour.saturation.Override(-15f);
        colour.postExposure.Override(-0.2f);
        Vignette v = profile.Add<Vignette>(true);
        v.intensity.Override(vignette);
        v.color.Override(new Color(0.02f, 0.08f, 0.12f));

        var go = new GameObject("Underwater Volume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.sharedProfile = profile;
        volume.enabled = false;

        // The surface seen from below: an extra pass drawn on the same ocean mesh (see LanternwakeOceanUnderside).
        OceanSurface surface = GetComponentInChildren<OceanSurface>(true);
        if (surface == null) surface = FindAnyObjectByType<OceanSurface>();
        if (surface != null) oceanRenderer = surface.GetComponent<MeshRenderer>();
        Shader underside = undersideShader != null ? undersideShader : Shader.Find("Lanternwake/Ocean Underside");
        if (underside != null) undersideMaterial = new Material(underside);
        else Debug.LogWarning("[UnderwaterView] Ocean Underside shader not found: you won't see the surface from below.");
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        Ocean ocean = Ocean.Instance;
        float above = cam != null && ocean != null
            ? cam.transform.position.y - ocean.GetHeight(cam.transform.position)
            : float.PositiveInfinity;

        // Full-screen pass: on whenever the camera is near or under the surface (it decides per pixel).
        Shader.SetGlobalFloat(ActiveId, above < activeAbove ? 1f : 0f);
        // In a river or lake the surface is higher than the sea, so the pass needs to know that height.
        float inland = 0f;
        bool inLake = cam != null && ocean != null && MeshIsland.TryWater(cam.transform.position.x, cam.transform.position.z, out inland) && inland > ocean.SeaLevel + 0.5f;
        Shader.SetGlobalVector(InlandId, new Vector4(inland, inLake ? 1f : 0f, 0f, 0f));
        Shader.SetGlobalColor(TintId, SeaColours.UnderTint(tint));
        Shader.SetGlobalColor(MurkId, SeaColours.UnderMurk(murkColour));
        Shader.SetGlobalFloat(DensityId, murkDensity);

        // Fully under: vignette + the surface from below.
        bool nowUnder = above < 0f;
        if (under && (!nowUnder || cam != underCamera)) Surface();
        if (nowUnder && !under) Dive(cam);
    }

    private void Dive(Camera cam)
    {
        under = true;
        CameraUnderwater = true;
        underCamera = cam;

        // The player camera has post-processing off normally; switch it on only while underwater so nothing else
        // in the scene starts post-processing above the waves.
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        savedPostProcessing = data.renderPostProcessing;
        data.renderPostProcessing = true;
        volume.enabled = true;

        // One extra material on a one-part mesh = the whole mesh is drawn again with it.
        if (oceanRenderer != null && undersideMaterial != null)
        {
            oceanMaterials = oceanRenderer.sharedMaterials;
            var withUnderside = new Material[oceanMaterials.Length + 1];
            oceanMaterials.CopyTo(withUnderside, 0);
            withUnderside[oceanMaterials.Length] = undersideMaterial;
            oceanRenderer.sharedMaterials = withUnderside;
        }
    }

    private void Surface()
    {
        under = false;
        CameraUnderwater = false;
        if (underCamera != null) underCamera.GetUniversalAdditionalCameraData().renderPostProcessing = savedPostProcessing;
        underCamera = null;
        volume.enabled = false;
        if (oceanRenderer != null && oceanMaterials != null) oceanRenderer.sharedMaterials = oceanMaterials;
        oceanMaterials = null;
    }

    private void OnDisable()
    {
        if (under) Surface();
        Shader.SetGlobalFloat(ActiveId, 0f);
    }
}
