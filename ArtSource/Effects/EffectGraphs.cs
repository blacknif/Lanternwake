// Lanternwake - EffectGraphs
// Builds the game's effect graphs (.vfx) by script, so a new effect starts from the same few lines as the others. The files it
// makes are ordinary Visual Effect Graphs: open them, tweak them, add to them.
// It runs in Claude's small test project, not in the game: VFX Graph only lets its own test code (this assembly's name) build
// graphs. Building one again overwrites changes made by hand, so say which one, never "all", once Jovan has tuned them.
// Every graph points along +Z: a shot's direction, or away from the surface that was hit.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEditor.VFX.Block;
using UnityEngine;
using UnityEngine.VFX;

class Graph
{
    public const string Art = "Assets/Art/Effects/", Out = "Assets/Resources/Effects/";
    private readonly VFXGraph graph; private readonly VisualEffectResource resource; private readonly string path;
    private readonly Dictionary<string, VFXParameter> sliders = new Dictionary<string, VFXParameter>();
    private int column;

    public Graph(string name)
    {
        Directory.CreateDirectory(Out); path = Out + name + ".vfx";
        VisualEffectAsset asset = VisualEffectAssetEditorUtility.CreateNewAsset(path);
        resource = asset.GetResource(); graph = resource.GetGraph(); graph.RemoveAllChildren();
    }
    public void Save() { graph.SetExpressionGraphDirty(); resource.WriteAssetWithSubAssets(); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); Debug.Log("FX built " + path); }

    /// <summary>A slider or colour that shows in the Inspector and that the game can set.</summary>
    public Graph Slider<T>(string name, T value, string help)
    {
        var p = ScriptableObject.CreateInstance<VFXParameter>(); p.Init(typeof(T)); graph.AddChild(p);
        p.SetSettingValue("m_ExposedName", name); p.SetSettingValue("m_Exposed", true); p.value = value; p.tooltip = help; p.position = new Vector2(-460, sliders.Count * 110); p.CreateDefaultNode(p.position); sliders[name] = p; return this;
    }
    public VFXSlot Of(string slider) => sliders[slider].outputSlots[0];

    public static void Put(VFXSlot slot, object v, Graph g)
    {
        if (v is Link l) { if (!slot.Link(g.Of(l.slider))) throw new Exception("can't link " + l.slider + " to " + slot.name); return; }
        Type want = slot.property.type;
        if (v is int i && want == typeof(float)) v = (float)i;
        if (v is int k && want == typeof(uint)) v = (uint)k;
        if (v is Color c && want == typeof(Vector3)) v = new Vector3(c.r, c.g, c.b);
        if (v is Vector3 d && want != typeof(Vector3)) v = want == typeof(DirectionType) ? new DirectionType { direction = d } : want == typeof(Vector) ? new Vector { vector = d } : want == typeof(Position) ? new Position { position = d } : v;
        slot.value = v;
    }
    public struct Link { public string slider; }
    public static Link By(string slider) => new Link { slider = slider };

    // ---- one kind of particle, from its birth to how it's drawn ----
    public class Bits
    {
        public Graph g; public VFXBasicSpawner spawn; public VFXBasicInitialize born; public VFXBasicUpdate live; public VFXContext draw;
        private static T New<T>() where T : ScriptableObject => ScriptableObject.CreateInstance<T>();
        private VFXBlock Add(VFXContext to, VFXBlock b, object[] settings, object[] values)
        {
            for (int i = 0; i < settings.Length; i += 2) b.SetSettingValue((string)settings[i], settings[i + 1]);
            to.AddChild(b); for (int i = 0; i < values.Length; i++) if (values[i] != null) Put(b.inputSlots[i], values[i], g); return b;
        }
        private static object[] S(params object[] s) => s;
        public Bits Set(string what, object v) { Add(born, New<SetAttribute>(), S("attribute", what), S(v)); return this; }
        public Bits Set(string what, object a, object b, bool each = false) { Add(born, New<SetAttribute>(), S("attribute", what, "Random", each ? RandomMode.PerComponent : RandomMode.Uniform), S(a, b)); return this; }
        public Bits Times(string what, object v) { Add(born, New<SetAttribute>(), S("attribute", what, "Composition", AttributeCompositionMode.Multiply), S(v)); return this; }
        public Bits Tint(object v) { Add(draw, New<SetAttribute>(), S("attribute", "color", "Composition", AttributeCompositionMode.Multiply), S(v)); return this; }
        public Bits Drag(float v) { Add(live, New<Drag>(), S(), S(v)); return this; }
        public Bits Fall(float metres) { VFXBlock b = Add(live, New<Force>(), S(), S(new Vector3(0, -metres, 0))); b.inputSlots[0].space = VFXSpace.World; return this; }
        public Bits Swirl(float strength, float drag, float size) { VFXBlock b = Add(live, New<Turbulence>(), S(), S(null, strength, drag, size)); b.inputSlots[0].space = VFXSpace.World; return this; }
        public Bits Over(string what, params float[] k)      // time, value, time, value... over its life
        {
            var keys = new Keyframe[k.Length / 2]; for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(k[2 * i], k[2 * i + 1]);
            var c = new AnimationCurve(keys); for (int i = 0; i < keys.Length; i++) { AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear); }
            Add(draw, New<AttributeFromCurve>(), S("attribute", what, "Mode", AttributeFromCurve.ComputeMode.Uniform, "Composition", what == "texIndex" ? AttributeCompositionMode.Overwrite : AttributeCompositionMode.Multiply), S(c)); return this;
        }
        public Bits Fade(params (float at, Color colour)[] k)
        {
            var gr = new Gradient(); gr.SetKeys(k.Select(x => new GradientColorKey(x.colour, x.at)).ToArray(), k.Select(x => new GradientAlphaKey(x.colour.a, x.at)).ToArray());
            Add(draw, New<ColorOverLife>(), S(), S(gr)); return this;
        }
        public Bits Face(Orient.Mode how, object axis = null, bool world = false) { VFXBlock b = Add(draw, New<Orient>(), S("mode", how), axis == null ? S() : S(axis)); if (axis != null) b.inputSlots[0].space = world ? VFXSpace.World : VFXSpace.Local; return this; }
        public Bits NearFade(float gone, float there) { Add(draw, New<CameraFade>(), S(), S(gone, there)); return this; }
        public Bits World() { born.space = VFXSpace.World; return this; }
        public Bits From(VFXSpace space) { foreach (VFXBlock b in born.children) foreach (VFXSlot s in b.inputSlots) if (s.spaceable) s.space = space; return this; }
    }

    /// <summary>A burst of flat pictures. sheet = how many frames across and down.</summary>
    public Bits Pictures(string title, object count, string picture, int sheet, string blend = "Alpha", bool soft = false, float delay = 0f, float rate = 0f, float seconds = 0f)
    {
        var o = ScriptableObject.CreateInstance<VFXPlanarPrimitiveOutput>(); o.SetSettingValue("blendMode", Enum.Parse(typeof(VFXAbstractRenderedOutput.BlendMode), blend)); if (sheet > 1) o.SetSettingValue("uvMode", VFXAbstractParticleOutput.UVMode.Flipbook); if (soft) o.SetSettingValue("useSoftParticle", true);
        o.SetSettingValue("cullMode", VFXAbstractRenderedOutput.CullMode.Off);
        // The sea draws at 3002 and Mistwood's water at 3003, over anything see-through drawn before them. Smoke first, fire on top.
        o.SetSettingValue("sortingPriority", picture == "FX_Flash" || picture == "FX_Flame" || picture == "FX_Spark" ? 42 : picture == "FX_Splash" ? 41 : 40);
        Bits b = System(title, count, o, delay, rate, seconds);
        foreach (VFXSlot s in o.inputSlots) { if (s.name == "mainTexture") s.value = picture == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Art + picture + ".png"); else if (s.name == "flipBookSize") s.value = s.property.type == typeof(Vector2) ? (object)new Vector2(sheet, sheet) : new FlipBook { x = sheet, y = sheet }; else if (s.name.StartsWith("softParticle")) s.value = 0.2f; }
        return b;
    }
    /// <summary>A burst of little models, lit like the rest of the world.</summary>
    public Bits Models(string title, object count, string model, float smooth = 0.1f)
    {
        Type t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.VFX.URP.VFXURPLitMeshOutput")).First(x => x != null); var o = (VFXContext)ScriptableObject.CreateInstance(t); o.SetSettingValue("blendMode", VFXAbstractRenderedOutput.BlendMode.Opaque); o.SetSettingValue("cullMode", VFXAbstractRenderedOutput.CullMode.Off); o.SetSettingValue("useBaseColorMap", Enum.ToObject(o.GetSetting("useBaseColorMap").field.FieldType, 0));
        Bits b = System(title, count, o, 0, 0, 0);
        foreach (VFXSlot s in o.inputSlots) { if (s.name == "mesh") s.value = AssetDatabase.LoadAllAssetsAtPath(Art + model + ".obj").OfType<Mesh>().First(); else if (s.name == "smoothness") s.value = smooth; else if (s.name == "metallic") s.value = 0f; }
        return b;
    }
    private Bits System(string title, object count, VFXContext draw, float delay, float rate, float seconds)
    {
        var b = new Bits { g = this, spawn = ScriptableObject.CreateInstance<VFXBasicSpawner>(), born = ScriptableObject.CreateInstance<VFXBasicInitialize>(), live = ScriptableObject.CreateInstance<VFXBasicUpdate>(), draw = draw };
        float x = column++ * 560; b.spawn.position = new Vector2(x, 0); b.born.position = new Vector2(x, 320); b.live.position = new Vector2(x, 1100); draw.position = new Vector2(x, 1500);
        graph.AddChild(b.spawn); graph.AddChild(b.born); graph.AddChild(b.live); graph.AddChild(draw); b.spawn.label = title; draw.label = title;
        b.spawn.SetSettingValue("loopDuration", VFXBasicSpawner.LoopMode.Constant); b.spawn.SetSettingValue("loopCount", VFXBasicSpawner.LoopMode.Constant); b.spawn.inputSlots.First(s => s.name == "LoopDuration").value = seconds > 0 ? seconds : 0.5f; b.spawn.inputSlots.First(s => s.name == "LoopCount").value = 1;
        VFXBlock from = rate > 0 ? ScriptableObject.CreateInstance<VFXSpawnerConstantRate>() : (VFXBlock)ScriptableObject.CreateInstance<VFXSpawnerBurst>(); b.spawn.AddChild(from); if (rate > 0) Put(from.inputSlots[0], count, this); else { Put(from.inputSlots[0], count, this); from.inputSlots[1].value = delay; }
        b.spawn.LinkTo(b.born); b.born.LinkTo(b.live); b.live.LinkTo(draw);
        b.born.SetSettingValue("capacity", 64u); b.born.SetSettingValue("boundsMode", BoundsSettingMode.Manual); VFXSlot box = b.born.inputSlots.First(s => s.name == "bounds"); box.value = new AABox { center = new Vector3(0, 0, 0.5f), size = new Vector3(5, 5, 6) };
        return b;
    }
}

