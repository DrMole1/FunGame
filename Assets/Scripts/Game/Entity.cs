using System.Collections.Generic;
using UnityEngine;

// Identifiants du GDD (chapitre 8) ; le Laser (ID 1) est un piège du décor, pas une entité mobile. V0.6.14 : L'Araignée est
// supprimée, les ID suivants sont décalés d'un cran. V0.7.29 : le Pion Dominateur (ID 12) et le Pion Nerveux (ID 13) sont des
// variantes du Pion (Pion.Breed), de même type réseau : un Pion peut devenir Dominateur en cours de partie.
public enum EntityKind : byte { Reine = 2, Tour = 3, Pion = 4, Cloche = 5, Fou = 6, Roi = 7, Cavalier = 8, Reveil = 9, TeteDeCloche = 10,
    // V0.7.32 (8.16 à 8.19) : Cloches Améliorées.
    ClocheAilee = 16, ClocheRessort = 17, ClocheAlerte = 18, ClocheCombat = 19,
    // V0.8.3 (8.20) : Baba Yaga, Sanction de la Lumière Rouge.
    BabaYaga = 20 }

// Ce que les entités demandent au jeu (implémenté par GameSession, chez l'hôte).
public interface IEntityHost
{
    // Le coup porte : dégâts et recul chez le joueur visé.
    void Hit(Entity entity, string targetId, int damage, float knockback);
    // Le joueur visé ne peut plus bouger pendant 'seconds'.
    void Immobilize(Entity entity, string targetId, float seconds);
    // V0.9.2 : la caméra du joueur visé se tourne vers l'entité pendant 'seconds', sans qu'il puisse la contrôler (Pion Nerveux).
    // 'untilAimed' : rendue plus tôt, dès qu'elle pointe vers l'entité.
    void LockLook(Entity entity, string targetId, float seconds, bool untilAimed = false);
    // Son d'alerte joué uniquement chez ce joueur (La Tour l'a repéré).
    void Alert(Entity entity, string targetId);
    // Le Pion vole un objet ramassable au joueur touché ; 'done' reçoit l'objet (None : rien à voler).
    void Steal(Entity entity, string targetId, System.Action<ItemType> done);
    // Le Pion dépose l'objet volé au sol.
    void DropStolen(Entity entity, ItemType type, Vector3 position);
    // V0.6.14 : le Pion ramasse un objet posé au sol (appareil 'deviceId') ; None s'il n'y est plus.
    ItemType TakeDevice(Entity entity, int deviceId);
    // Le Fou échange sa position avec celle du joueur visé : celui-ci est transporté en 'position' (au sol).
    void Swap(Entity entity, string targetId, Vector3 position);
    // Le Roi a accroché (on) ou lâché (off) le joueur avec sa chaîne.
    void Chain(Entity entity, string targetId, bool on);
    // V0.7.29 (8.12) : le Pion Dominateur passe (on) un collier au joueur, dont il devient le maître, ou le brise (off) ; faux si
    // le joueur porte déjà un collier.
    bool Leash(Entity entity, string targetId, bool on);
    // Balises posées dans le labyrinthe (Le Roi s'y dirige).
    IEnumerable<Vector3> BeaconPositions();
    // Secondes depuis la dernière action bruyante du joueur (aboiement, saut, objet ramassé ou posé).
    float NoiseAge(string playerId);
    // Le Réveil (ou La Cloche, V0.6) explose : dégâts et recul aux joueurs dans le rayon (Hub compris) ; objets au sol détruits
    // (hors Hub ; V0.7.10 : pour La Cloche aussi).
    void Explode(Entity entity, Vector3 center, float radius, int damage, float knockback, bool destroyObjects = true);
    // V0.7.32 (8.18) : la Cloche d'Alerte attire vers elle les Cauchemars de sa zone à moins de 'range' mètres.
    void LureNightmares(Entity entity, float range, float seconds);
    // V0.7.32 (8.19) : projeté par la Cloche de Combat, ce joueur brise les Balises qu'il heurte.
    void Hurled(string targetId);
    // V0.8.4 (8.20) : Balise posée hors Hub (ni Canon ni autre objet) la plus proche de 'around', à moins de 'range' mètres.
    bool NearestBeacon(Vector3 around, float range, out int id, out Vector3 position);
    // V0.8.5 (8.20) : le Couvre-Feu est en cours (Baba Yaga s'enfuit et n'apparaît plus).
    bool CurfewActive { get; }
}

