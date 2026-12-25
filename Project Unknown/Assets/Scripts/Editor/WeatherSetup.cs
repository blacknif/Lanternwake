// Lanternwake - WeatherSetup
// Lanternwake → World → Set Up Weather And Fog: one click for the shared sky and the Fog the story starts with.
//   Assets/Settings/Weather/LW Mist FX, LW Fog FX, LW Outer Fog FX — copies of COZY's "Fog Light" / "Fog Dense" cloud
//       effects. Their Fog Density is the knob for how thick each fog is (COZY's own assets stay untouched).
//   Assets/Settings/Weather/Sea Mist, Sea Fog, The Fog — weathers built from them (The Fog = the open sea).
//   Assets/Settings/Weather/LW Outer Fog Filter (in The Fog), LW Gloom Filter (in Sea Mist) — grey and darken the fog,
//       sky, ambient light and sun.
//   Ocean: its material draws after COZY's fog dome, and the Console says if the ocean shader still needs COZY's fog node.
//   Open sea (17 Nov): LW Fog Sky (the global sky: fog climbs the screen, thicker near the boat, its own colours
//       through the day) — the areas get a COZY Atmosphere module with the normal sky; The Fog also plays LW Fog Look
//       (darker post-processing), LW Fog Wind and LW Distant Thunder (far-off flashes, looks only).
//   Sea Drizzle: a Shallows weather until relit (rain, rain sound, the odd rumble).
//   Scene: "WeatherSync" (NetworkObject + WeatherSync) and "Weather Areas" with two COZY Biomes (trigger box + COZY
//       Weather module, layer Ignore Raycast): "Shallows" (both Shallows islands + Shallows Margin, fading into the
//       Fog over Shallows Fade) and "Driftwood Harbour" (the town's island + dock + Harbour Margin; higher priority, so
//       the last lit town stays clear inside the misty Shallows).
// Lanternwake → World → Mistwood → 4. Add Mistwood Weather: the same for Mistwood (area box, sky, weathers, fog colour).
// Safe to run again: existing assets (and your tuning) are kept; the boxes are re-fitted to the islands (moved a
// terrain? run it again); WeatherSync's area list is only filled when it's empty.
using System.Collections.Generic;
using System.IO;
using DistantLands.Cozy;
using DistantLands.Cozy.Data;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class WeatherSetup
{
    private const string Folder = "Assets/Settings/Weather";
    private const string Cozy = "Packages/com.distantlands.cozy.core/Content/Resources/Profiles";
    private const string Weathers = Cozy + "/Weather Profiles";

    // Area sizes (metres). Accepted 16 Nov: Shallows = islands + 250 m with a 150 m fade; harbour = island + 100 m.
    private const float ShallowsMargin = 250f, ShallowsFade = 150f;
    private const float HarbourMargin = 100f, HarbourFade = 60f;
    private const float OuterFogDensity = 4f;     // + COZY's base 1 = COZY's maximum 5: fully hidden at ~100 m (LW Outer Fog FX)
    private const float MistDensity = 1f;         // + base 1: islands fade out by ~600 m (tune in LW Mist FX)

    // The ocean is see-through, so URP draws it AFTER COZY's fog dome and it covers the fog: the sea stayed crisp to
    // the horizon. COZY's fix (docs, "Generic Shader Graph"): the water shader blends in the fog itself with COZY's
    // "Stylized Fog Blend" sub graph, and draws at queue 3002+ so it is always after the fog dome.
    private const string OceanGraph = "Assets/Shaders/LanternwakeOcean.shadergraph";
    private const string CozyFogBlendGuid = "29c1dd3534117d647b4c66030dc00c84";   // Stylized Fog Blend.shadersubgraph
    private const int OceanQueue = 3002;
    private static readonly string[] ShallowsIslands = { "Driftwood", "Coral" };
    private const string HarbourIsland = "Driftwood";

    [MenuItem("Lanternwake/World/Set Up Weather And Fog")]
    private static void SetUp()
    {
        if (CozyWeather.instance == null && Object.FindAnyObjectByType<CozyWeather>() == null)
        {
            EditorUtility.DisplayDialog("Set Up Weather And Fog", "No COZY Weather Sphere in the open scene. Open the Game scene first.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }

        // ---- Weathers (copies, so tuning them never changes COZY's) ----
        var mistFx = Copy<FXProfile>($"{Cozy}/FX/Cloud FX/Fog Light.asset", $"{Folder}/LW Mist FX.asset");
        var fogFx = Copy<FXProfile>($"{Cozy}/FX/Cloud FX/Fog Dense.asset", $"{Folder}/LW Fog FX.asset");
        bool newOuterFx = AssetDatabase.LoadAssetAtPath<FXProfile>($"{Folder}/LW Outer Fog FX.asset") == null;
        var outerFx = Copy<FXProfile>($"{Cozy}/FX/Cloud FX/Fog Dense.asset", $"{Folder}/LW Outer Fog FX.asset");
        if (newOuterFx && outerFx != null) SetFogDensity(outerFx, OuterFogDensity);
        var cozyFogFx = AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Cloud FX/Fog Dense.asset");
        var fogEvent = AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Event FX/Fog Event.asset");

        // Sea Fog: COZY's Dense Fog (overcast, desaturated, foggy) with our fog effect in place of theirs.
        string seaFogPath = $"{Folder}/Sea Fog.asset";
        bool newFog = AssetDatabase.LoadAssetAtPath<WeatherProfile>(seaFogPath) == null;
        var seaFog = Copy<WeatherProfile>($"{Weathers}/Dense Fog.asset", seaFogPath);
        if (newFog && seaFog != null && fogFx != null) SwapFx(seaFog, cozyFogFx, fogFx);

        // Sea Mist: only a light fog (its own soft clouds), so the sun still comes through.
        string mistPath = $"{Folder}/Sea Mist.asset";
        bool newMist = AssetDatabase.LoadAssetAtPath<WeatherProfile>(mistPath) == null;
        var seaMist = Copy<WeatherProfile>($"{Weathers}/Dense Fog.asset", mistPath);
        if (newMist && seaMist != null && mistFx != null)
        {
            seaMist.FX = fogEvent != null ? new[] { mistFx, fogEvent } : new[] { mistFx };
            EditorUtility.SetDirty(seaMist);
        }

        // The Fog: the open sea outside every area — Dense Fog with the thickest fog effect.
        string theFogPath = $"{Folder}/The Fog.asset";
        bool newTheFog = AssetDatabase.LoadAssetAtPath<WeatherProfile>(theFogPath) == null;
        var theFog = Copy<WeatherProfile>($"{Weathers}/Dense Fog.asset", theFogPath);
        if (newTheFog && theFog != null && outerFx != null) SwapFx(theFog, cozyFogFx, outerFx);

        // ---- Darker, greyer fog ----
        // COZY's weathers only change how THICK the fog is; its colour comes from the sky profile (sky blue by day),
        // so on its own thick fog just looks like a hazy clear day. Filter FX (part of a weather, so they fade with the
        // areas) grey the fog, sky and ambient light and dim the sun: dark grey in the open sea, gloomy in the unlit
        // Shallows, untouched in the harbour.
        var cozyFogFilter = AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Filter FX/Desaturated Fog Filter.asset");
        var outerFilter = MakeFilter($"{Folder}/LW Outer Fog Filter.asset", -0.15f, -0.08f, new Color(0.82f, 0.85f, 0.9f), 0.2f, 0.25f);
        var gloomFilter = MakeFilter($"{Folder}/LW Gloom Filter.asset", -0.3f, 0f, new Color(0.75f, 0.77f, 0.8f), 0.55f, 0.6f);
        // 17 Nov: the open-sea fog now has its own colours through the day (LW Fog Sky), so its filter no longer greys
        // everything out (saturation −0.6 → −0.15) — only if it still has the first values.
        if (outerFilter != null && Mathf.Approximately(outerFilter.filterSaturation, -0.6f) && Mathf.Approximately(outerFilter.filterValue, -0.1f))
            SetFilter(outerFilter, -0.15f, -0.08f, new Color(0.82f, 0.85f, 0.9f), 0.2f, 0.25f);
        if (outerFx != null && Mathf.Approximately(GetFogDensity(outerFx), 3.5f)) SetFogDensity(outerFx, OuterFogDensity);
        if (theFog != null && outerFilter != null) { SwapFx(theFog, cozyFogFilter, outerFilter); AddFx(theFog, outerFilter); }
        if (seaMist != null && gloomFilter != null) AddFx(seaMist, gloomFilter);
        // The first mist (0.5) was too faint to notice: double it, unless it has been tuned since.
        if (mistFx != null && Mathf.Approximately(GetFogDensity(mistFx), 0.5f)) SetFogDensity(mistFx, MistDensity);

        // ---- The open sea: dark look, cold wind, far-off lightning ----
        // Each is part of The Fog weather, so it fades in and out with the areas like the fog itself. Lightning is
        // looks only (every PC sees its own flashes); strikes that hurt come from the host in week 11.
        FXProfile fogLook = MakeFogLook();
        bool newWind = AssetDatabase.LoadAssetAtPath<AudioFX>($"{Folder}/LW Fog Wind.asset") == null;
        var wind = Copy<AudioFX>($"{Cozy}/FX/Audio FX/Arctic Wind SFX.asset", $"{Folder}/LW Fog Wind.asset");
        if (newWind && wind != null) { wind.maximumVolume = 0.45f; EditorUtility.SetDirty(wind); }
        bool newThunder = AssetDatabase.LoadAssetAtPath<ThunderFX>($"{Folder}/LW Distant Thunder.asset") == null;
        var thunder = Copy<ThunderFX>($"{Cozy}/FX/Thunder FX/Tranquil Thunder.asset", $"{Folder}/LW Distant Thunder.asset");
        if (newThunder && thunder != null) { thunder.timeBetweenStrikes = new Vector2(25f, 70f); EditorUtility.SetDirty(thunder); }
        if (theFog != null)
        {
            if (fogLook != null) AddFx(theFog, fogLook);
            if (wind != null) AddFx(theFog, wind);
            if (thunder != null) AddFx(theFog, thunder);
        }

        // ---- Sea Drizzle: the Shallows' passing showers (COZY's Light Precipitation + rain you can see and hear) ----
        string drizzlePath = $"{Folder}/Sea Drizzle.asset";
        bool newDrizzle = Load(drizzlePath) == null;
        var drizzle = Copy<WeatherProfile>($"{Weathers}/Light Precipitation.asset", drizzlePath);
        if (newDrizzle && drizzle != null)
        {
            if (mistFx != null) SwapFx(drizzle, AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Cloud FX/Fog Light.asset"), mistFx);
            AddFx(drizzle, AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Particle FX/Light Rain Particle FX.asset"));
            AddFx(drizzle, AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Audio FX/Light Rain SFX 1.asset"));
            if (thunder != null) AddFx(drizzle, thunder);   // the odd far-off rumble
        }
        // 18 Nov: the drizzle's rain (COZY's Light Rain SFX 1, measured at volume 0.38) was heard as a buzz. Our own
        // quieter copy instead, tuned in LW Drizzle Rain → Maximum Volume.
        bool newRain = AssetDatabase.LoadAssetAtPath<AudioFX>($"{Folder}/LW Drizzle Rain.asset") == null;
        var rain = Copy<AudioFX>($"{Cozy}/FX/Audio FX/Light Rain SFX 1.asset", $"{Folder}/LW Drizzle Rain.asset");
        if (newRain && rain != null) { rain.maximumVolume = 0.15f; EditorUtility.SetDirty(rain); }
        if (drizzle != null && rain != null)
            SwapFx(drizzle, AssetDatabase.LoadAssetAtPath<FXProfile>($"{Cozy}/FX/Audio FX/Light Rain SFX 1.asset"), rain);

        // ---- The open sea's own sky: fog up the screen, thicker near the boat, colours through the day ----
        CozyWeather cozy = CozyWeather.instance != null ? CozyWeather.instance : Object.FindAnyObjectByType<CozyWeather>();
        CozyAtmosphereModule globalSky = cozy.GetModule<CozyAtmosphereModule>();
        AtmosphereProfile normalSky = NormalSky(globalSky);
        AtmosphereProfile fogSky = MakeFogSky(normalSky);
        if (globalSky != null && fogSky != null && globalSky.atmosphereProfile != fogSky)
        {
            Undo.RecordObject(globalSky, "Set up weather and fog");
            globalSky.atmosphereProfile = fogSky;
            EditorUtility.SetDirty(globalSky);
        }
        AssetDatabase.SaveAssets();

        bool oceanFogged = FogTheOcean();

        // ---- WeatherSync ----
        WeatherSync sync = Object.FindAnyObjectByType<WeatherSync>();
        if (sync == null)
        {
            var go = new GameObject("WeatherSync");
            Undo.RegisterCreatedObjectUndo(go, "Set up weather and fog");
            go.AddComponent<NetworkObject>();
            sync = go.AddComponent<WeatherSync>();
        }

        // ---- Areas (COZY Biomes) fitted to the islands ----
        float sea = SeaLevel();
        var terrains = new List<Terrain>(Object.FindObjectsByType<Terrain>());
        List<Terrain> shallowsTerrains = terrains.FindAll(t => NameHasAny(t.name, ShallowsIslands));
        if (shallowsTerrains.Count == 0) shallowsTerrains = terrains;   // no recognised names: every island counts
        Terrain harbourTerrain = terrains.Find(t => t.name.Contains(HarbourIsland));
        if (shallowsTerrains.Count == 0)
        {
            EditorUtility.DisplayDialog("Set Up Weather And Fog", "No island terrains in the open scene — make the islands first (Island Maker).", "OK");
            return;
        }

        Bounds shallows = LandOf(shallowsTerrains[0], sea);
        foreach (Terrain t in shallowsTerrains) shallows.Encapsulate(LandOf(t, sea));
        foreach (Dock d in Object.FindObjectsByType<Dock>()) shallows.Encapsulate(BoundsOf(d.gameObject));

        Transform parent = FindOrCreate(null, "Weather Areas").transform;
        CozyBiome shallowsBiome = MakeArea(parent, "Shallows", shallows, ShallowsMargin, ShallowsFade, 0, sea, seaMist);

        CozyBiome harbourBiome = null;
        if (harbourTerrain != null)
        {
            Bounds harbour = LandOf(harbourTerrain, sea);
            Bounds tile = TileOf(harbourTerrain);
            foreach (Dock d in Object.FindObjectsByType<Dock>())
                if (tile.Intersects(BoundsOf(d.gameObject))) harbour.Encapsulate(BoundsOf(d.gameObject));
            harbourBiome = MakeArea(parent, "Driftwood Harbour", harbour, HarbourMargin, HarbourFade, 1, sea, Load(Weathers + "/Clear.asset"));
        }
        else Debug.LogWarning("[WeatherSetup] No terrain with 'Driftwood' in its name — no clear harbour area made.");

        // Inside the areas the sky stays COZY's normal one; only the open sea gets the fog sky.
        if (normalSky != null)
        {
            AddAreaSky(shallowsBiome, normalSky);
            if (harbourBiome != null) AddAreaSky(harbourBiome, normalSky);
        }

        // ---- WeatherSync's area list ----
        var so = new SerializedObject(sync);
        SerializedProperty regions = so.FindProperty("regions");
        if (regions.arraySize == 0)
        {
            SerializedProperty r = AddRegion(regions, "Open Sea", null);
            Add(r.FindPropertyRelative("unlit"), theFogPath, 1f, 6f, 12f);

            r = AddRegion(regions, "Shallows", shallowsBiome);
            SerializedProperty unlit = r.FindPropertyRelative("unlit"), relit = r.FindPropertyRelative("relit");
            Add(unlit, drizzlePath, 2f, 3f, 6f);   // first = what a new game starts with (17 Nov: drizzle)
            Add(unlit, mistPath, 3f, 5f, 10f);
            Add(unlit, Weathers + "/Overcast.asset", 2f, 4f, 8f);
            Add(unlit, seaFogPath, 1f, 3f, 5f);
            Add(relit, Weathers + "/Clear.asset", 3f, 5f, 10f);
            Add(relit, Weathers + "/Mostly Clear.asset", 3f, 5f, 10f);
            Add(relit, Weathers + "/Partly Cloudy.asset", 2f, 4f, 8f);
            Add(relit, mistPath, 1f, 3f, 5f);

            if (harbourBiome != null)
            {
                r = AddRegion(regions, "Driftwood Harbour", harbourBiome);
                unlit = r.FindPropertyRelative("unlit");
                Add(unlit, Weathers + "/Clear.asset", 3f, 5f, 10f);
                Add(unlit, Weathers + "/Mostly Clear.asset", 3f, 5f, 10f);
                Add(unlit, Weathers + "/Partly Cloudy.asset", 2f, 4f, 8f);
            }
        }
        else
        {
            // Already filled (maybe tuned): only re-link the areas by name in case their objects were re-made.
            for (int i = 0; i < regions.arraySize; i++)
            {
                SerializedProperty r = regions.GetArrayElementAtIndex(i);
                string n = r.FindPropertyRelative("name").stringValue;
                if (n == "Shallows")
                {
                    r.FindPropertyRelative("biome").objectReferenceValue = shallowsBiome;
                    SerializedProperty unlit = r.FindPropertyRelative("unlit");
                    if (!Has(unlit, drizzle))   // added 17 Nov: passing showers until relit
                        Add(unlit, drizzlePath, 2f, 3f, 6f);
                    // A new game starts with the first entry: drizzle (17 Nov — sailing out of the harbour into rain).
                    int at = IndexIn(unlit, drizzle);
                    if (at > 0) unlit.MoveArrayElement(at, 0);
                }
                else if (n == "Driftwood Harbour" && harbourBiome != null) r.FindPropertyRelative("biome").objectReferenceValue = harbourBiome;
            }
        }
        so.ApplyModifiedProperties();

        Selection.activeGameObject = sync.gameObject;
        EditorSceneManager.MarkSceneDirty(sync.gameObject.scene);
        Debug.Log($"[WeatherSetup] Weather and Fog ready. Shallows area {Size(shallowsBiome)}" +
                  (harbourBiome != null ? $", Driftwood Harbour area {Size(harbourBiome)}" : "") +
                  ". Open-sea knobs in Assets/Settings/Weather: thickness LW Outer Fog FX, colours/height LW Fog Sky, " +
                  "darkness LW Fog Look (post-processing) + LW Outer Fog Filter, wind LW Fog Wind, flashes LW Distant Thunder. " +
                  (oceanFogged ? "Ocean takes the fog ✔. " : "") + "Save the scene (Ctrl+S).", sync);
        if (!oceanFogged)
            Debug.LogWarning("[WeatherSetup] The ocean doesn't take COZY's fog yet, so the sea will look clear. Open " +
                             OceanGraph + ", put COZY's 'Stylized Fog Blend' node between 'Mix Fog' and Base Color, Save Asset, " +
                             "then run this menu again.", AssetDatabase.LoadAssetAtPath<Object>(OceanGraph));
    }

    // ==================================================================== Mistwood

    /// <summary>Mistwood's own area: a light mist, grey skies and drizzle until Lanternfall is relit, clear skies after.
    /// Without it the game takes Mistwood for open sea and hides it in the Fog. Your changes to its lists are kept.</summary>
    [MenuItem("Lanternwake/World/Mistwood/4. Add Mistwood Weather")]
    private static void AddMistwood()
    {
        const string Area = "Mistwood";
        GameObject land = GameObject.Find("Mistwood Land");
        WeatherSync sync = Object.FindAnyObjectByType<WeatherSync>();
        FogLayer layer = sync != null ? sync.GetComponent<FogLayer>() : null;
        string mist = $"{Folder}/Sea Mist.asset", drizzle = $"{Folder}/Sea Drizzle.asset";
        if (land == null || sync == null || layer == null || Load(mist) == null)
        {
            EditorUtility.DisplayDialog("Mistwood Weather", land == null
                ? "Mistwood isn't in this scene. Open Game and run 2. Add Mistwood To Scene first."
                : "Run World → Set Up Weather And Fog and Set Up Fog Layer first.", "OK");
            return;
        }

        // The island is about 1000 m across. The box reaches 200 m past it and fades over 600 m, like the sea's colour.
        var island = new Bounds(land.transform.position, new Vector3(1000f, 0f, 1000f));
        CozyBiome biome = MakeArea(FindOrCreate(null, "Weather Areas").transform, Area, island, 200f, 600f, 0, SeaLevel(), Load(mist));
        CozyWeather cozy = CozyWeather.instance != null ? CozyWeather.instance : Object.FindAnyObjectByType<CozyWeather>();
        AtmosphereProfile sky = cozy != null ? NormalSky(cozy.GetModule<CozyAtmosphereModule>()) : null;
        if (sky != null) AddAreaSky(biome, sky);

        var so = new SerializedObject(sync);
        SerializedProperty regions = so.FindProperty("regions"), r = null;
        for (int i = 0; i < regions.arraySize; i++)
            if (regions.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == Area) r = regions.GetArrayElementAtIndex(i);
        if (r != null) r.FindPropertyRelative("biome").objectReferenceValue = biome;
        else
        {
            r = AddRegion(regions, Area, biome);
            SerializedProperty unlit = r.FindPropertyRelative("unlit"), relit = r.FindPropertyRelative("relit");
            Add(unlit, mist, 4f, 5f, 10f);      // first = what a new game starts with
            Add(unlit, Weathers + "/Overcast.asset", 2f, 4f, 8f);
            Add(unlit, drizzle, 1f, 3f, 5f);
            Add(relit, Weathers + "/Clear.asset", 3f, 5f, 10f);
            Add(relit, Weathers + "/Mostly Clear.asset", 3f, 5f, 10f);
            Add(relit, Weathers + "/Partly Cloudy.asset", 2f, 4f, 8f);
            Add(relit, mist, 1f, 3f, 5f);
        }
        so.ApplyModifiedProperties();

        // The fog's colour here (the scene's list was saved before Mistwood existed).
        var fog = new SerializedObject(layer);
        SerializedProperty areas = fog.FindProperty("areas");
        bool known = false;
        for (int i = 0; i < areas.arraySize; i++) known |= areas.GetArrayElementAtIndex(i).FindPropertyRelative("area").stringValue == Area;
        if (!known)
        {
            areas.InsertArrayElementAtIndex(areas.arraySize);
            SerializedProperty a = areas.GetArrayElementAtIndex(areas.arraySize - 1);
            a.FindPropertyRelative("area").stringValue = Area;
            a.FindPropertyRelative("tint").colorValue = new Color(0.62f, 0.82f, 0.68f);
            a.FindPropertyRelative("tintStrength").floatValue = 0.55f;
            a.FindPropertyRelative("haze").floatValue = 0.08f;
            fog.ApplyModifiedProperties();
        }
        Selection.activeGameObject = biome.gameObject;
        EditorSceneManager.MarkSceneDirty(sync.gameObject.scene);
        Debug.Log($"[WeatherSetup] Mistwood has its own weather now, area {Size(biome)}. Save the scene (Ctrl+S).", biome);
    }

    // ==================================================================== ocean

    // Every ocean material in the scene draws after the fog dome; returns whether the ocean shader blends in COZY's fog.
    private static bool FogTheOcean()
    {
        var done = new HashSet<Material>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || m.shader == null || !done.Add(m) || AssetDatabase.GetAssetPath(m.shader) != OceanGraph) continue;
                // Both ways URP may pick the queue: the material's own number, and "Transparent + offset".
                if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", OceanQueue - 3000);
                if (m.renderQueue < OceanQueue) m.renderQueue = OceanQueue;
                EditorUtility.SetDirty(m);
                Debug.Log($"[WeatherSetup] Ocean material '{m.name}' now draws at queue {m.renderQueue} (after COZY's fog).", m);
            }
        if (done.Count == 0) Debug.LogWarning("[WeatherSetup] No renderer in the scene uses " + OceanGraph + ".");
        AssetDatabase.SaveAssets();
        return File.Exists(OceanGraph) && File.ReadAllText(OceanGraph).Contains(CozyFogBlendGuid);
    }

    // ==================================================================== areas

    // A COZY Biome: a trigger box (the area itself, at full strength anywhere inside) whose weather fades out over
    // `fade` metres beyond its sides. Tall enough that the camera is inside it on any hill.
    private static CozyBiome MakeArea(Transform parent, string name, Bounds land, float margin, float fade, int priority,
                                      float sea, WeatherProfile startWeather)
    {
        GameObject go = FindOrCreate(parent, name);
        go.layer = 2;   // Ignore Raycast: aiming, dropping and spawning never hit these huge boxes
        const float below = 40f, above = 260f;
        go.transform.SetPositionAndRotation(new Vector3(land.center.x, sea + (above - below) * 0.5f, land.center.z), Quaternion.identity);
        go.transform.localScale = Vector3.one;

        BoxCollider box = go.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(go);
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = new Vector3(land.size.x + margin * 2f, above + below, land.size.z + margin * 2f);

        CozyBiome biome = go.GetComponent<CozyBiome>();
        if (biome == null) biome = Undo.AddComponent<CozyBiome>(go);
        biome.mode = CozyBiome.BiomeMode.Local;
        biome.transitionMode = CozyBiome.TransitionMode.Distance;
        biome.transitionDistance = fade;
        biome.maxWeight = 1f;
        biome.priority = priority;
        biome.trigger = box;

        CozyWeatherModule weather = go.GetComponent<CozyWeatherModule>();
        if (weather == null)
        {
            // Added while the object is switched off, so COZY's Awake only runs after the lists below are filled
            // (with an empty list COZY's weather module throws a NullReferenceException in Awake).
            bool wasActive = go.activeSelf;
            go.SetActive(false);
            weather = Undo.AddComponent<CozyWeatherModule>(go);
            FillWeather(weather, startWeather);
            go.SetActive(wasActive);
        }
        else FillWeather(weather, startWeather);

        EditorUtility.SetDirty(box);
        EditorUtility.SetDirty(biome);
        EditorUtility.SetDirty(weather);
        return biome;
    }

    // The biome's own weather: WeatherSync chooses it ("automatic" = no random forecast), starting from one weather at
    // full strength so the Scene view and the first frame already show it.
    private static void FillWeather(CozyWeatherModule weather, WeatherProfile start)
    {
        if (weather.ecosystem == null) weather.ecosystem = new CozyEcosystem();
        CozyEcosystem eco = weather.ecosystem;
        eco.weatherSelectionMode = CozyEcosystem.EcosystemStyle.automatic;
        if (start == null) return;
        eco.currentWeather = start;
        if (eco.weightedWeatherProfiles == null || eco.weightedWeatherProfiles.Count == 0)
            eco.weightedWeatherProfiles = new List<WeatherRelation> { new WeatherRelation { profile = start, weight = 1f, transitioning = false } };
        if (weather.currentWeatherProfiles == null || weather.currentWeatherProfiles.Count == 0)
            weather.currentWeatherProfiles = new List<WeatherRelation> { new WeatherRelation { profile = start, weight = 1f, transitioning = false } };
    }

    // Where the terrain is above the sea (the island itself, not its square of seabed), in world space.
    private static Bounds LandOf(Terrain t, float sea)
    {
        TerrainData d = t.terrainData;
        Vector3 p = t.transform.position, s = d.size;
        const int steps = 128;
        bool any = false;
        Bounds b = default;
        for (int iz = 0; iz <= steps; iz++)
            for (int ix = 0; ix <= steps; ix++)
            {
                float nx = ix / (float)steps, nz = iz / (float)steps;
                float y = p.y + d.GetInterpolatedHeight(nx, nz);
                if (y <= sea) continue;
                var w = new Vector3(p.x + nx * s.x, y, p.z + nz * s.z);
                if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                else b.Encapsulate(w);
            }
        return any ? b : TileOf(t);   // nothing above the sea: use the whole square
    }

    private static Bounds TileOf(Terrain t)
    {
        Vector3 s = t.terrainData.size;
        return new Bounds(t.transform.position + s * 0.5f, s);
    }

    private static Bounds BoundsOf(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    private static GameObject FindOrCreate(Transform parent, string name)
    {
        Transform found = parent != null ? parent.Find(name) : null;
        if (found == null && parent == null)
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == name) { found = root.transform; break; }
        if (found != null) return found.gameObject;
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Set up weather and fog");
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    private static float SeaLevel()
    {
        Ocean ocean = Object.FindAnyObjectByType<Ocean>();
        return ocean != null ? ocean.SeaLevel : 0f;
    }

    private static bool NameHasAny(string name, string[] parts)
    {
        foreach (string p in parts) if (name.Contains(p)) return true;
        return false;
    }

    private static string Size(CozyBiome b)
    {
        Vector3 s = b.GetComponent<BoxCollider>().size;
        return $"{s.x:0} × {s.z:0} m";
    }

    // ==================================================================== assets

    // Copies a COZY asset into our folder once; afterwards returns our copy (keeping any tuning).
    private static T Copy<T>(string from, string to) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(to);
        if (existing != null) return existing;
        if (AssetDatabase.LoadAssetAtPath<T>(from) == null) { Debug.LogWarning($"[WeatherSetup] {from} not found."); return null; }
        if (!AssetDatabase.CopyAsset(from, to)) { Debug.LogWarning($"[WeatherSetup] Couldn't copy {from}."); return null; }
        return AssetDatabase.LoadAssetAtPath<T>(to);
    }

    private static void SwapFx(WeatherProfile weather, FXProfile from, FXProfile to)
    {
        if (weather.FX == null) return;
        for (int i = 0; i < weather.FX.Length; i++) if (weather.FX[i] == from) weather.FX[i] = to;
        EditorUtility.SetDirty(weather);
    }

    private static bool Has(SerializedProperty list, WeatherProfile profile) => IndexIn(list, profile) >= 0;

    private static int IndexIn(SerializedProperty list, WeatherProfile profile)
    {
        if (profile == null) return -1;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).FindPropertyRelative("profile").objectReferenceValue == profile) return i;
        return -1;
    }

    private static void AddFx(WeatherProfile weather, FXProfile fx)
    {
        if (fx == null) return;
        var list = new List<FXProfile>(weather.FX ?? new FXProfile[0]);
        if (list.Contains(fx)) return;
        list.Add(fx);
        weather.FX = list.ToArray();
        EditorUtility.SetDirty(weather);
    }

    // Our own Filter FX (a copy of COZY's Desaturated Fog Filter, so it keeps COZY's fade curve). Values are set only
    // when it's first made, so tuning it in the Inspector sticks.
    //   saturation/value: added to every fog, sky and ambient colour (−1..1); tint: multiplies them;
    //   sun: how much sunlight gets through (1 = all); clouds: cloud brightness.
    private static FilterFX MakeFilter(string path, float saturation, float value, Color tint, float sun, float clouds)
    {
        bool isNew = AssetDatabase.LoadAssetAtPath<FilterFX>(path) == null;
        var filter = Copy<FilterFX>($"{Cozy}/FX/Filter FX/Desaturated Fog Filter.asset", path);
        if (filter != null && isNew) SetFilter(filter, saturation, value, tint, sun, clouds);
        return filter;
    }

    private static void SetFilter(FilterFX filter, float saturation, float value, Color tint, float sun, float clouds)
    {
        filter.filterSaturation = saturation;
        filter.filterValue = value;
        filter.filterColor = tint;
        filter.sunFilter = new Color(sun, sun, sun);
        filter.cloudFilter = new Color(clouds, clouds, clouds);
        EditorUtility.SetDirty(filter);
    }

    // The open sea's post-processing (COZY Visual FX = a global URP Volume whose weight follows The Fog's weight):
    // darker and greyer with a heavy vignette, so the screen itself feels closed in. Made once; tune LW Fog Look Profile.
    private static FXProfile MakeFogLook()
    {
        string fxPath = $"{Folder}/LW Fog Look.asset", profilePath = $"{Folder}/LW Fog Look Profile.asset";
        var existing = AssetDatabase.LoadAssetAtPath<VisualFX>(fxPath);
        if (existing != null) return existing;

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            var colour = AddOverride<ColorAdjustments>(profile);
            colour.postExposure.Override(-0.5f);   // stops of light: −0.5 ≈ 30% darker
            colour.saturation.Override(-20f);
            colour.contrast.Override(8f);
            var vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.4f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.02f, 0.03f, 0.05f));
            EditorUtility.SetDirty(profile);
        }

        var look = ScriptableObject.CreateInstance<VisualFX>();
        look.layer = 0;          // Default: the player camera's Volume Mask only sees this layer
        look.priority = 100;     // above the scene's own Volume
        look.effectSettings = profile;
        AssetDatabase.CreateAsset(look, fxPath);
        return look;
    }

    // A volume override stored inside the profile asset (how URP's own "Add Override" button saves them).
    private static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>(false);
        component.name = typeof(T).Name;
        component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    // ==================================================================== skies

    // COZY's normal sky (what the scene used before the fog sky), found again on a re-run.
    private static AtmosphereProfile NormalSky(CozyAtmosphereModule globalSky)
    {
        if (globalSky != null && globalSky.atmosphereProfile != null && !globalSky.atmosphereProfile.name.StartsWith("LW "))
            return globalSky.atmosphereProfile;
        foreach (CozyAtmosphereModule m in Object.FindObjectsByType<CozyAtmosphereModule>(FindObjectsInactive.Include))
            if (m != globalSky && m.atmosphereProfile != null && !m.atmosphereProfile.name.StartsWith("LW "))
                return m.atmosphereProfile;
        return AssetDatabase.LoadAssetAtPath<AtmosphereProfile>($"{Cozy}/Atmosphere Profiles/Default Atmosphere.asset");
    }

    // A copy of the normal sky with the Fog's look. Only changed when first made, so tuning it sticks.
    //   Fog Height 1 → 1.7: COZY's fog only covered a strip at the horizon; now it climbs the screen and hides the sky.
    //   Fog colour opacity 2–4 up: thicker fog right around the boat.
    //   Fog colours over the day: rose-grey dawn, cold blue-grey day, dusty amber dusk, deep navy night.
    private static AtmosphereProfile MakeFogSky(AtmosphereProfile normal)
    {
        string path = $"{Folder}/LW Fog Sky.asset";
        var existing = AssetDatabase.LoadAssetAtPath<AtmosphereProfile>(path);
        if (existing != null || normal == null) return existing;
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(normal), path)) { Debug.LogWarning("[WeatherSetup] Couldn't copy the sky profile."); return null; }
        var sky = AssetDatabase.LoadAssetAtPath<AtmosphereProfile>(path);

        // (Not Sky/Clouds Fog Amount: COZY areas can't override those, so they'd change the harbour's sky too.)
        SetConstant(sky.fogHeight, 1.7f);
        Color night = new Color(0.035f, 0.055f, 0.09f), dawn = new Color(0.40f, 0.33f, 0.36f),
              day = new Color(0.42f, 0.49f, 0.52f), dusk = new Color(0.48f, 0.34f, 0.25f);
        SetDayColours(sky.fogColor5, night, dawn, day, dusk, 1f, 1f);
        SetDayColours(sky.fogColor4, night, dawn, day, dusk, 0.9f, 0.9f);
        SetDayColours(sky.fogColor3, night, dawn, day, dusk, 0.8f, 0.72f);
        SetDayColours(sky.fogColor2, night, dawn, day, dusk, 0.7f, 0.35f);
        EditorUtility.SetDirty(sky);
        return sky;
    }

    private static void SetConstant(VariableProperty p, float value)
    {
        p.overrideValue = true;
        p.mode = VariableProperty.Mode.constant;
        p.floatVal = value;
    }

    // One fog colour through the day (COZY time 0 = midnight, 0.25 ≈ sunrise, 0.75 ≈ sunset), scaled by `shade`,
    // with a fixed opacity.
    private static void SetDayColours(VariableProperty p, Color night, Color dawn, Color day, Color dusk, float shade, float alpha)
    {
        Color S(Color c) => new Color(c.r * shade, c.g * shade, c.b * shade);
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(S(night), 0f), new GradientColorKey(S(night), 0.2f), new GradientColorKey(S(dawn), 0.26f),
                new GradientColorKey(S(day), 0.34f), new GradientColorKey(S(day), 0.66f), new GradientColorKey(S(dusk), 0.74f),
                new GradientColorKey(S(night), 0.8f),
            },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) });
        p.overrideValue = true;
        p.mode = VariableProperty.Mode.interpolate;
        p.gradientVal = g;
    }

    // A COZY Atmosphere module on an area: inside it (fading out over the area's edge) the sky is the normal one.
    // Added while the object is off so COZY registers it with its profile already set.
    private static void AddAreaSky(CozyBiome area, AtmosphereProfile normal)
    {
        GameObject go = area.gameObject;
        CozyAtmosphereModule sky = go.GetComponent<CozyAtmosphereModule>();
        if (sky == null)
        {
            bool wasActive = go.activeSelf;
            go.SetActive(false);
            sky = Undo.AddComponent<CozyAtmosphereModule>(go);
            sky.atmosphereProfile = normal;
            go.SetActive(wasActive);
        }
        else sky.atmosphereProfile = normal;
        EditorUtility.SetDirty(sky);
    }

    private static float GetFogDensity(FXProfile fx)
    {
        SerializedProperty fog = new SerializedObject(fx).FindProperty("fogDensity");
        return fog != null ? fog.FindPropertyRelative("value").floatValue : -1f;
    }

    private static void SetFogDensity(FXProfile fx, float density)
    {
        var so = new SerializedObject(fx);
        SerializedProperty fog = so.FindProperty("fogDensity");
        if (fog == null) { Debug.LogWarning($"[WeatherSetup] {fx.name} has no Fog Density."); return; }
        fog.FindPropertyRelative("value").floatValue = density;
        fog.FindPropertyRelative("overrideValue").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static WeatherProfile Load(string path) => AssetDatabase.LoadAssetAtPath<WeatherProfile>(path);

    private static SerializedProperty AddRegion(SerializedProperty regions, string name, CozyBiome biome)
    {
        int i = regions.arraySize;
        regions.InsertArrayElementAtIndex(i);
        SerializedProperty r = regions.GetArrayElementAtIndex(i);
        r.FindPropertyRelative("name").stringValue = name;
        r.FindPropertyRelative("biome").objectReferenceValue = biome;
        r.FindPropertyRelative("unlit").ClearArray();
        r.FindPropertyRelative("relit").ClearArray();
        return r;
    }

    private static void Add(SerializedProperty list, string profilePath, float weight, float minMinutes, float maxMinutes)
    {
        var profile = Load(profilePath);
        if (profile == null) { Debug.LogWarning($"[WeatherSetup] {profilePath} not found — left out of the list."); return; }
        int i = list.arraySize;
        list.InsertArrayElementAtIndex(i);
        SerializedProperty e = list.GetArrayElementAtIndex(i);
        e.FindPropertyRelative("profile").objectReferenceValue = profile;
        e.FindPropertyRelative("weight").floatValue = weight;
        e.FindPropertyRelative("minMinutes").floatValue = minMinutes;
        e.FindPropertyRelative("maxMinutes").floatValue = maxMinutes;
    }
}