static class EffectGraphs
{
    private static readonly Color White = Color.white, Clear = new Color(1, 1, 1, 0);
    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    private static Color Hot(float k) => new Color(k, k, k, 1);

    // Painted smoke: plays its 36 pictures once over its life, lit by the game's own light colour.
    private static Graph.Bits Puff(Graph.Bits b, float near = 0.2f)
    {
        b.Face(Orient.Mode.FaceCameraPlane).Over("texIndex", 0, 0, 1, 34.9f).Set("angleZ", -180, 180).Set("angularVelocityZ", -25, 25);
        return b.Tint(Graph.By("Light")).NearFade(near, near * 3f);
    }

    public static void Shot()
    {
        Graph g = new Graph("Shot")
            .Slider("Size", 1f, "How big the whole shot is. 1 = the Revolver").Slider("Flash", 2.4f, "How bright the fire is").Slider("Flames", 2f, "Tongues of flame out of the barrel")
            .Slider("Sparks", 14f, "Hot grains of powder").Slider("Smoke", 11f, "Puffs thrown forward").Slider("Hanging Smoke", 5f, "Puffs that stay and drift")
            .Slider("Smoke Colour", new Color(0.93f, 0.90f, 0.86f), "Powder smoke: a warm white").Slider("Light", White, "Set by the game: how light it is here, so smoke isn't white at night");
        g.Pictures("1 Flash, seen along the barrel", 1, "FX_Flash", 2).Set("lifetime", 0.045f, 0.06f).Set("position", V(0, 0, 0.03f)).Set("texIndex", 0, 3.99f).Set("angleZ", -180, 180).Set("size", 0.30f, 0.40f).Times("size", Graph.By("Size"))
            .Face(Orient.Mode.FaceCameraPlane).Over("size", 0, 0.65f, 0.4f, 1.1f, 1, 0.75f).Set("color", Graph.By("Flash"));
        g.Pictures("2 Flames, seen from the side", Graph.By("Flames"), "FX_Flame", 2).Set("lifetime", 0.04f, 0.065f).Set("texIndex", 0, 3.99f).Set("pivotY", -0.48f).Set("size", 0.38f, 0.58f).Times("size", Graph.By("Size")).Set("scaleX", 0.75f, 1.1f)
            .Face(Orient.Mode.FixedAxis, V(0, 0, 1)).Over("size", 0, 0.5f, 0.35f, 1.05f, 1, 0.8f).Set("color", Graph.By("Flash"));
        g.Pictures("3 Sparks", Graph.By("Sparks"), "FX_Spark", 1, "Additive").Set("lifetime", 0.10f, 0.30f).Set("velocity", V(-1.7f, -1.4f, 3f), V(1.7f, 1.9f, 11f), true).Times("velocity", Graph.By("Size")).Set("size", 0.035f, 0.075f).Set("scaleX", 0.22f)
            .Drag(3.5f).Fall(7f).Face(Orient.Mode.AlongVelocity).Over("size", 0, 1, 0.5f, 0.8f, 1, 0).Set("color", Hot(2.2f));
        Puff(g.Pictures("4 Smoke, thrown forward", Graph.By("Smoke"), "FX_Smoke", 6, soft: true, delay: 0.04f).Set("lifetime", 0.45f, 1.0f).Set("position", V(-0.02f, -0.02f, 0.02f), V(0.02f, 0.02f, 0.14f), true).Set("velocity", V(-0.55f, -0.40f, 0.8f), V(0.55f, 0.60f, 5.5f), true).Times("velocity", Graph.By("Size"))
            .Set("size", 0.16f, 0.34f).Times("size", Graph.By("Size")).Set("color", Graph.By("Smoke Colour")).Drag(5.5f).Fall(-0.35f)).Over("size", 0, 0.55f, 0.35f, 1, 1, 1.25f).Fade((0, new Color(1, 0.62f, 0.30f, 0.95f)), (0.14f, new Color(1, 0.90f, 0.78f, 0.9f)), (0.3f, new Color(1, 1, 1, 0.85f)), (1, new Color(1, 1, 1, 0.55f)));
        Puff(g.Pictures("5 Smoke, hanging in the air", Graph.By("Hanging Smoke"), "FX_Smoke", 6, soft: true, delay: 0.06f).Set("lifetime", 1.3f, 2.3f).Set("position", V(-0.05f, -0.03f, 0.05f), V(0.05f, 0.06f, 0.35f), true).Set("velocity", V(-0.12f, 0.02f, 0.10f), V(0.12f, 0.16f, 0.9f), true)
            .Set("size", 0.22f, 0.40f).Times("size", Graph.By("Size")).Set("color", Graph.By("Smoke Colour")).Drag(1.4f).Fall(-0.10f).Swirl(0.35f, 1f, 1.2f)).Over("size", 0, 0.6f, 1, 1.5f).Fade((0, new Color(1, 1, 1, 0)), (0.12f, new Color(1, 1, 1, 0.42f)), (1, new Color(1, 1, 1, 0.12f)));
        g.Save();
    }

