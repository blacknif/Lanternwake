// Lanternwake - LoadingScreen (FishNet "Making a Loading Screen" pattern, built with UI Toolkit / Panel Renderer).
// One instance, registered with the NetworkManager and kept across scenes. Shown by LoadingScreenSceneProcessor
// while FishNet loads scenes, and by the main menu while Relay is connecting.
// The "sticker" look (24 Nov), no words: a lantern swinging from its ring, its flame flickering, and three dots hopping
// in turn. (The message is still accepted from callers and kept on a hidden label.)
// Must be a ROOT GameObject in the MainMenu scene (DontDestroyOnLoad only works on root objects).
using FishNet;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class LoadingScreen : MonoBehaviour
{
    [SerializeField] private Texture2D background;
    [Tooltip("Seconds for one swing of the lantern, there and back.")]
    [SerializeField, Min(0.5f)] private float swingSeconds = 1.8f;

    private PanelRenderer panelRenderer;
    private int uiVersion;
    private Label messageLabel;
    private VisualElement lantern, flame;
    private readonly VisualElement[] dots = new VisualElement[3];
    private string message = "";

    private void Start()
    {
        if (InstanceFinder.NetworkManager == null) { Debug.LogError("LoadingScreen: no NetworkManager in the scene."); return; }
        if (InstanceFinder.NetworkManager.HasInstance<LoadingScreen>())
        {
            Destroy(gameObject);          // we came back to MainMenu; the original is still alive
            return;
        }
        InstanceFinder.NetworkManager.RegisterInstance(this);
        DontDestroyOnLoad(gameObject);
        HideLoadingScreen();
    }

    private void OnEnable()
    {
        panelRenderer = GetComponent<PanelRenderer>();
        panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    private void OnDisable()
    {
        if (panelRenderer != null) panelRenderer.UnregisterUIReloadCallback(OnUIReload);
    }

    private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
    {
        if (version == uiVersion) return;
        uiVersion = version;
        messageLabel = root.Q<Label>("loading-message");
        lantern = root.Q("lantern");
        flame = root.Q("lantern-flame");
        for (int i = 0; i < dots.Length; i++) dots[i] = root.Q($"dot-{i}");
        if (background != null) root.Q("loading-screen").style.backgroundImage = new StyleBackground(background);
        if (messageLabel != null) messageLabel.text = message;
    }

    private void Update()
    {
        float t = Time.unscaledTime;   // keeps moving while a scene loads, whatever the time scale
        if (lantern != null)
        {
            // A gentle pendulum from the ring at the top (transform-origin in Lanternwake.uss).
            lantern.style.rotate = new Rotate(Angle.Degrees(12f * Mathf.Sin(t * Mathf.PI * 2f / swingSeconds)));
        }
        if (flame != null)
        {
            float flicker = 0.9f + 0.1f * Mathf.PerlinNoise(t * 6f, 0.3f) + 0.05f * Mathf.Sin(t * 23f);
            flame.style.scale = new Scale(new Vector3(0.92f + 0.08f * Mathf.Sin(t * 17f), flicker, 1f));
        }
        // The dots hop one after another: up quickly, down again, then a pause.
        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;
            float p = Mathf.Repeat(t / 1.1f - i * 0.16f, 1f);
            float hop = p < 0.3f ? Mathf.Sin(p / 0.3f * Mathf.PI) : 0f;
            dots[i].style.translate = new Translate(0f, -16f * hop);
        }
    }

    private void SetMessage(string text)
    {
        message = text ?? "";
        if (messageLabel != null) messageLabel.text = message;
    }

    /// Show the loading screen. With no message, keeps the current one if already showing.
    public static void ShowLoadingScreen(string text = null)
    {
        if (InstanceFinder.NetworkManager == null || !InstanceFinder.NetworkManager.TryGetInstance(out LoadingScreen screen)) return;
        if (text != null || !screen.gameObject.activeSelf) screen.SetMessage(text);
        screen.gameObject.SetActive(true);
    }

    public static void HideLoadingScreen()
    {
        if (InstanceFinder.NetworkManager == null || !InstanceFinder.NetworkManager.TryGetInstance(out LoadingScreen screen)) return;
        screen.gameObject.SetActive(false);
    }
}
