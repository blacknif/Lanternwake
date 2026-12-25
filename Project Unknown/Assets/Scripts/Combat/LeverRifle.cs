// Lanternwake - LeverRifle
// The lever-action rifle's moving parts and its round-by-round reload, as looks (like CoachGun for the shotgun): the
// lever swung down and up after every shot (a spent case flies out of the top), the gun turned to show its loading
// gate while you reload, the left hand pushing each round in through the gate, and a last work of the lever if it was
// empty. PlayerWeapons runs the reload (the host loads each round) and calls this on every PC to show it.
// A model for it needs a child named "Lever" whose pivot is the lever's hinge; it can also have a "Bolt" (slides back as
// the lever goes down), a "Hammer" and a "Trigger" (pivots at their pins). Points here are in the item's own space
// (metres: right, up, forward; the wrist of the stock at the pivot, barrel along +Z).
using System.Collections.Generic;
using UnityEngine;

public static class LeverRifle
{
    public const string LeverName = "Lever";
    public static readonly Vector3 LeverHinge = new Vector3(0f, 0.014f, 0.098f);    // item space: under the receiver's front
    public static readonly Vector3 ForeEndGrip = new Vector3(0f, 0.028f, 0.17f);    // item space: the left hand's hold, under the fore-end
    public static readonly Vector3 Gate = new Vector3(0.016f, 0.035f, 0.08f);       // item space: the loading gate, right side of the receiver
    public static readonly Vector3 Port = new Vector3(0f, 0.066f, 0.074f);          // item space: the top of the receiver, where cases fly out
    public static readonly Vector3 Pocket = new Vector3(-0.07f, -0.2f, 0f);         // item space: where the left hand fetches a round
    public const float SightHeight = 0.072f;                                        // item space: the sights' line above the pivot
    public const float LeverOpen = -55f;                                          // degrees (down)
    public const float HammerCocked = -32f, BoltTravel = 0.03f;                   // degrees back; metres back at full lever
    public const float CycleSeconds = 0.42f;                                      // one work of the lever
    public const float RoundLength = 0.04f;

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>How far the lever is swung down (degrees, negative) this long after a shot, or into a reload step.
    /// startedEmpty: the reload began with nothing in it, so it ends with a work of the lever.</summary>
    public static float LeverAngle(float sinceShot, CoachGun.Step step, float stepAge, bool startedEmpty)
    {
        float t = -1f;
        if (step == CoachGun.Step.Closing && startedEmpty) t = stepAge / CycleSeconds;
        else if (step == CoachGun.Step.None) t = sinceShot / CycleSeconds;
        if (t < 0f || t >= 1f) return 0f;
        return LeverOpen * Mathf.Sin(t * Mathf.PI);
    }

