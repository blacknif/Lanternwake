// Lanternwake - RevolverLooks
// The Revolver is a top-break (late 1800s): its reload as looks, like CoachGun for the shotgun. The left hand comes up
// and pushes the barrel down; it tips open on a hinge under the front of the frame, and the extractor throws the spent
// cases out of the back of the cylinder; the left hand fetches each round and pushes it into its chamber; then it pushes
// the barrel up and it snaps shut, and the hand drops away. The gun is held up and turned so you see into the cylinder.
// PlayerWeapons runs the reload a round at a time (the host loads each one) and calls this on every PC to show it. The
// cylinder also clicks round a chamber per shot.
// A model for it needs a child "Barrel" (pivot = the hinge; barrel, top strap and cylinder under it) with a child
// "CylinderPivot" (pivot on the cylinder's axis, turning about its own Z) holding "Round_0".."Round_5" (the case heads in
// its chambers), and may have a "Hammer" and a "Trigger" (each turning about its own X). Points are in the item's own space (metres: right, up, forward; grip at the pivot, barrel along +Z).
using System.Collections.Generic;
using UnityEngine;

public static class RevolverLooks
{
    public const string BreakName = "Barrel", CylinderName = "CylinderPivot", RoundPrefix = "Round_";
    public const int Chambers = 6;
    public static readonly Vector3 Hinge = new Vector3(0f, 0.05f, 0.058f);         // item space: under the front of the frame
    public static readonly Vector3 CylinderAt = new Vector3(0f, 0.065f, 0.03f);     // item space (closed): the cylinder's middle
    public static readonly Vector3 BarrelTop = new Vector3(0f, 0.086f, 0.11f);      // item space (closed): where the left hand pushes
    public static readonly Vector3 Pocket = new Vector3(-0.08f, -0.24f, -0.02f);    // item space: below, out of view (the left hand's rounds)
    /// <summary>Aiming: the left hand cups the right one from the other side (item space), a thicker "handle" as the
    /// right hand's fingers are in between, turned so the forearm comes up from the left.</summary>
    public static readonly Vector3 SupportAt = new Vector3(0f, -0.022f, 0.012f);
    public static readonly Quaternion SupportTurn = Quaternion.Euler(-8f, 24f, 0f);
    public const float SupportRadius = 0.036f;
    public const float ChamberRadius = 0.013f, CylinderLength = 0.044f, OpenAngle = 55f, RoundLength = 0.034f;

    public const string HammerName = "Hammer", TriggerName = "Trigger";
    public const float CockedAngle = -38f;
    private const float PulledAngle = 16f;
    public const float DropSpeed = 1500f, CockSpeed = 240f;   // degrees a second: it falls in a blink, the thumb is slower

