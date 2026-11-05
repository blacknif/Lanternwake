// Lanternwake - LoadingScreen (FishNet "Making a Loading Screen" pattern, built with UI Toolkit / Panel Renderer).
// One instance, registered with the NetworkManager and kept across scenes. Shown by LoadingScreenSceneProcessor
// while FishNet loads scenes, and by the main menu while Relay is connecting.
// Must be a ROOT GameObject in the MainMenu scene (DontDestroyOnLoad only works on root objects).
using FishNet;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(PanelRenderer))]
public class LoadingScreen : MonoBehaviour
{
    private const string DefaultMessage = "Setting sail";

    [SerializeField] private Texture2D background;
    [SerializeField] private float pulseInterval = 0.4f;

    private PanelRenderer panelRenderer;
    private int uiVersion;
    private Label messageLabel, dotsLabel;
    private VisualElement lantern;
    private string message = DefaultMessage;
    private float nextPulse;
    private int dots;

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
        dotsLabel = root.Q<Label>("loading-dots");
        lantern = root.Q("lantern");
        if (background != null) root.Q("loading-screen").style.backgroundImage = new StyleBackground(background);
        messageLabel.text = message;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextPulse || dotsLabel == null) return;
        nextPulse = Time.unscaledTime + pulseInterval;
        dots = (dots + 1) % 4;
        dotsLabel.text = new string('.', dots);
        lantern.EnableInClassList("dim", dots % 2 == 1);
    }

    private void SetMessage(string text)
    {
        message = string.IsNullOrEmpty(text) ? DefaultMessage : text;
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
