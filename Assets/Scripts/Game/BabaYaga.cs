using System.Collections.Generic;
using UnityEngine;

// V0.8.3 (8.20) : Baba Yaga (entité ID 20, type Sanction). Grande entité bipède masquée (taille de La Reine), aux doigts acérés
// qu'elle remue sans cesse ; elle boite (une jambe n'est qu'une barre de fer) et sa tête désarticulée part par à-coups à gauche puis
// à droite. Elle n'apparaît qu'en Sanction : un joueur resté isolé trop longtemps dans une zone à Lumière Rouge (10.3). V0.8.4 : une
// seule Baba Yaga en jeu à la fois (GameSession.SpawnBaba). Elle ne poursuit que lui :
// - elle apparaît à 25 m de lui et s'approche en courant jusqu'à 15 m (état curieux) ;
// - en état curieux, elle remue les doigts, secoue parfois la tête, respire, le regarde, et cherche toujours à le voir : si un mur
//   les sépare, elle se déplace jusqu'à le revoir, même si elle doit s'approcher plus près (V0.8.4) ;
// - V0.8.4 : en état curieux, si le joueur est à moins de 5 m d'une Balise, elle va la saisir d'un grand geste ample du bras et la
//   met dans sa poche (la Balise est détruite) ;
// - V0.8.4 (Note 02) : à moins de 0,8 m l'un de l'autre (qu'elle s'approche de lui ou qu'il s'approche d'elle), elle l'immobilise
//   et le tue (100 de dégâts). Plus de bond au bout de 20 s d'état curieux, ni de caméra braquée sur elle ;
// - V0.8.4 : elle traîne alors son cadavre (traînée de sang) jusqu'à disparaître avec lui ; la caméra du mort reste sur l'endroit
//   de sa mort ;
// - s'il entre dans un Hub (où elle ne peut pas entrer), ou s'il se rapproche à moins de 18 m d'un autre joueur (V0.8.4 ; 30 m
//   auparavant), elle s'enfuit en courant et disparaît au bout de 7 s.
public class BabaYaga : Entity
{
    public enum State : byte { Approach = 0, Curious = 1, Kill = 2, Flee = 3, Vanish = 4, Steal = 5, Drag = 6 }

    // Encore à la poursuite de sa proie (une seule Baba Yaga à ses trousses à la fois).
    public bool Hunting => Current <= State.Kill || Current == State.Steal;

    public override EntityKind Kind => EntityKind.BabaYaga;
    public override string DisplayName => "Baba Yaga";
    public override float ChestHeight => 1.4f * GameRules.BigEntityScale;
    protected override float ModelScale => GameRules.BigEntityScale;
    public override Vector3 EyesLocal => new Vector3(0f, 2.3f * GameRules.BigEntityScale, 0.2f);
    public override string KillSound => "baba_tuer";
    protected override Vector3 FaceOffset => new Vector3(0f, 0.25f, 0.12f);
    protected override float FaceHeight => 0.65f;

    // Son crâne est creux : filmée de si près, on verrait le décor par les trous du masque. Un fond noir les bouche, chez sa victime seulement.
    GameObject skullFill;

    protected override void OnFilmed(bool on)
    {
        if (skullFill == null)
        {
            Transform skull = FaceBone;
            if (!on || skull == null) return;
            GetFace(out Vector3 center, out Vector3 forward, out _);
            skullFill = GameArt.Prim(PrimitiveType.Sphere, skull, Vector3.zero, Vector3.one, GameArt.Unlit("BabaCrane", new Color(0.004f, 0.004f, 0.005f)));
            foreach (var c in skullFill.GetComponentsInChildren<Collider>()) Destroy(c);
            skullFill.name = "FondCrane";
            skullFill.transform.SetPositionAndRotation(center - forward * 0.06f + FaceUp * 0.06f, Quaternion.LookRotation(forward, FaceUp));
            skullFill.transform.localScale = new Vector3(0.4f, 0.5f, 0.16f) / Mathf.Max(0.0001f, skull.lossyScale.x);
        }
        skullFill.SetActive(on);
    }