// Entité mobile : l'hôte simule (Simulate) et envoie position, état, cible, compteur d'événements et données propres
// (Extra) ; les autres clients rejouent la position en douceur (NetSmoother) et réagissent aux changements d'état
// et d'événements (sons, animations), comme l'hôte.
public abstract class Entity : MonoBehaviour, IKillFace
{
    public static IEntityHost Host;
    // V0.7.25 : entités présentes chez ce joueur (horloges du Blockhaus qui s'affolent à l'approche d'un Cauchemar).
    public static readonly List<Entity> Live = new List<Entity>();
    protected void OnEnable() => Live.Add(this);
    protected void OnDisable() => Live.Remove(this);

    const float WaypointReach = 0.12f; // points de la grille tous les 0,5 m : on ne coupe pas les angles

    public int Id { get; private set; }
    public abstract EntityKind Kind { get; }
    public abstract string DisplayName { get; }
    public string TargetId { get; protected set; } = "";
    public byte NetState => state;
    // Compteur d'événements ponctuels (cri, scintillement...) : chaque incrément est joué une fois chez tous.
    public int Pulse { get; protected set; }
    // Hauteur du regard des joueurs qui la fixent (La Reine, La Cloche).
    public virtual float ChestHeight => 1f;
    // Type Cauchemar : le personnage tué voit la caméra plonger sur son visage (KillCam). EyesLocal : yeux, dans le repère de l'entité.
    public virtual bool Nightmare => false;
    public virtual Vector3 EyesLocal => new Vector3(0f, ChestHeight + 0.6f, 0.2f);

    // ================= Visage (KillCam) =================
    // Centre du visage depuis l'os de la tête (m, repère de l'entité dans la pose de liaison : droite, haut, avant) et sa hauteur.
    protected virtual Vector3 FaceOffset => new Vector3(0f, 0.2f, 0.2f);
    protected virtual float FaceHeight => 0.7f;
    public virtual float FaceLight => 1f;
    public Transform FaceHead => faceBone;
    public virtual float FaceZoom => 1f;
    public virtual float FaceRoll => 0f;
    public virtual bool FilmsExecution => false;
    // Ce que la caméra suit ; par défaut, l'os de la tête.
    protected virtual Transform FaceBone => animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
    Transform faceBone;
    Vector3 faceCenter, faceForward, faceUp;
    // Haut de la tête, à cette image (les axes de l'os sont quelconques).
    protected Vector3 FaceUp => faceBone != null ? faceBone.TransformDirection(faceUp) : transform.up;
    // Ce joueur est sa victime et la caméra filme son visage (les autres joueurs n'en savent rien).
    protected bool Filmed { get; private set; }
    AnimatorCullingMode cullingBefore;

    // Modèle encore dans sa pose de liaison : le visage y regarde droit devant.
    void ReadFace()
    {
        faceBone = FaceBone;
        if (faceBone == null) return;
        faceCenter = faceBone.InverseTransformPoint(faceBone.position + transform.TransformDirection(FaceOffset));
        faceForward = faceBone.InverseTransformDirection(transform.forward);
        faceUp = faceBone.InverseTransformDirection(transform.up);
    }

    public Transform FaceRoot => this != null ? transform : null;

    public void GetFace(out Vector3 center, out Vector3 forward, out float height)
    {
        height = FaceHeight;
        center = faceBone != null ? faceBone.TransformPoint(faceCenter) : transform.TransformPoint(EyesLocal);
        forward = faceBone != null ? faceBone.TransformDirection(faceForward) : transform.forward;
    }

