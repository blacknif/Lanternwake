// Lanternwake - HarpoonFlight
// How a shot flies (shared by every gun): fast, dropping a little, slowing hard and stopping under water, passing
// through players (no friendly fire), items, triggers and our own boat (so you can shoot over the rail).
// Step() is the maths, used by PlayerWeapons' harpoon on a rope. The component is a free-flying shot for guns without
// a rope (pistols later): every PC flies its own copy from the same start, only the host's copy deals the damage,
// and it sticks where it lands. Shots are reused from the EffectPool (21 Dec), not made and destroyed each time.
using UnityEngine;

public class HarpoonFlight : MonoBehaviour
{
    /// <summary>What a shot passes through: players and dropped items.</summary>
    public static int Mask => ~(LayerMask.GetMask("Player") | GameLayers.ItemMask);

    /// <summary>One step of flight. Moves pos/vel on. True when it hit something (hit is filled in); ended = it ran
    /// out of range or stopped under water without hitting anything.</summary>
    public static bool Step(WeaponData w, ref Vector3 pos, ref Vector3 vel, ref float flown, ref float underwater,
                            float dt, out RaycastHit hit, out bool ended)
    {
        hit = default;
        ended = false;
        Ocean ocean = Ocean.Instance;
        bool wet = ocean != null && pos.y < ocean.GetHeight(pos);
        if (wet)
        {
            vel *= Mathf.Exp(-4f * dt);   // water is thick: it slows quickly
            if (underwater > w.underwaterRange || vel.magnitude < 2f) { ended = true; return false; }
        }
        else vel.y -= w.projectileGravity * dt;

        Vector3 step = vel * dt;
        if (Nearest(pos, step, out hit)) { pos = hit.point; return true; }
        pos += step;
        flown += step.magnitude;
        if (wet) underwater += step.magnitude;
        if (flown > w.range) ended = true;
        return false;
    }

