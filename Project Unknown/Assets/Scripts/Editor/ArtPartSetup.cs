// Lanternwake - ArtPartSetup
// Editor menu that sets up AI-made art parts (<Part>.fbx + <Part>_BaseColor.png from clean_ai_part.py) in one click,
// so the same import settings and material are applied to every part without clicking through the Inspector.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ArtPartSetup
{
    private const string MenuPath = "Lanternwake/Art/Set Up Selected Parts";
    private const string CollidersMenuPath = "Lanternwake/Art/Turn Selected Into Convex Colliders";
    private const string ArtRoot = "Assets/Art/";
    private const string CollidersSuffix = "_Colliders";

    // Turns a placed collider-shape model (e.g. Boat_Hull_Colliders under Boat/Colliders) into invisible convex
    // MeshColliders. Convex is required: Unity only allows convex mesh colliders on a Rigidbody that physics moves.
    [MenuItem(CollidersMenuPath)]
    private static void TurnIntoConvexColliders()
    {
        foreach (GameObject go in Selection.gameObjects)
        {
            if (EditorUtility.IsPersistent(go)) continue; // scene objects only, not assets in the Project window

            // Unpack the model instance so the scene owns plain objects (no long list of prefab overrides).
            GameObject modelRoot = PrefabUtility.GetNearestPrefabInstanceRoot(go);
            if (modelRoot != null && PrefabUtility.GetPrefabAssetType(modelRoot) == PrefabAssetType.Model)
                PrefabUtility.UnpackPrefabInstance(modelRoot, PrefabUnpackMode.Completely, InteractionMode.UserAction);

            int added = 0;
            foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(true))
            {
                GameObject piece = filter.gameObject;
                if (piece.GetComponent<MeshCollider>() == null)
                {
                    var collider = Undo.AddComponent<MeshCollider>(piece);
                    collider.sharedMesh = filter.sharedMesh;
                    collider.convex = true;
                    added++;
                }
                // Colliders are invisible: drop the renderer and filter so they cost nothing to draw.
                MeshRenderer meshRenderer = piece.GetComponent<MeshRenderer>();
                if (meshRenderer != null) Undo.DestroyObjectImmediate(meshRenderer);
                Undo.DestroyObjectImmediate(filter);
            }
            Animator animator = go.GetComponent<Animator>(); // added by a Generic rig; colliders never animate
            if (animator != null) Undo.DestroyObjectImmediate(animator);

            Debug.Log($"[ArtPartSetup] {go.name}: {added} convex MeshCollider(s) added.");
        }
    }

    [MenuItem(CollidersMenuPath, true)]
    private static bool CanTurnIntoConvexColliders() =>
        Selection.gameObjects.Any(g => !EditorUtility.IsPersistent(g) && g.GetComponentInChildren<MeshFilter>(true) != null);

    [MenuItem(MenuPath)]
    private static void SetUpSelected()
    {
        List<string> models = SelectedModels();
        foreach (string path in models)
            SetUp(path);
        Debug.Log($"[ArtPartSetup] Done: {models.Count} part(s) set up.");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanSetUp() => SelectedModels().Count > 0;

    // Selected FBX files under Assets/Art, or every FBX inside a selected Art folder.
    private static List<string> SelectedModels()
    {
        var result = new List<string>();
        foreach (string guid in Selection.assetGUIDs)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith(ArtRoot) && path != ArtRoot.TrimEnd('/')) continue;
            if (AssetDatabase.IsValidFolder(path))
            {
                result.AddRange(AssetDatabase.FindAssets("t:GameObject", new[] { path })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(IsFbx));
            }
            else if (IsFbx(path))
            {
                result.Add(path);
            }
        }
        return result.Distinct().ToList();
    }

    private static bool IsFbx(string path) => path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

    private static void SetUp(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
        {
            Debug.LogWarning($"[ArtPartSetup] {path} is not a model, skipped.");
            return;
        }

        // Model: the FBX is already in metres (clean_ai_part.py), so keep scale 1 and use its normals,
        // which carry the smooth-by-angle shading. Colliders are hand-placed boxes, never the AI mesh.
        importer.globalScale = 1f;
        importer.useFileUnits = true;
        importer.importNormals = ModelImporterNormals.Import;
        importer.addCollider = false;
        importer.importCameras = false;
        importer.importLights = false;   // AI exporters like to bake preview lights in
        importer.importBlendShapes = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

        // Rig + animation: static props have no skeleton; anything that moves is animated in code. Creatures in
        // Art/Creatures may carry bones (rig_eel.py): Generic keeps them as plain transforms the code moves, no avatar.
        bool rigged = path.Replace('\\', '/').Contains("/Creatures/");
        importer.animationType = rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        if (rigged) importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = false;

        string name = Path.GetFileNameWithoutExtension(path);

        // Collider shapes (make_hull_colliders.py) are never drawn, so they need no material.
        if (name.EndsWith(CollidersSuffix, StringComparison.OrdinalIgnoreCase))
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            Debug.Log($"[ArtPartSetup] {name}: import settings applied (collider shapes, no material).");
            return;
        }

        // Material: our own URP Lit material next to the FBX, so it can be tweaked in the Inspector.
        string dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
        string matPath = $"{dir}/{name}_Mat.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        bool created = false;
        if (mat == null)
        {
            mat = CreateMaterial(name, $"{dir}/{name}_BaseColor.png", matPath);
            if (mat == null) return;
            created = true;
        }

        // Point every material slot inside the FBX at our material (existing remaps are kept).
        int remapped = 0;
        foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
        {
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), mat);
            remapped++;
        }

        importer.SaveAndReimport();
        Debug.Log($"[ArtPartSetup] {name}: import settings applied, material {matPath} " +
                  $"({(created ? "created" : "kept as is")}), {remapped} slot(s) remapped.");
    }

    private static Material CreateMaterial(string name, string texPath, string matPath)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null)
        {
            Debug.LogError("[ArtPartSetup] URP Lit shader not found. Is URP the active render pipeline?");
            return null;
        }

        var mat = new Material(lit) { name = $"{name}_Mat" };
        Texture2D baseColor = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (baseColor != null)
            mat.SetTexture("_BaseMap", baseColor);
        else
            Debug.LogWarning($"[ArtPartSetup] {texPath} not found, material created without a texture.");

        // Painted wood should look matte, not metal or plastic.
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.1f);

        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }
}