    public static void Wisp()
    {
        Graph g = new Graph("Wisp").Slider("Size", 1f, "How thick the thread of smoke is").Slider("Puffs", 16f, "Puffs a second").Slider("Smoke Colour", new Color(0.93f, 0.90f, 0.86f), "").Slider("Light", White, "Set by the game");
        Puff(g.Pictures("A thread of smoke that follows the barrel", Graph.By("Puffs"), "FX_Smoke", 6, soft: true, rate: 1, seconds: 0.9f).World().Set("lifetime", 0.7f, 1.3f).Set("position", V(0, 0, 0)).From(VFXSpace.Local).Set("size", 0.035f, 0.06f).Times("size", Graph.By("Size")).Set("color", Graph.By("Smoke Colour"))
            .Drag(1.2f).Fall(-0.55f).Swirl(0.8f, 1.2f, 2.5f), 0.08f).Over("size", 0, 0.5f, 1, 2.6f).Fade((0, new Color(1, 1, 1, 0.55f)), (0.6f, new Color(1, 1, 1, 0.4f)), (1, Clear));
        g.Save();
    }

    // What flies off a surface: dust, bits of it, and hot sparks on stone.
    private static Graph Hit(string name, int dust, Color dustColour, float dustSize, float dustSpeed)
    {
        Graph g = new Graph(name).Slider("Dust", (float)dust, "Puffs of dust").Slider("Dust Colour", dustColour, "").Slider("Light", White, "Set by the game");
        Puff(g.Pictures("Dust", Graph.By("Dust"), "FX_Smoke", 6, soft: true).Set("lifetime", 0.45f, 0.95f).Set("position", V(-0.02f, -0.02f, 0.02f), V(0.02f, 0.02f, 0.06f), true).Set("velocity", V(-1.1f, -1.1f, 0.3f) * dustSpeed, V(1.1f, 1.1f, 3.2f) * dustSpeed, true)
            .Set("size", dustSize * 0.6f, dustSize * 1.3f).Set("color", Graph.By("Dust Colour")).Drag(5f).Fall(0.5f)).Over("size", 0, 0.45f, 0.3f, 1, 1, 1.25f).Fade((0, new Color(1, 1, 1, 0.9f)), (0.4f, new Color(1, 1, 1, 0.75f)), (1, new Color(1, 1, 1, 0.25f)));
        return g;
    }
    private static Graph.Bits Bits(Graph g, string title, int count, string model, Color a, Color b, Vector3 scale, float speed)
    {
        return g.Models(title, count, model).Set("lifetime", 0.45f, 0.95f).Set("position", V(-0.01f, -0.01f, 0.02f), V(0.01f, 0.01f, 0.03f), true).Set("velocity", V(-1.5f, -1.5f, 1f) * speed, V(1.5f, 1.5f, 3.6f) * speed, true).Set("angle", V(0, 0, 0), V(360, 360, 360), true).Set("angularVelocity", V(-700, -700, -700), V(700, 700, 700), true)
            .Set("size", 0.6f, 1.25f).Set("scale", scale).Set("color", new Vector3(a.r, a.g, a.b), new Vector3(b.r, b.g, b.b)).Drag(0.6f).Fall(9.81f).Over("size", 0, 1, 0.75f, 1, 1, 0);
    }
    private static void Star(Graph g, float size, float bright, Color colour) => g.Pictures("Flash where it lands", 1, "FX_Flash", 2, "Additive").Set("lifetime", 0.05f, 0.07f).Set("position", V(0, 0, 0.04f)).Set("texIndex", 0, 3.99f).Set("angleZ", -180, 180).Set("size", size * 0.8f, size * 1.2f).Set("color", new Vector3(colour.r, colour.g, colour.b) * bright).Face(Orient.Mode.FaceCameraPlane).Over("size", 0, 0.7f, 0.4f, 1, 1, 0.3f);

