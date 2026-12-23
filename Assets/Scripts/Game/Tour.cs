using System.Collections.Generic;
using UnityEngine;

// La Tour (entité ID 3, type Cauchemar) : grande entité bipède armée d'une masse barbelée (V0.7.28, avant : une épée), à tête de tour médiévale, de la taille
// de La Reine. Elle arpente le terrain lentement (pas lourds de pierre audibles à 30 m) ; toutes les 7 à 15 secondes (V0.4.3),
// elle s'arrête 2 secondes pour regarder autour d'elle en respirant fort, puis continue (70 %) ou fait demi-tour (30 %).
// Elle voit à 50 m devant elle (les murs bloquent la vue). Un joueur repéré à plus de 20 m (distance d'attaque) voit la
// Tour courir vers lui (V0.4.6) ; à 20 m, il entend une alerte, sa position est mémorisée (localisation tampon) et la Tour
// se prépare 3 secondes. S'il est encore en vue, il est immobilisé et la Tour le charge à une vitesse fulgurante, à travers
// obstacles et dénivelés. S'il s'est caché, elle court vers la localisation tampon. Après 20 secondes de course cumulées
// sur un même joueur (même s'il lui échappe et qu'elle le retrouve), elle abandonne et l'ignore pendant 6 secondes.
// Monstres V1 : un cercle blanc s'allume dans chacun de ses yeux quand elle court vers un joueur ou se prépare ; il se resserre
// pendant la préparation (avertissement avant la charge). La machine de son dos porte les trois engrenages et crache un jet de
// vapeur à chaque pas boiteux.
public class Tour : Entity
{
    public enum State : byte { Walk = 0, Survey = 1, Channel = 2, Charge = 3, Investigate = 4, Approach = 5 }

    const float EyeHeight = 2.3f * GameRules.BigEntityScale, FieldOfView = 120f;
    const float ImpactDistance = 1.1f;

    public override EntityKind Kind => EntityKind.Tour;
    public override string DisplayName => "La Tour";
    public override float ChestHeight => 1.5f * GameRules.BigEntityScale;
    protected override float ModelScale => GameRules.BigEntityScale;
    public override bool Nightmare => true;
    public override Vector3 EyesLocal => new Vector3(0f, EyeHeight, 0.3f);
    protected override Vector3 FaceOffset => new Vector3(0f, 0.13f, 0.25f);
    protected override float FaceHeight => 0.9f;
    public override float FaceZoom => 0.82f;
    public State Current { get => (State)state; private set => state = (byte)value; }

    float surveyTimer, stateTimer, stepTimer, runTime;
    Vector3 buffer, chargeFrom, chargeTo;
    bool turnBack;
    string quarry = "";                   // joueur auquel 'runTime' se rapporte
    readonly Dictionary<string, float> ignoreUntil = new Dictionary<string, float>();

    protected override void Init() => surveyTimer = Range(GameRules.TourSurveyMin, GameRules.TourSurveyMax);

    // V0.7.25 (11.3) : Tour temporaire (dernier étage d'une Tour rouge) : inactive (immobile, aveugle) tant qu'aucun joueur ne l'a
    // regardée, puis elle chasse comme les autres ; elle disparaît au bout de 'lifetime' secondes.
    public bool Dormant { get; private set; }
    float lifeLeft = -1f;

    public void MakeTemporary(float lifetime)
    {
        Dormant = true;
        lifeLeft = lifetime;
    }

    public void Wake() => Dormant = false;

    public override string Extra => Dormant ? "D" : "";
    protected override void ApplyExtra(string extra) => Dormant = extra == "D";

