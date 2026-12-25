// Lanternwake - CoachGun
// The break-open shotgun's moving parts and its shell-by-shell reload, as looks: how far the barrels drop, where the
// left hand goes for each shell, the shell in its fingers, and the spent shells flying out. PlayerWeapons runs the
// reload (the host loads each shell) and calls this on every PC to show it.
// A model for it (the stand-in from Lanternwake → Combat → Create Coach Shotgun, or a real one later) needs a child
// named "Barrels" whose pivot is the hinge, with "Shell_L" and "Shell_R" inside it at the chambers; it may have "Hammer_L",
// "Hammer_R", "Trigger_L" and "Trigger_R" too (each turning about its own X). Points here are in
// the item's own space (metres: right, up, forward; the grip at the pivot, barrels along +Z).
using System.Collections.Generic;
using UnityEngine;

public static class CoachGun
{
    public enum Step : byte { None, Opening, Inserting, Closing }

    public const string BarrelsName = "Barrels";
    public static readonly string[] ShellNames = { "Shell_L", "Shell_R" };
    public static readonly Vector3 Hinge = new Vector3(0f, 0.036f, 0.112f);              // item space: where the barrels pivot, low and forward so the chambers rise clear
    public static readonly Vector3[] Chambers = { new Vector3(-0.012f, 0.026f, -0.032f), new Vector3(0.012f, 0.026f, -0.032f) };   // in Barrels
    // In Barrels: the wooden fore-end under them, and where the left hand holds it by default (close to the action, so
    // the arm reaches it without stretching; the weapon's Second Hand Point overrides it).
    public static readonly Vector3 ForeEnd = new Vector3(0f, -0.002f, 0.068f);
    public static readonly Vector3 ForeEndGrip = new Vector3(0f, -0.004f, 0.028f);
    public static readonly Vector3 Pocket = new Vector3(-0.07f, -0.22f, -0.04f);         // item space: where a new shell comes from
    public const float OpenAngle = 42f;                                                  // degrees the barrels drop
    public const float ShellLength = 0.06f;

    /// <summary>Where the left hand holds while it isn't loading (item space), the fore-end with the barrels shut.</summary>
    public static Vector3 ForeEndInItem => InItem(ForeEndGrip, 0f);

    /// <summary>The left hand's fore-end hold (item space) with the barrels dropped this far.</summary>
    public static Vector3 ForeAt(WeaponData w, float angle) =>
        Hinge + Quaternion.Euler(angle, 0f, 0f) * ((w.secondHandPoint != Vector3.zero ? w.secondHandPoint : ForeEndInItem) - Hinge);

    // A point on the barrels, in the item's space, with them dropped this far.
    private static Vector3 InItem(Vector3 barrelsPoint, float angle) => Hinge + Quaternion.Euler(angle, 0f, 0f) * barrelsPoint;
    private static Vector3 BarrelDir(float angle) => Quaternion.Euler(angle, 0f, 0f) * Vector3.forward;
    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>How far the barrels are dropped (degrees) this long into a reload step.</summary>
    public static float BarrelAngle(Step step, float age, WeaponData w)
    {
        switch (step)
        {
            case Step.Opening: return OpenAngle * Smooth(age / w.openSeconds);
            case Step.Inserting: return OpenAngle;
            case Step.Closing: return OpenAngle * (1f - Smooth(age / (w.closeSeconds * 0.6f)));   // flicked shut, quick
            default: return 0f;
        }
    }

