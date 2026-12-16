using System.Collections.Generic;
using UnityEngine;

// V0.7.32 (8.16 à 8.19) : Cloches Améliorées. À partir de la zone 3, chaque Cloche peut naître Cloche Ailée, Cloche à Ressort,
// Cloche d'Alerte ou Cloche de Combat (10 % chacune). Toutes patrouillent sans cesse ("en recherche"), à la vitesse d'un joueur qui
// marche, et obnubilent comme une Cloche. Aucun message réseau nouveau : leur état passe par l'envoi habituel des entités.
public abstract class ClochePatrouille : Cloche
{
    // Après avoir perdu sa dernière proie, elle n'obnubile plus pendant 5 secondes.
    protected float recoverUntil = float.NegativeInfinity;

    protected override void Init() => Current = State.Search;

    protected virtual bool Spots(PlayerPresence p, float range) => Valid(p) && !Released(p.PlayerId) && Sees(p, EyeHeight, range, 360f, false);

    protected override void LoseQuarry() => BackToSearch();

    protected void BackToSearch()
    {
        Current = State.Search;
        TargetId = "";
        obsessed.Clear();
        ClearPath();
        repathTimer = 0f;
        recoverUntil = Time.time + GameRules.ClocheRecoverTime;
    }

    // Joueurs en vue ; vrai si l'un d'eux vient d'être obnubilé.
    protected bool Obsess(IReadOnlyList<PlayerPresence> players, float range)
    {
        scratch.Clear();
        foreach (var p in players) if (Spots(p, range)) scratch.Add(p.PlayerId);
        obsessed.RemoveAll(id => !scratch.Contains(id));
        bool newcomer = false;
        foreach (string id in scratch)
            if (!obsessed.Contains(id)) { obsessed.Add(id); newcomer = true; }
        return newcomer;
    }

    protected void DropUnseen(IReadOnlyList<PlayerPresence> players, float range)
    {
        obsessed.RemoveAll(id =>
        {
            var p = Find(players, id);
            return p == null || !Spots(p, range);
        });
    }

    // Tête de cloche seule (Cloche Ailée, Cloche à Ressort) : celle du modèle de la Cloche (Resources/ClocheTete, V0732Setup), sa base
    // à l'origine.
    protected static Transform BuildHead(Transform parent)
    {
        var prefab = Resources.Load<GameObject>("ClocheTete");
        if (prefab != null)
        {
            var head = Instantiate(prefab, parent).transform;
            head.name = "Tete";
            head.localPosition = Vector3.zero;
            head.localScale = Vector3.one * Size;
            return head;
        }
        var node = new GameObject("Tete").transform;
        node.SetParent(parent, false);
        GameArt.Prim(PrimitiveType.Sphere, node, new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.5f), GameArt.Lit("ClocheBronze", new Color(0.72f, 0.6f, 0.32f), null, 0.7f));
        return node;
    }
}

// Cloche qui se jette sur le premier joueur obnubilé et explose à 0,4 m de lui (Cloche Ailée, Cloche à Ressort).
public abstract class ClocheBombe : ClochePatrouille
{
    protected override float ModelScale => 1f;
    protected override int BlastDamage => GameRules.ClocheAmelioreeDamage;

    protected abstract void Patrol(float dt);
    protected abstract void Hunt(PlayerPresence target, float dt);
    protected abstract bool Touches(PlayerPresence target);

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        if (Current == State.Explode)
        {
            Speed = 0f;
            obsessed.Clear();
            explodeTimer += dt;
            if (explodeTimer > 0.5f) Expired = true;
            return;
        }
        Speed = GameRules.BaseSpeed;
        if (Time.time < recoverUntil)
        {
            obsessed.Clear();
            Patrol(dt);
            return;
        }
        if (Obsess(players, GameRules.ClocheSightRange)) Pulse++;
        if (obsessed.Count == 0)
        {
            if (Current == State.Approach) BackToSearch();
            Patrol(dt);
            return;
        }
        if (Current != State.Approach || !obsessed.Contains(TargetId))
        {
            Current = State.Approach;
            TargetId = obsessed[0];
            repathTimer = 0f;
        }
        var target = Find(players, TargetId);
        if (target == null) return;
        if (Touches(target)) Detonate();
        else Hunt(target, dt);
    }
}