    public static void HitStone()
    {
        Graph g = Hit("Hit Stone", 11, new Color(0.70f, 0.69f, 0.66f), 0.22f, 1f); Bits(g, "Chips", 8, "FX_Chip", new Color(0.45f, 0.45f, 0.43f), new Color(0.68f, 0.67f, 0.63f), V(0.035f, 0.03f, 0.035f), 1.1f); Star(g, 0.14f, 1.6f, White);
        g.Pictures("Sparks", 7, "FX_Spark", 1, "Additive").Set("lifetime", 0.10f, 0.28f).Set("velocity", V(-4, -4, 1.5f), V(4, 4, 7), true).Set("size", 0.04f, 0.085f).Set("scaleX", 0.18f).Set("color", Hot(2.2f)).Drag(2f).Fall(9.81f).Face(Orient.Mode.AlongVelocity).Over("size", 0, 1, 1, 0);
        g.Save();
    }
    public static void HitWood() { Graph g = Hit("Hit Wood", 8, new Color(0.80f, 0.68f, 0.50f), 0.17f, 0.8f); Bits(g, "Splinters", 12, "FX_Splinter", new Color(0.55f, 0.36f, 0.20f), new Color(0.88f, 0.68f, 0.42f), V(0.17f, 0.17f, 0.11f), 1.15f); g.Save(); }
    public static void HitSand() { Graph g = Hit("Hit Sand", 15, new Color(0.90f, 0.80f, 0.60f), 0.24f, 1f); Bits(g, "Grains", 14, "FX_Chip", new Color(0.78f, 0.66f, 0.45f), new Color(0.95f, 0.86f, 0.66f), V(0.018f, 0.018f, 0.018f), 1f); g.Save(); }
    public static void HitGrass()
    {
        Graph g = Hit("Hit Grass", 9, new Color(0.50f, 0.40f, 0.28f), 0.19f, 0.8f); Bits(g, "Earth", 7, "FX_Chip", new Color(0.26f, 0.18f, 0.11f), new Color(0.42f, 0.30f, 0.19f), V(0.03f, 0.03f, 0.03f), 0.95f);
        Bits(g, "Blades of grass", 10, "FX_Leaf", new Color(0.30f, 0.46f, 0.18f), new Color(0.58f, 0.72f, 0.30f), V(0.12f, 0.12f, 0.10f), 0.9f).Drag(2.2f); g.Save();
    }
    public static void HitWater()
    {
        Graph g = new Graph("Hit Water").Slider("Light", White, "Set by the game"); Color foam = new Color(0.90f, 0.97f, 1f);
        g.Pictures("Crown of water", 1, "FX_Splash", 4).Set("lifetime", 0.55f, 0.65f).Set("pivotY", -0.47f).Set("size", 0.60f, 0.80f).Set("color", foam).Face(Orient.Mode.FixedAxis, V(0, 1, 0), true).Over("texIndex", 0, 0, 1, 15.9f).Tint(Graph.By("Light"));
        g.Pictures("Ripples", 2, "FX_Ring", 1).Set("lifetime", 0.6f, 1.1f).Set("position", V(0, 0, 0.015f)).Set("size", 0.55f, 0.9f).Set("angleZ", -180, 180).Set("color", foam).Over("size", 0, 0.2f, 0.4f, 0.75f, 1, 1.2f).Fade((0, new Color(1, 1, 1, 0.9f)), (0.5f, new Color(1, 1, 1, 0.6f)), (1, Clear)).Tint(Graph.By("Light"));
        g.Models("Drops", 12, "FX_Chip", 0.9f).Set("lifetime", 0.4f, 0.75f).Set("velocity", V(-1.3f, -1.3f, 2f), V(1.3f, 1.3f, 4.4f), true).Set("size", 0.6f, 1.2f).Set("scale", V(0.022f, 0.028f, 0.022f)).Set("color", new Vector3(0.82f, 0.94f, 1f)).Fall(9.81f).Over("size", 0, 1, 0.7f, 1, 1, 0);
        g.Save();
    }
    public static void HitCreature() { Graph g = Hit("Hit Creature", 10, new Color(0.88f, 0.92f, 0.95f), 0.21f, 0.75f); Star(g, 0.30f, 1.7f, new Color(1f, 0.95f, 0.85f)); g.Save(); }

