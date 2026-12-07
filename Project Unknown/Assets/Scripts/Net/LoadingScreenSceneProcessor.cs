// Lanternwake - LoadingScreenSceneProcessor (FishNet "Making a Loading Screen" pattern).
// Keeps FishNet's default scene loading, and shows/hides our loading screen around it. A scene where players spawn
// (it has a ScenePlayerSpawner) keeps the screen up until your own player is in (LoadingScreen.HoldForPlayer).
// The host runs every scene load twice, as server and then as client (FishNet's SceneManager calls the processor both
// times). Only the server pass counts there: its own player can arrive in between, and the client pass would show the
// screen again after it had already gone (a flash of the game, then the lantern again; Jovan, 7 Dec).
// Add to the NetworkManager and drag it into SceneManager -> Scene Processor.
using FishNet;
using FishNet.Managing.Scened;

public class LoadingScreenSceneProcessor : DefaultSceneProcessor
{
    public override void LoadStart(LoadQueueData queueData)
    {
        base.LoadStart(queueData);
        if (HostClientPass(queueData)) return;
        LoadingScreen.ShowLoadingScreen();
    }

    public override void LoadEnd(LoadQueueData queueData)
    {
        base.LoadEnd(queueData);
        if (HostClientPass(queueData)) return;
        if (UnityEngine.Object.FindAnyObjectByType<ScenePlayerSpawner>() != null) LoadingScreen.HoldForPlayer();
        else LoadingScreen.HideLoadingScreen();
    }

    // The host's second, client-side pass over a scene it has already loaded as the server.
    private static bool HostClientPass(LoadQueueData queueData) => !queueData.AsServer && InstanceFinder.IsServerStarted;
}