    public void SetFilmed(bool on)
    {
        if (Filmed == on) return;
        Filmed = on;
        if (animator != null)
        {
            // Ses os sont à jour dès la première image, même si le joueur lui tournait le dos.
            if (on) cullingBefore = animator.cullingMode;
            animator.cullingMode = on ? AnimatorCullingMode.AlwaysAnimate : cullingBefore;
        }
        OnFilmed(on);
    }

    protected virtual void OnFilmed(bool on) { }

    // Agrandissement du modèle (La Reine, La Tour, Le Roi, Le Cavalier : +25 %).
    protected virtual float ModelScale => 1f;

    // ================= Collisions entre entités (V0.7.28) =================
    // Aucune entité ne peut occuper la place d'une autre : deux entités au même niveau dont les corps (cercles de rayon
    // BodyRadius au sol) se chevauchent s'écartent l'une de l'autre, chacune de la moitié du chevauchement à son tour de
    // simulation (hôte), jamais à travers un mur. Au même endroit exact, elles s'écartent selon leur numéro.
    public virtual float BodyRadius => 0.35f * ModelScale;

    public void KeepApart(IReadOnlyList<Entity> others)
    {
        Vector3 push = Vector3.zero;
        foreach (var e in others)
        {
            if (e == null || e == this || !e.isActiveAndEnabled) continue;
            if (Mathf.Abs(e.transform.position.y - transform.position.y) > 1f) continue;
            Vector3 d = Horizontal(transform.position - e.transform.position);
            float gap = BodyRadius + e.BodyRadius;
            float dist = d.magnitude;
            if (dist >= gap) continue;
            Vector3 away = dist > 0.001f ? d / dist : Quaternion.Euler(0f, (Id * 137) % 360, 0f) * Vector3.forward;
            push += away * (gap - dist) * 0.5f;
        }
        if (push.sqrMagnitude < 1e-8f) return;
        Vector3 from = transform.position + Vector3.up * 0.3f;
        // Un peu plus loin que le pas, pour ne pas finir collé au mur.
        if (Physics.Linecast(from, from + push + push.normalized * 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        transform.position += push;
    }
    // L'entité a fini son rôle (Le Réveil a explosé) : l'hôte la retire de la partie.
    public bool Expired { get; protected set; }
    // Zone (1, 2, 3...) où elle est apparue (hôte) : ses entités disparaissent quand plus aucun joueur n'est à proximité.
    public int Zone { get; set; }

    protected byte state;
    protected MazeNav nav;
    protected System.Random rnd;
    protected readonly List<int> path = new List<int>();
    protected int pathIndex;
    protected float repathTimer;
    public float Speed { get; protected set; }

    // Affichage.
    protected Animator animator;
    protected float visualSpeed;
    Vector3 velocity;                     // vitesse horizontale lissée, mesurée à l'affichage (hôte et clients)
    const float RecedingSpeed = 0.3f;     // m/s : en deçà, elle est considérée comme immobile ou passant à côté
    NetSmoother smoother = new NetSmoother();
    bool hasNet;
    Vector3 lastPos;
    byte shownState;
    int shownPulse;
    string animState = "";

    public static T Create<T>(Transform parent, int id, Vector3 pos, float yaw, MazeNav nav) where T : Entity
    {
        var go = new GameObject(typeof(T).Name + " " + id);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var e = go.AddComponent<T>();
        e.Id = id;
        e.nav = nav;
        e.rnd = new System.Random(id * 7919 + 13 + (int)e.Kind * 104729);
        e.lastPos = pos;
        e.BuildVisual();
        var model = go.transform.Find("Modele");
        if (model != null) model.localScale *= e.ModelScale;
        e.ReadFace();
        AddGlow(go);
        e.Init();
        return e;
    }

    // Légère lueur propre (de la couleur de la texture) : les entités se devinent dans l'obscurité du labyrinthe.
    // Les matériaux déjà lumineux (yeux, auras) ou transparents gardent leur rendu.
    const float GlowLevel = 0.07f;
    // V0.7.33 : une seule copie lumineuse par matériau d'origine, partagée par toutes les entités (avant, chaque entité créée
    // gardait ses propres copies, jamais détruites).
    static readonly Dictionary<Material, Material> glowMaterials = new Dictionary<Material, Material>();

    static void AddGlow(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || !m.HasProperty("_EmissionColor") || m.IsKeywordEnabled("_EMISSION") || m.renderQueue > 2500) continue;
                if (!glowMaterials.TryGetValue(m, out var glow) || glow == null)
                {
                    glow = new Material(m) { name = m.name + " (lueur)" };
                    glow.EnableKeyword("_EMISSION");
                    glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (glow.HasProperty("_EmissionMap") && glow.mainTexture != null) glow.SetTexture("_EmissionMap", glow.mainTexture);
                    Color c = glow.HasProperty("_Color") ? glow.color : Color.white;
                    glow.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * GlowLevel);
                    glowMaterials[m] = glow;
                }
                mats[i] = glow;
                changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    // V0.7.11 : repoussée (onde de choc du Mégaphone, Super Balle lancée) : glisse sur la grille de navigation dans la direction
    // donnée, sans jamais quitter le sol praticable, puis reprend son chemin (hôte).
    protected Vector3 shove;

    public void Shove(Vector3 velocity)
    {
        velocity.y = 0f;
        shove = velocity;
        path.Clear();
        repathTimer = 0f;
    }

    public virtual void ApplyShove(float dt)
    {
        if (shove.sqrMagnitude < 0.04f || nav == null) { shove = Vector3.zero; return; }
        Vector3 next = transform.position + shove * dt;
        int node = nav.NodeAt(next);
        if (node >= 0)
        {
            Vector3 p = nav.Position(node);
            if (Mathf.Abs(p.y - transform.position.y) < 0.6f && new Vector2(p.x - next.x, p.z - next.z).magnitude < 0.6f)
                transform.position = new Vector3(next.x, p.y, next.z);
            else shove = Vector3.zero;
        }
        else shove = Vector3.zero;
        shove *= Mathf.Exp(-4f * dt);
    }

    // V0.6.13 : percutée par un boulet de canon (Cauchemar ou Sanction), elle vole en éclats, sans sang.
    public bool Shatter()
    {
        Transform model = transform.Find("Modele");
        GameObject source = model != null ? model.gameObject : gameObject;
        return Gibs.SpawnEntity(source, animator, transform.position + Vector3.up * ChestHeight * 0.6f);
    }

    protected abstract void BuildVisual();
    protected virtual void Init() { }
    public abstract void Simulate(float dt, IReadOnlyList<PlayerPresence> players);

    // Données propres à l'entité, sans ',' ';' ni '|'.
    public virtual string Extra => "";
    protected virtual void ApplyExtra(string extra) { }

    // Note 12 du chapitre 3.1 (V0.6.8), chez l'hôte : un joueur aboie à 15 m ou moins d'un Cauchemar. Il se retourne vers lui et le
    // prend en chasse, même s'il en chassait un autre, sauf s'il est occupé (voir chaque entité).
    public void HearBark(PlayerPresence barker)
    {
        if (!Nightmare || !Valid(barker) || barker.PlayerId == TargetId && IsHunting) return;
        if ((barker.Position - transform.position).sqrMagnitude > GameRules.BarkTauntRange * GameRules.BarkTauntRange || !CanBeTaunted) return;
        Vector3 d = Horizontal(barker.Position - transform.position);
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        OnTaunted(barker);
    }

    // V0.8.9 (8, Note 04), hôte : sa proie a quitté la partie (déconnectée) : l'entité repasse en recherche ; une Sanction s'en va et
    // disparaît (chaque entité le précise). Par défaut : plus de proie (elle en cherchera une autre).
    public virtual void PreyGone()
    {
        TargetId = "";
        ClearPath();
    }

    // Ce joueur est sa proie (hôte et clients : état et cible sont synchronisés) : du moment où un Cauchemar le prend en chasse
    // jusqu'à son retour en recherche, attaque comprise.
    public bool Hunts(string playerId) => Nightmare && !string.IsNullOrEmpty(playerId) && TargetId == playerId && HuntingState;
    protected virtual bool HuntingState => true;

    // Déjà en chasse (un aboiement de sa proie ne relance rien) ; capable de changer de proie ; mise en chasse.
    protected virtual bool IsHunting => false;
    protected virtual bool CanBeTaunted => false;
    protected virtual void OnTaunted(PlayerPresence barker) { }

    // ================= Réseau et affichage =================

    public void SetNetState(double time, Vector3 pos, float yaw, byte netState, string target, int pulse, string extra)
    {
        smoother.Push(time, pos, yaw);
        state = netState;
        TargetId = target;
        Pulse = pulse;
        // V0.7.33 : null : champ absent du message (inchangé depuis le dernier envoi).
        if (extra != null) ApplyExtra(extra);
        if (!hasNet)
        {
            hasNet = true;
            shownState = netState;
            shownPulse = pulse;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }
    }

    // V0.7.33 (clients) : entité cachée puis réaffichée (sortie puis retour dans la zone du joueur) : elle reprend à sa
    // nouvelle place sans glisser depuis l'ancienne, et relance son animation (l'Animator est remis à zéro en la cachant).
    public void ResetNet()
    {
        smoother = new NetSmoother();
        hasNet = false;
        animState = "";
    }

    // Chez tous (hôte compris) : sons et animations selon l'état affiché.
    public void Present(bool isHost, float dt)
    {
        if (!isHost && hasNet)
        {
            smoother.Sample(out Vector3 pos, out float yaw);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }
        if (isHost || hasNet)
        {
            if (state != shownState) OnStateChanged(shownState, state);
            shownState = state;
            if (Pulse != shownPulse) OnPulse();
            shownPulse = Pulse;
        }
        Vector3 step = Horizontal(transform.position - lastPos) / Mathf.Max(dt, 0.0001f);
        lastPos = transform.position;
        float smoothing = 1f - Mathf.Exp(-6f * dt);
        visualSpeed = Mathf.Lerp(visualSpeed, step.magnitude, smoothing);
        velocity = Vector3.Lerp(velocity, step, smoothing);
        // Vitesse de rotation (°/s, positive vers la droite), pour reconnaître un demi-tour sur place chez tous.
        float heading = transform.eulerAngles.y;
        if (!yawSeen) { lastYaw = heading; yawSeen = true; }
        float rate = Mathf.DeltaAngle(lastYaw, heading) / Mathf.Max(dt, 0.0001f);
        lastYaw = heading;
        visualYawRate = Mathf.Lerp(visualYawRate, rate, 1f - Mathf.Exp(-22f * dt));
        Animate(dt);
    }

    // ================= Se retourner (V0.7.28, entités Cauchemar) =================
    // Un Cauchemar qui repère un joueur loin de son regard (dans son dos, trop près, ou qui aboie) ne fait plus volte-face
    // d'un coup : il s'arrête et pivote en douceur (0,45 à 0,8 s selon l'angle, accéléré au milieu), puis reprend son action.
    // Chez tous, ce pivot sur place est reconnu à la vitesse de rotation et accompagné de l'animation Meshy "Alert Quick
    // Turn" (états "TurnR" / "TurnL" de l'Animator, le second en miroir ; FunGame/Installer le demi-tour des Cauchemars).
    public const float TurnMinAngle = 60f, TurnMinTime = 0.45f, TurnMaxTime = 0.8f;
    const float TurnShowRate = 60f, TurnKeepRate = 50f, TurnAnimSpeed = 1.3f;
    float turnTime = -1f, turnDuration, turnFrom, turnDelta;
    float lastYaw;
    bool yawSeen;
    protected float visualYawRate;
    protected bool turnShown;

    protected bool IsTurning => turnTime >= 0f;

    // Hôte : pivote vers 'toward' si le point est à plus de 60° de son regard.
    protected void BeginTurn(Vector3 toward)
    {
        Vector3 d = Horizontal(toward - transform.position);
        if (d.sqrMagnitude < 0.0001f) return;
        float delta = Mathf.DeltaAngle(transform.eulerAngles.y, Quaternion.LookRotation(d).eulerAngles.y);
        if (Mathf.Abs(delta) < TurnMinAngle) return;
        turnFrom = transform.eulerAngles.y;
        turnDelta = delta;
        turnDuration = Mathf.Lerp(TurnMinTime, TurnMaxTime, Mathf.InverseLerp(TurnMinAngle, 180f, Mathf.Abs(delta)));
        turnTime = 0f;
        Speed = 0f;
        ClearPath();
    }

    // Hôte, en tête de Simulate : vrai tant qu'il pivote (le reste de sa simulation attend). 'paused' : il reste figé.
    protected bool Turning(float dt, bool paused = false)
    {
        if (turnTime < 0f) return false;
        Speed = 0f;
        if (paused) return true;
        turnTime += dt;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turnTime / turnDuration));
        transform.rotation = Quaternion.Euler(0f, turnFrom + turnDelta * k, 0f);
        if (turnTime >= turnDuration) turnTime = -1f;
        return true;
    }

    // Affichage : joue l'animation de demi-tour pendant un pivot sur place ; faux sinon (l'entité choisit son animation).
    protected bool ShowTurn()
    {
        if (animator == null) return turnShown = false;
        float rate = Mathf.Abs(visualYawRate);
        bool turning = turnShown ? rate > TurnKeepRate && visualSpeed < 0.8f : rate > TurnShowRate && visualSpeed < 0.5f;
        if (!turning) return turnShown = false;
        string wanted = visualYawRate > 0f ? "TurnR" : "TurnL";
        if (!animator.HasState(0, Animator.StringToHash(wanted))) return turnShown = false;
        PlayAnim(wanted, turnShown ? 0.2f : 0.1f);
        animator.speed = TurnAnimSpeed;
        return turnShown = true;
    }

    // L'entité s'éloigne de ce point par son propre déplacement (celui du joueur ne compte pas).
    public bool MovingAwayFrom(Vector3 point) =>
        Vector3.Dot(velocity, Horizontal(transform.position - point).normalized) > RecedingSpeed;

    protected virtual void OnStateChanged(byte previous, byte next) { }
    protected virtual void OnPulse() { }
    protected virtual void Animate(float dt) { }

    // Son joué quand l'entité tue un joueur (GDD 12), ou null.
    public virtual string KillSound => null;
    // Son joué quand l'entité blesse un joueur sans le tuer (GDD 12, V0.4.9), ou null ; il sert aussi quand elle
    // tue, si elle n'a pas de son de mise à mort.
    public virtual string HurtSound => null;
    // GDD 12 (V0.5.2, colonne "Attribut") : sons de dégâts et de mise à mort entendus par tous les joueurs, spatialisés
    // (L'Araignée) ; sinon, seulement par le joueur touché.
    public virtual bool SoundsShared => false;

    // GDD 12 (V0.5.2) : sons "Client uniquement", joués seulement chez le joueur visé par l'entité.
    protected bool TargetIsLocal =>
        !string.IsNullOrEmpty(TargetId) && NetworkGame.Instance != null && TargetId == NetworkGame.Instance.MyId;

    public void PlayKillSound() => PlayAt(KillSound ?? HurtSound);

    public void PlayHurtSound() => PlayAt(HurtSound);

    void PlayAt(string clip)
    {
        if (clip != null) GameAudio.Play3D(clip, transform.position + Vector3.up * ChestHeight, 1f, 35f, 0f);
    }

    // Modèle Meshy animé (Resources/<art>) ; faux si absent.
    // ---------- Pieds au sol (Monstres V1) ----------
    string[] groundStates;
    float[] groundLifts;
    float groundLift = float.NaN;

    protected void UseGround(string[] states, float[] lifts)
    {
        if (states == null || lifts == null || states.Length == 0 || states.Length != lifts.Length) return;
        groundStates = states;
        groundLifts = lifts;
    }

    protected bool Grounded => groundStates != null;

    // Hauteur (m) à donner au modèle pour l'animation en cours ; elle glisse de l'une à l'autre pendant le fondu.
    protected float GroundLift(float dt)
    {
        if (groundStates == null) return 0f;
        int i = System.Array.IndexOf(groundStates, CurrentAnim);
        float goal = (i >= 0 ? groundLifts[i] : groundLifts[0]) * ModelScale;
        return groundLift = float.IsNaN(groundLift) ? goal : Mathf.MoveTowards(groundLift, goal, dt * 1.8f);
    }

    protected bool LoadCreature(string art)
    {
        var data = Resources.Load<CreatureArt>(art);
        if (data == null || data.model == null) return false;
        var model = Instantiate(data.model, transform);
        model.name = "Modele";
        model.transform.localPosition = Vector3.up * data.lift;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * data.scale;
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
        animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = data.controller;
        UseGround(data.groundStates, data.groundLifts);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        return true;
    }

    protected void PlayAnim(string wanted, float fade = 0.2f)
    {
        if (animator == null || wanted == animState) return;
        animState = wanted;
        animator.CrossFadeInFixedTime(wanted, fade);
    }

    protected string CurrentAnim => animState;

    // ================= Outils de simulation (hôte) =================

    protected static PlayerPresence Find(IReadOnlyList<PlayerPresence> players, string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var p in players) if (p.PlayerId == id) return p;
        return null;
    }

    // Personnage d'un joueur, chez tous (affichage).
    protected static PlayerPresence FindPresence(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var p in PlayerPresence.All) if (p.PlayerId == id) return p;
        return null;
    }

    // Cible possible : vivante, hors du Hub (endroit sûr) et hors d'un Canon ou de sa niche (une chasse en cours s'arrête).
    protected static bool Valid(PlayerPresence p) => p != null && p.Alive && p.isActiveAndEnabled && !p.InCannon && !p.Teleporting && !WorldBuilder.IsInHub(p.Position);

    // Pieds du personnage (sa position est le centre de sa capsule).
    protected static Vector3 Feet(PlayerPresence p) => p.Position + Vector3.down * 0.9f;

    protected static Vector3 Horizontal(Vector3 v) => new Vector3(v.x, 0f, v.z);

    protected float HorizontalDistance(PlayerPresence p) => Horizontal(p.Position - transform.position).magnitude;

    protected bool InReach(PlayerPresence p, float distance, float vertical = 1.7f)
    {
        Vector3 d = p.Position - transform.position;
        return Horizontal(d).magnitude < distance && Mathf.Abs(d.y - 0.9f) < vertical;
    }

    // Seuls les murs et le décor coupent la vue (les joueurs et les entités n'ont pas de collider bloquant).
    protected static bool ClearLine(Vector3 from, Vector3 to) =>
        !Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    // Voit le personnage : à portée (moitié moins en marche discrète, GDD 3.1), dans le champ de vision et sans mur.
    protected bool Sees(PlayerPresence p, float eyeHeight, float range, float fieldOfView, bool sneakHalves = true)
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = p.Position + Vector3.up * 0.4f;
        Vector3 d = target - eye;
        if (sneakHalves && p.Sneaking) range *= 0.5f;
        if (d.magnitude > range) return false;
        if (fieldOfView < 360f && Vector3.Angle(transform.forward, Horizontal(d)) > fieldOfView * 0.5f) return false;
        return ClearLine(eye, target);
    }

    protected void PlanPath(int goal, float delay, int maxExpansions = 20000)
    {
        repathTimer = delay;
        path.Clear();
        if (goal >= 0) path.AddRange(nav.Path(nav.NodeAt(transform.position), goal, maxExpansions));
        pathIndex = path.Count > 1 ? 1 : path.Count;
    }

    protected void ClearPath()
    {
        path.Clear();
        pathIndex = 0;
    }

    protected bool PathDone => pathIndex >= path.Count;

    protected void FollowPath(float dt)
    {
        if (pathIndex >= path.Count) return;
        Vector3 wp = nav.Position(path[pathIndex]);
        if (Horizontal(wp - transform.position).magnitude < WaypointReach)
        {
            pathIndex++;
            if (pathIndex >= path.Count) return;
            wp = nav.Position(path[pathIndex]);
        }
        MoveTowards(wp, dt);
    }

    // Poursuite d'un personnage sur la grille ; tout près et au même niveau, droit sur lui.
    protected void Pursue(PlayerPresence target, float dt)
    {
        Vector3 feet = Feet(target);
        repathTimer -= dt;
        if (repathTimer <= 0f)
            PlanPath(nav.NodeAt(feet), Mathf.Clamp(Horizontal(feet - transform.position).magnitude * 0.04f, 0.3f, 1.2f), 8000);
        if (pathIndex >= path.Count && Horizontal(feet - transform.position).magnitude < 1f && Mathf.Abs(feet.y - transform.position.y) < 0.4f)
            MoveTowards(new Vector3(feet.x, transform.position.y, feet.z), dt);
        else FollowPath(dt);
    }

    // V0.7.32 (8.18) : attirée vers une Cloche d'Alerte ; une entité qui se promène ('Wander') s'y rend, une chasse en cours continue.
    Vector3 lurePoint;
    float lureUntil = float.NegativeInfinity;
    bool Lured => Time.time < lureUntil;

    public void Lure(Vector3 point, float seconds)
    {
        if (!Lured && !IsHunting) ClearPath();
        lurePoint = point;
        lureUntil = Time.time + seconds;
    }

    // Promenade au hasard dans la zone de l'entité.
    protected void Wander(float dt, float minDistance = 10f, float maxDistance = 40f)
    {
        if (Lured && pathIndex >= path.Count && Horizontal(lurePoint - transform.position).magnitude > 4f) PlanPath(nav.NodeAt(lurePoint), 0f);
        if (pathIndex >= path.Count)
        {
            int node = nav.NodeAt(transform.position);
            int zone = node >= 0 ? nav.ZoneOfNode(node) : 0;
            PlanPath(nav.RandomNode(zone, rnd, transform.position, minDistance, maxDistance), 0f);
        }
        FollowPath(dt);
    }

    // Avance vers 'goal' (un point de la grille, ou le personnage au même niveau) ; la hauteur suit le segment,
    // donc les escaliers, sans jamais quitter le sol.
    protected void MoveTowards(Vector3 goal, float dt)
    {
        Vector3 d = Horizontal(goal - transform.position);
        float dist = d.magnitude;
        if (dist < 0.01f) return;
        float move = Mathf.Min(dist, Speed * dt);
        Vector3 p = transform.position + d / dist * move;
        p.y = Mathf.Lerp(transform.position.y, goal.y, move / dist);
        transform.position = p;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-8f * dt));
    }

    protected void Face(Vector3 point, float dt)
    {
        Vector3 d = Horizontal(point - transform.position);
        if (d.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-8f * dt));
    }

    protected float Range(float min, float max) => Mathf.Lerp(min, max, (float)rnd.NextDouble());

    // Point de la grille de sa zone, à 10-40 m par défaut, de préférence dans la direction donnée (demi-tour ou tout droit).
    protected int NodeAround(Vector3 direction, float minDistance = 10f, float maxDistance = 40f)
    {
        int here = nav.NodeAt(transform.position);
        int zone = here >= 0 ? nav.ZoneOfNode(here) : 0;
        int best = -1;
        for (int k = 0; k < 12; k++)
        {
            int node = nav.RandomNode(zone, rnd, transform.position, minDistance, maxDistance);
            if (node < 0) continue;
            best = node;
            if (Vector3.Dot(Horizontal(nav.Position(node) - transform.position), direction) > 0f) break;
        }
        return best;
    }

    // Pitch au hasard entre -1 et +1 demi-ton.
    protected static float RandomPitch() => Mathf.Pow(2f, Random.Range(-1f, 1f) / 12f);
}
