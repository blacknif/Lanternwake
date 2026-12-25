// Lanternwake - EffectShots
// Takes pictures of the effect graphs over time in the small test project, so they can be judged without the game.
using System; using System.IO; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using UnityEngine.VFX;
public static class EffectShots
{
    private static System.Collections.IEnumerator run; private static int ticks;
    // The effects only move on with the Editor's own frames, so the pictures are taken over many of them. Ends the program itself.
    public static void Look()
    {
        ShaderUtil.allowAsyncCompilation = false; run = Take(); ticks = 0;
        EditorApplication.update += () => { if (run == null) return; try { if (!run.MoveNext() || ++ticks > 6000) { run = null; EditorApplication.Exit(0); } else EditorApplication.QueuePlayerLoopUpdate(); } catch (Exception e) { Debug.Log("FX failed " + e); run = null; EditorApplication.Exit(1); } };
    }
    private static System.Collections.IEnumerator Take()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); const int W = 400, H = 300;
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.color = new Color(1, 0.95f, 0.85f); sun.transform.rotation = Quaternion.Euler(45, -40, 0); RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.6f);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = new Vector3(0, -1.55f, 0); wall.transform.localScale = new Vector3(30, 0.1f, 30); var wm = new Material(Shader.Find("Universal Render Pipeline/Lit")); wm.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.34f)); wall.GetComponent<Renderer>().sharedMaterial = wm;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.GetComponent<Renderer>().sharedMaterial = wm; floor.transform.position = new Vector3(0, -0.05f, 0); floor.transform.localScale = new Vector3(3, 0.1f, 3);
        var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.45f, 0.55f); cam.fieldOfView = 50; cam.nearClipPlane = 0.05f; cam.allowHDR = true;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt;
        float[] shotAt = { 0.017f, 0.05f, 0.12f, 0.30f, 0.70f, 1.5f }, hitAt = { 0.034f, 0.10f, 0.20f, 0.35f, 0.55f, 0.85f };
        // The four bullet marks, on the floor
        { var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static; cam.transform.position = new Vector3(0, 0.55f, -0.35f); cam.transform.LookAt(Vector3.zero); for (int i = 0; i < 4; i++) { var m = (GameObject)typeof(BulletMark).GetMethod("Make", flags).Invoke(null, null); m.GetComponent<MeshFilter>().sharedMesh = (Mesh)typeof(BulletMark).GetMethod("Picture", flags).Invoke(null, new object[] { i }); m.transform.SetPositionAndRotation(new Vector3(i * 0.14f - 0.21f, 0.004f, 0), Quaternion.LookRotation(Vector3.down, Vector3.forward)); m.transform.localScale = Vector3.one * 0.12f; }
          for (int k = 0; k < 3; k++) { yield return null; RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt }); } RenderTexture.active = rt; var p = new Texture2D(W, H); p.ReadPixels(new Rect(0, 0, W, H), 0, 0); p.Apply(); File.WriteAllBytes("Shots/marks.png", p.EncodeToPNG()); foreach (var b in UnityEngine.Object.FindObjectsByType<BulletMark>()) UnityEngine.Object.DestroyImmediate(b.gameObject); }
        foreach (var (name, eye, to, dir, at) in new[] {
            ("Shot", new Vector3(1.5f, 1.35f, 0.6f), new Vector3(0, 1.1f, 0.5f), Vector3.forward, shotAt), ("Shot", new Vector3(-0.16f, 1.22f, -0.75f), new Vector3(0, 1.1f, 3f), Vector3.forward, shotAt), ("Wisp", new Vector3(0.7f, 1.2f, 0), new Vector3(0, 1.2f, 0), Vector3.forward, new[] { 0.1f, 0.4f, 0.8f, 1.1f, 1.4f, 1.8f }),
            ("Hit Stone", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Hit Wood", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Hit Sand", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Hit Grass", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Hit Water", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Clash", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt), ("Hit Creature", new Vector3(0.7f, 0.65f, -0.95f), new Vector3(0, 0.25f, 0), Vector3.up, hitAt) })
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>("Assets/Resources/Effects/" + name + ".vfx"); if (asset == null) { Debug.Log("FX no " + name); continue; }
            floor.SetActive(name.StartsWith("Hit") || name == "Clash"); cam.transform.position = eye; cam.transform.LookAt(to);
            var go = new GameObject(name); go.transform.SetPositionAndRotation(name.StartsWith("Hit") || name == "Clash" ? Vector3.zero : new Vector3(0, 1.1f, 0), Quaternion.LookRotation(dir, dir == Vector3.up ? Vector3.back : Vector3.up)); var v = go.AddComponent<VisualEffect>(); v.visualEffectAsset = asset; v.resetSeedOnPlay = false; v.startSeed = 5;
            var sheet = new Texture2D(W * at.Length, H, TextureFormat.RGB24, false); float t = 0; v.Reinit(); v.pause = true; yield return null; yield return null; string alive = "";
            for (int i = 0; i < at.Length; i++)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt((at[i] - t) * 60)); v.Simulate(1f / 60, (uint)n); t += n / 60f; for (int k = 0; k < 3; k++) yield return null;
                var ask = new UniversalRenderPipeline.SingleCameraRequest { destination = rt }; RenderPipeline.SubmitRenderRequest(cam, ask); yield return null; RenderPipeline.SubmitRenderRequest(cam, ask);
                RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), W * i, 0); alive += v.aliveParticleCount + " ";
            }
            sheet.Apply(); File.WriteAllBytes("Shots/" + name + (eye.z < 0 && !name.StartsWith("Hit") ? " behind" : "") + ".png", sheet.EncodeToPNG()); Debug.Log("FX shot " + name + " alive " + alive); UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
