using System.Collections.Generic;
using UnityEngine;

// La Reine (entité ID 2, type Cauchemar, V0.4.6). Elle rôde au hasard dans le labyrinthe à la vitesse normale des joueurs ;
// ses pas résonnent en écho jusqu'à 30 m. Dès qu'elle voit un personnage à 20 m (ou qu'il passe à moins de 4 m d'elle),
// elle crie et le prend en chasse (x1,05 ; x2,2 tant qu'il la regarde) pendant 12 à 15 secondes, et attaque à moins
// de 1,3 m (100 de dégâts ; V0.9.0 : le survivant n'est plus repoussé). Elle ne saute pas, ne tombe pas et ne flotte pas : elle suit la grille de
// navigation (MazeNav), qui passe par les escaliers et les dalles surélevées mais pas au-dessus du vide.
// V0.4.7 : "en recherche", il lui arrive de pousser un cri de souffrance (tête renversée, 1,5 s, sans cesser d'avancer),
// à 12 secondes d'intervalle au moins.
// V0.7.28 (19, Note 01) : nouveau modèle Meshy (masque, couronne, voile, cou et griffes en métal). Le cou reste droit et
// stable ; la tête penche de 20° à gauche, attend 2 s, puis de 20° à droite, attend 2 s, et ainsi de suite. Les griffes
// (os ajoutés par "FunGame/Installer La Reine") ne restent jamais figées : flexions régulières d'avant en arrière, plus
// amples à la marche et en chasse ; elles s'ouvrent puis se referment sur le coup.
// À moins de 1,3 m d'un joueur, elle l'immobilise le temps de son geste et le frappe, puis repart en recherche
// (ce joueur est ignoré pendant IgnoreAfterChase secondes).
// Monstres V1 : modèle en plusieurs parties (MonsterRig). La tête a des à-coups frénétiques à gauche et à droite (20° au plus)
// et, rarement, fait un tour complet dans un craquement ; les yeux restent fixés sur le joueur poursuivi (avec, parfois, un
// roulement ou un coup d'œil au hasard) et s'agitent en tous sens quand elle tue ; la mâchoire s'ouvre d'un coup quand elle crie ; les
// griffes ondulent sans arrêt et se figent juste avant le cri.
public class Reine : Entity
{
    public enum State : byte { Wander = 0, Chase = 1, Attack = 2 }

    // Elle lance son attaque quand le personnage est à moins de 1,3 m ; le coup touche jusqu'à environ 2,12 m.
    const float AttackStartDistance = 1.3f;
    const float HitDistance = (1.15f + 0.6f) * 1.1f * 1.1f * GameRules.BigEntityScale;
    // Attaque courte : le clip est accéléré pour se jouer en entier pendant AttackDuration.
    const float AttackDuration = 0.7f;
    // Le coup porte quand ses bras sont au plus bas : à 30 % du clip d'attaque (mesuré sur l'animation Meshy).
    const float AttackHitFraction = 0.3f;
    const float AttackHitTime = AttackDuration * AttackHitFraction;
    const float EyeHeight = 2.28f * GameRules.BigEntityScale, FieldOfView = 160f;
    // Hors chasse, elle sent un personnage qui passe tout près, devant comme dans son dos.
    const float SenseRadius = 4f;
    const float IgnoreAfterChase = 5f;   // 8.2 (V0.7.33, avant : 6)

    public override EntityKind Kind => EntityKind.Reine;
    public override string DisplayName => "La Reine";
    public override float ChestHeight => 1.4f * GameRules.BigEntityScale;
    protected override float ModelScale => GameRules.BigEntityScale;
    public override bool Nightmare => true;
    public override Vector3 EyesLocal => new Vector3(0f, EyeHeight, 0.22f);
    protected override Vector3 FaceOffset => new Vector3(0f, 0.17f, 0.13f);
    protected override float FaceHeight => 0.75f;
    public override float FaceZoom => 0.7f;
    // Jamais de tour complet de la tête pendant que sa victime la voit de tout près.
    protected override void OnFilmed(bool on)
    {
        spinShownAt = -10f;
        if (on) nextSpin = Mathf.Max(nextSpin, Time.time + SpinMin);
    }
    public State Current { get => (State)state; private set => state = (byte)value; }
    public bool Watched;

