// Lanternwake - Ocean
// The one ocean in the scene: runs the wave clock, sends the waves to the ocean shader, and answers "how high is the water here?".
using FishNet.Managing;
using UnityEngine;

[ExecuteAlways]               // also runs in edit mode, so the ocean shows its waves while you build the level
[DefaultExecutionOrder(-100)] // update the waves before boats and floating items read them this frame
public class Ocean : MonoBehaviour
{
    public static Ocean Instance { get; private set; }

    [SerializeField] private WaveSettings settings;

    [Header("Distance fade (shader only)")]
    [Tooltip("A wave starts to flatten this many wavelengths away from the camera. Far ocean vertices are too far apart to draw short waves without shimmering.")]
    [SerializeField, Min(0.5f)] private float waveFadeStart = 4f;
    [Tooltip("...and is completely flat by this many wavelengths.")]
    [SerializeField, Min(1f)] private float waveFadeEnd = 8f;

    [Header("Network wave clock")]
    [Tooltip("If this PC's wave clock is further than this from the host's (seconds), jump straight to it instead of easing.")]
    [SerializeField, Min(0.05f)] private float clockSnapSeconds = 0.5f;
    [Tooltip("How quickly small clock differences are eased away (per second). Higher = corrects faster but can look less smooth.")]
    [SerializeField, Min(0.1f)] private float clockCorrectionRate = 2f;

    [Header("Debug (Scene view, Gizmos on)")]
    [Tooltip("Draws the wave surface as a wire grid around this object, to check the maths against what the shader shows.")]
    [SerializeField] private bool drawDebugGrid = false;
    [SerializeField, Min(2f)] private float debugGridSize = 40f;
    [SerializeField, Min(0.25f)] private float debugGridSpacing = 1f;

    // Shader global names, looked up once (must match LanternwakeWaves.hlsl).
    private static readonly int WaveAId = Shader.PropertyToID("_LW_WaveA");
    private static readonly int WaveBId = Shader.PropertyToID("_LW_WaveB");
    private static readonly int WaveCountId = Shader.PropertyToID("_LW_WaveCount");
    private static readonly int SeaLevelId = Shader.PropertyToID("_LW_SeaLevel");
    private static readonly int FadeStartId = Shader.PropertyToID("_LW_WaveFadeStart");
    private static readonly int FadeEndId = Shader.PropertyToID("_LW_WaveFadeEnd");

    private readonly PackedWave[] waves = new PackedWave[WaveSettings.MaxWaves];
    private readonly Vector4[] shaderA = new Vector4[WaveSettings.MaxWaves];
    private readonly Vector4[] shaderB = new Vector4[WaveSettings.MaxWaves];
    private int waveCount;

    private NetworkManager networkManager;
    private bool clockStarted;
    private bool clockWasNetworked;

    public WaveSettings Settings => settings;
    public bool UsingNetworkClock => clockWasNetworked;
    public double WaveTime { get; private set; }
    public float SeaLevel => settings != null ? settings.seaLevel : 0f;

