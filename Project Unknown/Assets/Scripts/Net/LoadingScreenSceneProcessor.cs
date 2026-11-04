// Lanternwake - LoadingScreenSceneProcessor (FishNet "Making a Loading Screen" pattern).
// Keeps FishNet's default scene loading, and shows/hides our loading screen around it.
// Add to the NetworkManager and drag it into SceneManager -> Scene Processor.
using FishNet.Managing.Scened;

public class LoadingScreenSceneProcessor : DefaultSceneProcessor
{
    public override void LoadStart(LoadQueueData queueData)
    {
        base.LoadStart(queueData);
        LoadingScreen.ShowLoadingScreen();
    }

    public override void LoadEnd(LoadQueueData queueData)
    {
        base.LoadEnd(queueData);
        LoadingScreen.HideLoadingScreen();
    }
}
