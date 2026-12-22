using UnityEngine;

// Déplacement du joueur en ZQSD (relatif à la caméra), course (Shift), marche discrète (C) et saut (Espace).
// Danses (V0.4.6) : I, O et P lancent les danses 1 à 3 ; une autre touche de danse change de danse, bouger ou sauter l'arrête.
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    enum Gait { Normal, Run, Sneak }

    public float moveSpeed = 4f;
    public float jumpForce = 4.6f;
    public Transform cameraTransform;

    // Bloque les commandes (lobby, Terminal, game over).
    public static bool InputLocked;

    Rigidbody rb;
    public Rigidbody Body => rb;
    CapsuleCollider col;
    CharacterAvatar avatar;
    PlayerStatus status;
    // PlayerStatus est ajouté par NetworkGame après l'Awake de ce composant.
    PlayerStatus Status => status != null ? status : (status = GetComponent<PlayerStatus>());
    Vector3 inputDir;
    Gait gait;
    bool jumpRequested, grounded;
    Vector3 groundNormal = Vector3.up;
    float airborneLock;
    // Recul (coup de La Reine) : vitesse horizontale imposée qui s'amortit.
    Vector3 knockVelocity;
    float knockTimer;
    const float KnockDuration = 0.6f;

    // Immobilisé (attaque de La Reine) jusqu'à cet instant : plus de déplacement ni de saut.
    float lockedUntil;
    public void Immobilize(float seconds) => lockedUntil = Mathf.Max(lockedUntil, Time.time + seconds);
    public void ReleaseImmobilize() => lockedUntil = 0f;
    bool Immobilized => Time.time < lockedUntil;

    public bool Grounded => grounded;
    // Sur un Téléporteur en marche : le personnage danse tant qu'il ne bouge pas.
    public bool Dancing { get; set; }
    // En train de creuser un monticule (animation "Creuser", commandes bloquées par le jeu).
    public bool Digging { get; set; }
    // Marche automatique vers ce point (en courant, commandes bloquées) ; null : aucune.
    public Vector3? WalkTarget { get; set; }
    // V0.8.9 : cap imposé quand il ne se déplace pas (tourné vers le Super Monticule qu'il creuse) ; null : aucun.
    public float? FaceYaw { get; set; }
    // Danse choisie au clavier (0 : aucune, 1 à 3).
    int chosenDance;
    static readonly AnimState[] Dances = { AnimState.Dance, AnimState.Dance2, AnimState.Dance3 };
    // Un saut ou un déplacement demandé (même refusé) : sert à sortir du Canon.
    public bool WantsToMove { get; private set; }
    // Dernier saut.
    public float LastJumpTime { get; private set; } = -10f;
    public float VerticalSpeed => rb.velocity.y;

    // Multiplicateur de vitesse imposé par le jeu (brume du Couvre Feu).
    public float SpeedFactor { get; set; } = 1f;
    // V0.7.11 (7.14) : maître du joueur soumis (laisse de 5 m), null sinon.
    public Vector3? Tether { get; set; }
    public float TetherLength = 5f;
    // Aura blanche du Roi : impossible de courir.
    public bool RunBlocked { get; set; }
    // Chaîne du Roi : vitesse horizontale imposée (le personnage est traîné), null sinon.
    public Vector3? Pull { get; set; }
    // Pont suspendu qui se balance (V0.6.9) : vitesse transmise au personnage posé dessus, renouvelée à chaque image.
    Vector3 carry;
    int carryFrame = -10;
    public void Carry(Vector3 velocity)
    {
        carry = velocity;
        carryFrame = Time.frameCount;
    }

    public AnimState CurrentAnimState => avatar != null ? avatar.State : AnimState.Idle;
    // Saut : action bruyante (annoncée à l'hôte).
    public event System.Action Jumped;
    public bool Sneaking => gait == Gait.Sneak;
    // Capsule raccourcie (marche discrète).
    public bool Crouched { get; private set; }
    CharacterLibrary library;
    CharacterLibrary Library => library != null ? library : (library = GetComponent<CharacterLibrary>());

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        avatar = GetComponent<CharacterAvatar>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Physics.gravity = new Vector3(0f, GameRules.Gravity, 0f);
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    bool CanControl => !InputLocked && (Status == null || !Status.Dead);

    void Update()
    {
        float v = 0f, h = 0f;
        bool runHeld = false, sneakHeld = false;
        if (CanControl && !Immobilized)
        {
            // Touches modifiables dans le menu pause (Controls) ; par défaut Z/W, Q (selon le clavier), S, D, Shift et C.
            if (Controls.Held(GameAction.Forward)) v += 1f;
            if (Controls.Held(GameAction.Back)) v -= 1f;
            if (Controls.Held(GameAction.Right)) h += 1f;
            if (Controls.Held(GameAction.Left)) h -= 1f;
            runHeld = Controls.Held(GameAction.Run) && !RunBlocked;
            // V0.4.1 : la marche discrète passe sur la touche C (Ctrl + touche est réservé par les navigateurs).
            sneakHeld = Controls.Held(GameAction.Sneak);
        }
        // Marche automatique (approche d'un monticule) : en courant.
        if (WalkTarget.HasValue) runHeld = !RunBlocked;

        // Course et marche discrète sont exclusives : la première touche enfoncée fait foi.
        // On ne se relève que s'il y a la place au-dessus de la tête.
        if (gait == Gait.Run && !runHeld) gait = Gait.Normal;
        if (gait == Gait.Sneak && !sneakHeld && CanStandUp()) gait = Gait.Normal;
        if (gait == Gait.Normal)
        {
            if (runHeld) gait = Gait.Run;
            else if (sneakHeld) gait = Gait.Sneak;
        }
        if (Crouched != (gait == Gait.Sneak))
        {
            Crouched = gait == Gait.Sneak;
            if (Library != null) CharacterAvatar.SetCrouched(col, Library, Crouched);
        }

        Vector3 forward = Vector3.forward, right = Vector3.right;
        if (cameraTransform != null)
        {
            forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
        }
        inputDir = Vector3.ClampMagnitude(forward * v + right * h, 1f);
        if (WalkTarget.HasValue)
        {
            Vector3 to = WalkTarget.Value - transform.position;
            to.y = 0f;
            // Ralenti au dernier pas pour s'arrêter pile sur le point.
            inputDir = Vector3.ClampMagnitude(to / Mathf.Max(0.01f, CurrentSpeed() * Time.fixedDeltaTime), 1f);
        }

        // Danses : I, O, P par défaut (l'IA a choisi les danses 2 et 3) ; un déplacement ou un saut y met fin.
        if (CanControl && !Immobilized)
        {
            if (Controls.Down(GameAction.Dance1)) chosenDance = 1;
            else if (Controls.Down(GameAction.Dance2)) chosenDance = 2;
            else if (Controls.Down(GameAction.Dance3)) chosenDance = 3;
        }
        bool jumpPressed = CanControl && Controls.Down(GameAction.Jump);
        WantsToMove = v != 0f || h != 0f || jumpPressed;
        if (WantsToMove || !CanControl) chosenDance = 0;

        grounded = IsGrounded();
        TrackFall();
        if (jumpPressed && !Immobilized && grounded && airborneLock <= 0f)
        {
            jumpRequested = true;
            // Juste après l'impulsion, le sol est encore détecté : on reste en état "saut".
            airborneLock = 0.2f;
            LastJumpTime = Time.time;
            Jumped?.Invoke();
        }
        airborneLock -= Time.deltaTime;
        // V0.7.16 (Note 02) : en montant ou en descendant un escalier (colimaçons du Blockhaus et des Tours du Château), le corps quitte
        // le sol d'une marche à l'autre : tant qu'il n'a ni sauté ni été projeté et qu'un sol est tout proche dessous, il garde
        // l'animation de déplacement (marche) au lieu de celle du saut.
        if (airborneLock > 0f) leftGroundOnPurpose = true;
        else if (grounded) leftGroundOnPurpose = false;
        bool animGround = airborneLock <= 0f && (grounded || !leftGroundOnPurpose && !rb.isKinematic && GroundJustBelow());

        // Note 14 du chapitre 3.2 (V0.6.14) : accroupi sans bouger pendant 0,8 s, le personnage s'assoit par terre. Il se
        // relève dès qu'il se déplace, saute, danse ou que la touche "s'accroupir" est relâchée. Il peut aboyer assis.
        bool still = gait == Gait.Sneak && sneakHeld && grounded && airborneLock <= 0f && inputDir.sqrMagnitude < 0.01f
                     && !WantsToMove && chosenDance == 0 && !Dancing && !Digging && !Immobilized && CanControl && !rb.isKinematic;
        crouchStill = still ? crouchStill + Time.deltaTime : 0f;
        SeatedOnFloor = crouchStill >= GameRules.SitOnFloorDelay;
        if (avatar != null) avatar.SetSeated(SeatedOnFloor);

        if (avatar != null && (Status == null || !Status.Dead))
            avatar.SetState(ComputeAnimState(animGround));
    }

    bool leftGroundOnPurpose;
    const float StairGroundTolerance = 0.6f;

    // Un sol (pas un mur) à moins de StairGroundTolerance sous les pieds.
    bool GroundJustBelow()
    {
        float r = col.radius * 0.85f;
        return Physics.SphereCast(transform.position, r, Vector3.down, out RaycastHit info, HalfHeight - r + StairGroundTolerance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && info.normal.y > 0.5f;
    }

    float crouchStill;
    // Assis par terre (Note 14) : l'état est transmis aux autres joueurs avec la position (NetworkGame.FlagSeated).
    public static bool SeatedOnFloor { get; private set; }

    // Hauteur tombée depuis le point le plus haut du saut ou de la chute, annoncée à l'atterrissage (V0.6.7).
    public event System.Action<float> Landed;
    bool airborne;
    float fallPeak;

    void TrackFall()
    {
        float y = transform.position.y;
        if (rb.isKinematic)
        {
            airborne = false;
            return;
        }
        if (!grounded)
        {
            fallPeak = airborne ? Mathf.Max(fallPeak, y) : y;
            airborne = true;
        }
        else if (airborne)
        {
            airborne = false;
            Landed?.Invoke(fallPeak - y);
        }
    }

    float CurrentSpeed()
    {
        int items = Status != null ? Status.ItemCount : 0;
        switch (gait)
        {
            case Gait.Run: return moveSpeed * GameRules.RunMultiplier(items) * SpeedFactor;
            case Gait.Sneak: return moveSpeed * GameRules.SneakMultiplier * SpeedFactor;
            default: return moveSpeed * SpeedFactor;
        }
    }

    void FixedUpdate()
    {
        if (rb.isKinematic) return;
        Vector3 move = inputDir * CurrentSpeed();

        // En marche discrète, impossible de tomber d'une surface en hauteur.
        if (gait == Gait.Sneak && grounded && move.sqrMagnitude > 0f)
        {
            if (!HasGroundAhead(new Vector3(move.x, 0f, 0f))) move.x = 0f;
            if (!HasGroundAhead(new Vector3(0f, 0f, move.z))) move.z = 0f;
        }

        if (Pull.HasValue) move = Pull.Value;
        else if (knockTimer > 0f)
        {
            knockTimer -= Time.fixedDeltaTime;
            move = knockVelocity * Mathf.Clamp01(knockTimer / KnockDuration);
            // V0.7.32 : projection violente (Cloche de Combat) : jamais à travers un mur, même à grande vitesse ; il glisse le long.
            for (int k = 0; k < 2; k++)
            {
                float step = move.magnitude * Time.fixedDeltaTime;
                if (step < 0.1f || !rb.SweepTest(move.normalized, out RaycastHit wall, step + 0.05f, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(wall.normal.y) > 0.6f) break;
                Vector3 n = new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
                float into = Vector3.Dot(move, n);
                if (into < 0f) move -= n * into;
                else { move = Vector3.zero; break; }
                if (k == 1 && rb.SweepTest(move.normalized, out _, move.magnitude * Time.fixedDeltaTime, QueryTriggerInteraction.Ignore)) move = Vector3.zero;
            }
            knockVelocity = move / Mathf.Max(0.05f, Mathf.Clamp01(knockTimer / KnockDuration));
        }

        if (grounded && !Pull.HasValue && Time.frameCount - carryFrame <= 1) move += carry;

        // V0.7.11 (7.14) : tenu en laisse, le joueur soumis ne s'éloigne pas à plus de 5 m de son maître : il est traîné derrière lui.
        if (Tether.HasValue)
        {
            Vector3 d = rb.position - Tether.Value;
            d.y = 0f;
            float over = d.magnitude - TetherLength;
            if (over > 0f)
            {
                Vector3 outward = d.normalized;
                float away = Vector3.Dot(move, outward);
                if (away > 0f) move -= outward * away;
                move -= outward * Mathf.Min(over * 8f, 25f);
            }
        }

        Vector3 vel = rb.velocity;
        vel.x = move.x;
        vel.z = move.z;
        if (jumpRequested)
        {
            vel.y = jumpForce / GameRules.JumpTimeScale;
            jumpRequested = false;
        }
        else if (grounded && airborneLock <= 0f && groundNormal.y > 0.5f && groundNormal.y < 0.995f && vel.y <= 0.5f)
        {
            // Rampes et escaliers : on suit la pente sans glisser à l'arrêt.
            vel = Vector3.ProjectOnPlane(move, groundNormal);
        }
        else if (!grounded || airborneLock > 0f)
        {
            // Saut moins planant : en l'air, la gravité du personnage est augmentée (encore plus en descente).
            vel.y += GameRules.Gravity * (GameRules.AirGravityMultiplier(vel.y < 0f) - 1f) * Time.fixedDeltaTime;
        }
        rb.velocity = vel;

        // Le personnage s'oriente dans la direction du mouvement.
        // À la première personne, le corps suit le regard (les autres joueurs voient où l'on regarde).
        if (OrbitCamera.FirstPerson)
            rb.MoveRotation(Quaternion.Euler(0f, OrbitCamera.Yaw, 0f));
        else if (inputDir.sqrMagnitude > 0.01f)
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(inputDir), 15f * Time.fixedDeltaTime));
        else if (FaceYaw.HasValue)
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.Euler(0f, FaceYaw.Value, 0f), 15f * Time.fixedDeltaTime));
    }

    AnimState ComputeAnimState(bool onGround)
    {
        if (Digging) return AnimState.Dig;
        if (!onGround) return AnimState.Jump;
        if (inputDir.sqrMagnitude < 0.01f)
            return chosenDance > 0 ? Dances[chosenDance - 1] : Dancing ? AnimState.Dance : gait == Gait.Sneak ? AnimState.SneakIdle : AnimState.Idle;
        switch (gait)
        {
            case Gait.Run: return AnimState.Run;
            case Gait.Sneak: return AnimState.Sneak;
            default: return AnimState.Walk;
        }
    }

    // Du centre du personnage (pivot fixe) jusqu'à ses pieds, accroupi ou non.
    float HalfHeight => col.height * 0.5f - col.center.y;

    bool CanStandUp()
    {
        if (Library == null || col.height >= Library.height - 0.001f) return true;
        float r = col.radius * 0.95f;
        Vector3 top = transform.position + col.center + Vector3.up * (col.height * 0.5f - col.radius);
        return !Physics.SphereCast(top, r, Vector3.up, out _, Library.height - col.height,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Sphère sous le personnage : les murs ne comptent pas comme sol (pas de saut le long des murs).
    bool IsGrounded()
    {
        float r = col.radius * 0.85f;
        bool hit = Physics.SphereCast(transform.position, r, Vector3.down, out RaycastHit info, HalfHeight - r + 0.08f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        groundNormal = hit ? info.normal : Vector3.up;
        return hit;
    }

    bool HasGroundAhead(Vector3 move)
    {
        Vector3 probe = rb.position + move.normalized * (col.radius + 0.15f);
        return Physics.Raycast(probe, Vector3.down, HalfHeight + 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Téléporte le personnage (apparition, réanimation).
    public void Teleport(Vector3 position, float yaw)
    {
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        rb.position = position;
        rb.rotation = transform.rotation;
        // La chute éventuelle se compte depuis le point d'arrivée.
        airborne = true;
        fallPeak = position.y;
        if (!rb.isKinematic) rb.velocity = Vector3.zero;
    }

    // Trampoline (V0.4.7) : projeté vers le haut à cette vitesse ; un plafond l'arrête comme un saut normal.
    public void Launch(float upSpeed)
    {
        if (rb.isKinematic) return;
        jumpRequested = false;
        Vector3 v = rb.velocity;
        v.y = upSpeed;
        rb.velocity = v;
        airborneLock = 0.3f;
        chosenDance = 0;
        if (avatar != null && (Status == null || !Status.Dead)) avatar.SetState(AnimState.Jump, true);
    }

    // Repousse le personnage dans la direction 'away' (horizontale), avec un petit bond.
    public void Knockback(Vector3 away, float speed)
    {
        if (rb.isKinematic) return;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) away = -transform.forward;
        knockVelocity = away.normalized * speed;
        knockTimer = KnockDuration;
        // Petit bond de même hauteur qu'avant malgré la gravité renforcée en l'air.
        rb.velocity = knockVelocity + Vector3.up * (4f / GameRules.JumpTimeScale);
        airborneLock = 0.25f;
    }

    public void SetFrozen(bool frozen)
    {
        // V0.7.8 (chapitre 17, Note 01) : figé, le personnage est déplacé à la main (boule du Téléporteur, à 70 m/s). Avec
        // l'interpolation du corps physique, Unity ramenait à chaque image le personnage entre ses deux dernières positions
        // physiques (jusqu'à 1,4 m en arrière) : la boule et la caméra avançaient par à-coups. Pas d'interpolation tant qu'il
        // est figé.
        rb.interpolation = frozen ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        rb.isKinematic = frozen;
        col.enabled = !frozen;
        jumpRequested = false;
        if (!frozen) rb.velocity = Vector3.zero;
    }
}