    // Blade on blade.
    public static void Clash()
    {
        Graph g = new Graph("Clash").Slider("Sparks", 22f, "Sparks thrown off the blades"); Star(g, 0.34f, 2f, White);
        g.Pictures("Sparks", Graph.By("Sparks"), "FX_Spark", 1, "Additive").Set("lifetime", 0.15f, 0.42f).Set("velocity", V(-3.6f, -3.6f, 0.5f), V(3.6f, 3.6f, 4.5f), true).Set("size", 0.05f, 0.10f).Set("scaleX", 0.16f).Set("color", Hot(2.4f)).Drag(1.5f).Fall(9.81f).Face(Orient.Mode.AlongVelocity).Over("size", 0, 1, 1, 0);
        g.Save();
    }

    // How Unity should read the pictures and models, and the material the bullet marks wear.
    public static void Setup()
    {
        foreach (string f in Directory.GetFiles(Graph.Art, "*.png"))
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); bool bumps = f.Contains("_Normal"); t.textureType = bumps ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = !bumps; t.alphaIsTransparency = !bumps; t.wrapMode = TextureWrapMode.Clamp; t.mipmapEnabled = true; t.maxTextureSize = 2048; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport();
        }
        foreach (string f in Directory.GetFiles(Graph.Art, "*.obj")) { var m = (ModelImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Calculate; m.normalSmoothingAngle = 0; m.SaveAndReimport(); }
        const string path = Graph.Out + "BulletMark.mat"; Directory.CreateDirectory(Graph.Out); var mat = AssetDatabase.LoadAssetAtPath<Material>(path); if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Graph.Art + "FX_Marks.png")); mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Graph.Art + "FX_Marks_Normal.png")); mat.SetColor("_BaseColor", White); mat.SetFloat("_Smoothness", 0.05f); mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetFloat("_BlendModePreserveSpecular", 0); mat.SetFloat("_Cull", 2);
        BaseShaderGUIFix(mat); EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
    }
    private static void BaseShaderGUIFix(Material m)      // what the Inspector does when you pick Transparent
    {
        m.SetOverrideTag("RenderType", "Transparent"); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_NORMALMAP"); m.DisableKeyword("_ALPHATEST_ON"); m.renderQueue = 2990; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
    }

    public static void All() { AssetDatabase.Refresh(); Setup(); foreach (Action a in new Action[] { Shot, Wisp, HitStone, HitWood, HitSand, HitGrass, HitWater, HitCreature, Clash }) try { a(); } catch (Exception e) { Debug.LogError("FX failed " + a.Method.Name + " " + e); } AssetDatabase.SaveAssets(); }
    public static void BuildAndLook() { All(); EffectShots.Look(); }
}
