using System.Collections.Generic;
using UnityEngine;

// Le Roi (entité ID 8, type Cauchemar, V0.4.7) : grande entité bipède et mince, long cou dressé, dents pointues, drap sur
// les yeux et couronne, une longue épée bâtarde à la main ; de la taille de La Reine.
// "En recherche", il arpente le terrain sans un bruit (x0,7), s'arrête parfois 2 à 5 s, immobile (toutes les 7 à 15 s),
// puis repart (20 % : demi-tour). S'il voit une Balise, il s'y rend (puis 40 s sans s'en soucier). Toutes les lumières à
// moins de 30 m de lui clignotent frénétiquement (géré chez chaque joueur). Un joueur repéré à 20 m devant lui est
// "chassé" (de même, sans mur, à moins de 6 m, quel que soit l'angle) : rire, et flash lumineux sur l'écran du joueur ;
// le Roi avance lentement vers lui en levant le bras (gauche depuis la V0.7.28) 1,5 s, puis, si le joueur est toujours en ligne de vue, lance
// une chaîne qui file droit sur lui. Touché, le joueur est immobilisé et traîné vers le Roi (qui ne bouge plus) au son de
// son rire, sauf s'il appuie 3 fois sur Espace (la chaîne se rompt). Pas de ligne de vue, ou chaîne ratée ou rompue (V0.4.9 :
// elle se brise, ses maillons tombent au sol puis disparaissent) : s'il voit encore le joueur, il repart vers lui et relance
// sa chaîne 1 s plus tard (nouvelle visée), sinon il reprend sa recherche. À moins de 0,8 m, il immobilise le joueur et le tue (il lève
// son épée, Roi_Epee). Une musique d'ambiance l'entoure (Roi_Autour, à moins de 30 m).
// V0.7.28 (19, Note 01) : nouveau modèle Meshy (squelette de métal couronné, drap noir en lambeaux ; Roi.prefab, RoiSetup).
// Monstres V1 : tête en deux parties (MonsterRig) : la mâchoire suit le volume de son rire ; les deux verres des yeux grésillent
// puis s'allument en blanc pendant la chasse et projettent un faisceau de phares vers le joueur (une seule lampe, sans ombre).
// L'épée, générée à part, est tenue dans sa main droite (la poignée au creux de la main) ; la chaîne part de la gauche.
// Il se tient droit, la tête droite ; quand il change de direction, sa tête pivote d'abord, puis son corps suit. Ses yeux
// sont noirs et obscurs ; une lumière rouge s'allume dans un œil quand il prend un joueur en chasse. Les lambeaux du drap
// suivent ses mouvements par la physique (RoiCloth).
public class Roi : Entity
{
    public enum State : byte { Walk = 0, Pause = 1, Beacon = 2, Aim = 3, Throw = 4, Pull = 5, Recover = 6, Grab = 7 }

    const float EyeHeight = 2.35f * GameRules.BigEntityScale, FieldOfView = 120f;
    // Mise à mort : il lève son épée au-dessus de sa tête, puis l'abat sur le joueur (le coup porte à la fin du geste).
    const float GrabRaise = 0.6f, GrabStrike = 0.2f;
    const float GrabHitTime = GrabRaise + GrabStrike, GrabDuration = 1.5f;
    const float LinkSpacing = 0.17f;

    public override EntityKind Kind => EntityKind.Roi;
    public override string DisplayName => "Le Roi";
    public override float ChestHeight => 1.6f * GameRules.BigEntityScale;
    protected override float ModelScale => GameRules.BigEntityScale;
    public override bool Nightmare => true;
    public override Vector3 EyesLocal => headBone != null
        ? transform.InverseTransformPoint(headBone.position + transform.forward * 0.12f + Vector3.up * 0.04f)
        : new Vector3(0f, EyeHeight, 0.15f);
    protected override Vector3 FaceOffset => new Vector3(0f, 0.03f, 0.22f);
    protected override float FaceHeight => 0.65f;
    public override float FaceLight => 1.9f;
    public override bool FilmsExecution => true;
    public State Current { get => (State)state; private set => state = (byte)value; }

    // La chaîne est visible (en vol ou accrochée au joueur).
    public bool ChainOut => Current == State.Throw || Current == State.Pull;
    public Vector3 ChainTip { get; private set; }

    float stateTimer, walkTimer, pauseDuration, aimDuration, beaconCooldown;
    bool grabHit;
    // V0.6.12 : la cible s'est déjà libérée de la chaîne au cours de cette agression (remis à zéro quand il repart en
    // recherche ou change de cible) ; les chaînes suivantes ne demandent alors que 2 appuis sur Espace au lieu de 3.
    bool brokenFree;
    public int BreakPresses => brokenFree ? GameRules.RoiBreakPressesAgain : GameRules.RoiBreakPresses;
    Vector3 buffer;

    protected override void Init() => walkTimer = Range(GameRules.RoiWalkMin, GameRules.RoiWalkMax);