// Cloche Ailée (ID 16) : une tête de cloche et deux ailes. Elle vole (jusqu'à 10 m au-dessus du Hub), survole ravins et profondeurs,
// penche dans ses virages et zigzague comme un moustique.
public class ClocheAilee : ClocheBombe
{
    const float FlyRadius = 0.45f, FloorGap = 1.1f, CeilingGap = 0.7f, HeadHeight = 0.62f;
    Vector3 goal;
    bool hasGoal;
    float goalTimer, wobble;

    public override EntityKind Kind => EntityKind.ClocheAilee;
    public override string DisplayName => "La Cloche Ailée";
    // Sa position est le bas de la cloche.
    protected override float EyeHeight => HeadHeight * 0.5f;
    public override float ChestHeight => HeadHeight * 0.5f;
    public override Vector3 LookPoint => transform.position + Vector3.up * EyeHeight;
    protected override Vector3 BlastCenter => LookPoint;
    Vector3 Center => transform.position + Vector3.up * EyeHeight;

    protected override void Init()
    {
        base.Init();
        wobble = Range(0f, 100f);
    }

    static float Ground(Vector3 p) =>
        Physics.Raycast(p, Vector3.down, out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y - 30f;

    static float Ceiling(Vector3 p) =>
        Physics.Raycast(p, Vector3.up, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y + 30f;

    // Hauteur permise à cet endroit : au large du sol et du plafond, 10 m au plus au-dessus du niveau du Hub.
    static float ClampHeight(Vector3 p)
    {
        float top = Mathf.Min(Ceiling(p) - CeilingGap, GameRules.AileeMaxHeight);
        float low = Ground(p) + FloorGap;
        return low > top ? top : Mathf.Clamp(p.y, low, top);
    }

    static bool Free(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float length = d.magnitude;
        return length < 0.01f || !Physics.SphereCast(from, FlyRadius, d / length, out _, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    protected override void Patrol(float dt)
    {
        goalTimer -= dt;
        if (!hasGoal || goalTimer <= 0f || (goal - Center).sqrMagnitude < 1f) PickGoal();
        if (hasGoal) Fly(goal, dt, true);
    }

    // Un point de sa zone (au-dessus du vide compris), en ligne droite et sans obstacle ; sinon un point voisin de la grille.
    void PickGoal()
    {
        hasGoal = false;
        goalTimer = 8f;
        Vector3 from = Center;
        for (int k = 0; k < 14 && !hasGoal; k++)
        {
            // D'abord à peu près tout droit, puis dans toutes les directions.
            float spread = k < 5 ? 50f : 180f;
            Vector3 dir = Quaternion.Euler(0f, Range(-spread, spread), 0f) * Horizontal(transform.forward).normalized;
            Vector3 p = from + dir * Range(4f, k < 8 ? 25f : 10f);
            p.y = Range(-2f, GameRules.AileeMaxHeight);
            if (nav.ZoneAt(p) < 0 || WorldBuilder.IsInHub(p)) continue;
            p.y = Mathf.Clamp(p.y, from.y - 4f, from.y + 4f);
            if (!Free(from, p)) continue;
            p.y = ClampHeight(p);
            if (!Free(from, p)) continue;
            goal = p;
            hasGoal = true;
        }
        if (hasGoal) return;
        // Coincée (passage étroit, porte) : elle suit la grille sur quelques mètres.
        int here = nav.NodeAt(new Vector3(from.x, Ground(from), from.z));
        if (here < 0) return;
        int there = nav.RandomNode(nav.ZoneOfNode(here), rnd, nav.Position(here), 8f, 30f);
        if (there < 0) return;
        var way = nav.Path(here, there, 4000);
        for (int k = Mathf.Min(way.Count - 1, 16); k >= 2; k -= 2)
        {
            Vector3 p = nav.Position(way[k]) + Vector3.up * 1.4f;
            if (!Physics.Linecast(from, p, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { goal = p; hasGoal = true; goalTimer = 4f; return; }
        }
    }

    protected override void Hunt(PlayerPresence target, float dt)
    {
        hasGoal = false;
        Fly(target.Position, dt, false);
    }

    protected override bool Touches(PlayerPresence target) =>
        HorizontalDistance(target) <= GameRules.ClocheStopDistance && Mathf.Abs(target.Position.y - Center.y) <= 1.2f;

    void Fly(Vector3 to, float dt, bool erratic)
    {
        Vector3 d = to - Center;
        float dist = d.magnitude;
        if (dist < 0.02f) return;
        Vector3 dir = d / dist;
        if (erratic && dist > 2f)
        {
            // Écarts de cap irréguliers, sans perdre sa direction.
            float t = Time.time * 1.3f + wobble;
            dir = Quaternion.Euler(0f, (Mathf.PerlinNoise(t, wobble) - 0.5f) * 110f, 0f) * dir;
            dir.y += (Mathf.PerlinNoise(wobble, t * 1.4f) - 0.5f) * 0.9f;
            dir.Normalize();
        }
        float step = Mathf.Min(Speed * dt, dist);
        Move(dir * step, erratic);
        Vector3 flat = Horizontal(dir);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-3.5f * dt));
    }

    // Glisse le long des murs, sans jamais les traverser.
    void Move(Vector3 move, bool keepHeight)
    {
        for (int k = 0; k < 2 && move.sqrMagnitude > 1e-8f; k++)
        {
            if (Physics.SphereCast(Center, FlyRadius * 0.8f, move.normalized, out RaycastHit hit, move.magnitude + 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                move = Vector3.ProjectOnPlane(move, hit.normal);
                if (k == 1) return;
                if (keepHeight) goalTimer = Mathf.Min(goalTimer, 0.6f);
                continue;
            }
            break;
        }
        Vector3 p = transform.position + move;
        if (p.y > GameRules.AileeMaxHeight) p.y = GameRules.AileeMaxHeight;
        transform.position = p;
    }

    public override void ApplyShove(float dt)
    {
        if (shove.sqrMagnitude < 0.04f) { shove = Vector3.zero; return; }
        Move(shove * dt, false);
        hasGoal = false;
        shove *= Mathf.Exp(-4f * dt);
    }

    // ---------- Affichage ----------

    const float Bank = 28f, BankPerRate = 0.22f, WingBeat = 16f, WingSwing = 48f, WingLength = 0.75f;
    Transform body, wingL, wingR;
    float roll;
    readonly GameAudio.FadedLoop buzz = new GameAudio.FadedLoop("cloche_wing", 0.8f, 22f, 0.4f);

    protected override void BuildModel()
    {
        body = new GameObject("Modele").transform;
        body.SetParent(transform, false);
        BuildHead(body);
        wingL = Wing(-1f);
        wingR = Wing(1f);
    }

    // Aile (Meshy) blanche et translucide ; attachée par sa base au flanc de la cloche, elle s'étend vers l'extérieur.
    Transform Wing(float side)
    {
        var pivot = new GameObject(side < 0f ? "AileG" : "AileD").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = new Vector3(side * 0.1f, 0.4f, -0.06f);
        var model = GameArt.SpawnModel("AileCloche", pivot, WingLength);
        Material mat = Resources.Load<Material>("Materials/AileCloche");
        if (model == null) model = GameArt.Prim(PrimitiveType.Quad, pivot, Vector3.zero, new Vector3(0.28f, WingLength, 1f), mat != null ? mat : GameArt.Unlit("AileBlanche", Color.white));
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // Le modèle est debout, sa base en bas : couché vers l'extérieur, un peu relevé.
        model.transform.localScale = new Vector3(side, 1f, 1f);
        model.transform.localRotation = Quaternion.Euler(0f, 0f, side * -62f);
        return pivot;
    }

    protected override void AnimateBody(float dt)
    {
        if (body == null) return;
        // Penche à gauche en tournant à gauche (vitesse de rotation négative), à droite en tournant à droite.
        roll = Mathf.Lerp(roll, Mathf.Clamp(-visualYawRate * BankPerRate, -Bank, Bank), 1f - Mathf.Exp(-5f * dt));
        float t = Time.time * 3f + Id * 1.7f;
        body.localPosition = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(2f, t) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f) * 0.28f;
        body.localRotation = Quaternion.Euler(Mathf.Clamp(visualSpeed * 2.5f, 0f, 12f), 0f, roll);
        float beat = Mathf.Sin(Time.time * WingBeat * Mathf.PI * 2f * 0.5f) * WingSwing;
        wingL.localRotation = Quaternion.Euler(0f, 0f, -beat * 0.5f);
        wingR.localRotation = Quaternion.Euler(0f, 0f, beat * 0.5f);
        buzz.Update(transform, Vector3.up * EyeHeight, true, 1f, dt);
    }

    protected override void OnStateChanged(byte previous, byte next)
    {
        base.OnStateChanged(previous, next);
        if ((State)next == State.Explode) buzz.Update(transform, Vector3.zero, false, 1f, 10f);
    }
}

// Cloche à Ressort (ID 17) : une tête de cloche sur un grand ressort. Elle avance par bonds : le ressort se courbe au sol puis se
// détend. La hauteur du bond en cours passe dans Extra (numéro et hauteur) ; chaque joueur rejoue le bond.
public class ClocheRessort : ClocheBombe
{
    const float Gravity = 16f, Crouch = 0.3f, SpringHeight = 0.65f, HeadHeight = 0.62f, BodyTop = SpringHeight + HeadHeight;
    int hop, shownHop = -1;
    float hopHeight = 2f, hopTime, shownTime = 100f;

    public override EntityKind Kind => EntityKind.ClocheRessort;
    public override string DisplayName => "La Cloche à Ressort";
    float Lift => HopLift(hopTime);
    float AirTime => 2f * Mathf.Sqrt(2f * hopHeight / Gravity);
    protected override float EyeHeight => SpringHeight + HeadHeight * 0.5f + Lift;
    public override float ChestHeight => SpringHeight + HeadHeight * 0.5f;
    public override Vector3 LookPoint => transform.position + Vector3.up * (ChestHeight + ShownLift);
    protected override Vector3 BlastCenter => LookPoint;
    float ShownLift => HopLift(shownTime);

    // Hauteur du bond 't' secondes après le début de l'appui au sol.
    float HopLift(float t)
    {
        t -= Crouch;
        float air = AirTime;
        if (t <= 0f || t >= air) return 0f;
        return Gravity * 0.5f * t * (air - t);
    }

    // Vue depuis la cloche en plein bond ou depuis sa hauteur au repos : un bond sous un plafond bas ne lui fait pas perdre sa proie.
    protected override bool Spots(PlayerPresence p, float range) => base.Spots(p, range)
        || Valid(p) && !Released(p.PlayerId) && Sees(p, ChestHeight, range, 360f, false);

    bool InAir => hopTime > Crouch && hopTime < Crouch + AirTime;

    protected override void Init()
    {
        base.Init();
        NewHop();
    }

    void NewHop()
    {
        float room = Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.up, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance + 0.3f : 30f;
        bool high = room > GameRules.RessortHighCeiling;
        float min = high ? GameRules.RessortHighMin : GameRules.RessortHopMin, max = high ? GameRules.RessortHighMax : GameRules.RessortHopMax;
        // Sans jamais heurter le plafond.
        hopHeight = Mathf.Clamp(Range(min, max), 0.3f, Mathf.Max(0.3f, room - BodyTop - 0.2f));
        hopTime = 0f;
        hop++;
    }

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        if (Current != State.Explode)
        {
            hopTime += dt;
            if (hopTime >= Crouch + AirTime) NewHop();
        }
        base.Simulate(dt, players);
    }

    // Immobile à l'appui, plus vite en l'air : la vitesse moyenne est celle d'un joueur qui marche.
    void HopSpeed() => Speed = InAir ? GameRules.BaseSpeed * (Crouch + AirTime) / AirTime : 0f;

    protected override void Patrol(float dt)
    {
        HopSpeed();
        if (InAir) Wander(dt, 15f, 50f);
    }

    protected override void Hunt(PlayerPresence target, float dt)
    {
        HopSpeed();
        if (!InAir) return;
        Vector3 feet = Feet(target);
        if (Horizontal(feet - transform.position).magnitude < 2f && Mathf.Abs(feet.y - transform.position.y) < 0.6f)
            MoveTowards(new Vector3(feet.x, transform.position.y, feet.z), dt);
        else Pursue(target, dt);
    }

    protected override bool Touches(PlayerPresence target) =>
        HorizontalDistance(target) <= GameRules.ClocheStopDistance && Mathf.Abs(Feet(target).y - transform.position.y - Lift) <= 1.5f;

    public override string Extra => hop + "*" + Mathf.RoundToInt(hopHeight * 100f) + "*" + base.Extra;

    protected override void ApplyExtra(string extra)
    {
        string[] p = extra.Split('*');
        if (p.Length < 3) { base.ApplyExtra(""); return; }
        int n = NetworkGame.I(p[0]);
        if (n != hop)
        {
            hop = n;
            hopTime = 0f;
        }
        hopHeight = Mathf.Max(0.1f, NetworkGame.I(p[1]) / 100f);
        base.ApplyExtra(p[2]);
    }

    // ---------- Affichage ----------

    Transform body, head, spring;

    protected override void BuildModel()
    {
        body = new GameObject("Modele").transform;
        body.SetParent(transform, false);
        var metal = GameArt.Lit("RessortCloche", new Color(0.36f, 0.33f, 0.29f), GameArt.Noise("rust", 64, 0.6f, 0.35f, 23), 0.55f);
        spring = GameArt.MeshObject("Ressort", body, SpringMesh(), metal).transform;
        head = BuildHead(body);
        head.localPosition = Vector3.up * SpringHeight;
    }

    static Mesh springMesh;

    // Ressort de 1 m de haut (mis à l'échelle), 5 spires un peu plus larges en bas.
    static Mesh SpringMesh()
    {
        if (springMesh != null) return springMesh;
        const int turns = 5, perTurn = 16, sides = 6;
        const float wire = 0.03f;
        int rings = turns * perTurn + 1;
        var v = new Vector3[rings * sides];
        var n = new Vector3[v.Length];
        var t = new List<int>();
        for (int i = 0; i < rings; i++)
        {
            float k = i / (float)(rings - 1), a = k * turns * Mathf.PI * 2f, radius = Mathf.Lerp(0.23f, 0.17f, k);
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 c = outward * radius + Vector3.up * Mathf.Lerp(wire, 1f, k);
            for (int s = 0; s < sides; s++)
            {
                float b = s * Mathf.PI * 2f / sides;
                Vector3 d = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                v[i * sides + s] = c + d * wire;
                n[i * sides + s] = d;
                if (i == 0) continue;
                int p = (i - 1) * sides + s, q = (i - 1) * sides + (s + 1) % sides, r = i * sides + s, u = i * sides + (s + 1) % sides;
                t.AddRange(new[] { p, q, r, q, u, r });
            }
        }
        var m = new Mesh { name = "RessortCloche", vertices = v, normals = n, uv = new Vector2[v.Length] };
        m.SetTriangles(t, 0);
        // Les deux faces : le ressort reste plein quel que soit son sens d'enroulement.
        var flipped = new List<int>(t);
        for (int i = 0; i < flipped.Count; i += 3) (flipped[i], flipped[i + 1]) = (flipped[i + 1], flipped[i]);
        t.AddRange(flipped);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return springMesh = m;
    }

    protected override void AnimateBody(float dt)
    {
        if (body == null) return;
        if (hop != shownHop)
        {
            if (shownHop >= 0) jumpSound = true;
            shownHop = hop;
            shownTime = 0f;
        }
        shownTime += dt;
        if (jumpSound && shownTime >= Crouch)
        {
            jumpSound = false;
            // GDD 14 : hauteur tirée entre celle du son et une plus grave (plus bas d'une quinte environ).
            GameAudio.Play3D("cloche_spring", transform.position + Vector3.up * 0.3f, 0.9f, 25f, 0f, Random.Range(0.65f, 1f));
        }
        float lift = ShownLift, stretch;
        float air = AirTime, tAir = shownTime - Crouch;
        if (tAir < 0f) stretch = 1f - 0.5f * Mathf.Sin(Mathf.Clamp01(shownTime / Crouch) * Mathf.PI);
        else stretch = 1f + 0.35f * Mathf.Exp(-tAir * 4f) * Mathf.Cos(tAir * 22f);
        stretch = Mathf.Clamp(stretch, 0.4f, 1.4f);
        float bend = tAir < 0f ? Mathf.Sin(Mathf.Clamp01(shownTime / Crouch) * Mathf.PI) * 14f : Mathf.Clamp(tAir / Mathf.Max(0.01f, air) * 2f - 1f, -1f, 1f) * 9f;
        body.localPosition = Vector3.up * lift;
        body.localRotation = Quaternion.Euler(bend, 0f, 0f);
        spring.localScale = new Vector3(1f, SpringHeight * stretch, 1f);
        head.localPosition = Vector3.up * SpringHeight * stretch;
    }

    bool jumpSound;
}

// Cloche d'Alerte (ID 18) : repère un joueur à 18 m, s'en approche jusqu'à 12 m (l'abandonne au-delà de 25 m), puis se cloue au sol,
// rentre ses jambes centrales et balance 10 s autour de son axe de bois : chaque aller-retour obnubile les joueurs en vision directe.
// Les Cauchemars de sa zone à moins de 60 m se dirigent vers elle.
public class ClocheAlerte : ClochePatrouille
{
    const float Scale = 1.5f, Height = Size * Scale, AlertSight = 60f, WalkStride = 2.6f;
    float alertTimer, swingTimer;

    public override EntityKind Kind => EntityKind.ClocheAlerte;
    public override string DisplayName => "La Cloche d'Alerte";
    protected override float EyeHeight => Height * 0.65f;
    public override float ChestHeight => Height * 0.6f;
    protected override float ModelScale => 1f;
    public override float BodyRadius => 0.75f;
    public override bool RingsAgain => true;
    protected override float RingPitch => 1.1f;

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        switch (Current)
        {
            case State.Alert:
                Speed = 0f;
                alertTimer += dt;
                swingTimer += dt;
                DropUnseen(players, AlertSight);
                if (alertTimer >= GameRules.AlerteDuration)
                {
                    BackToSearch();
                    break;
                }
                if (swingTimer < GameRules.AlerteSwing) break;
                swingTimer -= GameRules.AlerteSwing;
                Obsess(players, AlertSight);
                if (obsessed.Count > 0) Pulse++;
                Host?.LureNightmares(this, GameRules.AlerteLure, GameRules.AlerteDuration - alertTimer + 0.5f);
                break;

            case State.Approach:
            {
                var target = Find(players, TargetId);
                if (!Valid(target) || HorizontalDistance(target) > GameRules.AlerteLose)
                {
                    Current = State.Search;
                    TargetId = "";
                    ClearPath();
                    break;
                }
                Speed = GameRules.BaseSpeed * GameRules.AlerteApproach;
                if (Vector3.Distance(target.Position, transform.position) <= GameRules.AlerteActivate)
                {
                    Current = State.Alert;
                    Speed = 0f;
                    alertTimer = 0f;
                    // Tintement au milieu de chaque aller-retour : dix en dix secondes, avec le son (AnimateBody).
                    swingTimer = GameRules.AlerteSwing * 0.5f;
                    ClearPath();
                    Host?.LureNightmares(this, GameRules.AlerteLure, GameRules.AlerteDuration);
                    break;
                }
                Pursue(target, dt);
                break;
            }

            default:
                Speed = GameRules.BaseSpeed;
                obsessed.Clear();
                if (Time.time >= recoverUntil)
                    foreach (var p in players)
                        if (Spots(p, GameRules.ClocheSightRange))
                        {
                            Current = State.Approach;
                            TargetId = p.PlayerId;
                            repathTimer = 0f;
                            return;
                        }
                Wander(dt, 20f, 60f);
                break;
        }
    }

    public override void ApplyShove(float dt)
    {
        // Clouée au sol.
        if (Current == State.Alert) { shove = Vector3.zero; return; }
        base.ApplyShove(dt);
    }

    // ---------- Affichage ----------

    // Axe de bois (pivot de la cloche), hauteurs en mètres à la taille en jeu.
    const float AxleY = 1.12f, BellHeight = 1.25f, BellLow = 0.62f, FrameHeight = 1.3f, FrameX = 0.72f, LegHeight = 1.06f, LegX = 0.17f, SwingAngle = 34f;
    Transform bell, frameL, frameR, legL, legR;
    float retract, swingShown, gait;

    protected override void BuildModel()
    {
        var body = new GameObject("Modele").transform;
        body.SetParent(transform, false);
        // Cloche et bras, suspendus à l'axe.
        bell = new GameObject("Pivot").transform;
        bell.SetParent(body, false);
        bell.localPosition = Vector3.up * AxleY;
        var model = GameArt.SpawnModel("ClocheAlerte", bell, BellHeight);
        if (model != null) model.transform.localPosition = Vector3.up * (BellLow - AxleY);
        else GameArt.Prim(PrimitiveType.Sphere, bell, Vector3.zero, Vector3.one * 0.9f, GameArt.Lit("ClocheBronze", new Color(0.72f, 0.6f, 0.32f), null, 0.7f));
        Material wood = GameArt.Lit("AxeClocheAlerte", new Color(0.2f, 0.15f, 0.11f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.2f);
        var axle = GameArt.Prim(PrimitiveType.Cylinder, bell, Vector3.zero, new Vector3(0.13f, FrameX + 0.06f, 0.13f), wood);
        axle.name = "Axe";
        axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        frameL = Part(body, "ClocheAlerteBois", new Vector3(-FrameX, AxleY, 0f), FrameHeight, -AxleY, 90f);
        frameR = Part(body, "ClocheAlerteBois", new Vector3(FrameX, AxleY, 0f), FrameHeight, -AxleY, -90f);
        legL = Part(body, "ClocheAlerteJambe", new Vector3(-LegX, LegHeight, 0f), LegHeight, -LegHeight, LegYaw);
        legR = Part(body, "ClocheAlerteJambe", new Vector3(LegX, LegHeight, 0f), LegHeight, -LegHeight, LegYaw);
    }

    // La jambe Meshy est vue de profil, la pointe du pied vers +X : tournée vers l'avant.
    const float LegYaw = -90f;

    static Transform Part(Transform parent, string art, Vector3 pivot, float height, float low, float yaw)
    {
        var node = new GameObject(art).transform;
        node.SetParent(parent, false);
        node.localPosition = pivot;
        var model = GameArt.SpawnModel(art, node, height);
        if (model != null)
        {
            model.transform.localPosition = Vector3.up * low;
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }
        return node;
    }

    protected override void AnimateBody(float dt)
    {
        if (bell == null) return;
        bool alert = Current == State.Alert;
        retract = Mathf.MoveTowards(retract, alert ? 1f : 0f, dt / 0.4f);
        swingShown = Mathf.MoveTowards(swingShown, alert ? 1f : 0f, dt / 0.6f);
        // Marche : les jambes centrales se balancent, les montants de bois avancent tour à tour comme des échasses.
        float walk = Mathf.Clamp01(visualSpeed / 2f) * (1f - retract);
        gait += visualSpeed * dt / WalkStride * Mathf.PI * 2f;
        float s = Mathf.Sin(gait);
        legL.localRotation = Quaternion.Euler(-s * 30f * walk, 0f, 0f);
        legR.localRotation = Quaternion.Euler(s * 30f * walk, 0f, 0f);
        legL.localPosition = new Vector3(-LegX, LegHeight + retract * 0.2f, 0f);
        legR.localPosition = new Vector3(LegX, LegHeight + retract * 0.2f, 0f);
        // Rentrées dans la cloche.
        legL.localScale = legR.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.15f, retract), 1f);
        frameL.localRotation = Quaternion.Euler(s * 14f * walk, 0f, 0f);
        frameR.localRotation = Quaternion.Euler(-s * 14f * walk, 0f, 0f);
        frameL.localPosition = new Vector3(-FrameX, AxleY + Mathf.Max(0f, Mathf.Cos(gait)) * 0.1f * walk, 0f);
        frameR.localPosition = new Vector3(FrameX, AxleY + Mathf.Max(0f, -Mathf.Cos(gait)) * 0.1f * walk, 0f);
        float before = swingPhase;
        swingPhase = alert ? swingPhase + dt / GameRules.AlerteSwing : 0f;
        // Chaque aller-retour tinte et scintille, qu'un joueur soit en vue ou non.
        if (alert && Mathf.Floor(swingPhase + 0.5f) > Mathf.Floor(before + 0.5f))
        {
            shimmer = 1f;
            GameAudio.Play3D(RingClip, LookPoint, 1f, AlertSight, 0.04f, RingPitch);
            Rings++;
        }
        float swing = alert || swingShown > 0f ? Mathf.Sin(swingPhase * Mathf.PI * 2f) * SwingAngle * swingShown : 0f;
        bell.localRotation = Quaternion.Euler(swing + Mathf.Sin(gait * 2f) * 3f * walk, 0f, Mathf.Sin(gait) * 2f * walk);
    }

    float swingPhase;
    // Tintements joués chez ce joueur.
    public int Rings { get; private set; }

    // Le son suit le balancement affiché : le Pulse ne sert qu'à frapper de nouveau les joueurs obnubilés. (Avant, il passait par
    // l'intervalle d'une seconde commun à toutes les Cloches, qui avalait un tintement sur deux ou presque.)
    protected override void OnPulse() { }
}

// Cloche de Combat (ID 19) : boxeuse de bronze à gants rouges. Elle chasse en courant le joueur repéré à 15 m, obnubile toutes les 3 s
// les joueurs en vue, et le projette d'un coup de poing à 1 m. Cinq secondes sans frapper : elle abandonne.
public class ClocheCombat : ClochePatrouille
{
    const float Scale = 1.5f, Height = Size * Scale;
    float chaseTimer, ringTimer, punchTimer;
    bool hitDone;

