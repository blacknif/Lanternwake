// Lanternwake - LoadingScreen (FishNet "Making a Loading Screen" pattern, built with UI Toolkit / Panel Renderer).
// One instance, registered with the NetworkManager and kept across scenes. Shown by LoadingScreenSceneProcessor
// while FishNet loads scenes, and by the main menu while Relay is connecting.
// The "sticker" look (24 Nov), no words: a lantern swinging from its ring, its flame flickering, and three dots hopping
// in turn. (The message is still accepted from callers and kept on a hidden label.)
// Arriving in the game it stays up until your own player's camera is on (HoldForPlayer → PlayerReady), so you never
// see the scene camera's view in between; it gives up by itself after HoldSeconds in case the player never comes.
// Then it waits SettleSeconds more, starting again when the save puts you back where you were, so the jump, the sky and the
// houses loading in stay hidden. Only smooth time counts: one long hitch can't use the wait up.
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
    private const float HoldSeconds = 60f, SettleSeconds = 2f, LongestFrame = 0.1f;
    private float hideIn = -1f;   // > 0: hide after this many seconds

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
        if (hideIn > 0f && (hideIn -= Mathf.Min(Time.unscaledDeltaTime, LongestFrame)) <= 0f)
        {
            if (!PlayerSetup.LocalReady) Debug.LogWarning("[Loading] Your player didn't arrive in time: showing the scene anyway.");
            hideIn = -1f;
            gameObject.SetActive(false);
            return;
        }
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
        screen.hideIn = -1f;   // a wait left over from last time must not close it early
        screen.gameObject.SetActive(true);
    }

    public static void HideLoadingScreen()
    {
        if (InstanceFinder.NetworkManager == null || !InstanceFinder.NetworkManager.TryGetInstance(out LoadingScreen screen)) return;
        screen.hideIn = -1f;
        screen.gameObject.SetActive(false);
    }

    /// <summary>The game scene has loaded: keep showing until your player is in (PlayerReady), at most HoldSeconds.</summary>
    public static void HoldForPlayer()
    {
        if (InstanceFinder.NetworkManager == null || !InstanceFinder.NetworkManager.TryGetInstance(out LoadingScreen screen)) return;
        ShowLoadingScreen();
        screen.hideIn = PlayerSetup.LocalReady ? SettleSeconds : HoldSeconds;
    }

    /// <summary>Your own player's camera is on, or the save just moved you: hide once things have settled.</summary>
    public static void PlayerReady()
    {
        if (InstanceFinder.NetworkManager == null || !InstanceFinder.NetworkManager.TryGetInstance(out LoadingScreen screen)) return;
        if (screen.gameObject.activeSelf) screen.hideIn = SettleSeconds;
    }
}