    private void OnEnable()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Ocean] There is more than one Ocean in the scene; only the first one is used.", this);
            return;
        }
        Instance = this;
        Refresh();
        if (Application.isPlaying && !TryGetComponent(out SeaColours _)) gameObject.AddComponent<SeaColours>();   // the sea's colour per region
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        if (waveFadeEnd <= waveFadeStart) waveFadeEnd = waveFadeStart + 1f;
        if (Instance == this) Refresh(); // see Inspector tweaks straight away
    }

    private void Update()
    {
        if (Instance != this) return;
        // Edit mode: waves frozen at time 0 so the Scene view doesn't flicker.
        WaveTime = Application.isPlaying ? GetWaveClock() : 0.0;
        Refresh(); // re-read the asset every frame so you can tweak waves live in Play mode
    }

    // Every player must see the same crest in the same place, so the waves run on the HOST's clock.
    // FishNet's TimeManager.Tick is this PC's estimate of the server's tick, so ticks → seconds is the host's time.
    // That estimate can nudge up or down a little as FishNet adjusts timing, so instead of copying it raw
    // (the waves would hitch), our clock runs smoothly by itself and is gently steered toward it.
    private double GetWaveClock()
    {
        bool networked = TryGetNetworkTime(out double target);
        if (!networked) target = Time.timeAsDouble; // no session (e.g. Game scene played on its own): local clock

        double clock = WaveTime + Time.unscaledDeltaTime;
        double error = target - clock;

        // First frame, switching between local and network time, or far off (e.g. just joined): jump to it.
        if (!clockStarted || networked != clockWasNetworked || System.Math.Abs(error) > clockSnapSeconds)
        {
            if (networked && !clockWasNetworked)
                Debug.Log($"[Ocean] Waves now follow the host's clock ({target:F1} s).");
            clock = target;
        }
        else
            clock += error * Mathf.Clamp01(clockCorrectionRate * Time.unscaledDeltaTime);

        clockStarted = true;
        clockWasNetworked = networked;
        return clock;
    }

    private bool TryGetNetworkTime(out double seconds)
    {
        seconds = 0.0;
        // Look the NetworkManager up directly: InstanceFinder logs a message every time it finds none.
        if (networkManager == null && NetworkManager.Instances.Count > 0)
            networkManager = NetworkManager.Instances[0];
        if (networkManager == null || !(networkManager.IsServerStarted || networkManager.IsClientStarted))
            return false;

        var time = networkManager.TimeManager;
        // Whole ticks plus how far we are into the next one, so the clock moves every frame, not only on ticks.
        seconds = time.TicksToTime(time.Tick) + time.GetTickElapsedAsDouble();
        return true;
    }

    private void Refresh()
    {
        waveCount = settings != null ? settings.Pack(waves, WaveTime) : 0;
        PushToShader();
    }

    // Sends the same packed numbers WaveMath uses to the shader, so the GPU surface and the CPU heights match.
    private void PushToShader()
    {
        for (int i = 0; i < WaveSettings.MaxWaves; i++)
        {
            PackedWave w = waves[i];
            bool used = i < waveCount;
            shaderA[i] = used ? new Vector4(w.dirX, w.dirZ, w.k, w.height) : new Vector4(1f, 0f, 1f, 0f);
            shaderB[i] = used ? new Vector4(w.side, w.phase, 0f, 0f) : Vector4.zero;
        }
        Shader.SetGlobalVectorArray(WaveAId, shaderA);
        Shader.SetGlobalVectorArray(WaveBId, shaderB);
        Shader.SetGlobalFloat(WaveCountId, waveCount);
        Shader.SetGlobalFloat(SeaLevelId, SeaLevel);
        Shader.SetGlobalFloat(FadeStartId, waveFadeStart);
        Shader.SetGlobalFloat(FadeEndId, waveFadeEnd);
    }

    /// <summary>How high the water stands here: the sea with its waves, or a river or lake on an island if that is higher.</summary>
    public float GetHeight(Vector3 worldPos)
    {
        float sea = WaveMath.GetHeight(waves, waveCount, SeaLevel, worldPos.x, worldPos.z);
        return MeshIsland.TryWater(worldPos.x, worldPos.z, out float inland) ? Mathf.Max(sea, inland) : sea;
    }

    public Vector3 GetNormal(Vector3 worldPos) => WaveMath.GetNormal(waves, waveCount, worldPos.x, worldPos.z);

    private void OnDrawGizmos()
    {
        if (!drawDebugGrid || settings == null) return;

        Gizmos.color = new Color(0.31f, 0.76f, 0.71f); // Lanternwake teal
        int lines = Mathf.Min(200, Mathf.CeilToInt(debugGridSize / debugGridSpacing));
        Vector3 centre = transform.position;
        float start = -debugGridSize * 0.5f;

        // Draw the surface where each calm-sea grid point really ends up after the waves move it.
        for (int a = 0; a <= lines; a++)
        {
            Vector3 prevRow = Vector3.zero, prevCol = Vector3.zero;
            for (int b = 0; b <= lines; b++)
            {
                Vector3 row = SurfacePoint(centre.x + start + b * debugGridSpacing, centre.z + start + a * debugGridSpacing);
                Vector3 col = SurfacePoint(centre.x + start + a * debugGridSpacing, centre.z + start + b * debugGridSpacing);
                if (b > 0)
                {
                    Gizmos.DrawLine(prevRow, row);
                    Gizmos.DrawLine(prevCol, col);
                }
                prevRow = row;
                prevCol = col;
            }
        }
    }

    private Vector3 SurfacePoint(float x, float z)
    {
        Vector3 d = WaveMath.GetDisplacement(waves, waveCount, x, z);
        return new Vector3(x + d.x, SeaLevel + d.y, z + d.z);
    }
}