    /// <summary>The nearest thing along this step that isn't our boat.</summary>
    public static bool Nearest(Vector3 from, Vector3 step, out RaycastHit nearest)
    {
        nearest = default;
        float length = step.magnitude;
        if (length < 0.0001f) return false;
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(from, step / length, length, Mask, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.GetComponentInParent<BoatDeck>() != null) continue;
            best = h.distance;
            nearest = h;
        }
        return best < float.MaxValue;
    }

    // ============ The free-flying shot (guns without a rope) ============
    private WeaponData weapon;
    private Vector3 velocity;
    private bool authoritative, visible, stuck;
    private int pellet;
    private float flown, underwater;
    private FishNet.Object.NetworkObject shooter;

    private static Mesh rodMesh;
    private static Material rodMaterial;

    /// <summary>Starts a shot. visible = draw it on this PC; authoritative = this copy deals the damage (host only).</summary>
    public static void Launch(WeaponData weapon, Vector3 origin, Vector3 direction, bool authoritative, bool visible,
                              FishNet.Object.NetworkObject shooter, int pellet = 0)
    {
        if (weapon == null || (!authoritative && !visible)) return;
        // One pool per gun's look; the host's unseen damage copy has no look at all.
        string kind = visible ? "Shot " + weapon.name : "Shot (unseen)";
        GameObject go = EffectPool.Get(kind, () => MakeShot(weapon, visible), origin, Quaternion.LookRotation(direction));
        var flight = go.GetComponent<HarpoonFlight>();
        flight.weapon = weapon;
        flight.velocity = direction.normalized * weapon.projectileSpeed;
        flight.authoritative = authoritative;
        flight.shooter = shooter;
        flight.visible = visible;
        flight.pellet = pellet;
        flight.stuck = false;   // a reused shot starts fresh
        flight.flown = flight.underwater = 0f;
    }

    private static GameObject MakeShot(WeaponData weapon, bool visible)
    {
        var go = new GameObject("Shot");
        go.AddComponent<HarpoonFlight>();
        if (visible) MakeLook(weapon, go.transform);
        return go;
    }

    /// <summary>The shot's look under `parent`: the weapon's Projectile Model, or a plain dark rod with its tip at the pivot.</summary>
    public static GameObject MakeLook(WeaponData weapon, Transform parent)
    {
        if (weapon.projectileModel != null)
        {
            GameObject look = Instantiate(weapon.projectileModel, parent, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Destroy(c);
            return look;
        }
        if (rodMesh == null)
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rodMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);
            rodMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            rodMaterial.SetColor("_BaseColor", new Color(0.25f, 0.24f, 0.22f));
        }
        var rod = new GameObject("Rod");
        rod.transform.SetParent(parent, false);
        rod.transform.localPosition = new Vector3(0f, 0f, -0.45f);
        rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rod.transform.localScale = new Vector3(0.03f, 0.45f, 0.03f);
        rod.AddComponent<MeshFilter>().sharedMesh = rodMesh;
        rod.AddComponent<MeshRenderer>().sharedMaterial = rodMaterial;
        return rod;
    }

    private void Update()
    {
        if (stuck) return;
        Vector3 pos = transform.position, from = pos;
        bool landed = Step(weapon, ref pos, ref velocity, ref flown, ref underwater, Time.deltaTime, out RaycastHit hit, out bool ended);
        if (ShowsImpact) Splash(from, pos);
        if (landed)
        {
            Stick(hit);
            return;
        }
        if (ended) { EffectPool.Release(gameObject); return; }
        transform.position = pos;
        if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
    }

    // Bullets only, and only the copy you can see (the host also flies an unseen one that deals the damage). A shotgun's
    // pellets each make a smaller one, every other with a sound: eight at full size would be a mess.
    private bool ShowsImpact => visible && weapon.killType == KillType.Gun;
    private float ImpactSize => weapon.pellets > 1 ? 0.6f : 1f;
    private bool ImpactSound => pellet % 2 == 0;

    // Went into the sea during this step: a splash about where it crossed the surface.
    private void Splash(Vector3 from, Vector3 to)
    {
        if (IntoSea(from, to, out Vector3 at)) BulletImpact.Play(SurfaceKind.Water, at, Vector3.up, ImpactSize, ImpactSound);
    }

    /// <summary>Did this step go down through the sea's surface? at = where.</summary>
    public static bool IntoSea(Vector3 from, Vector3 to, out Vector3 at)
    {
        at = default;
        Ocean ocean = Ocean.Instance;
        if (ocean == null) return false;
        float above = from.y - ocean.GetHeight(from), below = ocean.GetHeight(to) - to.y;
        if (above < 0f || below <= 0f) return false;
        at = Vector3.Lerp(from, to, above / (above + below));
        at.y = ocean.GetHeight(at);
        return true;
    }

    private void Stick(RaycastHit hit)
    {
        stuck = true;
        transform.position = hit.point;
        transform.SetParent(hit.collider.transform, true);   // rides along with what it hit
        // Your own shot hitting a wall, the ground or the water's edge: a small cream marker (a creature's comes from the host).
        if (!authoritative && shooter != null && shooter.IsOwner && hit.collider.GetComponentInParent<IDamageable>() == null)
            GameHud.ShowHitMarker(GameHud.HitMark.Surface);
        if (authoritative)
        {
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null)
            {
                HitResult result = target.TakeHit(new HitInfo { damage = weapon.HitDamage, kind = weapon.killType, point = hit.point,
                                                                direction = velocity.normalized, attacker = shooter });
                if (shooter != null && shooter.TryGetComponent(out PlayerWeapons pw)) pw.ServerHitLanded(result);   // the shooter's hit marker
            }
            Debug.Log($"[Weapons] {weapon.name} hit {hit.collider.name}{(target != null ? " (damaged)" : "")}.");
        }
        SoundMix.PlayAt(weapon.hitSound, hit.point);
        bool underWater = Ocean.Instance != null && hit.point.y < Ocean.Instance.GetHeight(hit.point);   // the splash was enough
        if (ShowsImpact && !underWater)
            BulletImpact.Play(Surface.Of(hit), hit.point, hit.normal, ImpactSize, ImpactSound, hit.collider.transform, velocity);
        EffectPool.ReleaseAfter(gameObject, weapon.stickSeconds);
    }
}