    // ================= Simulation (hôte) =================

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        // V0.7.28 : il se retourne d'abord vers le joueur repéré (la tête la première), puis lève le bras et vise.
        if (Turning(dt)) return;
        stateTimer += dt;
        beaconCooldown -= dt;
        var target = Find(players, TargetId);
        // En chasse, au contact du joueur : il l'immobilise et le tue.
        if (Current >= State.Aim && Current != State.Grab && Valid(target) && InReach(target, GameRules.RoiKillDistance))
        {
            BeginGrab();
            return;
        }
        switch (Current)
        {
            case State.Walk:
            case State.Pause:
            case State.Beacon:
            {
                foreach (var p in players)
                    if (Valid(p) && (Sees(p, EyeHeight, GameRules.RoiSightRange, FieldOfView) || Senses(p))) { BeginAim(p, true); return; }
                if (Current == State.Pause)
                {
                    Speed = 0f;
                    if (stateTimer < pauseDuration) break;
                    Current = State.Walk;
                    stateTimer = 0f;
                    walkTimer = Range(GameRules.RoiWalkMin, GameRules.RoiWalkMax);
                    // 20 % : il repart dans l'autre sens.
                    if (rnd.NextDouble() < GameRules.RoiTurnBackChance) PlanPath(NodeAround(-transform.forward), 0f);
                    break;
                }
                Speed = GameRules.BaseSpeed * GameRules.RoiWalkMultiplier;
                if (Current == State.Beacon)
                {
                    FollowPath(dt);
                    if (PathDone)
                    {
                        // Balise atteinte : il reprend sa route, et l'ignore pendant 40 secondes.
                        beaconCooldown = GameRules.RoiBeaconCooldown;
                        Current = State.Walk;
                        stateTimer = 0f;
                        ClearPath();
                    }
                    break;
                }
                if (beaconCooldown <= 0f && Host != null)
                    foreach (Vector3 b in Host.BeaconPositions())
                        if (SeesPoint(b + Vector3.up * 0.5f))
                        {
                            Current = State.Beacon;
                            stateTimer = 0f;
                            PlanPath(nav.NodeAt(b), 0f);
                            return;
                        }
                walkTimer -= dt;
                if (walkTimer <= 0f)
                {
                    Current = State.Pause;
                    stateTimer = 0f;
                    pauseDuration = Range(GameRules.RoiPauseMin, GameRules.RoiPauseMax);
                    break;
                }
                Wander(dt, 10f, 40f);
                break;
            }

            case State.Aim:
                if (!Valid(target)) { Search(); break; }
                // En chasse, il avance lentement vers le joueur en levant le bras ; il ne s'arrête que pour lancer la chaîne.
                Speed = GameRules.BaseSpeed * GameRules.RoiChaseMultiplier;
                Pursue(target, dt);
                if (stateTimer < aimDuration) break;
                ClearPath();
                // V0.4.6 : la chaîne ne part que si le joueur est encore en ligne de vue (aucun mur entre eux).
                if (!ClearLine(transform.position + Vector3.up * EyeHeight, target.Position + Vector3.up * 0.4f)) { BeginRecover(); break; }
                buffer = target.Position;
                ChainTip = HandPosition();
                Current = State.Throw;
                stateTimer = 0f;
                Pulse++; // lancer de la chaîne
                break;

            case State.Throw:
            {
                Speed = 0f;
                // Elle file droit sur le joueur, où qu'il aille.
                if (Valid(target)) buffer = target.Position;
                Vector3 to = buffer - ChainTip;
                float step = GameRules.RoiChainSpeed * dt;
                Vector3 next = to.magnitude <= step ? buffer : ChainTip + to.normalized * step;
                // Un mur arrête la chaîne.
                bool blocked = Physics.Linecast(ChainTip, next, out RaycastHit wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (blocked) next = wall.point;
                // Touché si le joueur visé se trouve sur le trajet de la pointe.
                if (Valid(target) && SegmentDistance(target.Position, ChainTip, next) < GameRules.RoiChainRadius)
                {
                    ChainTip = target.Position;
                    Current = State.Pull;
                    stateTimer = 0f;
                    Host?.Chain(this, TargetId, true);
                    break;
                }
                ChainTip = next;
                if (blocked || next == buffer || stateTimer > 3f) BeginRecover();
                break;
            }

            case State.Pull:
                Speed = 0f;
                if (!Valid(target)) { Host?.Chain(this, TargetId, false); Search(); break; }
                Face(target.Position, dt);
                ChainTip = target.Position;
                break;

            case State.Recover:
                if (!Valid(target)) { Search(); break; }
                // Chaîne ratée ou rompue (V0.4.9 : sans attente, la chaîne repart 1 s plus tard en tout) :
                // toujours en vue, nouvelle visée, plus courte ; sinon il abaisse le bras et repart.
                if (Sees(target, EyeHeight, GameRules.RoiSightRange, FieldOfView)) BeginAim(target, false);
                else Search();
                break;

            case State.Grab:
                Speed = 0f;
                if (target != null) Face(target.Position, dt);
                if (!grabHit && stateTimer >= GrabHitTime)
                {
                    grabHit = true;
                    if (target != null && target.Alive) Host?.Hit(this, TargetId, GameRules.MaxHp, 0f);
                }
                if (stateTimer >= GrabDuration) Search();
                break;
        }
    }

    // Le joueur chaîné a rompu la chaîne (3 appuis sur Espace, puis 2 pour les chaînes suivantes de la même agression).
    public void BreakFree(string playerId)
    {
        if (Current != State.Pull || playerId != TargetId) return;
        brokenFree = true;
        BeginRecover();
    }

    protected override bool IsHunting => Current == State.Aim || Current == State.Recover;
    protected override bool CanBeTaunted => Current != State.Throw && Current != State.Pull && Current != State.Grab;
    protected override void OnTaunted(PlayerPresence barker) => BeginAim(barker, true);

    void BeginAim(PlayerPresence p, bool first)
    {
        Current = State.Aim;
        stateTimer = 0f;
        if (TargetId != p.PlayerId) brokenFree = false;
        TargetId = p.PlayerId;
        aimDuration = first ? GameRules.RoiAimFirst : GameRules.RoiAimAgain;
        ClearPath();
        repathTimer = 0f;
        BeginTurn(p.Position);
    }

    void BeginRecover()
    {
        Current = State.Recover;
        stateTimer = 0f;
        repathTimer = 0f;
    }

    void BeginGrab()
    {
        if (Current == State.Pull) Host?.Chain(this, TargetId, false);
        Current = State.Grab;
        stateTimer = 0f;
        grabHit = false;
        ClearPath();
        Host?.Immobilize(this, TargetId, GrabDuration);
    }

    // V0.8.9 (8, Note 04) : proie partie : retour en recherche.
    public override void PreyGone() => Search();

