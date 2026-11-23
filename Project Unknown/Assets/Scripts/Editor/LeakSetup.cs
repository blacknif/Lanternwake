// Lanternwake - LeakSetup
// Lanternwake → Boat → Add Leaks (week 6): measures the boat's own hull colliders (Col_Wall_* sides, Col_Bottom_*
// deck) and builds
//   · "Leaks": a row of HullLeak spots on the inside of each side wall, knee height above the deck there (each with a
//     dark hole, a water spray and a use box, all off until it leaks), none right at the ladder;
//   · "BilgeWater": a flat water shape the size of the deck inside the walls, just under the lowest deck, which
//     BoatLeaks raises as the boat fills (it stays hidden under the raised bow and stern decks);
//   · BoatLeaks on the Boat, and marks the Repair Hammer (hold E) and Repair Patch (used up) as repair tools.
// Running it again rebuilds both (the old ones are removed first) and keeps BoatLeaks' settings.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class LeakSetup
{
    private const string Folder = "Assets/Art/Boat/Leaks";
    private const float KneeHeight = 0.3f;      // spot height above the deck under it (m)
    private const float FullDepth = 0.4f;       // BoatLeaks' default: how high the water rises
    private const float WallMargin = 0.05f;     // the water stops this short of the walls, so it never shows outside
    private static readonly float[] SpotZ = { -2.9f, -1.85f, -0.8f, 0.25f, 1.3f, 2.35f, 3.4f };   // boat-local, stern → bow

    [MenuItem("Lanternwake/Boat/Add Leaks")]
    private static void Add()
    {
        BoatDeck deck = Object.FindAnyObjectByType<BoatDeck>(FindObjectsInactive.Include);
        if (deck == null || deck.GetComponent<Rigidbody>() == null)
        {
            EditorUtility.DisplayDialog("Add Leaks", "No boat (BoatDeck + Rigidbody) in the open scene. Open the Game scene first.", "OK");
            return;
        }
        Transform boat = deck.transform;
        var walls = new List<Collider>();
        var floors = new List<Collider>();
        foreach (Collider c in boat.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger) continue;
            if (c.name.StartsWith("Col_Wall")) walls.Add(c);
            else if (c.name.StartsWith("Col_Bottom")) floors.Add(c);
        }
        if (walls.Count == 0 || floors.Count == 0)
        {
            EditorUtility.DisplayDialog("Add Leaks", "The boat has no Col_Wall_* / Col_Bottom_* colliders (Boat/Colliders/Boat_Hull_Colliders) to measure.", "OK");
            return;
        }
        Physics.SyncTransforms();

        foreach (string old in new[] { "Leaks", "BilgeWater" })
        {
            Transform t = boat.Find(old);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Boat", "Leaks");
        Material holeMat = LitMat("LW Leak Hole", new Color(0.07f, 0.055f, 0.045f), 0.2f, false);
        Material waterMat = LitMat("LW Bilge Water", new Color(0.2f, 0.45f, 0.47f, 0.62f), 0.92f, true);
        Material sprayMat = SprayMat();

        // ---- Leak spots, both sides ----
        var ladders = boat.GetComponentsInChildren<BoatLadder>(true);
        var root = new GameObject("Leaks").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add leaks");
        root.SetParent(boat, false);
        var spots = new List<HullLeak>();
        int skipped = 0;
        foreach (int side in new[] { -1, 1 })
            foreach (float z in SpotZ)
            {
                if (!FloorAt(boat, floors, 0f, z, out float floor) ||
                    !WallHit(boat, walls, floor + KneeHeight, z, side, out RaycastHit hit)) { skipped++; continue; }
                Vector3 local = boat.InverseTransformPoint(hit.point);
                if (NearLadder(boat, ladders, local)) { skipped++; continue; }
                spots.Add(MakeSpot(root, boat, hit, side, z, holeMat, sprayMat));
            }

        // ---- The water shape ----
        float lowest = float.MaxValue;
        for (float z = -3f; z <= 2f; z += 0.5f)
            if (FloorAt(boat, floors, 0f, z, out float f)) lowest = Mathf.Min(lowest, f);
        if (lowest == float.MaxValue) lowest = 0.47f;
        float baseY = lowest - 0.03f;   // just under the deck: hidden while dry
        Mesh mesh = WaterMesh(boat, walls, baseY);
        Transform water = null;
        if (mesh != null)
        {
            var go = new GameObject("BilgeWater");
            Undo.RegisterCreatedObjectUndo(go, "Add bilge water");
            water = go.transform;
            water.SetParent(boat, false);
            water.localPosition = new Vector3(0f, baseY, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = waterMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- BoatLeaks on the boat ----
        BoatLeaks leaks = boat.GetComponent<BoatLeaks>();
        if (leaks == null) leaks = Undo.AddComponent<BoatLeaks>(boat.gameObject);
        var so = new SerializedObject(leaks);
        SerializedProperty list = so.FindProperty("spots");
        list.arraySize = spots.Count;
        for (int i = 0; i < spots.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = spots[i];
        so.FindProperty("water").objectReferenceValue = water;
        so.ApplyModifiedPropertiesWithoutUndo();

        string tools = MarkRepairTools();
        Selection.activeGameObject = root.gameObject;
        EditorSceneManager.MarkSceneDirty(boat.gameObject.scene);
        Debug.Log($"[LeakSetup] {spots.Count} leak spots on the hull ({skipped} skipped: no wall there, or at the ladder); " +
                  $"bilge water {(mesh != null ? $"{mesh.vertexCount / 2} rows, start {baseY:0.00} m" : "NOT made (no walls found)")}. {tools} Press Ctrl+S.", root);
    }

    // The deck height (boat-local y) at a point, from straight above.
    private static bool FloorAt(Transform boat, List<Collider> floors, float x, float z, out float y)
    {
        var ray = new Ray(boat.TransformPoint(new Vector3(x, 4f, z)), -boat.up);
        float best = float.MaxValue;
        foreach (Collider c in floors)
            if (c.Raycast(ray, out RaycastHit h, 8f) && h.distance < best) best = h.distance;
        y = 4f - best;
        return best < float.MaxValue;
    }

    // The inside of the side wall (side -1 = port, +1 = starboard) at a height and place along the boat.
    private static bool WallHit(Transform boat, List<Collider> walls, float y, float z, int side, out RaycastHit hit)
    {
        var ray = new Ray(boat.TransformPoint(new Vector3(0f, y, z)), boat.right * side);
        hit = default;
        float best = float.MaxValue;
        foreach (Collider c in walls)
            if (c.Raycast(ray, out RaycastHit h, 5f) && h.distance < best) { best = h.distance; hit = h; }
        return best < float.MaxValue;
    }

    private static bool NearLadder(Transform boat, BoatLadder[] ladders, Vector3 local)
    {
        foreach (BoatLadder l in ladders)
        {
            Vector3 d = boat.InverseTransformPoint(l.transform.position) - local;
            if (d.x * d.x + d.z * d.z < 0.8f * 0.8f) return true;   // its look box would hide the leak's prompt
        }
        return false;
    }

    private static HullLeak MakeSpot(Transform root, Transform boat, RaycastHit hit, int side, float z, Material holeMat, Material sprayMat)
    {
        var go = new GameObject($"Leak_{(side < 0 ? "Port" : "Starboard")}_{z:+0.0;-0.0}");
        go.transform.SetParent(root, false);
        Vector3 inward = Vector3.ProjectOnPlane(hit.normal, boat.up).normalized;
        if (inward.sqrMagnitude < 0.5f) inward = -boat.right * side;
        go.transform.SetPositionAndRotation(hit.point + inward * 0.012f, Quaternion.LookRotation(inward, boat.up));   // +Z into the boat

        GameObject hole = EconomySetup.Shape(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0f, -0.004f), new Vector3(0.16f, 0.1f, 0.03f), holeMat, false);
        hole.name = "Hole";
        hole.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        hole.SetActive(false);

        var sprayGo = new GameObject("Spray");
        sprayGo.transform.SetParent(go.transform, false);
        sprayGo.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        ParticleSystem spray = MakeSpray(sprayGo, sprayMat);

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;                 // only for the look ray: nobody bumps into it
        box.center = new Vector3(0f, 0f, 0.12f);
        box.size = new Vector3(0.5f, 0.45f, 0.26f);
        box.enabled = false;                  // on only while leaking

        HullLeak leak = go.AddComponent<HullLeak>();
        var so = new SerializedObject(leak);
        so.FindProperty("hole").objectReferenceValue = hole;
        so.FindProperty("spray").objectReferenceValue = spray;
        so.FindProperty("useCollider").objectReferenceValue = box;
        so.ApplyModifiedPropertiesWithoutUndo();
        return leak;
    }

    // A small jet of drops shooting in through the hole and falling to the deck. Local space: they stay in the boat.
    private static ParticleSystem MakeSpray(GameObject go, Material mat)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
        main.startColor = new Color(0.85f, 0.95f, 1f, 0.8f);
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 150;
        var emission = ps.emission;
        emission.rateOverTime = 70f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;   // along the spot's +Z: into the boat
        shape.angle = 14f;
        shape.radius = 0.02f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    // Rows across the boat from stern to bow, each as wide as the walls allow at both the empty and the full height
    // (the narrower of the two, so the water never pokes out through a sloping hull).
    private static Mesh WaterMesh(Transform boat, List<Collider> walls, float baseY)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        for (float z = -5.4f; z <= 4.81f; z += 0.2f)
        {
            float left = float.MaxValue, right = float.MaxValue;
            bool ok = true;
            foreach (float y in new[] { baseY + 0.08f, baseY + FullDepth + 0.02f })
            {
                if (!WallHit(boat, walls, y, z, -1, out RaycastHit l) || !WallHit(boat, walls, y, z, 1, out RaycastHit r)) { ok = false; break; }
                left = Mathf.Min(left, -boat.InverseTransformPoint(l.point).x);
                right = Mathf.Min(right, boat.InverseTransformPoint(r.point).x);
            }
            if (!ok || left < 0.3f || right < 0.3f) continue;
            verts.Add(new Vector3(-(left - WallMargin), 0f, z));
            verts.Add(new Vector3(right - WallMargin, 0f, z));
            uvs.Add(new Vector2(-left, z) * 0.5f);
            uvs.Add(new Vector2(right, z) * 0.5f);
        }
        if (verts.Count < 4) return null;
        var tris = new List<int>();
        for (int i = 0; i + 3 < verts.Count; i += 2)
        {
            // Two triangles per row pair, facing up.
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i + 1); tris.Add(i + 2); tris.Add(i + 3);
        }
        var mesh = new Mesh { name = "BilgeWater" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = $"{Folder}/BilgeWater.asset";
        AssetDatabase.CreateAsset(mesh, path);   // replaces an older one
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static Material LitMat(string name, Color colour, float smoothness, bool transparent)
    {
        string path = $"{Folder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Smoothness", smoothness);
        if (transparent) MakeTransparent(mat, 3003);   // after the ocean (3002), which it always sits in front of
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // URP's "Surface Type: Transparent, Blend: Alpha", set the way its material inspector would.
    private static void MakeTransparent(Material mat, int queue)
    {
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        // URP's inspector works the queue out as Transparent (3000) + Queue Offset, so store the offset too, or opening
        // the material would put it back to 3000.
        mat.SetFloat("_QueueOffset", queue - (int)RenderQueue.Transparent);
        mat.renderQueue = queue;
    }

    private static Material SprayMat()
    {
        string path = $"{Folder}/LW Leak Spray.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            mat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", DropletTexture());
        mat.SetColor("_BaseColor", new Color(0.88f, 0.96f, 1f, 0.85f));
        MakeTransparent(mat, 3004);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // A soft round drop (32 px), so the spray isn't little squares.
    private static Texture2D DropletTexture()
    {
        string path = $"{Folder}/LW_Droplet.png";
        if (!File.Exists(path))
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // The two repair tools from week 6 (Lanternwake → Items → Create Week 6 Items made them).
    private static string MarkRepairTools()
    {
        var found = new List<string>();
        foreach ((string file, RepairUse use) in new[] { ("RepairHammer", RepairUse.Hammer), ("RepairPatch", RepairUse.Patch) })
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/Resources/Items/{file}.asset");
            if (item == null) continue;
            item.repair = use;
            EditorUtility.SetDirty(item);
            found.Add(item.displayName);
        }
        AssetDatabase.SaveAssets();
        return found.Count == 2 ? "Repair Hammer and Repair Patch now fix leaks."
             : "⚠ Repair Hammer / Patch not found in Assets/Resources/Items: run Lanternwake → Items → Create Week 6 Items, then this again.";
    }
}