    public State Current { get => (State)state; private set => state = (byte)value; }

    float stateTimer, repositionTimer, stealCooldown;
    Vector3 corpseFrom, beaconPos;
    int beaconId = -1;
    bool grabbing;

    public void Setup(string prey) => TargetId = prey;

    // ================= Simulation (hôte) =================

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        stateTimer += dt;
        var prey = Find(players, TargetId);
        switch (Current)
        {
            case State.Approach:
            case State.Curious:
            case State.Steal:
            {
                if (ShouldLeave(prey, players)) { BeginFlee(prey); break; }
                // V0.8.4 (Note 02) : à moins de 0,8 m l'un de l'autre, elle l'immobilise et le tue (même en volant une Balise).
                if (InReach(prey, GameRules.BabaKillDistance)) { BeginKill(); break; }
                float distance = HorizontalDistance(prey);
                bool sees = ClearLine(transform.position + Vector3.up * EyesLocal.y, prey.Position + Vector3.up * 0.4f);
                if (Current == State.Approach)
                {
                    Speed = GameRules.BaseSpeed * GameRules.BabaRunMultiplier;
                    Pursue(prey, dt);
                    if (distance <= GameRules.BabaCuriousDistance && sees) { Current = State.Curious; stateTimer = 0f; ClearPath(); }
                    break;
                }
                if (Current == State.Steal) { UpdateSteal(dt); break; }
                // Elle se tient à distance, face à lui ; elle se replace (en boitant) dès qu'un mur la cache, ou s'il s'éloigne.
                if (distance > GameRules.BabaCuriousDistance + GameRules.BabaCuriousSlack) { Current = State.Approach; break; }
                // V0.8.4 : le joueur à moins de 5 m d'une Balise : elle va la lui voler.
                stealCooldown -= dt;
                if (stealCooldown <= 0f && Host != null && Host.NearestBeacon(prey.Position, GameRules.BabaBeaconRange, out beaconId, out beaconPos))
                {
                    BeginSteal();
                    break;
                }
                // V0.8.4 : sans vue directe, elle se déplace jusqu'à le revoir, même si elle doit s'approcher plus près.
                if (distance > GameRules.BabaCuriousDistance + 1f || !sees)
                {
                    repositionTimer = 0.6f;
                    Speed = GameRules.BaseSpeed;
                    Pursue(prey, dt);
                }
                else if (repositionTimer > 0f && distance > GameRules.BabaCuriousMin)
                {
                    repositionTimer -= dt;
                    Speed = GameRules.BaseSpeed;
                    Pursue(prey, dt);
                }
                else
                {
                    Speed = 0f;
                    ClearPath();
                    Face(prey.Position, dt);
                }
                break;
            }

            case State.Kill:
            {
                // Immobilisé, il la voit frapper (clip Attack), puis le coup mortel.
                Speed = 0f;
                if (prey != null) Face(prey.Position, dt * 4f);
                if (stateTimer >= GameRules.BabaKillTime)
                {
                    if (prey != null && prey.Alive)
                    {
                        Host?.Hit(this, TargetId, GameRules.BabaDamage, 0f);
                        BeginDrag(prey);
                    }
                    else BeginFlee(prey);
                }
                break;
            }

            case State.Drag:
                // V0.8.4 : elle s'éloigne en traînant le cadavre (GameSession.UpdateCorpseDrag), puis disparaît avec lui.
                Speed = GameRules.BaseSpeed;
                if (PathDone) PlanPath(AwayFrom(corpseFrom), 0f);
                FollowPath(dt);
                if (stateTimer >= GameRules.BabaDragTime) { Current = State.Vanish; stateTimer = 0f; }
                break;

            case State.Flee:
                Speed = GameRules.BaseSpeed * GameRules.BabaRunMultiplier;
                if (PathDone) PlanPath(AwayFrom(prey != null ? prey.Position : transform.position), 0f);
                FollowPath(dt);
                if (stateTimer >= GameRules.BabaLeaveTime) { Current = State.Vanish; stateTimer = 0f; }
                break;

            case State.Vanish:
                // Le temps que tous les joueurs reçoivent sa disparition, puis elle quitte la partie.
                Speed = 0f;
                if (stateTimer > 0.6f) Expired = true;
                break;
        }
    }

    // Mort, parti, à l'abri (Hub, niche, Canon, téléportation), ou à moins de 18 m d'un autre joueur en vie : elle renonce.
    // V0.8.5 (8.20) : le Couvre-Feu arrive : elle s'enfuit en courant aussi (et disparaît au bout de 7 s).
    bool ShouldLeave(PlayerPresence prey, IReadOnlyList<PlayerPresence> players)
    {
        if (Host != null && Host.CurfewActive) return true;
        if (prey == null || !prey.Alive || !prey.isActiveAndEnabled || prey.InCannon || prey.Teleporting) return true;
        if (WorldBuilder.IsInHub(prey.Position)) return true;
        foreach (var p in players)
            if (p != null && p != prey && p.Alive && p.isActiveAndEnabled && (p.Position - prey.Position).sqrMagnitude < GameRules.BabaFleeRange * GameRules.BabaFleeRange)
                return true;
        return false;
    }

    void BeginKill()
    {
        Current = State.Kill;
        stateTimer = 0f;
        Speed = 0f;
        grabbing = false;
        beaconId = -1;
        ClearPath();
        // Le joueur ne peut plus bouger, le temps du coup.
        Host?.Immobilize(this, TargetId, GameRules.BabaKillTime + 0.6f);
    }

    // V0.8.9 (8, Note 04) : Sanction : sa proie partie, elle s'en va (en courant) et disparaît.
    public override void PreyGone()
    {
        if (Current == State.Approach || Current == State.Curious || Current == State.Steal || Current == State.Kill) BeginFlee(null);
    }

    void BeginFlee(PlayerPresence prey)
    {
        Current = State.Flee;
        stateTimer = 0f;
        PlanPath(AwayFrom(prey != null ? prey.Position : transform.position), 0f);
    }

    void BeginDrag(PlayerPresence prey)
    {
        Current = State.Drag;
        stateTimer = 0f;
        corpseFrom = prey != null ? Feet(prey) : transform.position;
        PlanPath(AwayFrom(corpseFrom), 0f);
    }

    // ---------- Vol d'une Balise (V0.8.4) ----------

    void BeginSteal()
    {
        Current = State.Steal;
        stateTimer = 0f;
        grabbing = false;
        PlanPath(nav.NodeAt(beaconPos), 0f);
    }

    void UpdateSteal(float dt)
    {
        if (!grabbing)
        {
            // Ramassée ou détruite entre-temps, ou hors d'atteinte : elle y renonce.
            if (Host == null || !Host.NearestBeacon(beaconPos, 0.2f, out _, out _) || stateTimer > GameRules.BabaStealTimeout) { EndSteal(); return; }
            Speed = GameRules.BaseSpeed;
            Vector3 flat = Horizontal(beaconPos - transform.position);
            if (flat.magnitude <= GameRules.BabaGrabReach)
            {
                // Le grand geste du bras, joué chez tous (OnPulse).
                grabbing = true;
                stateTimer = 0f;
                Speed = 0f;
                ClearPath();
                Pulse++;
                return;
            }
            if (PathDone) MoveTowards(new Vector3(beaconPos.x, transform.position.y, beaconPos.z), dt);
            else FollowPath(dt);
            return;
        }
        Speed = 0f;
        Face(beaconPos, dt);
        // La main se referme sur la Balise au milieu du geste : elle disparaît dans sa poche.
        if (beaconId >= 0 && stateTimer >= GameRules.BabaGrabTime * 0.45f)
        {
            Host?.TakeDevice(this, beaconId);
            beaconId = -1;
        }
        if (stateTimer >= GameRules.BabaGrabTime) EndSteal();
    }

    void EndSteal()
    {
        Current = State.Curious;
        stateTimer = 0f;
        grabbing = false;
        beaconId = -1;
        stealCooldown = 1f;
        repositionTimer = 0f;
        ClearPath();
    }

    // Point de sa zone à 20-40 m, de préférence à l'opposé de 'from'.
    int AwayFrom(Vector3 from)
    {
        Vector3 away = Horizontal(transform.position - from);
        return NodeAround(away.sqrMagnitude > 0.01f ? away : transform.forward, 20f, 40f);
    }

    // ================= Modèle =================

    Transform modelRoot, headBone, neckBone, leftHand, rightHand, leftLeg, rightArm;
    Transform[] fingers = new Transform[0];
    Quaternion[] fingerRest;
    float modelLift, limpPhase, jerkAt, nextJerk, curiousShownAt = -10f;
    Quaternion jerkFrom = Quaternion.identity, jerkTo = Quaternion.identity;
    int jerkSide = 1;

    protected override void BuildVisual()
    {
        if (LoadCreature("BabaYagaArt"))
        {
            modelRoot = transform.Find("Modele");
            SelfLit(modelRoot);
            modelLift = modelRoot.localPosition.y;
            if (animator.isHuman)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                // V0.8.4 (Note 06) : le nouveau modèle Meshy porte déjà sa jambe de fer : plus de barre ajoutée.
                // Les doigts, s'ils existent dans le rig (sinon : les mains tremblent).
                var list = new List<Transform>();
                for (var b = HumanBodyBones.LeftThumbProximal; b <= HumanBodyBones.RightLittleDistal; b++)
                {
                    var t = animator.GetBoneTransform(b);
                    if (t != null) list.Add(t);
                }
                fingers = list.ToArray();
                fingerRest = new Quaternion[fingers.Length];
                for (int i = 0; i < fingers.Length; i++) fingerRest[i] = fingers[i].localRotation;
            }
            return;
        }
        // Repli : silhouette longue et grise, masque blanc, longues griffes, barre de fer en guise de jambe gauche.
        Material rags = GameArt.Lit("BabaHaillons", new Color(0.28f, 0.27f, 0.25f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
        Material mask = GameArt.Lit("BabaMasque", new Color(0.9f, 0.88f, 0.82f), null, 0.6f);
        Material iron = GameArt.Lit("BabaFer", new Color(0.3f, 0.22f, 0.18f), GameArt.Noise("rust", 64, 0.55f, 0.35f, 23), 0.55f);
        var body = new GameObject("Modele").transform;
        body.SetParent(transform, false);
        modelRoot = body;
        GameArt.Prim(PrimitiveType.Cylinder, body, new Vector3(0.12f, 0.5f, 0f), new Vector3(0.12f, 0.5f, 0.12f), rags);
        GameArt.Prim(PrimitiveType.Cylinder, body, new Vector3(-0.12f, 0.5f, 0f), new Vector3(0.05f, 0.5f, 0.05f), iron);
        GameArt.Prim(PrimitiveType.Capsule, body, new Vector3(0f, 1.45f, 0f), new Vector3(0.5f, 0.55f, 0.35f), rags);
        var head = new GameObject("Tete").transform;
        head.SetParent(body, false);
        head.localPosition = new Vector3(0f, 2.15f, 0f);
        headBone = head;
        GameArt.Prim(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.3f, 0.38f, 0.3f), rags);
        GameArt.Prim(PrimitiveType.Sphere, head, new Vector3(0f, 0f, 0.1f), new Vector3(0.24f, 0.32f, 0.14f), mask);
        foreach (float s in new[] { -1f, 1f })
        {
            var hand = new GameObject(s < 0 ? "MainG" : "MainD").transform;
            hand.SetParent(body, false);
            hand.localPosition = new Vector3(0.38f * s, 1.05f, 0.1f);
            if (s < 0) leftHand = hand; else rightHand = hand;
            GameArt.Prim(PrimitiveType.Cylinder, body, new Vector3(0.36f * s, 1.45f, 0.05f), new Vector3(0.07f, 0.4f, 0.07f), rags);
            for (int f = 0; f < 4; f++)
                GameArt.Prim(PrimitiveType.Cylinder, hand, new Vector3((f - 1.5f) * 0.035f, -0.12f, 0f), new Vector3(0.015f, 0.12f, 0.015f), iron);
        }
        foreach (var c in body.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    // V0.8.4 (Note 01) : Baba Yaga se voit bien, même dans l'obscurité : sa propre texture lui sert d'émission (elle paraît éclairée,
    // sans briller), comme le chien secret. Une seule copie par matériau d'origine, partagée (entités et modèle de la Control Room).
    static readonly Color SelfLight = new Color(0.5f, 0.5f, 0.5f);
    static readonly Dictionary<Material, Material> selfLitMaterials = new Dictionary<Material, Material>();

    public static void SelfLit(Transform root)
    {
        if (root == null) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null || !src.HasProperty("_EmissionColor")) continue;
                if (!selfLitMaterials.TryGetValue(src, out var lit) || lit == null)
                {
                    lit = new Material(src) { name = src.name + " (eclaire)" };
                    lit.EnableKeyword("_EMISSION");
                    if (lit.HasProperty("_EmissionMap") && lit.mainTexture != null) lit.SetTexture("_EmissionMap", lit.mainTexture);
                    Color c = lit.HasProperty("_Color") ? lit.color : Color.white;
                    lit.SetColor("_EmissionColor", SelfLight * c);
                    lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    selfLitMaterials[src] = lit;
                }
                mats[i] = lit;
            }
            r.sharedMaterials = mats;
        }
    }

    // ================= Affichage =================

    readonly GameAudio.FadedLoop steps = new GameAudio.FadedLoop("dame_step", 0.55f, 25f, 0.35f);

    // V0.8.4 : elle saisit une Balise (geste du bras, LateUpdate).
    float grabShownAt = -10f;
    protected override void OnPulse()
    {
        grabShownAt = Time.time;
        FindGrabTarget();
    }

    protected override void OnStateChanged(byte previous, byte next)
    {
        if ((State)next == State.Curious) curiousShownAt = Time.time;
        if ((State)next != State.Vanish) return;
        // Elle disparaît d'un coup, sans son ni particules.
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    protected override void Animate(float dt)
    {
        steps.Update(transform, Vector3.zero, visualSpeed > 0.3f && Current != State.Vanish && Current != State.Kill, Current == State.Curious ? 0.8f : 1.25f, dt);
        if (animator == null) return;
        string wanted = Current == State.Kill ? "Attack" : visualSpeed < 0.3f ? (Current == State.Curious ? "Breathe" : "Idle")
            : visualSpeed > 3.2f ? "Run" : "Walk";
        if (!animator.HasState(0, Animator.StringToHash(wanted))) wanted = wanted == "Breathe" ? "Idle" : wanted;
        PlayAnim(wanted, wanted == "Attack" ? 0.05f : 0.2f);
        animator.speed = wanted == "Walk" ? Mathf.Clamp(visualSpeed / 1.3f, 0.5f, 2f) * 0.85f : wanted == "Run" ? Mathf.Clamp(visualSpeed / 4.5f, 0.8f, 2.2f)
            : wanted == "Attack" ? AttackSpeed() : 1f;
    }

    // Le clip "Jump Attack" de Meshy dure près de 6 s : il est joué en entier, accéléré, pendant la mise à mort (BabaKillTime), et se
    // termine avec le coup mortel.
    float attackLength = -1f;

    float AttackSpeed()
    {
        if (attackLength < 0f)
        {
            attackLength = 0f;
            if (animator.runtimeAnimatorController != null)
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    if (clip != null && clip.name.Contains("Attack")) attackLength = clip.length;
        }
        return attackLength > 0f ? attackLength / GameRules.BabaKillTime : 1.6f;
    }

    void LateUpdate()
    {
        if (Current == State.Vanish) return;
        float dt = Time.deltaTime;
        // Elle boite : à chaque pas, le corps plonge et penche du côté de la barre de fer.
        if (modelRoot != null)
        {
            bool moving = visualSpeed > 0.3f && Current != State.Kill;
            limpPhase = Mathf.Repeat(limpPhase + dt * (moving ? Mathf.Clamp(visualSpeed, 1f, 6f) * 1.1f : 0f), 2f * Mathf.PI);
            float limp = moving ? Mathf.Max(0f, Mathf.Sin(limpPhase)) : 0f;
            modelRoot.localPosition = Vector3.up * (modelLift - 0.12f * limp);
            modelRoot.localRotation = Quaternion.Euler(0f, 0f, 6f * limp);
        }
        GrabPose();
        JerkHead();
        ShakeFingers();
    }

    // ---------- Vol d'une Balise : grand geste ample du bras (V0.8.4) ----------
    // Le bras droit s'écarte et se lève, puis elle se plie en deux et s'accroupit (pieds au sol) juste assez pour que sa main
    // se pose sur le cristal de la Balise à GrabContact (au moment où l'hôte la retire) ; elle se relève en portant la main à
    // sa hanche (la poche).

    const float GrabContact = 0.45f;   // même instant que Host.TakeDevice (UpdateSteal)
    const float GrabBend = 65f;        // buste plié vers l'avant (degrés, à la taille)
    const float GrabMaxDrop = 1.1f;    // accroupie de 1,1 m au plus
    const float PalmLength = 0.12f;    // du poignet au milieu de la paume (le rig n'a pas d'os de doigts)
    Transform rightLower, spine, hips, leftUpLeg, leftLowLeg, leftFoot, rightUpLeg, rightLowLeg, rightFoot;
    bool grabBones;
    Vector3 grabTarget;
    bool hasGrabTarget;
    float grabDrop = -1f;

    // Avancement du geste (0 à 1), négatif hors du geste.
    float GrabProgress()
    {
        float k = (Time.time - grabShownAt) / GameRules.BabaGrabTime;
        return k >= 0f && k <= 1f && Current == State.Steal ? k : -1f;
    }

    // Balise visée (chez tous : elle est encore là au début du geste) : la plus proche d'elle.
    void FindGrabTarget()
    {
        hasGrabTarget = false;
        grabDrop = -1f;
        float best = 9f;
        foreach (var b in FindObjectsOfType<Beacon>())
        {
            if (b == null || b.Kind != DeviceKind.Beacon || b.IsHub) continue;
            float d = Horizontal(b.transform.position - transform.position).sqrMagnitude;
            if (d >= best) continue;
            best = d;
            grabTarget = b.Top;
            hasGrabTarget = true;
        }
    }

    void FindGrabBones()
    {
        grabBones = true;
        if (animator == null || !animator.isHuman) return;
        rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        leftUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        leftLowLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightUpLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        rightLowLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    static float Bump(float k, float a, float peak, float b) =>
        k <= a || k >= b ? 0f : k < peak ? Mathf.SmoothStep(0f, 1f, (k - a) / (peak - a)) : Mathf.SmoothStep(1f, 0f, (k - peak) / (b - peak));

    // Poids du bras tendu vers la Balise : monte jusqu'au contact, le tient un instant, puis se relâche.
    static float ReachWeight(float k) =>
        k <= 0.08f ? 0f
        : k < GrabContact ? Mathf.SmoothStep(0f, 1f, (k - 0.08f) / (GrabContact - 0.08f))
        : k <= 0.55f ? 1f
        : k < 0.75f ? Mathf.SmoothStep(1f, 0f, (k - 0.55f) / 0.2f) : 0f;

    // Poids de la posture (pliée et accroupie) : complète au contact, puis elle se relève.
    static float PoseWeight(float k) =>
        k < GrabContact ? Mathf.SmoothStep(0f, 1f, k / GrabContact)
        : k <= 0.55f ? 1f
        : Mathf.SmoothStep(1f, 0f, (k - 0.55f) / 0.4f);

    bool CanCrouch => spine != null && leftUpLeg != null && leftLowLeg != null && leftFoot != null
        && rightUpLeg != null && rightLowLeg != null && rightFoot != null;

    // Plus petit accroupissement qui, buste plié de GrabBend, met le cristal à portée de la main (calcul sans bouger les os).
    float SolveDrop()
    {
        float arm = (rightLower.position - rightArm.position).magnitude + (rightHand.position - rightLower.position).magnitude + PalmLength;
        Quaternion bend = Quaternion.AngleAxis(GrabBend, transform.right);
        Vector3 pivot = spine.position, shoulder = rightArm.position;
        float bestDrop = 0f, bestGap = float.MaxValue;
        for (float d = 0f; d <= GrabMaxDrop + 1e-3f; d += 0.03f)
        {
            Vector3 s = pivot - Vector3.up * d + bend * (shoulder - pivot);
            float gap = (grabTarget - s).magnitude - arm * 0.95f;
            if (gap <= 0f) return d;
            if (gap < bestGap) { bestGap = gap; bestDrop = d; }
        }
        return bestDrop;
    }

    void GrabPose()
    {
        float k = GrabProgress();
        if (k < 0f || rightArm == null) return;
        if (!grabBones) FindGrabBones();
        bool reachable = hasGrabTarget && rightLower != null && rightHand != null;
        // Posture : pliée en deux et accroupie, les pieds restent posés.
        if (reachable && CanCrouch && modelRoot != null)
        {
            if (grabDrop < 0f) grabDrop = SolveDrop();
            float pose = PoseWeight(k);
            if (pose > 0f)
            {
                Vector3 leftPlant = leftFoot.position, rightPlant = rightFoot.position;
                modelRoot.position -= Vector3.up * grabDrop * pose;
                spine.rotation = Quaternion.AngleAxis(GrabBend * pose, transform.right) * spine.rotation;
                TwoBone(leftUpLeg, leftLowLeg, leftFoot, leftPlant, transform.forward, 1f);
                TwoBone(rightUpLeg, rightLowLeg, rightFoot, rightPlant, transform.forward, 1f);
            }
        }
        // Ampleur : bras écarté et levé au début du geste.
        float wide = Bump(k, 0f, 0.18f, GrabContact);
        rightArm.rotation = Quaternion.AngleAxis(25f * wide, transform.up) * Quaternion.AngleAxis(80f * wide, transform.forward) * rightArm.rotation;
        if (!reachable) return;
        // La paume (et non le poignet) se pose sur le cristal : le poignet s'arrête juste avant, dans l'axe du bras.
        float reach = ReachWeight(k);
        if (reach > 0f)
        {
            Vector3 toward = grabTarget - rightArm.position;
            Vector3 wrist = toward.magnitude > PalmLength ? grabTarget - toward.normalized * PalmLength : grabTarget;
            TwoBone(rightArm, rightLower, rightHand, wrist, -transform.forward, reach);
        }
        // Puis la main file à la hanche droite (la poche).
        float pocket = Bump(k, 0.55f, 0.85f, 1f);
        if (pocket > 0f)
        {
            Vector3 hip = (hips != null ? hips.position : transform.position + Vector3.up * 1.8f) + transform.right * 0.32f - Vector3.up * 0.1f;
            TwoBone(rightArm, rightLower, rightHand, hip, -transform.forward, pocket);
        }
    }

    // Cinématique inverse à deux os (épaule-coude-poignet, hanche-genou-cheville) : l'articulation du milieu se plie juste
    // assez pour la bonne longueur, puis le membre s'oriente vers la cible. 'hint' : sens de la pliure si le membre est tendu.
    void TwoBone(Transform upper, Transform middle, Transform end, Vector3 target, Vector3 hint, float weight)
    {
        Vector3 s = upper.position, e = middle.position, w = end.position;
        float a = (e - s).magnitude, b = (w - e).magnitude;
        if (a < 1e-4f || b < 1e-4f) return;
        float c = Mathf.Clamp((target - s).magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
        float wanted = Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
        float current = Vector3.Angle(s - e, w - e);
        Vector3 axis = Vector3.Cross(s - e, w - e);
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(w - s, hint);
        if (axis.sqrMagnitude < 1e-8f) return;
        middle.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(wanted - current, axis.normalized), weight) * middle.rotation;
        upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(end.position - s, target - s), weight) * upper.rotation;
    }

    // Tête désarticulée : à-coups secs, à gauche puis à droite (plus vifs en état curieux).
    void JerkHead()
    {
        if (headBone == null) return;
        if (Time.time >= nextJerk)
        {
            jerkFrom = CurrentJerk();
            jerkSide = -jerkSide;
            bool curious = Current == State.Curious;
            jerkTo = Quaternion.Euler(Random.Range(-6f, 10f), jerkSide * Random.Range(10f, curious ? 32f : 20f), jerkSide * Random.Range(8f, 22f));
            jerkAt = Time.time;
            nextJerk = Time.time + (curious ? Random.Range(0.3f, 1.1f) : Random.Range(0.45f, 1.5f));
        }
        headBone.rotation = transform.rotation * LookAtPrey() * CurrentJerk() * Quaternion.Inverse(transform.rotation) * headBone.rotation;
    }

    // V0.8.4 : en état curieux, elle regarde le joueur, même en se déplaçant (tête tournée vers lui, dans la limite du cou).
    Quaternion look = Quaternion.identity;

    Quaternion LookAtPrey()
    {
        Quaternion wanted = Quaternion.identity;
        var prey = Current == State.Curious || Current == State.Steal && GrabProgress() < 0f ? FindPresence(TargetId) : null;
        if (prey != null && headBone != null)
        {
            Vector3 d = Quaternion.Inverse(transform.rotation) * (prey.Position + Vector3.up * 0.4f - headBone.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -75f, 75f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -40f, 40f);
            wanted = Quaternion.Euler(pitch, yaw, 0f);
        }
        look = Quaternion.Slerp(look, wanted, 1f - Mathf.Exp(-6f * Time.deltaTime));
        return look;
    }

    Quaternion CurrentJerk() => Quaternion.Slerp(jerkFrom, jerkTo, (Time.time - jerkAt) / 0.06f);

    // Doigts acérés remués frénétiquement (comme La Reine) ; sans os de doigts, ce sont les mains qui tremblent.
    void ShakeFingers()
    {
        float t = Time.time;
        float amp = Current == State.Curious ? 1.5f : 1f;
        if (fingers.Length > 0)
            for (int i = 0; i < fingers.Length; i++)
                fingers[i].localRotation = fingerRest[i] * Quaternion.Euler(Mathf.Sin(t * 13f + i * 0.9f) * 22f * amp, 0f, 0f);
        foreach (var (hand, phase) in new[] { (leftHand, 0f), (rightHand, 1.7f) })
        {
            if (hand == null) continue;
            float a = Mathf.Sin(t * 17f + phase) * 9f * amp, b = Mathf.Sin(t * 11f + phase * 2f) * 7f * amp;
            hand.rotation = Quaternion.AngleAxis(a, transform.right) * Quaternion.AngleAxis(b, transform.forward) * hand.rotation;
        }
    }
}