    protected override void BuildVisual()
    {
        if (LoadCreature("TourArt"))
        {
            // V0.7.28 (19, Note 01) : nouveau modèle Meshy (armure noire à créneaux), masse barbelée Meshy dans la main
            // droite, engrenages qui tournent dans le dos. Modèle hybride (Assets/Models/TourHybride) : ce corps retexturé
            // comme l'ancienne Tour, coiffé de la tête de l'ancienne ; son squelette et la masse viennent de
            // Assets/Models/TourMasse, ses clips de l'ancienne Tour (extraits en .anim).
            Transform hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var art = Resources.Load<CreatureArt>("TourArt");
            walkArt = art;
            rig = new MonsterRig(animator.transform);
            if (hand != null)
            {
                if (art.weapon != null) BuildMace(hand, art.weapon);
                else BuildSword(hand);
            }
            if (animator.isHuman && art.weapon != null) BuildGears();
            if (animator.isHuman)
            {
                // L'accroupissement modifie la pose après l'Animator : il doit la recalculer à chaque image, même hors champ.
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                legs = new[]
                {
                    (animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.LeftFoot)),
                    (animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightFoot)),
                };
            }
            return;
        }
        Material stone = GameArt.Lit("TourStone", new Color(0.32f, 0.32f, 0.33f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
        GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.5f), stone);
        GameArt.Prim(PrimitiveType.Cube, transform, new Vector3(0f, 2.15f, 0f), new Vector3(0.9f, 0.8f, 0.9f), stone);
    }

    void BuildSword(Transform hand)
    {
        var sword = new GameObject("Epee").transform;
        sword.SetParent(hand, false);
        // Échelle monde fixe malgré l'échelle du modèle.
        float s = 1f / Mathf.Max(0.0001f, hand.lossyScale.x);
        sword.localScale = Vector3.one * s;
        sword.localRotation = Quaternion.Euler(0f, 0f, -90f);
        Material steel = GameArt.Lit("TourSteel", new Color(0.42f, 0.43f, 0.45f), null, 0.75f);
        Material grip = GameArt.Lit("TourGrip", new Color(0.12f, 0.1f, 0.09f), null, 0.2f);
        GameArt.Prim(PrimitiveType.Cube, sword, new Vector3(0f, 0.75f, 0f), new Vector3(0.07f, 1.3f, 0.02f), steel);
        GameArt.Prim(PrimitiveType.Cube, sword, new Vector3(0f, 0.08f, 0f), new Vector3(0.32f, 0.04f, 0.05f), steel);
        GameArt.Prim(PrimitiveType.Cylinder, sword, new Vector3(0f, -0.04f, 0f), new Vector3(0.04f, 0.1f, 0.04f), grip);
    }

    // Masse barbelée (modèle Meshy, ~1 m de long ; 1,82 m une fois la Tour agrandie, 40 % de plus qu'à l'origine). Dans le modèle, le manche n'est pas
    // dans l'axe Y : il va du centre du bas de la tête (B) au pommeau (T), incliné d'environ 13°. La prise (P) est au milieu
    // du manche nu, entre la tête barbelée et le pommeau. Repère du FBX avant son échelle ×100.
    static readonly Vector3 MaceBottom = new Vector3(0.003f, -0.475f, 0.075f), MaceTop = new Vector3(0.021f, 0.475f, -0.153f);
    const float MaceGripAlong = 0.837f;   // position de la prise de B (0) à T (1)
    const float MaceLength = 1.3f * 1.4f / GameRules.BigEntityScale;
    // Prise dans le repère de l'os de la main (le rig Meshy le place au poignet ; le gant pend une quarantaine de cm en
    // dessous) : la main est entrouverte, paume vers l'arrière, pouce vers l'intérieur. Le manche passe dans le creux des
    // doigts repliés, le long de la ligne des phalanges ; la tête sort côté pouce, le pommeau côté auriculaire. Relevé sur
    // le maillage de la main seule, ramené dans le repère de l'os par sa bind pose (tous ses sommets sont portés par cet
    // os : la prise reste juste dans toutes les animations).
    static readonly Vector3 MaceInHand = new Vector3(-0.0917f, 0.3121f, -0.0671f), MaceInHandEuler = new Vector3(22.10f, 350.64f, 121.99f);

    void BuildMace(Transform hand, GameObject prefab)
    {
        // Repère de prise : origine au centre de la prise, +Y le long de la ligne des phalanges (vers l'auriculaire).
        var holder = new GameObject("Masse").transform;
        holder.SetParent(hand, false);
        holder.localScale = Vector3.one / Mathf.Max(0.0001f, hand.lossyScale.x);
        holder.localPosition = MaceInHand;
        holder.localRotation = Quaternion.Euler(MaceInHandEuler);
        Transform hold = rig?.Find("PriseMasse");
        if (hold != null)
        {
            // Monstres V1 : le manche traverse le poing, dans la pose de liaison d'avant (pouce) en arrière (auriculaire).
            holder.position = hold.position;
            holder.rotation = Quaternion.FromToRotation(Vector3.up, -transform.forward);
        }
        var mace = Instantiate(prefab, holder).transform;
        Vector3 shaft = (MaceTop - MaceBottom).normalized;
        Vector3 grip = MaceBottom + MaceGripAlong * (MaceTop - MaceBottom);
        Quaternion align = Quaternion.FromToRotation(shaft, Vector3.up);   // le pommeau vers +Y : la tête côté pouce
        mace.localRotation = align;
        mace.localScale = prefab.transform.localScale * MaceLength;   // le FBX Meshy porte une échelle ×100 à la racine
        mace.localPosition = -(align * grip) * MaceLength;
        foreach (var c in mace.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    // ================= Engrenages du dos =================
    // Trois roues dentées de cuivre plaquées sur les engrenages sculptés du dos (la grande en haut, deux en dessous), qui
    // suivent l'os de la colonne. La grande entraîne les deux autres, qui tournent en sens inverse, d'autant plus vite
    // qu'elles sont petites ; tout s'accélère quand les yeux s'allument.
    // Repère de l'os Spine, relevé dans la pose Idle sur les engrenages sculptés (posées juste devant eux pour ne pas s'y
    // enfoncer) : x, y, z du centre, rayon, nombre de dents.
    static readonly float[][] GearLayout =
    {
        new[] { -0.068f, 0.349f, -0.62f, 0.21f, 18f },
        new[] { -0.196f, 0.012f, -0.60f, 0.15f, 12f },
        new[] { 0.132f, 0.021f, -0.60f, 0.145f, 12f },
    };
    static readonly Vector3 GearEuler = new Vector3(349.9f, 359.4f, 1f);   // plan des roues : celui du dos de la Tour
    // Rayons des engrenages de la machine (Monstres V1).
    static readonly float[] MachineGears = { 0.2f, 0.145f, 0.14f };
    const float GearThickness = 0.04f, GearBaseSpeed = 30f;
    readonly List<(Transform gear, float speed)> gears = new List<(Transform, float)>();

    void BuildGears()
    {
        Transform spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
        if (spineBone == null) return;
        Material copper = GameArt.Lit("TourCuivre", new Color(0.40f, 0.30f, 0.22f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.45f);
        copper.SetFloat("_Metallic", 0.7f);
        Material axle = GameArt.Lit("TourAxe", new Color(0.2f, 0.17f, 0.15f), null, 0.4f);
        float big = GearLayout[0][3];
        for (int i = 0; i < GearLayout.Length; i++)
        {
            float[] g = GearLayout[i];
            float radius = g[3];
            var t = new GameObject("Engrenage" + i).transform;
            Transform axis = rig?.Find("Engrenage" + i);
            if (axis != null)
            {
                // Monstres V1 : axes posés sur la plaque de la machine, dans le dos.
                radius = MachineGears[i];
                t.name = "Roue" + i;
                spineBone = axis.parent;
                t.SetParent(spineBone, false);
                t.position = axis.position;
                t.rotation = transform.rotation;
                t.localScale = Vector3.one / Mathf.Max(0.0001f, spineBone.lossyScale.x);
            }
            else
            {
                t.SetParent(spineBone, false);
                t.localPosition = new Vector3(g[0], g[1], g[2]);
                t.localRotation = Quaternion.Euler(GearEuler);
                t.localScale = Vector3.one;
            }
            var mf = t.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = GearMesh((int)g[4], radius, GearThickness);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = copper;
            // Moyeu.
            var hub = GameArt.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0f, -GearThickness * 0.6f), new Vector3(radius * 0.35f, GearThickness, radius * 0.35f), axle);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // La grande tourne dans un sens, celles qu'elle entraîne dans l'autre (vitesse inversement proportionnelle au rayon).
            gears.Add((t, i == 0 ? GearBaseSpeed : -GearBaseSpeed * big / radius));
            // Fumée qui s'en échappe sans arrêt (émetteur sur l'os, pas sur le rouage : il ne tourne pas avec lui).
            gearSmoke.Add(new GearSmokeSource { smoke = Fx.GearSmoke(spineBone, t.localPosition, radius * 1.2f), gear = t, radius = radius, share = radius / big });
        }
    }

    // V0.7.28 : les rouages fument sans arrêt ; quand elle canalise, ils tournent deux fois plus vite, puis reviennent en douceur.
    const float GearChannelBoost = 2f, GearSmokeRate = 60f;
    class GearSmokeSource { public ParticleSystem smoke; public Transform gear; public float radius, share, debt; }
    readonly List<GearSmokeSource> gearSmoke = new List<GearSmokeSource>();
    float gearHeat;

    void TurnGears()
    {
        float goal = Current == State.Channel ? 1f : 0f;
        gearHeat = Mathf.MoveTowards(gearHeat, goal, Time.deltaTime * (goal > gearHeat ? 2.5f : 0.8f));
        gearKick = Mathf.MoveTowards(gearKick, 0f, Time.deltaTime * 2.5f);
        float boost = Mathf.Lerp(1f, GearChannelBoost, gearHeat) + gearKick * 1.6f;
        foreach (var (gear, speed) in gears)
            if (gear != null) gear.Rotate(0f, 0f, speed * boost * Time.deltaTime, Space.Self);
        // Appelé après l'accroupissement : la fumée naît là où sont vraiment les rouages, même baissée pour canaliser.
        foreach (var s in gearSmoke)
        {
            if (s.smoke == null || s.gear == null) continue;
            s.debt += GearSmokeRate * s.share * Time.deltaTime;
            int n = Mathf.Min(12, (int)s.debt);
            s.debt -= Mathf.Floor(s.debt);
            if (n > 0) Fx.EmitSmoke(s.smoke, s.gear.position, s.radius * 0.5f, n);
        }
    }

    // Jet de vapeur sous l'effort de chaque pas boiteux : les rouages accélèrent un instant.
    void SteamBurst()
    {
        gearKick = 1f;
        foreach (var s in gearSmoke)
            if (s.smoke != null && s.gear != null) Fx.EmitSmoke(s.smoke, s.gear.position, s.radius * 0.8f, Mathf.RoundToInt(14f * s.share));
    }
    float gearKick;

    // Roue dentée extrudée le long de Z (dents trapézoïdales), mise en cache par nombre de dents et taille.
    static readonly Dictionary<string, Mesh> gearMeshes = new Dictionary<string, Mesh>();

    static Mesh GearMesh(int teeth, float radius, float thickness)
    {
        string key = teeth + "_" + radius + "_" + thickness;
        if (gearMeshes.TryGetValue(key, out var cached) && cached != null) return cached;
        // Contour : pour chaque dent, 4 points (pied, sommet, sommet, pied).
        var outline = new List<Vector2>();
        float root = radius * 0.8f, step = Mathf.PI * 2f / teeth;
        for (int i = 0; i < teeth; i++)
        {
            float a = i * step;
            outline.Add(Polar(root, a));
            outline.Add(Polar(radius, a + step * 0.15f));
            outline.Add(Polar(radius, a + step * 0.45f));
            outline.Add(Polar(root, a + step * 0.6f));
        }
        int n = outline.Count;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        float h = thickness * 0.5f;
        // Faces avant et arrière (éventail depuis le centre).
        foreach (float z in new[] { -h, h })
        {
            int c = verts.Count;
            verts.Add(new Vector3(0f, 0f, z));
            foreach (var p in outline) verts.Add(new Vector3(p.x, p.y, z));
            for (int i = 0; i < n; i++)
            {
                int a = c + 1 + i, b = c + 1 + (i + 1) % n;
                if (z < 0f) { tris.Add(c); tris.Add(b); tris.Add(a); }
                else { tris.Add(c); tris.Add(a); tris.Add(b); }
            }
        }
        // Tranche (sommets dupliqués pour des normales nettes).
        for (int i = 0; i < n; i++)
        {
            Vector2 p = outline[i], q = outline[(i + 1) % n];
            int s = verts.Count;
            verts.Add(new Vector3(p.x, p.y, -h)); verts.Add(new Vector3(q.x, q.y, -h));
            verts.Add(new Vector3(q.x, q.y, h)); verts.Add(new Vector3(p.x, p.y, h));
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
        }
        var mesh = new Mesh { name = "Engrenage" + teeth };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        // UV planaires pour la texture de bruit.
        var uv = new List<Vector2>();
        foreach (var v in verts) uv.Add(new Vector2(v.x / radius * 0.5f + 0.5f, v.y / radius * 0.5f + 0.5f + v.z));
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return gearMeshes[key] = mesh;
    }

    static Vector2 Polar(float r, float a) => new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);

    // ================= Simulation (hôte) =================

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        if (lifeLeft >= 0f)
        {
            lifeLeft -= dt;
            if (lifeLeft <= 0f) { Expired = true; Speed = 0f; return; }
        }
        if (Dormant) { Speed = 0f; return; }
        // V0.7.28 : elle se retourne d'abord vers le joueur repéré, puis court vers lui ou se prépare à charger.
        if (Turning(dt)) return;
        stateTimer += dt;
        switch (Current)
        {
            case State.Walk:
            case State.Investigate:
            {
                // Toujours à l'affût, même en allant vers la localisation tampon.
                foreach (var p in players)
                    if (CanSpot(p) && Sees(p, EyeHeight, GameRules.TourSightRange, FieldOfView)) { Spot(p); return; }

                if (Current == State.Investigate)
                {
                    if (RunExhausted(dt)) { GiveUp(); break; }
                    Speed = GameRules.BaseSpeed * GameRules.TourRunMultiplier;
                    FollowPath(dt);
                    if (PathDone) BeginSurvey();
                    break;
                }
                Speed = GameRules.BaseSpeed * GameRules.TourWalkMultiplier;
                surveyTimer -= dt;
                if (surveyTimer <= 0f) { BeginSurvey(); break; }
                Wander(dt);
                break;
            }

            case State.Survey:
                Speed = 0f;
                foreach (var p in players)
                    if (CanSpot(p) && Sees(p, EyeHeight, GameRules.TourSightRange, 360f)) { Spot(p); return; }
                if (stateTimer >= GameRules.TourSurveyDuration)
                {
                    // Plus personne en vue : la prochaine poursuite repart de zéro.
                    runTime = 0f;
                    quarry = "";
                    Current = State.Walk;
                    surveyTimer = Range(GameRules.TourSurveyMin, GameRules.TourSurveyMax);
                    // 30 % : demi-tour, vers un point derrière elle ; sinon elle reprend sa route.
                    turnBack = rnd.NextDouble() < GameRules.TourTurnBackChance;
                    if (turnBack || PathDone) PlanPath(NodeAround(turnBack ? -transform.forward : transform.forward), 0f);
                }
                break;

            case State.Approach:
            {
                // Elle court vers le joueur repéré jusqu'à sa distance d'attaque.
                if (RunExhausted(dt)) { GiveUp(); break; }
                var target = Find(players, TargetId);
                bool seen = Valid(target) && Sees(target, EyeHeight, GameRules.TourSightRange, 360f);
                if (seen) buffer = Feet(target);
                if (!seen)
                {
                    // Perdu de vue en chemin : elle court là où elle l'a vu pour la dernière fois.
                    TargetId = "";
                    Current = State.Investigate;
                    stateTimer = 0f;
                    PlanPath(nav.NodeAt(buffer), 0f);
                    break;
                }
                if (Horizontal(target.Position - transform.position).magnitude <= GameRules.TourAttackDistance) { BeginChannel(target); break; }
                Speed = GameRules.BaseSpeed * GameRules.TourRunMultiplier;
                Pursue(target, dt);
                break;
            }

            case State.Channel:
            {
                Speed = 0f;
                var target = Find(players, TargetId);
                if (target != null) Face(target.Position, dt);
                if (stateTimer < GameRules.TourChannel) break;
                if (Valid(target) && Sees(target, EyeHeight, GameRules.TourSightRange, 360f))
                {
                    // La charge : le joueur est immobilisé, la Tour fonce droit sur lui.
                    Current = State.Charge;
                    stateTimer = 0f;
                    chargeFrom = transform.position;
                    chargeTo = Feet(target);
                    float duration = Vector3.Distance(chargeFrom, chargeTo) / GameRules.TourChargeSpeed;
                    Host?.Immobilize(this, TargetId, duration + 0.3f);
                }
                else
                {
                    // Le joueur s'est caché : la Tour va voir la localisation tampon.
                    TargetId = "";
                    Current = State.Investigate;
                    stateTimer = 0f;
                    PlanPath(nav.NodeAt(buffer), 0f);
                }
                break;
            }

            case State.Charge:
            {
                var target = Find(players, TargetId);
                if (Valid(target)) chargeTo = Feet(target);
                Vector3 d = chargeTo - transform.position;
                float step = GameRules.TourChargeSpeed * dt;
                if (Horizontal(d).sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(Horizontal(d));
                // À travers murs et dénivelés : en ligne droite.
                transform.position = d.magnitude <= step ? chargeTo : transform.position + d.normalized * step;
                if (d.magnitude > ImpactDistance && stateTimer < 3f) break;
                if (target != null && InReach(target, ImpactDistance + 0.6f, 2.5f))
                    Host?.Hit(this, TargetId, GameRules.TourDamage, GameRules.TourKnockback);
                Pulse++; // impact
                // Elle se repose sur la grille de navigation la plus proche.
                int node = nav.NodeAt(transform.position);
                if (node >= 0) transform.position = nav.Position(node);
                TargetId = "";
                runTime = 0f;
                BeginSurvey();
                break;
            }
        }
    }

    bool CanSpot(PlayerPresence p) => Valid(p) && !(ignoreUntil.TryGetValue(p.PlayerId, out float until) && Time.time < until);

    bool RunExhausted(float dt)
    {
        runTime += dt;
        return runTime >= GameRules.TourRunLimit;
    }

    // V0.8.9 (8, Note 04) : proie partie : elle regarde autour d'elle (recherche).
    public override void PreyGone() => GiveUp();

    // Trop longue course : elle s'arrête, regarde autour d'elle et laisse ce joueur tranquille un moment.
    void GiveUp()
    {
        if (quarry.Length > 0) ignoreUntil[quarry] = Time.time + GameRules.TourIgnore;
        TargetId = "";
        ClearPath();
        BeginSurvey();
    }

    protected override bool IsHunting => Current == State.Approach;
    protected override bool CanBeTaunted => Current != State.Channel && Current != State.Charge;
    protected override void OnTaunted(PlayerPresence barker) => Spot(barker);

    // Joueur repéré : trop loin, elle court vers lui ; à sa distance d'attaque, elle canalise.
    void Spot(PlayerPresence p)
    {
        BeginTurn(p.Position);
        if (p.PlayerId != quarry)
        {
            quarry = p.PlayerId;
            runTime = 0f;
        }
        if (Horizontal(p.Position - transform.position).magnitude <= GameRules.TourAttackDistance) { BeginChannel(p); return; }
        Current = State.Approach;
        stateTimer = 0f;
        TargetId = p.PlayerId;
        buffer = Feet(p);
        ClearPath();
        repathTimer = 0f;
    }

    void BeginChannel(PlayerPresence p)
    {
        Current = State.Channel;
        stateTimer = 0f;
        TargetId = p.PlayerId;
        buffer = Feet(p);
        ClearPath();
        Host?.Alert(this, p.PlayerId);
    }

    void BeginSurvey()
    {
        Current = State.Survey;
        stateTimer = 0f;
        Speed = 0f;
    }

    // ================= Affichage =================

    protected override void OnStateChanged(byte previous, byte next)
    {
        Vector3 mouth = transform.position + Vector3.up * 2.2f;
        switch ((State)next)
        {
            case State.Survey: GameAudio.Play3D("tour_breath", mouth, 0.9f, 25f, 0.08f); break;
            case State.Channel:
                channelShownAt = Time.time;
                // La fin du son coïncide avec la fin de la canalisation (GDD 12).
                GameAudio.Play3DEndingIn("tour_channel", mouth, 1f, 35f, GameRules.TourChannel);
                break;
            case State.Charge:
            {
                // La fin du son coïncide avec le moment où la Tour atteint le joueur (GDD 12).
                PlayerPresence target = FindPresence(TargetId);
                float distance = target != null ? Vector3.Distance(transform.position, target.Position + Vector3.down * 0.9f) : 0f;
                float duration = Mathf.Min(Mathf.Max(0f, distance - ImpactDistance) / GameRules.TourChargeSpeed, 3f);
                GameAudio.Play3DEndingIn("tour_charge", mouth, 1f, 35f, duration);
                break;
            }
        }
    }

    public override string KillSound => "tour_kill";

    // ================= Canalisation : accroupissement lent et yeux rouges =================

    // Pendant les 3 s de canalisation, elle s'accroupit lentement (bassin abaissé, buste penché, genoux pliés, pieds
    // au sol). V0.7.2 : le modèle (Meshy) a de vrais yeux rouges, deux cercles qui brillent faiblement dans le noir ; ils
    // s'illuminent pendant la canalisation et la charge.
    const float CrouchDrop = 0.7f, CrouchLean = 22f, CrouchRelease = 0.3f;
    Transform hips, spine, head, eyes;
    (Transform upper, Transform lower, Transform foot)[] legs;
    Light eyeGlow;
    float channelShownAt = -10f, crouch;

    void LateUpdate()
    {
        if (Grounded && animator != null) animator.transform.localPosition = Vector3.up * GroundLift(Time.deltaTime);
        float goal = Current == State.Channel ? Mathf.SmoothStep(0f, 1f, (Time.time - channelShownAt) / GameRules.TourChannel) : 0f;
        crouch = goal >= crouch ? goal : Mathf.MoveTowards(crouch, goal, Time.deltaTime / CrouchRelease);
        if (crouch > 0.001f) Crouch(crouch);
        if (rig != null && rig.HasEyes) RaiseHead();
        if (eyes == null) BuildEyes();
        float eyeGoal = EyeGoal();
        eyeLevel = Mathf.MoveTowards(eyeLevel, eyeGoal, Time.deltaTime * (eyeGoal > eyeLevel ? 4f : 1.5f));
        if (Mathf.Abs(eyeLevel - eyeShown) > 0.01f || rings && Current == State.Channel) ShowEyes();
        if (eyeGlow != null) eyeGlow.enabled = eyeLevel > 0.05f;
        TurnGears();
    }

    // Monstres V1 : même penchée pour charger, elle garde le visage tourné vers sa proie : les cercles de ses yeux se voient.
    const float HeadRaiseMax = 95f;
    MonsterRig.PoseKeeper headPose;

    void RaiseHead()
    {
        if (head == null) return;
        headPose ??= new MonsterRig.PoseKeeper(head);
        headPose.Restore();
        PlayerPresence target = eyeLevel > 0.01f ? FindPresence(TargetId) : null;
        headTurn = Mathf.MoveTowards(headTurn, target != null ? 1f : 0f, Time.deltaTime * 3f);
        if (target != null) headAim = target.Position + Vector3.up * 0.4f;
        if (headTurn > 0.001f)
        {
            Vector3 forward = rig.HeadForward;
            Vector3 aim = Vector3.RotateTowards(forward, (headAim - rig.EyeCenter).normalized, HeadRaiseMax * Mathf.Deg2Rad, 0f);
            head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(forward, aim), Mathf.SmoothStep(0f, 1f, headTurn)) * head.rotation;
        }
        headPose.Save();
    }
    float headTurn;
    Vector3 headAim;

    // V0.7.28 (19, Note 01) : yeux noirs et éteints tant qu'elle arpente ou observe ; lueur rouge moyenne quand elle
    // court vers un joueur ou une localisation tampon, vive pendant la canalisation et la charge.
    float EyeGoal()
    {
        // Ses cercles restent allumés pour le joueur qu'elle vient de tuer.
        if (Filmed) return 1f;
        switch (Current)
        {
            case State.Channel:
            case State.Charge: return 1f;
            case State.Approach:
            case State.Investigate: return 0.45f;
            default: return 0f;
        }
    }

    // Lueur des yeux : nulle au repos (yeux noirs), vive en charge.
    const float EyeIdleGlow = 0f, EyeChargeGlow = 5f;
    static readonly Color EyeColor = new Color(1f, 0.12f, 0.06f);
    float eyeLevel, eyeShown = -1f;
    readonly List<Material> eyeMaterials = new List<Material>();

    // V0.7.33 : les copies de matériaux propres à cette Tour (yeux) partent avec elle.
    void OnDestroy()
    {
        foreach (var m in eyeMaterials) if (m != null) Destroy(m);
    }

    void ShowEyes()
    {
        eyeShown = eyeLevel;
        if (rings)
        {
            // Cercle blanc : il s'ouvre en s'allumant, se resserre pendant la préparation, puis brûle pendant la charge.
            float ready = Current == State.Channel ? Mathf.Clamp01((Time.time - channelShownAt) / GameRules.TourChannel) : Current == State.Charge ? 1f : 0f;
            float pulse = Current == State.Channel ? 1f + 0.06f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 40f, ready)) : 1f;
            rig.ScaleEyes(eyeLevel < 0.02f ? 0.0001f : Mathf.Lerp(1.15f, 0.45f, ready * ready) * pulse);
            rig.Glow("cercle", Color.white * Mathf.Lerp(0f, Mathf.Lerp(4f, 9f, ready), eyeLevel));
            if (eyeGlow != null) eyeGlow.intensity = Mathf.Lerp(1.2f, 2.6f, ready) * eyeLevel;
            return;
        }
        Color c = EyeColor * Mathf.Lerp(EyeIdleGlow, EyeChargeGlow, eyeLevel);
        foreach (var m in eyeMaterials) if (m != null) m.SetColor("_EmissionColor", c);
        if (eyeGlow != null) eyeGlow.intensity = 1.4f * eyeLevel;
    }

    void Crouch(float w)
    {
        if (hips == null || legs == null) return;
        var feet = new Vector3[legs.Length];
        for (int i = 0; i < legs.Length; i++) feet[i] = legs[i].foot != null ? legs[i].foot.position : Vector3.zero;
        hips.position += Vector3.down * CrouchDrop * GameRules.BigEntityScale * w;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(CrouchLean * w, transform.right) * spine.rotation;
        for (int i = 0; i < legs.Length; i++)
            if (legs[i].upper != null && legs[i].lower != null && legs[i].foot != null) MonsterRig.SolveLeg(legs[i].upper, legs[i].lower, legs[i].foot, feet[i], transform);
    }

    void BuildEyes()
    {
        Transform parent = head != null ? head : transform;
        eyes = new GameObject("YeuxRouges").transform;
        eyes.SetParent(parent, false);
        var art = Resources.Load<CreatureArt>("TourArt");
        Vector2 offset = art != null && art.eyeOffset != Vector2.zero ? art.eyeOffset : new Vector2(EyeUp, EyeForward);
        Vector3 at = head != null ? head.position + transform.up * offset.x + transform.forward * offset.y : transform.position + Vector3.up * EyeHeight + transform.forward * 0.4f;
        eyes.SetPositionAndRotation(at, transform.rotation);
        rings = rig != null && rig.HasEyes;
        if (rings) eyes.position = rig.EyeCenter;
        // Les yeux sont peints en noir dans la texture : la carte d'émission (l'emplacement des yeux) les fait rougeoyer selon
        // le comportement. V0.7.28 : modèle hybride (corps neuf, tête de l'ancienne Tour) : la carte Art/TourYeux, sur le
        // seul matériau de la tête (eyeSlot).
        var emission = art != null && !rings ? art.eyeMap : null;
        int slot = art != null ? art.eyeSlot : -1;
        if (emission != null)
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (slot >= 0 && i != slot) continue;
                    var m = mats[i];
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", emission);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    eyeMaterials.Add(m);
                }
                r.materials = mats;
            }
        eyeGlow = new GameObject("Lueur").AddComponent<Light>();
        eyeGlow.transform.SetParent(eyes, false);
        eyeGlow.transform.localPosition = new Vector3(0f, 0f, 0.3f);
        eyeGlow.type = LightType.Point;
        eyeGlow.color = rings ? new Color(0.92f, 0.96f, 1f) : new Color(1f, 0.1f, 0.05f);
        eyeGlow.range = 2.5f;
        eyeGlow.intensity = 0f;
        eyeGlow.shadows = LightShadows.None;
        eyeGlow.enabled = false;
        ShowEyes();
    }

    // Position des yeux par rapport à l'os de la tête (modèle Meshy à tête de tour, une fois agrandi ; voir CreatureArt.eyeOffset).
    const float EyeUp = 0.09f, EyeForward = 0.17f;

    // Impact de la charge.
    protected override void OnPulse() => GameAudio.Play3D("tour_impact", transform.position + Vector3.up, 1f, 35f, 0.05f);

    protected override void Animate(float dt)
    {
        // Pas lourds, comme de la pierre (son spatialisé à 30 m). V0.7.28 : en marche blessée, le pas sonne quand la jambe
        // valide se pose au sol (instants de l'animation dans walkSteps) ; sinon (course), à intervalles réguliers.
        bool synced = animator != null && CurrentAnim == "Walk" && walkArt != null && walkArt.walkSteps != null && walkArt.walkSteps.Length > 0;
        if (synced)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            float now = info.IsName("Walk") ? info.normalizedTime : -1f;
            // Pas de rafale de pas après une interruption (image très longue, retour de veille) : plus d'un cycle d'écart, on saute.
            if (now >= 0f && walkPhase >= 0f && now > walkPhase && now - walkPhase < 1f)
                for (int cycle = Mathf.FloorToInt(walkPhase); cycle <= Mathf.FloorToInt(now); cycle++)
                    foreach (float at in walkArt.walkSteps)
                        if (cycle + at > walkPhase && cycle + at <= now)
                        {
                            GameAudio.Play3D("tour_step", transform.position, 0.9f, GameRules.TourStepRange, 0.12f);
                            SteamBurst();
                        }
            walkPhase = now;
        }
        else walkPhase = -1f;
        if (!synced && visualSpeed > 0.3f && Current != State.Charge)
        {
            stepTimer -= dt * Mathf.Clamp(visualSpeed / 2.2f, 0.6f, 2.2f);
            if (stepTimer <= 0f)
            {
                stepTimer = 0.62f;
                GameAudio.Play3D("tour_step", transform.position, 0.9f, GameRules.TourStepRange, 0.12f);
            }
        }
        if (animator == null) return;
        if (Current != State.Charge && ShowTurn()) return;
        string wanted = Current == State.Survey ? "Look" : Current == State.Channel ? "Stance"
            : Current == State.Charge || Current == State.Investigate || Current == State.Approach ? "Run" : visualSpeed < 0.3f ? "Idle" : "Walk";
        PlayAnim(wanted);
        // V0.7.28 : marche blessée (Meshy, faite pour ce rig) : cadence calée sur sa foulée (walkStride, m/s à vitesse 1) et
        // modèle remonté de walkLift (le décalage 'lift' compense les autres animations, reprises de l'ancien modèle).
        float stride = walkArt != null && walkArt.walkStride > 0f ? walkArt.walkStride : 1.6f;
        animator.speed = wanted == "Walk" ? Mathf.Clamp(visualSpeed / stride, 0.5f, 3f) : wanted == "Run" && Current == State.Charge ? 2.5f : 1f;
        if (Grounded) return;   // Monstres V1 : voir LateUpdate
        if (walkArt != null && walkArt.walkLift != 0f && animator.transform.parent == transform)
        {
            Vector3 p = animator.transform.localPosition;
            float goal = walkArt.lift + (wanted == "Walk" ? walkArt.walkLift : 0f);
            p.y = Mathf.MoveTowards(p.y, goal, dt * 1.5f);
            animator.transform.localPosition = p;
        }
    }

    MonsterRig rig;
    bool rings;   // cercles blancs des yeux (Monstres V1)
    CreatureArt walkArt;
    float walkPhase = -1f;   // temps normalisé de la marche à l'image précédente (-1 : hors marche)
}