    /// <summary>Where the left hand is (item space) this long into a reload step, and the shell it carries (item space)
    /// if it has one. Loading a shell: down to the pocket, up behind the open chamber, then pushed in.</summary>
    public static Vector3 LeftHand(Step step, float age, WeaponData w, int chamber, bool fromForeEnd,
                                   out bool shellInHand, out Vector3 shellAt, out Quaternion shellTurn)
    {
        shellInHand = false;
        shellAt = Vector3.zero;
        shellTurn = Quaternion.identity;
        float angle = BarrelAngle(step, age, w);
        // The fore-end hold (the weapon's Second Hand Point, barrels shut), dropping with the barrels as they open.
        Vector3 foreShut = w.secondHandPoint != Vector3.zero ? w.secondHandPoint : ForeEndInItem;
        Vector3 fore = Hinge + Quaternion.Euler(angle, 0f, 0f) * (foreShut - Hinge);
        Vector3 dir = BarrelDir(angle), up = Quaternion.Euler(angle, 0f, 0f) * Vector3.up;
        chamber = Mathf.Clamp(chamber, 0, Chambers.Length - 1);
        Vector3 mouth = InItem(Chambers[chamber], angle);
        // The fingers hold the shell by its base: lined up behind the chamber, then pushed home.
        Vector3 lined = mouth - dir * (ShellLength + 0.02f) + up * 0.012f, home = mouth - dir * 0.012f + up * 0.012f;

        if (step == Step.Inserting)
        {
            float t = Mathf.Clamp01(age / w.shellSeconds);
            Vector3 start = fromForeEnd ? fore : InItem(Chambers[1 - chamber], angle) - dir * 0.012f + up * 0.012f;
            Vector3 hand;
            if (t < 0.35f) hand = Vector3.Lerp(start, Pocket, Smooth(t / 0.35f));
            else if (t < 0.75f) { hand = Vector3.Lerp(Pocket, lined, Smooth((t - 0.35f) / 0.4f)); shellInHand = true; }
            else { hand = Vector3.Lerp(lined, home, Smooth((t - 0.75f) / 0.2f)); shellInHand = t < 0.95f; }
            if (shellInHand)
            {
                shellAt = hand - up * 0.012f;   // the base in the fingers, the shell pointing where it's going
                shellTurn = Quaternion.LookRotation(t < 0.6f ? Vector3.Slerp(Vector3.down, dir, Smooth((t - 0.35f) / 0.25f)) : dir, up);
            }
            return hand;
        }
        if (step == Step.Closing)
        {
            // From the last shell back to the fore-end, flicking the barrels up.
            Vector3 last = InItem(Chambers[Chambers.Length - 1], OpenAngle) - BarrelDir(OpenAngle) * 0.012f;
            return Vector3.Lerp(last, fore, Smooth(age / (w.closeSeconds * 0.5f)));
        }
        return fore;
    }

    // ---- the parts on a held copy of the gun (your view's, and your Keeper's for everyone else) ----
    private class Parts { public Transform barrels; public Quaternion rest; public GameObject[] shells; public GameObject handShell; public Transform[] hammers = new Transform[2], triggers = new Transform[2]; public Quaternion[] hammerRest = new Quaternion[2], triggerRest = new Quaternion[2]; }
    private static readonly Dictionary<Transform, Parts> parts = new Dictionary<Transform, Parts>();

    /// <summary>Poses a held copy: barrels dropped by angle, loaded chambers showing their shells, and a shell in the
    /// left hand's fingers if it's carrying one. hammers: each side's, degrees back = minus; pulled: whose trigger is
    /// pulled, by how much.</summary>
    public static void Pose(GameObject visual, float angle, int loaded, bool shellInHand, Vector3 shellAt, Quaternion shellTurn,
                            float[] hammers, int pulled, float trigger, GameObject roundModel)
    {
        if (visual == null) return;
        Parts p = Find(visual.transform);
        if (p == null) return;
        p.barrels.localRotation = p.rest * Quaternion.Euler(angle, 0f, 0f);
        for (int i = 0; i < p.shells.Length; i++)
            if (p.shells[i] != null && p.shells[i].activeSelf != (i < loaded)) p.shells[i].SetActive(i < loaded);
        for (int i = 0; i < 2; i++)
        {
            if (p.hammers[i] != null) p.hammers[i].localRotation = p.hammerRest[i] * Quaternion.Euler(hammers[i], 0f, 0f);
            if (p.triggers[i] != null) p.triggers[i].localRotation = p.triggerRest[i] * Quaternion.Euler(i == pulled ? trigger : 0f, 0f, 0f);
        }
        if (shellInHand && p.handShell == null)
        {
            p.handShell = roundModel != null ? RevolverLooks.MakeRound(roundModel, visual.transform, spent: false, withCollider: false)
                                             : MakeShell(visual.transform, withCollider: false);
            p.handShell.name = "Shell (in hand)";
            MatchShadows(p.handShell, visual);
        }
        if (p.handShell != null)
        {
            if (p.handShell.activeSelf != shellInHand) p.handShell.SetActive(shellInHand);
            if (shellInHand) p.handShell.transform.SetLocalPositionAndRotation(shellAt, shellTurn);
        }
    }

    private static Parts Find(Transform root)
    {
        if (parts.TryGetValue(root, out Parts p)) return p;
        if (parts.Count > 16) { var dead = new List<Transform>(); foreach (var k in parts.Keys) if (k == null) dead.Add(k); foreach (var k in dead) parts.Remove(k); }
        Transform barrels = Child(root, BarrelsName);
        if (barrels == null) { parts[root] = null; return null; }   // not a break-open model
        p = new Parts { barrels = barrels, rest = barrels.localRotation, shells = new GameObject[ShellNames.Length] };
        for (int i = 0; i < ShellNames.Length; i++) { Transform s = Child(barrels, ShellNames[i]); p.shells[i] = s != null ? s.gameObject : null; }
        for (int i = 0; i < 2; i++)
        {
            p.hammers[i] = Child(root, i == 0 ? "Hammer_L" : "Hammer_R");
            p.triggers[i] = Child(root, i == 0 ? "Trigger_L" : "Trigger_R");
            if (p.hammers[i] != null) p.hammerRest[i] = p.hammers[i].localRotation;
            if (p.triggers[i] != null) p.triggerRest[i] = p.triggers[i].localRotation;
        }
        parts[root] = p;
        return p;
    }