    public override EntityKind Kind => EntityKind.ClocheCombat;
    public override string DisplayName => "La Cloche de Combat";
    // Le modèle est installé à sa taille en jeu (V0732Setup).
    protected override float ModelScale => 1f;
    protected override float EyeHeight => Height * 0.85f;
    public override float ChestHeight => Height * 0.75f;
    public override float BodyRadius => 0.6f;
    public override bool RingsAgain => true;
    protected override string RingClip => "cloche_combat";
    // Cloche_Coup : quand son poing touche un joueur (et seulement alors), entendu par tous.
    public override string HurtSound => "cloche_punch";
    public override bool SoundsShared => true;
    protected override float RingPitch => 1f;

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        var target = Find(players, TargetId);
        switch (Current)
        {
            case State.Punch:
                Speed = 0f;
                punchTimer += dt;
                if (target != null) Face(target.Position, dt);
                if (!hitDone && punchTimer >= GameRules.CombatHitTime)
                {
                    hitDone = true;
                    if (Valid(target) && InReach(target, GameRules.CombatReach + 0.6f))
                    {
                        // Le coup porte : le délai de chasse repart de zéro.
                        chaseTimer = 0f;
                        Host?.Hit(this, TargetId, GameRules.CombatDamage, GameRules.CombatKnockback);
                        Host?.Hurled(TargetId);
                    }
                }
                if (punchTimer < GameRules.CombatPunchTime) break;
                if (!Valid(target)) BackToSearch();
                else { Current = State.Approach; repathTimer = 0f; }
                break;

            case State.Approach:
                chaseTimer += dt;
                ringTimer += dt;
                DropUnseen(players, GameRules.CombatSight);
                if (!Valid(target) || chaseTimer >= GameRules.CombatChase) { BackToSearch(); break; }
                if (ringTimer >= GameRules.CombatRing)
                {
                    ringTimer = 0f;
                    Obsess(players, GameRules.CombatSight);
                    if (obsessed.Count > 0) Pulse++;
                }
                Speed = GameRules.BaseSpeed * GameRules.CombatRun;
                if (InReach(target, GameRules.CombatReach))
                {
                    Current = State.Punch;
                    Speed = 0f;
                    punchTimer = 0f;
                    hitDone = false;
                    ClearPath();
                    // Juste avant l'impact, il redevient libre : la projection n'est pas bloquée.
                    Host?.Immobilize(this, TargetId, GameRules.CombatHitTime);
                    break;
                }
                Pursue(target, dt);
                break;

            default:
                Speed = GameRules.BaseSpeed;
                obsessed.Clear();
                if (Time.time >= recoverUntil && Obsess(players, GameRules.CombatSight))
                {
                    Pulse++;
                    Current = State.Approach;
                    TargetId = obsessed[0];
                    chaseTimer = ringTimer = 0f;
                    repathTimer = 0f;
                    break;
                }
                Wander(dt, 20f, 60f);
                break;
        }
    }