    /// <summary>The hammer's angle (degrees, back = minus) and the trigger's, this long after the last shot: the shot
    /// drops the hammer, then the thumb draws it back. It stays down when the gun is empty or being loaded.</summary>
    public static float Hammer(float sinceShot, float shotInterval, bool ready, out float trigger)
    {
        trigger = PulledAngle * (1f - Smooth((sinceShot - 0.06f) / 0.1f));
        return ready ? CockedAngle * Smooth((sinceShot - 0.12f) / Mathf.Max(0.05f, shotInterval - 0.14f)) : 0f;
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    /// <summary>A point of the tipping part (given in item space as if shut) where it is with the barrel this far open.</summary>
    public static Vector3 InItem(Vector3 closedPoint, float angle) => Hinge + Quaternion.Euler(angle, 0f, 0f) * (closedPoint - Hinge);

    /// <summary>How far the barrel is tipped down (degrees) this long into a reload step: pushed open late in Opening,
    /// open while loading, pushed shut early in Closing.</summary>
    public static float BreakAngle(CoachGun.Step step, float age, WeaponData w) => step switch
    {
        CoachGun.Step.Opening => OpenAngle * Smooth((age / w.openSeconds - 0.4f) / 0.5f),
        CoachGun.Step.Inserting => OpenAngle,
        CoachGun.Step.Closing => OpenAngle * (1f - Smooth((age / w.closeSeconds - 0.2f) / 0.35f)),
        _ => 0f,
    };

    /// <summary>Chamber i's mouth (item space) and the way into it, with the barrel this far open and the cylinder turned
    /// spin degrees.</summary>
    public static Vector3 Mouth(int i, float angle, float spin, out Vector3 inward)
    {
        float a = (i * 360f / Chambers + spin) * Mathf.Deg2Rad;
        Vector3 closed = CylinderAt + new Vector3(Mathf.Cos(a) * ChamberRadius, Mathf.Sin(a) * ChamberRadius, -CylinderLength * 0.5f);
        inward = Quaternion.Euler(angle, 0f, 0f) * Vector3.forward;
        return InItem(closed, angle);
    }

    /// <summary>How the whole gun is moved (view metres) and turned while it's being loaded: kept low and right of the
    /// middle (21 Dec: raised to eye level, the left arm reached right across your view), muzzle up a little and rolled
    /// to the left, so you look down into the open cylinder and the left arm comes up from below.</summary>
    public static void ReloadTilt(CoachGun.Step step, float age, WeaponData w, out Vector3 offset, out Quaternion turn)
    {
        float k = step switch
        {
            CoachGun.Step.Opening => Smooth(age / (w.openSeconds * 0.6f)),
            CoachGun.Step.Inserting => 1f,
            CoachGun.Step.Closing => 1f - Smooth((age / w.closeSeconds - 0.55f) / 0.45f),
            _ => 0f,
        };
        // A little jolt as it snaps shut.
        float snap = step == CoachGun.Step.Closing ? Mathf.Max(0f, 1f - Mathf.Abs(age / w.closeSeconds - 0.55f) / 0.12f) : 0f;
        offset = new Vector3(-0.08f, -0.04f, -0.05f) * k + new Vector3(0f, 0.012f, 0f) * snap;
        turn = Quaternion.Euler(-15f * k - 6f * snap, 0f, 20f * k);
    }

    /// <summary>Where the left hand is (item space) this long into a reload step, and the round in its fingers (item
    /// space) if it has one. chamber = the one being loaded; fromBarrel = the first round (the hand comes from the barrel).</summary>
    public static Vector3 LeftHand(CoachGun.Step step, float age, WeaponData w, int chamber, bool fromBarrel, float spin,
                                   out bool roundInHand, out Vector3 roundAt, out Quaternion roundTurn)
    {
        roundInHand = false;
        roundAt = Vector3.zero;
        roundTurn = Quaternion.identity;
        float angle = BreakAngle(step, age, w);
        switch (step)
        {
            case CoachGun.Step.Opening:
            {
                // Up from below onto the barrel, then down with it as it tips open.
                float t = age / w.openSeconds;
                return t < 0.4f ? Vector3.Lerp(Pocket, InItem(BarrelTop, 0f), Smooth(t / 0.4f)) : InItem(BarrelTop, angle);
            }
            case CoachGun.Step.Inserting:
            {
                float t = Mathf.Clamp01(age / w.shellSeconds);
                Vector3 start = fromBarrel || chamber <= 0 ? InItem(BarrelTop, OpenAngle) : Mouth(chamber - 1, OpenAngle, spin, out _);
                Vector3 mouth = Mouth(Mathf.Clamp(chamber, 0, Chambers - 1), OpenAngle, spin, out Vector3 inward);
                Vector3 lined = mouth - inward * (RoundLength + 0.012f);   // the round held just behind its chamber
                Vector3 hand;
                if (t < 0.35f) hand = Vector3.Lerp(start, Pocket, Smooth(t / 0.35f));
                else if (t < 0.75f) { hand = Vector3.Lerp(Pocket, lined, Smooth((t - 0.35f) / 0.4f)); roundInHand = true; }
                else { hand = Vector3.Lerp(lined, mouth - inward * 0.004f, Smooth((t - 0.75f) / 0.2f)); roundInHand = t < 0.95f; }
                if (roundInHand)
                {
                    roundAt = hand;   // the fingers hold it by its base
                    Vector3 along = t < 0.6f ? Vector3.Slerp(Vector3.up, inward, Smooth((t - 0.35f) / 0.25f)) : inward;
                    roundTurn = Quaternion.LookRotation(along, Vector3.up);
                }
                return hand;
            }
            case CoachGun.Step.Closing:
            {
                // From the last chamber onto the barrel, up with it as it shuts, then away down out of view.
                float t = age / w.closeSeconds;
                Vector3 last = Mouth(Mathf.Clamp(chamber, 0, Chambers - 1), OpenAngle, spin, out _);
                if (t < 0.2f) return Vector3.Lerp(last, InItem(BarrelTop, OpenAngle), Smooth(t / 0.2f));
                if (t < 0.6f) return InItem(BarrelTop, angle);
                return Vector3.Lerp(InItem(BarrelTop, 0f), Pocket, Smooth((t - 0.6f) / 0.4f));
            }
            default:
                return Pocket;
        }
    }

    // ---- the parts on a held copy (your view's, and your Keeper's for everyone else) ----
    private class Parts
    {
        public Transform barrel, cylinder, hammer, trigger;
        public Quaternion barrelRest, cylinderRest, hammerRest, triggerRest;
        public GameObject[] rounds = new GameObject[Chambers];
        public GameObject handRound;
    }
    private static readonly Dictionary<Transform, Parts> parts = new Dictionary<Transform, Parts>();

    /// <summary>Poses a held copy: the barrel tipped `angle`, the cylinder turned `spin`, a case head in each chamber that
    /// has something in it (all of them until the spent ones are thrown out; then the live ones, and `extra` = one just
    /// pushed home), and a round in the left hand's fingers if it has one.</summary>
    public static void Pose(GameObject visual, float angle, float spin, int live, bool casesOut, int extra,
                            bool roundInHand, Vector3 roundAt, Quaternion roundTurn, float hammer, float trigger, GameObject roundModel)
    {
        if (visual == null) return;
        Parts p = Find(visual.transform);
        if (p == null) return;
        if (p.barrel != null) p.barrel.localRotation = p.barrelRest * Quaternion.Euler(angle, 0f, 0f);
        if (p.cylinder != null) p.cylinder.localRotation = p.cylinderRest * Quaternion.Euler(0f, 0f, spin);
        if (p.hammer != null) p.hammer.localRotation = p.hammerRest * Quaternion.Euler(hammer, 0f, 0f);
        if (p.trigger != null) p.trigger.localRotation = p.triggerRest * Quaternion.Euler(trigger, 0f, 0f);
        for (int i = 0; i < Chambers; i++)
        {
            if (p.rounds[i] == null) continue;
            bool show = !casesOut || i < live || i == extra;
            if (p.rounds[i].activeSelf != show) p.rounds[i].SetActive(show);
        }
        if (roundInHand && p.handRound == null)
        {
            if (roundModel != null) p.handRound = MakeRound(roundModel, visual.transform, spent: false, withCollider: false);
            else
            {
                p.handRound = LeverRifle.LiveRound(visual.transform);
                p.handRound.transform.localScale = Vector3.one * (RoundLength / LeverRifle.RoundLength);
            }
            p.handRound.name = "Round (in hand)";
            CoachGun.MatchShadows(p.handRound, visual);
        }
        if (p.handRound != null)
        {
            if (p.handRound.activeSelf != roundInHand) p.handRound.SetActive(roundInHand);
            if (roundInHand) p.handRound.transform.SetLocalPositionAndRotation(roundAt, roundTurn);
        }
    }

    // A round (or shotgun shell) from its model (spent: just the case), on Ignore Raycast like the plain ones.
    internal static GameObject MakeRound(GameObject model, Transform parent, bool spent, bool withCollider, float length = RoundLength * 0.7f, float radius = 0.006f)
    {
        GameObject round = Object.Instantiate(model, parent, false);
        foreach (Transform t in round.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = 2;
            if (spent && t.name == "Bullet") t.gameObject.SetActive(false);
        }
        if (withCollider)
        {
            var col = round.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = radius; col.height = length; col.center = new Vector3(0f, 0f, length * 0.5f);
        }
        return round;
    }

    internal static GameObject ThrownCase(GameObject model, bool inView)
    {
        GameObject c = MakeRound(model, null, spent: true, withCollider: !inView);
        c.AddComponent<Rigidbody>().mass = 0.01f;
        return c;
    }

    private static Parts Find(Transform root)
    {
        if (parts.TryGetValue(root, out Parts p)) return p;
        if (parts.Count > 16) { var dead = new List<Transform>(); foreach (var k in parts.Keys) if (k == null) dead.Add(k); foreach (var k in dead) parts.Remove(k); }
        p = new Parts();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == BreakName && p.barrel == null) { p.barrel = t; p.barrelRest = t.localRotation; }
            else if (t.name == CylinderName && p.cylinder == null) { p.cylinder = t; p.cylinderRest = t.localRotation; }
            else if (t.name == HammerName && p.hammer == null) { p.hammer = t; p.hammerRest = t.localRotation; }
            else if (t.name == TriggerName && p.trigger == null) { p.trigger = t; p.triggerRest = t.localRotation; }
            else if (t.name.StartsWith(RoundPrefix) && int.TryParse(t.name.Substring(RoundPrefix.Length), out int i) && i >= 0 && i < Chambers)
                p.rounds[i] = t.gameObject;
        }
        parts[root] = p;
        return p;
    }

    /// <summary>The extractor throws these chambers' spent cases out of the back of a held copy's open cylinder.</summary>
    public static void Eject(GameObject visual, int from, int count, float spin, bool inView, GameObject roundModel)
    {
        if (visual == null) return;
        Transform v = visual.transform;
        for (int i = from; i < from + count && i < Chambers; i++)
        {
            Vector3 mouth = Mouth(i, OpenAngle, spin, out Vector3 inward);
            Vector3 at = v.TransformPoint(mouth);
            Quaternion turn = v.rotation * Quaternion.LookRotation(inward, Vector3.up);
            GameObject c = roundModel != null ? EffectPool.Get(roundModel.name + (inView ? " case (view)" : " case"), () => ThrownCase(roundModel, inView), at, turn)
                                              : LeverRifle.ThrownCase(inView, at, turn);
            c.transform.localScale = Vector3.one * v.lossyScale.x * (roundModel != null ? 1f : RoundLength / LeverRifle.RoundLength);
            var body = c.GetComponent<Rigidbody>();
            body.linearVelocity = v.TransformDirection(-inward * 1.3f + Vector3.up * 0.4f) + Random.insideUnitSphere * 0.25f;
            body.angularVelocity = Random.insideUnitSphere * 12f;
            EffectPool.ReleaseAfter(c, inView ? 0.8f : 4f);
            if (i % 3 == 0) Effects.Wisp(at, 0.5f * v.lossyScale.x, 8f);   // smoke out of the open cylinder
        }
    }
}