    float chaseTimer, attackTimer, wailTimer;
    bool hitDone;
    readonly Dictionary<string, float> ignoreUntil = new Dictionary<string, float>();
    float attackClipLength = AttackDuration;

    protected override void Init() => wailTimer = Range(GameRules.ReineWailMin, GameRules.ReineWailMax);

    protected override void BuildVisual()
    {
        var art = Resources.Load<ReineArt>("ReineArt");
        if (art != null && art.model != null)
        {
            var model = Instantiate(art.model, transform);
            model.name = "Modele";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * art.scale;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = art.controller;
            UseGround(art.groundStates, art.groundLifts);
            foreach (var clip in art.controller.animationClips)
                if (clip.name == "Attack") attackClipLength = clip.length;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (animator.isHuman)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
                chestBone = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            }
            // Pose de repos (modèle encore au bind) : le cou y est ramené à chaque image, les griffes s'y plient.
            if (neckBone != null) neckRest = neckBone.localRotation;
            rig = new MonsterRig(model.transform);
            pose = new MonsterRig.PoseKeeper(headBone, chestBone);
            claws = rig.Fingers();
            if (headBone != null && neckBone != null) spinAxis = headBone.parent.InverseTransformDirection(model.transform.up);
            nextSpin = Time.time + Random.Range(SpinMin, SpinMax);
            nextGlance = Time.time + Random.Range(2f, 6f);
        }
        else
        {
            // Repli : robe, voile et couronne en primitives.
            Material robe = GameArt.Lit("ReineRobe", new Color(0.55f, 0.55f, 0.56f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
            Material mask = GameArt.Lit("ReineMask", new Color(0.85f, 0.84f, 0.8f), null, 0.6f);
            Material iron = GameArt.Lit("ReineCrown", new Color(0.12f, 0.12f, 0.13f), null, 0.7f);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.9f, 0.8f, 0.7f), robe);
            GameArt.Prim(PrimitiveType.Sphere, transform, new Vector3(0f, 1.62f, 0f), new Vector3(0.95f, 0.5f, 0.75f), robe);
            GameArt.Prim(PrimitiveType.Sphere, transform, new Vector3(0f, 1.85f, 0f), new Vector3(0.36f, 0.44f, 0.38f), robe);
            GameArt.Prim(PrimitiveType.Sphere, transform, new Vector3(0f, 1.86f, 0.12f), new Vector3(0.24f, 0.32f, 0.16f), mask);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 2.07f, 0f), new Vector3(0.28f, 0.06f, 0.28f), iron);
        }
    }

    // ================= Simulation (hôte) =================

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        // V0.7.28 : elle se retourne d'abord vers le joueur repéré (sans avancer), puis le prend en chasse.
        if (Turning(dt)) return;
        switch (Current)
        {
            case State.Attack:
                attackTimer += dt;
                if (!hitDone && attackTimer >= AttackHitTime)
                {
                    hitDone = true;
                    var target = Find(players, TargetId);
                    if (target != null && InReach(target, HitDistance)) Host?.Hit(this, TargetId, GameRules.ReineDamage, 0f);
                }
                // Son geste fini, elle lâche sa proie et repart en recherche.
                if (attackTimer >= AttackDuration) StopChase();
                break;

            case State.Chase:
            {
                chaseTimer -= dt;
                var target = Find(players, TargetId);
                if (chaseTimer <= 0f || !Valid(target)) { StopChase(); break; }
                Speed = GameRules.BaseSpeed * (Watched ? GameRules.ReineWatchedMultiplier : GameRules.ReineChaseMultiplier);
                Pursue(target, dt);
                if (InReach(target, AttackStartDistance)) StartAttack(target.PlayerId);
                break;
            }

            default:
            {
                Speed = GameRules.BaseSpeed;
                Watched = false;
                // Au contact d'un joueur, elle l'attaque ; tout près d'elle, elle le chasse ; sinon elle cherche une proie du regard.
                foreach (var p in players)
                {
                    if (!Valid(p)) continue;
                    // Le joueur qu'elle vient de lâcher (ou de frapper) est ignoré quelques secondes.
                    if (ignoreUntil.TryGetValue(p.PlayerId, out float until) && Time.time < until) continue;
                    if (InReach(p, AttackStartDistance)) { BeginChase(p); StartAttack(p.PlayerId); return; }
                    if (Senses(p)) { BeginChase(p); return; }
                    if (Sees(p, EyeHeight, GameRules.ReineSightRange, FieldOfView)) { BeginChase(p); return; }
                }
                // Cri de souffrance, de temps en temps (au moins 12 s d'écart).
                wailTimer -= dt;
                if (wailTimer <= 0f)
                {
                    wailTimer = Range(GameRules.ReineWailMin, GameRules.ReineWailMax);
                    Pulse++;
                }
                Wander(dt);
                break;
            }
        }
    }

    protected override bool IsHunting => Current == State.Chase;
    protected override bool CanBeTaunted => Current != State.Attack;
    protected override void OnTaunted(PlayerPresence barker) => BeginChase(barker);

    void BeginChase(PlayerPresence p)
    {
        Current = State.Chase;
        TargetId = p.PlayerId;
        chaseTimer = Range(GameRules.ReineChaseMin, GameRules.ReineChaseMax);
        Watched = false;
        repathTimer = 0f;
        BeginTurn(p.Position);
    }

    // V0.8.9 (8, Note 04) : proie partie : retour en recherche.
    public override void PreyGone() => StopChase();

    void StopChase()
    {
        if (!string.IsNullOrEmpty(TargetId)) ignoreUntil[TargetId] = Time.time + IgnoreAfterChase;
        Current = State.Wander;
        TargetId = "";
        Watched = false;
        ClearPath();
    }

    void StartAttack(string targetId)
    {
        Current = State.Attack;
        TargetId = targetId;
        attackTimer = 0f;
        hitDone = false;
        Speed = 0f;
        // Le joueur visé ne peut plus bouger jusqu'à la fin de son geste.
        Host?.Immobilize(this, targetId, AttackDuration);
    }

    // Personnage à moins de 4 m (2 m en marche discrète), quel que soit l'angle, sans mur entre eux.
    bool Senses(PlayerPresence p)
    {
        Vector3 d = p.Position - transform.position;
        float radius = SenseRadius * (p.Sneaking ? 0.5f : 1f);
        if (Horizontal(d).magnitude > radius || Mathf.Abs(d.y - 0.9f) > 2.5f) return false;
        return ClearLine(transform.position + Vector3.up * 1.2f, p.Position + Vector3.up * 0.4f);
    }

    // ================= Affichage =================

    protected override void OnStateChanged(byte previous, byte next)
    {
        // Elle crie en repérant un joueur (Dame_Cri), pitché au hasard. GDD 12 (V0.5.2) : Dame_Cri et Dame_Attaque
        // ne sont entendus que par le joueur visé.
        if ((State)next == State.Chase && (State)previous == State.Wander && TargetIsLocal)
            soundPending = "dame_scream";
        if ((State)next == State.Chase && (State)previous == State.Wander) Scream("dame_scream", ScreamDuration);
        if ((State)next == State.Attack) prey = FindPresence(TargetId);
        if ((State)next == State.Attack && TargetIsLocal) GameAudio.Play3D("dame_attack", transform.position + Vector3.up * 1.4f, 1f, 25f, 0f);
        if ((State)next == State.Attack) attackShownAt = Time.time;
    }

    public override string KillSound => "dame_kill";

    // Cri de souffrance (en recherche, Dame_Cri2) : son et geste, la tête renversée.
    Transform headBone, neckBone, chestBone;
    float wailShownAt = -10f;

    protected override void OnPulse()
    {
        wailShownAt = Time.time + ClawFreeze;
        soundPending = "dame_wail";
        Scream("dame_wail", GameRules.ReineWailDuration);
    }

    void LateUpdate()
    {
        // Après l'Animator. Hors champ, il ne réécrit plus les os (CullUpdateTransforms) : on repart alors de la pose
        // qu'il avait donnée, pour ne pas cumuler les rotations d'une image à l'autre.
        if (pose == null) return;
        pose.Restore();
        float dt = Time.deltaTime;
        animator.transform.localPosition = Vector3.up * GroundLift(dt);
        // Le cou en métal reste droit et stable, quelle que soit l'animation.
        if (neckBone != null) neckBone.localRotation = neckRest;
        AnimateHead(dt);
        AnimateClaws(dt);

        // Cri de souffrance : le buste se cambre, la tête bascule en arrière et tremble.
        float t = Time.time - wailShownAt;
        if (t >= 0f && t < GameRules.ReineWailDuration && Current == State.Wander)
        {
            float w = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / GameRules.ReineWailDuration));
            float shake = Mathf.Sin(t * 47f) * 4f + Mathf.Sin(t * 31f) * 3f;
            Vector3 side = transform.right;
            if (chestBone != null) chestBone.rotation = Quaternion.AngleAxis(-14f * w, side) * chestBone.rotation;
            if (headBone != null) headBone.rotation = Quaternion.AngleAxis((-36f + shake * 1.4f) * w, side) * Quaternion.AngleAxis(shake * w, transform.up) * headBone.rotation;
        }
        pose.Save();
        AnimateJaw(dt);
        AnimateEyes(dt);
    }

    MonsterRig rig;
    MonsterRig.PoseKeeper pose;
    Quaternion neckRest;

    // ---------- Tête : à-coups frénétiques, et rarement un tour complet ----------
    const float HeadMax = 20f, HeadSpeed = 520f, SpinMin = 18f, SpinMax = 45f, SpinDuration = 0.45f;
    float headRoll, headYaw, rollGoal, yawGoal, nextJerk, nextSpin, spinShownAt = -10f, spinSign = 1f;
    int jerksLeft;
    Vector3 spinAxis = Vector3.up;

    void AnimateHead(float dt)
    {
        if (headBone == null) return;
        if (Time.time >= nextJerk)
        {
            // Rafales de secousses d'un côté à l'autre, entrecoupées de courtes pauses (plus rares en chasse).
            if (jerksLeft-- <= 0)
            {
                jerksLeft = Random.Range(3, 9);
                nextJerk = Time.time + (Current == State.Chase ? Random.Range(0.1f, 0.35f) : Random.Range(0.4f, 1.3f));
            }
            else
            {
                float side = rollGoal > 0f ? -1f : 1f;
                rollGoal = side * Random.Range(0.45f, 1f) * HeadMax;
                yawGoal = side * Random.Range(-0.3f, 0.7f) * HeadMax;
                nextJerk = Time.time + Random.Range(0.05f, 0.16f);
            }
        }
        headRoll = Mathf.MoveTowards(headRoll, rollGoal, HeadSpeed * dt);
        headYaw = Mathf.MoveTowards(headYaw, yawGoal, HeadSpeed * dt);

        // Tour complet, très vite, dans un craquement de vertèbres (jamais pendant un cri ni un coup).
        if (Time.time >= nextSpin)
        {
            nextSpin = Time.time + Random.Range(SpinMin, SpinMax);
            if (Current != State.Attack && Time.time > screamAt + screamLength)
            {
                spinShownAt = Time.time;
                spinSign = Random.value < 0.5f ? -1f : 1f;
                GameAudio.Play3D("reine_crack", headBone.position, 0.9f, 18f, 0.08f);
            }
        }
        float s = Mathf.Clamp01((Time.time - spinShownAt) / SpinDuration);
        float spin = spinSign * 360f * Mathf.SmoothStep(0f, 1f, s);
        Vector3 up = headBone.parent.TransformDirection(spinAxis);
        headBone.rotation = Quaternion.AngleAxis(spin + headYaw, up) * Quaternion.AngleAxis(headRoll, transform.forward) * headBone.rotation;
    }

    // ---------- Mâchoire et cris ----------
    // Les griffes se figent ClawFreeze secondes, puis le cri part et la mâchoire s'ouvre d'un coup.
    const float ClawFreeze = 0.22f, ScreamDuration = 1.8f, JawOpen = 30f;
    float screamAt = -10f, screamLength, jaw;
    string screamSound = "", soundPending;

    void Scream(string sound, float length)
    {
        screamAt = Time.time + ClawFreeze;
        screamLength = length;
        screamSound = sound;
    }

    void PlayPendingScream()
    {
        if (soundPending == null || Time.time < screamAt) return;
        GameAudio.Play3DSmooth(soundPending, transform.position + Vector3.up * 1.7f, 1f, GameRules.ReineScreamRange, RandomPitch());
        soundPending = null;
    }

    void AnimateJaw(float dt)
    {
        float t = Time.time - screamAt, goal = 0f;
        if (t >= 0f && t < screamLength)
            goal = (0.75f + 0.25f * MonsterRig.Voice(screamSound, t, 1f)) * (1f - 0.12f * Mathf.PerlinNoise(t * 24f, 0f));
        else if (Current == State.Attack) goal = 0.55f;
        // Filmée de près par sa victime : la mâchoire reste plus grande ouverte.
        if (Filmed) goal = Mathf.Max(goal, 0.85f);
        jaw = Mathf.MoveTowards(jaw, goal, dt * (goal > jaw ? 14f : 3.5f));
        rig.Jaw(jaw * JawOpen, jaw * 0.012f);
    }

    // ---------- Yeux ----------
    const float EyeMax = 38f, DartMax = 42f, DartSpeed = 1800f;
    readonly float[] nextDart = new float[2], dartAngle = new float[2];
    readonly Vector2[] dart = new Vector2[2];
    float nextGlance, glanceUntil, frenzyUntil;
    bool glanceSpin;
    Vector2 glance;
    PlayerPresence prey;

    void AnimateEyes(float dt)
    {
        // Elle tue (et tant que sa victime la voit de tout près) : ses yeux s'agitent frénétiquement, chacun de son côté.
        if (prey != null && Time.time - attackShownAt < 2f && !prey.Alive)
        {
            frenzyUntil = Time.time + 2.6f;
            prey = null;
        }
        if (Filmed || Time.time < frenzyUntil)
        {
            for (int i = 0; i < 2; i++)
            {
                if (Time.time >= nextDart[i])
                {
                    nextDart[i] = Time.time + Random.Range(0.04f, 0.11f);
                    // Loin du regard précédent (au moins un quart de tour), presque toujours au bord de l'orbite.
                    dartAngle[i] += Random.Range(90f, 270f);
                    float a = dartAngle[i] * Mathf.Deg2Rad;
                    dart[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.55f, 1f) * DartMax;
                }
                rig.LookLocal(i, dart[i].x, dart[i].y, DartSpeed, dt);
            }
            return;
        }
        if (Time.time >= nextGlance)
        {
            // De temps en temps : roulement complet des yeux, ou coup d'œil dans une direction au hasard.
            glanceSpin = Random.value < 0.4f;
            glanceUntil = Time.time + (glanceSpin ? 0.55f : Random.Range(0.15f, 0.4f));
            glance = Random.insideUnitCircle.normalized * Random.Range(18f, 32f);
            nextGlance = glanceUntil + (Current == State.Chase ? Random.Range(2.5f, 6f) : Random.Range(0.6f, 2.2f));
        }
        if (Time.time < glanceUntil)
        {
            if (glanceSpin)
            {
                float a = (glanceUntil - Time.time) / 0.55f * 4f * Mathf.PI;
                rig.LookLocal(Mathf.Cos(a) * 28f, Mathf.Sin(a) * 28f, 2000f, dt);
            }
            else rig.LookLocal(glance.x, glance.y, 900f, dt);
            return;
        }
        PlayerPresence target = FindPresence(TargetId);
        if (target != null) rig.LookAt(target.Position + Vector3.up * 0.5f, EyeMax, 900f, dt);
        else rig.LookLocal(0f, 0f, 400f, dt);
    }

    // ---------- Griffes articulées ----------
    // Trois phalanges par doigt (deux pour le pouce), toujours en mouvement : une vague de haut en bas, d'un doigt à l'autre.
    List<MonsterRig.Finger> claws = new List<MonsterRig.Finger>();
    float clawPhase, clawFreq = 0.5f, clawAmp = 10f, clawBias = 5f, attackShownAt = -10f;

    void AnimateClaws(float dt)
    {
        if (claws.Count == 0) return;
        if (Current == State.Attack)
        {
            // Griffes grandes ouvertes, puis refermées d'un coup au moment où le coup porte.
            float p = Mathf.Clamp01((Time.time - attackShownAt) / AttackDuration);
            float angle = p < AttackHitFraction ? Mathf.Lerp(clawBias, -28f, p / AttackHitFraction)
                : Mathf.Lerp(-28f, 48f, Mathf.Clamp01((p - AttackHitFraction) / 0.25f));
            foreach (var f in claws) { f.Bend(0, angle); f.Bend(1, angle * 0.8f); f.Bend(2, angle * 0.6f); }
            return;
        }
        // Figées juste avant le cri ; crispées pendant qu'il dure.
        if (Time.time < screamAt) return;
        bool screaming = Time.time < screamAt + screamLength;
        bool moving = visualSpeed > 0.3f;
        float freq = screaming ? 3.2f : Current == State.Chase ? 1.8f : moving ? 1.1f * Mathf.Clamp(visualSpeed / 1.3f, 0.6f, 2f) : 0.6f;
        float amp = Current == State.Chase ? 26f : moving ? 21f : 14f;
        float k = 1f - Mathf.Exp(-dt * 4f);
        clawFreq = Mathf.Lerp(clawFreq, freq, k);
        clawAmp = Mathf.Lerp(clawAmp, amp, k);
        clawBias = Mathf.Lerp(clawBias, screaming ? -10f : 4f, k);
        clawPhase = Mathf.Repeat(clawPhase + dt * clawFreq * 2f * Mathf.PI, 2f * Mathf.PI);
        foreach (var f in claws)
        {
            float a = clawPhase - f.index * 0.75f - (f.left ? 0f : 0.9f);
            f.Bend(0, clawBias + clawAmp * Mathf.Sin(a));
            f.Bend(1, clawBias + clawAmp * 0.8f * Mathf.Sin(a - 0.6f));
            f.Bend(2, clawBias + clawAmp * 0.65f * Mathf.Sin(a - 1.2f));
        }
    }

    readonly GameAudio.FadedLoop steps = new GameAudio.FadedLoop("dame_step", 0.7f, GameRules.ReineStepRange, 0.35f);

    protected override void Animate(float dt)
    {
        PlayPendingScream();
        // Pas résonnant en écho (Dame_Deplacement, en boucle), à moins de 30 m : tempo plus rapide quand elle court.
        steps.Update(transform, Vector3.zero, visualSpeed > 0.3f && Current != State.Attack, Current == State.Chase ? 1.3f : 1f, dt);
        if (animator == null) return;
        // V0.7.28 : demi-tour (après son cri) avant de courir.
        if (Current != State.Attack && ShowTurn()) return;
        // En chasse, elle court (même à peine plus vite que sa marche).
        string wanted = Current == State.Attack ? "Attack" : visualSpeed < 0.3f ? "Idle" : Current == State.Chase ? "Run" : "Walk";
        // L'attaque démarre presque sans fondu : le geste reste calé sur le moment du coup.
        PlayAnim(wanted, wanted == "Attack" ? 0.03f : 0.2f);
        animator.speed = wanted == "Walk" ? Mathf.Clamp(visualSpeed / 1.3f, 0.6f, 2f) : wanted == "Run" ? Mathf.Clamp(visualSpeed / 4.5f, 0.8f, 2.2f) : wanted == "Attack" ? attackClipLength / AttackDuration : 1f;
    }
}