    private static Transform Child(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    /// <summary>The spent shells (chambers from..from+count-1) thrown out of a held copy as it breaks open.</summary>
    public static void Eject(GameObject visual, int from, int count, bool inView, GameObject roundModel)
    {
        if (visual == null) return;
        Transform v = visual.transform;
        float scale = v.lossyScale.x;
        for (int i = from; i < from + count && i < Chambers.Length; i++)
        {
            // From the EffectPool. Your own view's copy is drawn small and near: it just drops away (no collider).
            GameObject shell = EffectPool.Get((roundModel != null ? roundModel.name : "Shell") + (inView ? " (view)" : ""),
                                              roundModel != null ? () => Thrown(RevolverLooks.MakeRound(roundModel, null, spent: true, withCollider: !inView, length: ShellLength, radius: 0.01f))
                                              : inView ? (System.Func<GameObject>)MakeViewShell : MakeWorldShell,
                                              v.TransformPoint(InItem(Chambers[i], OpenAngle)), v.rotation * Quaternion.Euler(OpenAngle, 0f, 0f));
            shell.transform.localScale = Vector3.one * scale;
            var body = shell.GetComponent<Rigidbody>();
            body.linearVelocity = v.TransformDirection(new Vector3((i == 0 ? -0.4f : 0.4f), 1.6f, -1.2f)) * (inView ? 1f : 1f);
            body.angularVelocity = Random.insideUnitSphere * 12f;
            EffectPool.ReleaseAfter(shell, inView ? 0.8f : 4f);
            Effects.Wisp(shell.transform.position, 0.8f * v.lossyScale.x, 10f);   // smoke out of the open barrel
        }
    }

    // A thrown-out shell, made once for the pool: the shell plus the physics that throws it.
    private static GameObject MakeViewShell() => Thrown(MakeShell(null, withCollider: false));
    private static GameObject MakeWorldShell() => Thrown(MakeShell(null, withCollider: true));
    private static GameObject Thrown(GameObject shell)
    {
        shell.AddComponent<Rigidbody>().mass = 0.02f;
        return shell;
    }

    // A shotgun shell from Unity shapes: a red paper body along +Z and a brass base at its back (its pivot).
    private static Material paper, brass;
    private static GameObject MakeShell(Transform parent, bool withCollider)
    {
        if (paper == null) paper = Flat(new Color(0.62f, 0.12f, 0.1f));
        if (brass == null) brass = Flat(new Color(0.76f, 0.56f, 0.22f));
        var shell = new GameObject("Shell");
        if (parent != null) shell.transform.SetParent(parent, false);
        Piece(shell.transform, new Vector3(0f, 0f, ShellLength * 0.55f), new Vector3(0.019f, ShellLength * 0.45f, 0.019f), paper);
        Piece(shell.transform, new Vector3(0f, 0f, 0.004f), new Vector3(0.021f, 0.004f, 0.021f), brass);
        shell.layer = 2;   // Ignore Raycast: a spent shell on the deck mustn't stop shots or the crosshair's E
        if (withCollider)
        {
            var c = shell.AddComponent<CapsuleCollider>();
            c.direction = 2; c.radius = 0.01f; c.height = ShellLength; c.center = new Vector3(0f, 0f, ShellLength * 0.5f);
        }
        return shell;
    }

    private static void Piece(Transform parent, Vector3 at, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(g.GetComponent<Collider>());
        g.layer = 2;
        g.transform.SetParent(parent, false);
        g.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    /// <summary>Parts added to a held copy draw the way the copy does. On your own PC your Keeper's copy only casts a
    /// shadow (you see the one in your view instead), so anything added to it must too, or it floats in the air where
    /// your body's hand is.</summary>
    public static void MatchShadows(GameObject part, GameObject visual)
    {
        Renderer like = null;
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            if (!r.transform.IsChildOf(part.transform)) { like = r; break; }
        if (like == null) return;
        foreach (Renderer r in part.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = like.shadowCastingMode;
    }

    /// <summary>A plain coloured material made at run time (stand-in parts).</summary>
    public static Material Paint(Color c) => Flat(c);

    private static Material Flat(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(s != null ? s : Shader.Find("Standard"));
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        return m;
    }
}