    /// <summary>How the whole rifle is turned and moved (view metres) while loading: rolled over to show the gate on
    /// its right side and raised a little, and back again at the end.</summary>
    public static void ReloadTilt(CoachGun.Step step, float age, WeaponData w, out Vector3 offset, out Quaternion turn)
    {
        float k = step switch
        {
            CoachGun.Step.Opening => Smooth(age / w.openSeconds),
            CoachGun.Step.Inserting => 1f,
            CoachGun.Step.Closing => 1f - Smooth(age / (w.closeSeconds * 0.5f)),
            _ => 0f,
        };
        offset = new Vector3(-0.04f, 0.04f, -0.02f) * k;
        turn = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-8f, 0f, 35f), k);
    }

    /// <summary>Where the left hand is (item space) this long into a reload step, and the round in its fingers (item
    /// space) if it has one: down to the pocket, up to the gate, pushed in.</summary>
    public static Vector3 LeftHand(CoachGun.Step step, float age, WeaponData w, bool fromForeEnd,
                                   out bool roundInHand, out Vector3 roundAt, out Quaternion roundTurn)
    {
        roundInHand = false;
        roundAt = Vector3.zero;
        roundTurn = Quaternion.identity;
        // Rounds go in pointing forward, through the gate on the right: lined up behind it, then pushed home.
        Vector3 lined = Gate + new Vector3(0.012f, 0f, -RoundLength - 0.015f), home = Gate + new Vector3(0.006f, 0f, -0.01f);
        if (step == CoachGun.Step.Inserting)
        {
            float t = Mathf.Clamp01(age / w.shellSeconds);
            Vector3 start = fromForeEnd ? ForeEndGrip : home;
            Vector3 hand;
            if (t < 0.35f) hand = Vector3.Lerp(start, Pocket, Smooth(t / 0.35f));
            else if (t < 0.75f) { hand = Vector3.Lerp(Pocket, lined, Smooth((t - 0.35f) / 0.4f)); roundInHand = true; }
            else { hand = Vector3.Lerp(lined, home, Smooth((t - 0.75f) / 0.2f)); roundInHand = t < 0.95f; }
            if (roundInHand)
            {
                roundAt = hand;
                roundTurn = Quaternion.LookRotation(t < 0.6f ? Vector3.Slerp(Vector3.up, Vector3.forward, Smooth((t - 0.35f) / 0.25f)) : Vector3.forward);
            }
            return hand;
        }
        if (step == CoachGun.Step.Closing) return Vector3.Lerp(home, ForeEndGrip, Smooth(age / (w.closeSeconds * 0.5f)));
        return ForeEndGrip;
    }

    // ---- the parts on a held copy (your view's, and your Keeper's for everyone else) ----
    private class Parts
    {
        public Transform lever, bolt, hammer, trigger;
        public Quaternion rest, hammerRest, triggerRest;
        public Vector3 boltRest;
        public GameObject round;
    }
    private static readonly Dictionary<Transform, Parts> parts = new Dictionary<Transform, Parts>();

    /// <summary>The hammer (degrees back = minus) and the trigger this long after a shot: it falls, then the bolt cocks it
    /// again as the lever goes down.</summary>
    public static float Hammer(float sinceShot, bool drawn, out float trigger)
    {
        trigger = 14f * (1f - Mathf.Clamp01((sinceShot - 0.06f) / 0.1f));
        return drawn && sinceShot > 0.08f ? HammerCocked : 0f;
    }

    /// <summary>Poses a held copy: the lever swung by angle (the bolt goes with it), the hammer and trigger, and a round
    /// in the left hand's fingers if it has one.</summary>
    public static void Pose(GameObject visual, float angle, bool roundInHand, Vector3 roundAt, Quaternion roundTurn,
                            float hammer, float trigger, GameObject roundModel)
    {
        if (visual == null) return;
        Parts p = Find(visual.transform);
        if (p == null) return;
        if (p.lever != null) p.lever.localRotation = p.rest * Quaternion.Euler(angle, 0f, 0f);
        if (p.bolt != null) p.bolt.localPosition = p.boltRest + Vector3.back * (BoltTravel * Mathf.Clamp01(angle / LeverOpen));
        if (p.hammer != null) p.hammer.localRotation = p.hammerRest * Quaternion.Euler(hammer, 0f, 0f);
        if (p.trigger != null) p.trigger.localRotation = p.triggerRest * Quaternion.Euler(trigger, 0f, 0f);
        if (roundInHand && p.round == null)
        {
            p.round = roundModel != null ? RevolverLooks.MakeRound(roundModel, visual.transform, spent: false, withCollider: false)
                                         : MakeRound(visual.transform, withCollider: false);
            p.round.name = "Round (in hand)";
            CoachGun.MatchShadows(p.round, visual);
        }
        if (p.round != null)
        {
            if (p.round.activeSelf != roundInHand) p.round.SetActive(roundInHand);
            if (roundInHand) p.round.transform.SetLocalPositionAndRotation(roundAt, roundTurn);
        }
    }

    private static Parts Find(Transform root)
    {
        if (parts.TryGetValue(root, out Parts p)) return p;
        if (parts.Count > 16) { var dead = new List<Transform>(); foreach (var k in parts.Keys) if (k == null) dead.Add(k); foreach (var k in dead) parts.Remove(k); }
        p = new Parts();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == LeverName && p.lever == null) { p.lever = t; p.rest = t.localRotation; }
            else if (t.name == "Bolt" && p.bolt == null) { p.bolt = t; p.boltRest = t.localPosition; }
            else if (t.name == "Hammer" && p.hammer == null) { p.hammer = t; p.hammerRest = t.localRotation; }
            else if (t.name == "Trigger" && p.trigger == null) { p.trigger = t; p.triggerRest = t.localRotation; }
        }
        parts[root] = p;
        return p;
    }

    /// <summary>A spent case thrown up and to the right out of the top of a held copy (as the lever comes down).</summary>
    public static void EjectCase(GameObject visual, bool inView, GameObject roundModel)
    {
        if (visual == null) return;
        Transform v = visual.transform;
        Vector3 at = v.TransformPoint(Port);
        Quaternion turn = v.rotation * Quaternion.Euler(-60f, 30f, 0f);
        GameObject c = roundModel != null ? EffectPool.Get(roundModel.name + (inView ? " case (view)" : " case"), () => RevolverLooks.ThrownCase(roundModel, inView), at, turn)
                                          : ThrownCase(inView, at, turn);
        c.transform.localScale = Vector3.one * v.lossyScale.x;
        var body = c.GetComponent<Rigidbody>();
        body.linearVelocity = v.TransformDirection(new Vector3(1.1f, 1.8f, -0.3f));
        body.angularVelocity = Random.insideUnitSphere * 15f;
        EffectPool.ReleaseAfter(c, inView ? 0.8f : 4f);
        Effects.Wisp(at, 0.6f * v.lossyScale.x, 8f);   // the case and the open bolt still smoke
    }

    /// <summary>A spent brass case from the EffectPool, with physics to throw it (the Revolver's are thrown out of its
    /// cylinder too). Your own view's copy has no collider: it's drawn small and near, it just drops away.
    /// Put it back with EffectPool.ReleaseAfter.</summary>
    public static GameObject ThrownCase(bool inView, Vector3 at, Quaternion turn) =>
        EffectPool.Get(inView ? "Case (view)" : "Case", inView ? (System.Func<GameObject>)MakeViewCase : MakeWorldCase, at, turn);

    private static GameObject MakeViewCase() => Thrown(MakeRound(null, withCollider: false, spent: true));
    private static GameObject MakeWorldCase() => Thrown(MakeRound(null, withCollider: true, spent: true));
    private static GameObject Thrown(GameObject c)
    {
        c.AddComponent<Rigidbody>().mass = 0.01f;
        return c;
    }
    /// <summary>A live round, held in the fingers while loading (no collider).</summary>
    public static GameObject LiveRound(Transform parent) => MakeRound(parent, withCollider: false);

    // A rifle round from Unity shapes: a brass case along +Z with a lead bullet at its tip (spent: just the case).
    private static Material brass, lead;
    private static GameObject MakeRound(Transform parent, bool withCollider, bool spent = false)
    {
        if (brass == null) brass = CoachGun.Paint(new Color(0.76f, 0.56f, 0.22f));
        if (lead == null) lead = CoachGun.Paint(new Color(0.3f, 0.31f, 0.33f));
        var round = new GameObject(spent ? "Case" : "Round");
        if (parent != null) round.transform.SetParent(parent, false);
        Piece(round.transform, new Vector3(0f, 0f, RoundLength * 0.35f), new Vector3(0.012f, RoundLength * 0.35f, 0.012f), brass);
        if (!spent) Piece(round.transform, new Vector3(0f, 0f, RoundLength * 0.82f), new Vector3(0.01f, RoundLength * 0.13f, 0.01f), lead);
        round.layer = 2;   // Ignore Raycast, like the shotgun's shells
        if (withCollider)
        {
            var col = round.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.006f; col.height = RoundLength; col.center = new Vector3(0f, 0f, RoundLength * 0.4f);
        }
        return round;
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
}
