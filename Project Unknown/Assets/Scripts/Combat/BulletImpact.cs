// Lanternwake - BulletImpact
// What a bullet does where it lands, on every PC by itself (each flies its own copy of the shot): dust and sparks on
// rock, splinters on wood, a puff on sand or grass, a splash in the sea, pale wisps on a creature (no blood), with a
// short sound, and a small dark mark on wood and rock that shrinks away after 8 seconds. Reused from the EffectPool.
// Placeholder looks from Unity shapes: to use a proper VFX later, change what Make() builds for that surface.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class BulletImpact
{
    private const float EffectSeconds = 1.3f, MarkSeconds = 8f;
    private const int MaxMarks = 30;

    private static readonly Dictionary<Color, Material> matte = new Dictionary<Color, Material>();
    private static readonly List<(GameObject go, float gone)> marks = new List<(GameObject go, float gone)>();
    private static Material spark;
    private static Mesh ball, cube, disc;

    // Play Mode starts without a domain reload in this project, so forget the last session's marks.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => marks.Clear();

    /// <summary>Shows a hit. size = 1 for a bullet, smaller for one pellet of many; sound = play its sound too.</summary>
    public static void Play(SurfaceKind kind, Vector3 at, Vector3 normal, float size, bool sound)
    {
        if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
        GameObject go = EffectPool.Get("Impact " + kind, () => Make(kind), at + normal * 0.02f, Quaternion.LookRotation(normal));
        go.transform.localScale = Vector3.one * size;
        EffectPool.ReleaseAfter(go, EffectSeconds);
        if (kind == SurfaceKind.Rock || kind == SurfaceKind.Wood) Mark(at, normal, size);
        if (sound && kind != SurfaceKind.Creature)   // a creature has its own hit sound
            Sfx.PlayClip(WeaponSounds.Impact(kind), "impact_" + kind, at, 0.5f, 35f, 0.1f);
    }

    private static void Mark(Vector3 at, Vector3 normal, float size)
    {
        // Ones whose time is up are back in the pool already (and may be in use again): just forget them.
        marks.RemoveAll(m => m.go == null || m.gone <= Time.time);
        if (marks.Count >= MaxMarks) { EffectPool.Release(marks[0].go); marks.RemoveAt(0); }
        GameObject go = EffectPool.Get("Bullet Mark", MakeMark, at + normal * 0.003f, Quaternion.FromToRotation(Vector3.up, normal));
        go.transform.localScale = Vector3.one * size;
        EffectPool.ReleaseAfter(go, MarkSeconds);
        marks.Add((go, Time.time + MarkSeconds));
    }

    // ============ The looks ============
    private static GameObject Make(SurfaceKind kind)
    {
        FindShapes();
        var root = new GameObject("Impact");
        root.SetActive(false);   // a particle system can't be set up while it's playing
        switch (kind)
        {
            case SurfaceKind.Wood:
                Burst(root, cube, Matte(new Color(0.72f, 0.52f, 0.32f)), 9, 40f, 2f, 4.5f, 0.35f, 0.7f, new Vector3(0.012f, 0.012f, 0.07f), 1f);
                Burst(root, ball, Matte(new Color(0.78f, 0.66f, 0.5f)), 4, 30f, 0.4f, 1f, 0.3f, 0.5f, Vector3.one * 0.09f, 0f);
                break;
            case SurfaceKind.Sand:
                Burst(root, ball, Matte(new Color(0.87f, 0.77f, 0.56f)), 12, 28f, 0.8f, 2.8f, 0.35f, 0.7f, Vector3.one * 0.1f, 0.6f);
                break;
            case SurfaceKind.Grass:
                Burst(root, ball, Matte(new Color(0.42f, 0.33f, 0.22f)), 7, 30f, 0.8f, 2.4f, 0.3f, 0.6f, Vector3.one * 0.07f, 0.8f);
                Burst(root, cube, Matte(new Color(0.4f, 0.56f, 0.27f)), 6, 40f, 1.2f, 2.8f, 0.4f, 0.7f, new Vector3(0.012f, 0.004f, 0.06f), 0.8f);
                break;
            case SurfaceKind.Water:
                Burst(root, ball, Matte(new Color(0.86f, 0.95f, 0.96f)), 14, 14f, 2f, 4.5f, 0.4f, 0.8f, Vector3.one * 0.08f, 1f);
                Burst(root, ball, Matte(new Color(0.93f, 0.98f, 0.98f)), 10, 70f, 0.8f, 1.6f, 0.25f, 0.45f, Vector3.one * 0.07f, 0.5f);
                break;
            case SurfaceKind.Creature:
                Burst(root, ball, Matte(new Color(0.86f, 0.9f, 0.93f)), 7, 45f, 0.5f, 1.5f, 0.4f, 0.8f, Vector3.one * 0.12f, -0.1f);
                break;
            default:
                Burst(root, ball, Matte(new Color(0.6f, 0.6f, 0.58f)), 8, 32f, 0.6f, 2f, 0.35f, 0.7f, Vector3.one * 0.1f, 0.1f);
                Burst(root, cube, Spark(), 4, 50f, 4f, 8f, 0.12f, 0.25f, new Vector3(0.008f, 0.008f, 0.05f), 0.6f);
                break;
        }
        return root;
    }

    // One burst of little shapes thrown out along the surface's normal, each shrinking to nothing.
    private static void Burst(GameObject root, Mesh mesh, Material material, int count, float angle, float slow, float fast,
                              float shortest, float longest, Vector3 size, float gravity)
    {
        var go = new GameObject("Bits");
        go.transform.SetParent(root.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = true;   // switched on by the pool = plays
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = count;
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startSpeed = new ParticleSystem.MinMaxCurve(slow, fast);
        main.gravityModifier = gravity;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(size.x * 0.6f, size.x * 1.2f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(size.y * 0.6f, size.y * 1.2f);
        main.startSizeZ = new ParticleSystem.MinMaxCurve(size.z * 0.6f, size.z * 1.2f);
        main.startRotation3D = true;
        var any = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationX = any; main.startRotationY = any; main.startRotationZ = any;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = 0.01f;
        var shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
        Look(go, mesh, material, ParticleSystemRenderSpace.World);
    }

    // The mark is one still particle, so its shrinking away needs no script of its own.
    private static GameObject MakeMark()
    {
        FindShapes();
        var go = new GameObject("Mark");
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = MarkSeconds;
        main.loop = false;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 1;
        main.startLifetime = MarkSeconds;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = main.startSizeZ = 0.05f;
        main.startSizeY = 0.002f;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var shape = ps.shape;
        shape.enabled = false;
        var shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.75f, 1f, 0f, 0f), new Keyframe(1f, 0f)));
        Look(go, disc, Matte(new Color(0.12f, 0.1f, 0.09f)), ParticleSystemRenderSpace.Local);
        return go;
    }

    private static void Look(GameObject go, Mesh mesh, Material material, ParticleSystemRenderSpace space)
    {
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = mesh;
        r.sharedMaterial = material;
        r.alignment = space;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Material Matte(Color colour)
    {
        if (matte.TryGetValue(colour, out Material m) && m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Smoothness", 0.1f);
        matte[colour] = m;
        return m;
    }

    private static Material Spark()
    {
        if (spark != null) return spark;
        spark = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        spark.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f));
        return spark;
    }

    private static void FindShapes()
    {
        if (ball == null) ball = Shape(PrimitiveType.Sphere);
        if (cube == null) cube = Shape(PrimitiveType.Cube);
        if (disc == null) disc = Shape(PrimitiveType.Cylinder);
    }

    private static Mesh Shape(PrimitiveType type)
    {
        GameObject temp = GameObject.CreatePrimitive(type);
        temp.SetActive(false);   // its collider mustn't be there for even a frame
        Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(temp);
        return mesh;
    }
}