    void Search()
    {
        Current = State.Walk;
        stateTimer = 0f;
        TargetId = "";
        brokenFree = false;
        walkTimer = Range(GameRules.RoiWalkMin, GameRules.RoiWalkMax);
        ClearPath();
    }

    // À moins de 6 m (3 m en marche discrète), devant comme dans son dos, sans mur entre eux.
    bool Senses(PlayerPresence p)
    {
        Vector3 d = p.Position - transform.position;
        float radius = GameRules.RoiSenseRadius * (p.Sneaking ? 0.5f : 1f);
        if (Horizontal(d).magnitude > radius || Mathf.Abs(d.y - 0.9f) > 2.5f) return false;
        return ClearLine(transform.position + Vector3.up * 1.5f, p.Position + Vector3.up * 0.4f);
    }

    bool SeesPoint(Vector3 point)
    {
        Vector3 eye = transform.position + Vector3.up * EyeHeight;
        Vector3 d = point - eye;
        if (d.magnitude > GameRules.RoiSightRange) return false;
        if (Vector3.Angle(transform.forward, Horizontal(d)) > FieldOfView * 0.5f) return false;
        return ClearLine(eye, point);
    }

    static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector3.Distance(p, a + ab * t);
    }

    // ================= Réseau =================

    public override string Extra => ChainOut
        ? NetworkGame.F(ChainTip.x) + ":" + NetworkGame.F(ChainTip.y) + ":" + NetworkGame.F(ChainTip.z) : "";

    protected override void ApplyExtra(string extra)
    {
        string[] p = extra.Split(':');
        if (p.Length == 3) netTip = new Vector3(NetworkGame.P(p[0]), NetworkGame.P(p[1]), NetworkGame.P(p[2]));
    }

    // ================= Modèle =================

    Transform headBone, handBone, upperArm, lowerArm;
    Transform swordHand, swordUpper, swordLower;
    Transform modelRoot, headFront, neckBone, spineBone, hipsBone, chainPalm;
    RoiCloth cloth;
    float grabShownAt = -1f;
    Transform fallbackArm;
    Transform chainRoot;
    readonly List<Transform> links = new List<Transform>();
    Vector3 netTip, shownTip;
    float armRaise;
    bool tipShown;

    protected override void BuildVisual()
    {
        if (LoadCreature("RoiArt") && animator.isHuman)
        {
            modelRoot = animator.transform;
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
            spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            // V0.7.28 : la chaîne part de la main gauche, l'épée est dans la droite.
            handBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            upperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lowerArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            swordHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            swordLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            swordUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            // Repères posés par RoiSetup (creux des mains, œil) et "headfront" (devant de la tête) du rig Meshy.
            headFront = FindChild(modelRoot, "headfront");
            chainPalm = FindChild(modelRoot, "PaumeG");
            Transform palm = FindChild(modelRoot, "PaumeD");
            if (palm != null) BuildSword(palm);
            else if (swordHand != null && swordLower != null) BuildSword(swordHand, swordHand.position - swordLower.position);
            rig = new MonsterRig(modelRoot);
            if (rig.HasJaw && rig.HasEyes) BuildHeadlights();
            else BuildEye(FindChild(modelRoot, "OeilD"));
            for (int k = 0; k < 2; k++)
            {
                fingersR[k] = FindChild(modelRoot, "DoigtsD_" + (k == 0 ? "a" : "b"));
                fingersL[k] = FindChild(modelRoot, "DoigtsG_" + (k == 0 ? "a" : "b"));
                if (fingersR[k] != null) fingersRestR[k] = fingersR[k].localRotation;
                if (fingersL[k] != null) fingersRestL[k] = fingersL[k].localRotation;
            }
            cloth = new RoiCloth(animator);
        }
        else if (animator == null)
        {
            // Repli : silhouette en primitives (robe, long cou, couronne, épée à gauche).
            Material robe = GameArt.Lit("RoiRobe", new Color(0.12f, 0.12f, 0.13f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
            Material skin = GameArt.Lit("RoiSkin", new Color(0.55f, 0.54f, 0.5f), null, 0.2f);
            Material cloth = GameArt.Lit("RoiCloth", new Color(0.6f, 0.58f, 0.55f), null, 0.1f);
            Material iron = GameArt.Lit("RoiIron", new Color(0.2f, 0.2f, 0.21f), null, 0.7f);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.6f, 0.8f, 0.5f), robe);
            GameArt.Prim(PrimitiveType.Cube, transform, new Vector3(0f, 1.75f, 0f), new Vector3(0.6f, 0.5f, 0.3f), robe);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 2.2f, 0f), new Vector3(0.12f, 0.25f, 0.12f), skin);
            GameArt.Prim(PrimitiveType.Sphere, transform, new Vector3(0f, 2.5f, 0f), new Vector3(0.24f, 0.28f, 0.24f), skin);
            GameArt.Prim(PrimitiveType.Cube, transform, new Vector3(0f, 2.54f, 0.04f), new Vector3(0.26f, 0.07f, 0.22f), cloth);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 2.66f, 0f), new Vector3(0.24f, 0.05f, 0.24f), iron);
            GameArt.Prim(PrimitiveType.Cube, transform, new Vector3(-0.42f, 1.0f, 0.1f), new Vector3(0.06f, 1.3f, 0.02f), iron);
            fallbackArm = new GameObject("BrasD").transform;
            fallbackArm.SetParent(transform, false);
            fallbackArm.localPosition = new Vector3(0.36f, 1.95f, 0f);
            GameArt.Prim(PrimitiveType.Cube, fallbackArm, new Vector3(0f, -0.45f, 0f), new Vector3(0.1f, 0.9f, 0.1f), robe);
        }
        chainRoot = new GameObject("Chaine").transform;
        chainRoot.SetParent(transform, false);
    }

    static Transform FindChild(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // V0.7.28 : épée Meshy (Resources/Art/EpeeRoi, debout, pommeau en bas) ; sa poignée passe par le creux de la main
    // (repère "PaumeD", dont le +Y donne l'axe de la lame). Longueur avant l'agrandissement du modèle (x1,25 : 1,8 m).
    const float SwordLength = 1.45f, SwordGrip = 0.15f;

    void BuildSword(Transform palm)
    {
        var sword = new GameObject("Epee").transform;
        sword.SetParent(palm, false);
        sword.localScale = Vector3.one / Mathf.Max(0.0001f, palm.lossyScale.x);
        var model = GameArt.SpawnModel("EpeeRoi", sword, SwordLength);
        if (model != null)
        {
            // Centre de la poignée (15 % de la longueur au-dessus du pommeau) au creux de la main.
            model.transform.localPosition = Vector3.down * SwordLength * SwordGrip;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return;
        }
        PrimitiveSword(sword);
    }

    // ---------- Phares et mâchoire (Monstres V1) ----------
    const float BeamLength = 7f, BeamRadius = 0.85f, LightFlicker = 0.75f;
    MonsterRig rig;
    Light headlight;
    readonly Transform[] beams = new Transform[2];
    readonly Renderer[] beamRenderers = new Renderer[2];
    static Mesh beamMesh;
    float lampOn, lampSince = -10f, laughAt = -10f, jaw;
    bool lampWanted;

    void BuildHeadlights()
    {
        headlight = new GameObject("Phares").AddComponent<Light>();
        headlight.transform.SetParent(transform, false);
        headlight.type = LightType.Spot;
        headlight.color = new Color(0.88f, 0.94f, 1f);
        headlight.range = 18f;
        headlight.spotAngle = 42f;
        headlight.innerSpotAngle = 16f;
        headlight.shadows = LightShadows.None;
        headlight.enabled = false;
        var material = Resources.Load<Material>("Materials/PharesRoi");
        for (int i = 0; i < 2 && material != null; i++)
        {
            var b = new GameObject("Faisceau" + i);
            b.transform.SetParent(transform, false);
            b.AddComponent<MeshFilter>().sharedMesh = BeamMesh();
            var r = b.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            beams[i] = b.transform;
            beamRenderers[i] = r;
        }
        rig.Glow("vitre", Color.black);
    }

    // Cône ouvert le long de +Z ; UV.y de 0 (lentille) à 1 (bout).
    static Mesh BeamMesh()
    {
        if (beamMesh != null) return beamMesh;
        const int n = 20;
        var v = new Vector3[(n + 1) * 2];
        var normals = new Vector3[v.Length];
        var uv = new Vector2[v.Length];
        var t = new int[n * 6];
        for (int i = 0; i <= n; i++)
        {
            float a = i * 2f * Mathf.PI / n;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            v[i * 2] = d * 0.025f;
            v[i * 2 + 1] = d * BeamRadius + Vector3.forward * BeamLength;
            normals[i * 2] = normals[i * 2 + 1] = d;
            uv[i * 2 + 1] = Vector2.up;
            if (i == n) break;
            int k = i * 6, q = i * 2;
            t[k] = q; t[k + 1] = q + 2; t[k + 2] = q + 1;
            t[k + 3] = q + 1; t[k + 4] = q + 2; t[k + 5] = q + 3;
        }
        beamMesh = new Mesh { name = "FaisceauRoi", vertices = v, normals = normals, uv = uv, triangles = t };
        beamMesh.RecalculateBounds();
        beamMesh.UploadMeshData(true); // illisible : Gibs ignore ainsi les faisceaux quand le Roi vole en éclats
        return beamMesh;
    }

    void AnimateHeadlights(float dt)
    {
        if (headlight == null) return;
        bool want = Current >= State.Aim;
        if (want != lampWanted)
        {
            lampWanted = want;
            lampSince = Time.time;
        }
        float t = Time.time - lampSince, level;
        if (want)
        {
            // Les phares grésillent avant de s'allumer pour de bon.
            level = t < LightFlicker ? (Mathf.PerlinNoise(t * 26f, Id * 3.7f) > 0.52f ? Mathf.Lerp(0.35f, 1f, t / LightFlicker) : 0.04f) : 1f;
            if (t >= LightFlicker && Mathf.PerlinNoise(Time.time * 3f, Id * 1.3f) > 0.86f) level = 0.55f;
        }
        else level = Mathf.MoveTowards(lampOn, 0f, dt * 5f);
        bool changed = !Mathf.Approximately(level, lampOn);
        lampOn = level;
        bool lit = lampOn > 0.01f;
        if (headlight.enabled != lit) headlight.enabled = lit;
        if (changed) rig.Glow("vitre", new Color(0.9f, 0.95f, 1f) * (lampOn * 8f));
        for (int i = 0; i < 2; i++) if (beamRenderers[i] != null && beamRenderers[i].enabled != lampOn > 0.3f) beamRenderers[i].enabled = lampOn > 0.3f;
        if (!lit) return;
        // Dirigés vers le joueur (à 40° au plus du devant de la tête).
        PlayerPresence target = FindPresence(TargetId);
        Vector3 from = rig.EyeCenter, forward = rig.HeadForward;
        Vector3 to = target != null ? target.Position - from : forward;
        Vector3 aim = Vector3.RotateTowards(forward, to.normalized, 40f * Mathf.Deg2Rad, 0f);
        headlight.transform.SetPositionAndRotation(from + forward * 0.06f, Quaternion.LookRotation(aim));
        headlight.intensity = 5f * lampOn;
        for (int i = 0; i < 2; i++)
            if (beams[i] != null) beams[i].SetPositionAndRotation(rig.Eye(i).position + forward * 0.03f, Quaternion.LookRotation(aim));
    }

    // La mâchoire suit le volume du rire (relevé sur le son, chez tous) ; ouverte en grand pour la mise à mort.
    const float LaughLength = 3.2f;

    void AnimateJaw(float dt)
    {
        if (rig == null || !rig.HasJaw) return;
        float t = Time.time - laughAt, goal = 0f;
        if (t < LaughLength)
        {
            float voice = MonsterRig.Voice("roi_laugh", t, 0.5f + 0.5f * Mathf.Sin(t * 22f));
            goal = Mathf.Clamp01(Mathf.Sqrt(voice) * 1.15f);
        }
        if (Current == State.Grab) goal = Mathf.Max(goal, 0.9f);
        jaw = Mathf.MoveTowards(jaw, goal, dt * (goal > jaw ? 16f : 9f));
        rig.Jaw(jaw * 29f, jaw * 0.012f);
    }

    // Œil droit : lumière rouge (globe lumineux et lampe), éteinte hors de la chasse.
    Renderer eyeRenderer;
    Light eyeGlow;

    void BuildEye(Transform at)
    {
        if (at == null) return;
        var eye = new GameObject("OeilRouge").transform;
        eye.SetParent(at, false);
        eye.localScale = Vector3.one / Mathf.Max(0.0001f, at.lossyScale.x);
        eye.rotation = transform.rotation;
        Material red = GameArt.Emissive("RoiEyeRed", new Color(1f, 0.1f, 0.05f), new Color(3.5f, 0.2f, 0.05f));
        // (Le repère est au fond de l'orbite, vers le haut : le globe est avancé pour en sortir et centré dans l'orbite.)
        var globe = GameArt.Prim(PrimitiveType.Sphere, eye, new Vector3(0f, -0.028f, 0.02f), new Vector3(0.04f, 0.032f, 0.03f), red);
        eyeRenderer = globe.GetComponent<Renderer>();
        eyeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        eyeRenderer.enabled = false;
        eyeGlow = new GameObject("Lueur").AddComponent<Light>();
        eyeGlow.transform.SetParent(eye, false);
        eyeGlow.transform.localPosition = new Vector3(0f, -0.028f, 0.2f);
        eyeGlow.type = LightType.Point;
        eyeGlow.color = new Color(1f, 0.08f, 0.04f);
        eyeGlow.range = 2.5f;
        eyeGlow.intensity = 1.2f;
        eyeGlow.shadows = LightShadows.None;
        eyeGlow.enabled = false;
    }

    // Repli (sans repère de paume) : la lame prolonge l'avant-bras (bras tombant : pointe vers le sol), un peu inclinée vers l'avant.
    void BuildSword(Transform hand, Vector3 forearm)
    {
        var sword = new GameObject("Epee").transform;
        sword.SetParent(hand, false);
        // Échelle monde fixe malgré l'échelle des os.
        sword.localScale = Vector3.one / Mathf.Max(0.0001f, hand.lossyScale.x);
        Vector3 along = forearm.normalized;
        Vector3 tilt = Vector3.Cross(along, transform.forward).normalized;
        sword.rotation = Quaternion.AngleAxis(25f, tilt) * Quaternion.FromToRotation(Vector3.up, along);
        sword.position = hand.position + along * 0.06f;
        // V0.4.7 : l'épée générée par Meshy (debout, poignée en bas), le pommeau sous la main ; sinon, en primitives.
        var model = GameArt.SpawnModel("EpeeRoi", sword, 1.45f);
        if (model != null)
        {
            model.transform.localPosition = Vector3.down * 0.2f;
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return;
        }
        PrimitiveSword(sword);
    }

    void PrimitiveSword(Transform sword)
    {
        Material steel = GameArt.Lit("RoiSteel", new Color(0.33f, 0.31f, 0.29f), GameArt.Noise("rust", 64, 0.55f, 0.35f, 23), 0.55f);
        Material grip = GameArt.Lit("RoiGrip", new Color(0.1f, 0.08f, 0.07f), null, 0.2f);
        GameArt.Prim(PrimitiveType.Cube, sword, new Vector3(0f, 0.68f, 0f), new Vector3(0.06f, 1.05f, 0.018f), steel);
        GameArt.Prim(PrimitiveType.Cube, sword, new Vector3(0f, 0.14f, 0f), new Vector3(0.045f, 0.035f, 0.3f), steel);
        GameArt.Prim(PrimitiveType.Cylinder, sword, new Vector3(0f, 0f, 0f), new Vector3(0.035f, 0.12f, 0.035f), grip);
        GameArt.Prim(PrimitiveType.Sphere, sword, new Vector3(0f, -0.14f, 0f), new Vector3(0.06f, 0.06f, 0.06f), steel);
    }

    Vector3 HandPosition()
    {
        if (chainPalm != null) return chainPalm.position;
        if (handBone != null) return handBone.position;
        if (fallbackArm != null) return fallbackArm.TransformPoint(new Vector3(0f, -0.9f, 0f));
        return transform.position + Vector3.up * 1.9f + transform.right * 0.4f;
    }

    // ================= Affichage =================

    protected override void OnStateChanged(byte previous, byte next)
    {
        Vector3 head = transform.position + Vector3.up * EyeHeight;
        // Rire quand il commence à lever le bras. GDD 12 (V0.5.2) : Roi_Rire, Roi_Flash, Roi_Chaine et Roi_Epee ne sont
        // entendus que par le joueur visé.
        if ((State)next == State.Aim && (State)previous < State.Aim && TargetIsLocal) GameAudio.Play3D("roi_laugh", head, 1f, 35f, 0f);
        if ((State)next == State.Aim && (State)previous < State.Aim || (State)next == State.Pull) laughAt = Time.time;
        if ((State)next == State.Aim)
        {
            aimShownAt = Time.time;
            // (Chez les autres joueurs, l'état Recover, qui ne dure qu'une image, peut passer inaperçu.)
            aimShownLen = (State)previous >= State.Throw ? GameRules.RoiAimAgain : GameRules.RoiAimFirst;
            // Flash lumineux sur l'écran du joueur visé (GameSession), avec son bruitage.
            PlayerPresence target = FindPresence(TargetId);
            if (target != null && (State)previous < State.Aim && TargetIsLocal) GameAudio.Play3D("roi_flash", target.Position, 1f, 30f, 0f);
        }
        // V0.4.7 : la chaîne accroche le joueur, et le rire retentit à nouveau.
        if ((State)next == State.Pull && TargetIsLocal) GameAudio.Play3D("roi_laugh", head, 1f, 35f, 0f);
        if ((State)next == State.Throw) throwShownAt = Time.time;
        // La chaîne a touché son objectif ou fini sa course : le son du lancer se coupe.
        if ((State)previous == State.Throw && chainSound != null)
        {
            // (La source a pu être reprise par un autre son entre-temps.)
            if (chainSound.clip == SoundBank.Get("roi_chain"))
            {
                chainSound.Stop();
                chainSound.loop = false;
            }
            chainSound = null;
        }
        // V0.4.9 : chaîne ratée ou rompue, elle se brise (chez tous). Elle disparaît sans se briser quand elle a touché
        // le joueur (Pull) ou quand le Roi l'attrape (Grab).
        if (((State)previous == State.Throw || (State)previous == State.Pull) && (State)next != State.Pull && (State)next != State.Grab) BreakChain();
        if ((State)next == State.Grab)
        {
            grabShownAt = Time.time;
            // Il lève son épée pour tuer le joueur.
            if (TargetIsLocal) GameAudio.Play3D("roi_slash", transform.position + Vector3.up * EyeHeight, 1f, 30f, 0f);
        }
    }

    public override string KillSound => "roi_kill";

    AudioSource chainSound;
    // V0.7.28 (GDD 14, Roi_Chaine) : le son boucle sur lui-même pendant tout le vol de la chaîne, son pitch montant
    // progressivement (de 1 à 1,6 sur la durée prévue du vol), et se coupe quand elle touche ou finit sa course.
    const float ChainPitchStart = 1f, ChainPitchEnd = 1.6f;
    float chainFlight;

    // Lancer de la chaîne.
    protected override void OnPulse()
    {
        if (Current != State.Throw || !TargetIsLocal) return;
        chainSound = GameAudio.Play3D("roi_chain", HandPosition(), 1f, 30f, 0f, ChainPitchStart);
        if (chainSound != null) chainSound.loop = true;
        // Durée prévue du vol : jusqu'au joueur visé, à la vitesse de la chaîne (au plus 3 s, sa portée en temps).
        PlayerPresence target = FindPresence(TargetId);
        float distance = target != null ? Vector3.Distance(HandPosition(), target.Position) : 10f;
        chainFlight = Mathf.Clamp(distance / GameRules.RoiChainSpeed, 0.3f, 3f);
    }

    void RaiseChainPitch()
    {
        if (chainSound == null || Current != State.Throw || chainSound.clip != SoundBank.Get("roi_chain")) return;
        float k = Mathf.Clamp01((Time.time - throwShownAt) / chainFlight);
        chainSound.pitch = Mathf.Lerp(ChainPitchStart, ChainPitchEnd, k);
    }

    // V0.7.28 (GDD 14, Chaine_Brise) : la chaîne qui se brise (son enregistré, plus aigu, avec réverbération : quelques
    // échos retardés, faute de filtre audio en WebGL) ; les maillons qui tombent font le leur (ChainLink), plus grave.
    const float BreakPitch = 1.25f;

    void BreakChain()
    {
        GameAudio.Play3DTail("roi_chain_break", ChainTipShown, 1f, 25f, BreakPitch);
        // La chaîne vole en éclats : chaque maillon encore affiché se détache et tombe au sol, puis disparaît.
        Vector3 snap = ChainTipShown;
        foreach (var link in links)
            if (link.gameObject.activeSelf) ChainLink.Shatter(link, snap);
        if (hook != null && hook.gameObject.activeSelf) ChainLink.Shatter(hook, snap, hookBoxCenter, hookBoxSize, 1f);
    }

    Vector3 ChainTipShown => tipShown ? shownTip : transform.position + Vector3.up;

    // Musique d'ambiance autour du Roi (Roi_Autour) : spatialisée, elle s'éteint en douceur en s'éloignant (30 m).
    readonly GameAudio.FadedLoop ambience = new GameAudio.FadedLoop("roi_ambience", 0.8f, GameRules.RoiAmbienceRange, 1.5f);

    protected override void Animate(float dt)
    {
        ambience.Update(transform, Vector3.up * EyeHeight, true, 1f, dt);
        if (animator != null)
        {
            if (!ShowTurn())
            {
                PlayAnim(visualSpeed < 0.2f ? "Idle" : "Walk");
                animator.speed = CurrentAnim == "Walk" ? Mathf.Clamp(visualSpeed / 1.4f, 0.5f, 1.6f) : 1f;
            }
        }
        // Le bras gauche (V0.7.28) se lève vers le joueur pendant la chasse, et retombe en recherche.
        // (Pas pendant son demi-tour : il se retourne d'abord, puis lève le bras.)
        bool raised = Current >= State.Aim && Current <= State.Recover && !turnShown;
        armRaise = Mathf.MoveTowards(armRaise, raised ? 1f : 0f, dt * 2.5f);
        // V0.7.28 : l'œil rouge s'allume pendant la chasse (de la visée à la mise à mort).
        bool hunting = Current >= State.Aim;
        if (eyeRenderer != null && eyeRenderer.enabled != hunting) eyeRenderer.enabled = hunting;
        if (eyeGlow != null && eyeGlow.enabled != hunting) eyeGlow.enabled = hunting;
    }

    void LateUpdate()
    {
        if (Grounded && modelRoot != null) modelRoot.localPosition = Vector3.up * GroundLift(Time.deltaTime);
        TurnHeadFirst();
        StandStraight();
        // Après l'Animator : le bras pointe vers le joueur visé.
        Vector3 aim = AimPoint();
        if (armRaise > 0.001f)
        {
            if (upperArm != null && handBone != null) PointArm(upperArm, lowerArm, handBone, aim, armRaise);
            else if (fallbackArm != null)
            {
                Vector3 local = fallbackArm.parent.InverseTransformDirection(aim - fallbackArm.position);
                fallbackArm.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.down, local), armRaise);
            }
        }
        else if (fallbackArm != null) fallbackArm.localRotation = Quaternion.identity;
        AnimateSword();
        CurlFingers();
        HoldHead();
        AnimateJaw(Time.deltaTime);
        AnimateHeadlights(Time.deltaTime);
        cloth?.Step(Time.deltaTime);
        UpdateChain();
        RaiseChainPitch();
    }

    // ---------- Doigts (V0.7.28) ----------
    // Os ajoutés par RoiSetup (repliés par une rotation autour de leur X) : la main droite serre la poignée de l'épée ;
    // la gauche reste détendue, et se referme sur la chaîne quand il la lance ou la tient.
    readonly Transform[] fingersR = new Transform[2], fingersL = new Transform[2];
    readonly Quaternion[] fingersRestR = new Quaternion[2], fingersRestL = new Quaternion[2];
    static readonly float[] FistCurl = { 60f, 55f }, RelaxedCurl = { 15f, 20f };
    float leftGrip;

    void CurlFingers()
    {
        bool holding = Current == State.Throw || Current == State.Pull;
        leftGrip = Mathf.MoveTowards(leftGrip, holding ? 1f : 0f, Time.deltaTime * 6f);
        for (int k = 0; k < 2; k++)
        {
            if (fingersR[k] != null) fingersR[k].localRotation = fingersRestR[k] * Quaternion.Euler(FistCurl[k], 0f, 0f);
            if (fingersL[k] != null) fingersL[k].localRotation = fingersRestL[k] * Quaternion.Euler(Mathf.Lerp(RelaxedCurl[k], FistCurl[k], leftGrip), 0f, 0f);
        }
    }

    // ---------- La tête d'abord, puis le corps (V0.7.28) ----------
    // L'entité pivote d'un bloc (simulation) ; à l'affichage, la tête prend aussitôt la nouvelle direction, et le corps
    // (le modèle) ne suit qu'un instant plus tard.
    const float HeadTurnSpeed = 420f, BodyTurnDelay = 0.3f, BodyTurnSpeed = 110f, HeadTurnMax = 80f;
    float headYaw, bodyYaw, turnWait;
    bool yawShown, bodyTurning;

    void TurnHeadFirst()
    {
        if (modelRoot == null) return;
        float dt = Time.deltaTime;
        float yaw = transform.eulerAngles.y;
        if (!yawShown)
        {
            headYaw = bodyYaw = yaw;
            yawShown = true;
        }
        headYaw = Mathf.MoveTowardsAngle(headYaw, yaw, HeadTurnSpeed * dt);
        float lead = Mathf.Abs(Mathf.DeltaAngle(bodyYaw, yaw));
        if (lead < 0.5f) bodyTurning = false;
        turnWait = lead > 4f ? turnWait + dt : 0f;
        // Demi-tour sur place (V0.7.28) : la tête part la première, le corps suit aussitôt, pour tenir dans les 0,8 s.
        if (turnWait > BodyTurnDelay || lead > 120f || turnShown) bodyTurning = true;
        if (bodyTurning) bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, yaw, Mathf.Max(BodyTurnSpeed, lead * 2.5f) * dt);
        modelRoot.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(yaw, bodyYaw), 0f);
    }

    // Il se tient droit : le buste est redressé à la verticale, au-dessus des hanches.
    void StandStraight()
    {
        if (spineBone == null || hipsBone == null || neckBone == null) return;
        Vector3 up = neckBone.position - hipsBone.position;
        if (up.sqrMagnitude > 1e-6f) spineBone.rotation = Quaternion.FromToRotation(up, Vector3.up) * spineBone.rotation;
    }

    // Tête droite (regard à l'horizontale), tournée vers sa nouvelle direction avant le corps.
    void HoldHead()
    {
        if (headBone == null || headFront == null || neckBone == null) return;
        Vector3 forward = headFront.position - headBone.position;
        Vector3 up = headBone.position - neckBone.position;
        if (forward.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f) return;
        float turn = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, headYaw), -HeadTurnMax, HeadTurnMax);
        Vector3 want = Quaternion.Euler(0f, bodyYaw + turn, 0f) * Vector3.forward;
        Quaternion current = Quaternion.LookRotation(forward, up);
        headBone.rotation = Quaternion.LookRotation(want, Vector3.up) * Quaternion.Inverse(current) * headBone.rotation;
    }

    // Mise à mort : le bras droit (V0.7.28) monte l'épée au-dessus de la tête, puis l'abat d'un coup sec sur le joueur.
    void AnimateSword()
    {
        if (Current != State.Grab || grabShownAt < 0f || swordUpper == null || swordHand == null) return;
        float t = Time.time - grabShownAt;
        float raise = Mathf.SmoothStep(0f, 1f, t / GrabRaise);
        float strike = Mathf.SmoothStep(0f, 1f, (t - GrabRaise) / GrabStrike);
        Vector3 shoulder = swordUpper.position;
        Vector3 overhead = shoulder + Vector3.up * 1.2f - transform.forward * 0.35f;
        PlayerPresence target = FindPresence(TargetId);
        Vector3 victim = target != null ? target.Position + Vector3.down * 0.3f : transform.position + transform.forward * 1f + Vector3.up * 0.6f;
        Vector3 aim = Vector3.Lerp(overhead, victim, strike);
        PointArm(swordUpper, swordLower, swordHand, aim, raise);
    }


    // Oriente le bras (épaule puis coude) pour que la main pointe vers 'aim', avec un poids de 0 à 1.
    static void PointArm(Transform upper, Transform lower, Transform hand, Vector3 aim, float weight)
    {
        Quaternion turn = Quaternion.FromToRotation(hand.position - upper.position, aim - upper.position);
        upper.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * upper.rotation;
        if (lower == null) return;
        Quaternion straighten = Quaternion.FromToRotation(hand.position - lower.position, aim - lower.position);
        lower.rotation = Quaternion.Slerp(Quaternion.identity, straighten, weight) * lower.rotation;
    }

    // Geste du lancer : bras tendu vers le joueur pendant la visée ; juste avant de lancer, il lève légèrement le bras,
    // puis le retend d'un coup sec vers le joueur quand la chaîne part.
    const float LiftTime = 0.35f, SnapTime = 0.1f, LiftAngle = 35f;
    float aimShownAt = -10f, aimShownLen, throwShownAt = -10f;

    Vector3 AimPoint()
    {
        PlayerPresence p = FindPresence(TargetId);
        Vector3 target = ChainOut ? ChainTipShown : p != null ? p.Position : transform.position + transform.forward * 5f + Vector3.up * 1.5f;
        Vector3 shoulder = upperArm != null ? upperArm.position : fallbackArm != null ? fallbackArm.position : transform.position + Vector3.up * 2.4f;
        Vector3 toTarget = target - shoulder;
        Vector3 side = Vector3.Cross(Vector3.up, toTarget);
        // Bras relevé : la direction du joueur, inclinée de 35° vers le haut.
        Vector3 lifted = side.sqrMagnitude > 0.0001f
            ? shoulder + Quaternion.AngleAxis(-LiftAngle, side.normalized) * toTarget
            : target + Vector3.up;
        if (Current == State.Aim)
        {
            float left = aimShownAt + aimShownLen - Time.time;
            if (left < LiftTime) return Vector3.Lerp(target, lifted, Mathf.SmoothStep(0f, 1f, 1f - left / LiftTime));
        }
        if (Current == State.Throw && Time.time - throwShownAt < SnapTime)
        {
            // Coup sec : le bras retombe vite au début, puis se pose sur le joueur.
            float k = (Time.time - throwShownAt) / SnapTime;
            return Vector3.Lerp(lifted, target, 1f - (1f - k) * (1f - k));
        }
        return target;
    }

    // Maillons alignés de la main jusqu'à la pointe, tournés d'un quart de tour un sur deux.
    void UpdateChain()
    {
        bool isHost = GameSession.Instance != null && GameSession.Instance.IsHost;
        if (!ChainOut)
        {
            tipShown = false;
            SetLinks(0);
            if (hook != null) hook.gameObject.SetActive(false);
            return;
        }
        Vector3 goal = isHost ? ChainTip : netTip;
        if (!tipShown)
        {
            shownTip = HandPosition();
            tipShown = true;
        }
        // Chez les autres joueurs, la pointe rattrape en douceur la position reçue (10 envois par seconde).
        shownTip = isHost ? goal : Vector3.MoveTowards(shownTip, goal, Mathf.Max(GameRules.RoiChainSpeed * 1.5f, Vector3.Distance(shownTip, goal) * 12f) * Time.deltaTime);
        Vector3 from = HandPosition();
        Vector3 d = shownTip - from;
        int count = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / LinkSpacing), 1, 220);
        SetLinks(count);
        // Le crochet au bout : son anneau sur la pointe, le crochet tourné vers l'avant.
        if (hook == null) BuildHook();
        if (hook != null)
        {
            hook.gameObject.SetActive(true);
            hook.position = shownTip;
            if (d.sqrMagnitude > 0.0001f) hook.rotation = Quaternion.FromToRotation(Vector3.up, -d.normalized);
        }
        Quaternion along = d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : transform.rotation;
        for (int k = 0; k < count; k++)
        {
            links[k].position = from + d * ((k + 0.5f) / count);
            links[k].rotation = along * Quaternion.Euler(0f, 0f, k % 2 == 0 ? 0f : 90f);
        }
    }

    // Crochet de fer forgé (modèle Meshy Resources/Art/Crochet) : environ 60 cm, l'anneau à l'origine, la pointe vers -Y.
    const float HookLength = 0.6f;
    Transform hook;
    Vector3 hookBoxCenter, hookBoxSize;
    bool hookTried;

    void BuildHook()
    {
        if (hookTried) return;
        hookTried = true;
        var model = Resources.Load<GameObject>("Art/Crochet");
        if (model == null) return;
        hook = new GameObject("Crochet").transform;
        hook.SetParent(chainRoot, false);
        var shape = Instantiate(model, hook);
        shape.name = "Forme";
        foreach (var c in shape.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in shape.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Mise à l'échelle et recentrage d'après le modèle : le haut (l'anneau) sur l'origine.
        var filters = shape.GetComponentsInChildren<MeshFilter>();
        if (filters.Length == 0) return;
        Bounds b = filters[0].sharedMesh.bounds;
        Matrix4x4 toHook = hook.worldToLocalMatrix * filters[0].transform.localToWorldMatrix;
        Bounds local = new Bounds(toHook.MultiplyPoint3x4(b.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            local.Encapsulate(toHook.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one)));
        float scale = HookLength / Mathf.Max(0.0001f, local.size.y);
        shape.transform.localScale *= scale;
        shape.transform.localPosition = -new Vector3(local.center.x, local.max.y, local.center.z) * scale;
        hookBoxCenter = new Vector3(0f, -HookLength * 0.5f, 0f);
        hookBoxSize = new Vector3(Mathf.Max(0.05f, local.size.x * scale), HookLength, Mathf.Max(0.05f, local.size.z * scale));
    }

    void SetLinks(int count)
    {
        while (links.Count < count) links.Add(ChainLink.Create(chainRoot));
        for (int k = 0; k < links.Count; k++)
            if (links[k].gameObject.activeSelf != k < count) links[k].gameObject.SetActive(k < count);
    }
}