    // ---------- Affichage ----------

    ParticleSystem steam;
    Transform neck;
    float steamDebt;

    protected override void BuildModel()
    {
        if (!LoadCreature("ClocheCombatArt"))
        {
            var model = new GameObject("Modele").transform;
            model.SetParent(transform, false);
            GameArt.Prim(PrimitiveType.Capsule, model, new Vector3(0f, Height * 0.5f, 0f), new Vector3(0.9f, Height * 0.5f, 0.7f), GameArt.Lit("ClocheBronze", new Color(0.72f, 0.6f, 0.32f), null, 0.7f));
        }
        foreach (var t in GetComponentsInChildren<Transform>()) if (t.name.ToLowerInvariant() == "neck") neck = t;
        steam = Fx.GearSmoke(transform, new Vector3(0f, Height * 0.8f, -0.25f), 0.5f);
    }

    protected override void AnimateBody(float dt)
    {
        // Vapeur du cou, dans son dos (même fumée que La Tour).
        if (steam != null)
        {
            steamDebt += 22f * dt;
            int n = Mathf.FloorToInt(steamDebt);
            steamDebt -= n;
            Vector3 at = (neck != null ? neck.position : transform.position + Vector3.up * Height * 0.78f) - transform.forward * 0.25f;
            if (n > 0) Fx.EmitSmoke(steam, at, 0.1f, n);
        }
        if (animator == null) return;
        string wanted = Current == State.Punch ? "Attack" : visualSpeed < 0.3f ? "Idle" : Current == State.Approach ? "Run" : "Walk";
        PlayAnim(wanted, wanted == "Attack" ? 0.08f : 0.2f);
        animator.speed = wanted == "Walk" ? Mathf.Clamp(visualSpeed / 1.6f, 0.6f, 2.4f) : wanted == "Run" ? Mathf.Clamp(visualSpeed / 4.5f, 0.8f, 2f) : wanted == "Attack" ? PunchSpeed : 1f;
    }

    // L'impact de l'animation tombe au moment du coup (mesuré sur le clip, V0732Setup).
    const float PunchSpeed = 1.4f;
}
