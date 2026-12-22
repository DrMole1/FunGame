using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Le Pion (entité ID 4, type Normal) : petite entité à grosse tête, plus petite qu'un joueur, qui marche à la vitesse
// d'un joueur. Les Pions apparaissent par groupes de 1 à 3 et vivent à 30 m au plus de leur point d'apparition.
// Un joueur qui entre dans cette zone est observé à 5 m (état "curieux") et suivi à distance ; au bout de 12 à 15 secondes,
// le Pion crie et court vers lui. Au contact : dégâts, recul, et vol d'un objet ramassable (le Canard), qu'il emporte
// sur sa tête pour le déposer plus loin dans sa zone. Ramasser un objet volé déclenche son attaque sur-le-champ.
// En état curieux, il lui arrive de sauter sur place (V0.4.6 ; animation locale, sans effet sur le jeu).
// V0.6.14 : un Canard (coloré ou non) ou une Peluche posé au sol à 5 m ou moins d'un Pion curieux : il court le prendre et
// part au loin avec, pour le déposer plus loin (GameSession.OfferToPions).
// V0.7.10 : une petite clef de jouet mécanique (Meshy, Resources/Art/ClefPion) tourne continuellement dans son dos.
// V0.7.28 (19, Note 01) : nouveau modèle Meshy (grosse tête blanche aux yeux ronds et aux dents apparentes, petit corps
// mécanique de la même couleur que le visage, pagne rouge), découpé en pièces (Resources/PionModele, PionSetup) pour garder
// les mêmes animations ; toutes les 4 à 6 secondes, il ouvre la mâchoire et la referme. La clef tourne toujours dans son dos.
// V0.7.29 (8.4, 8.12, 8.13) : à partir de la zone 3, un Pion par groupe au plus peut naître dans une variante améliorée (type
// "Pion Amélioré", même visuel, ne fuit pas au double aboiement) :
// - Pion Dominateur (ID 12, 0 de dégâts) : au lieu d'attaquer et de voler, il passe un collier au joueur touché (même mécanisme
//   que le Collier à Laisse, maître : ce Pion ; chaîne du Roi), court 7 s dans une direction en le traînant (5 m au plus), puis
//   collier et chaîne se brisent (sons de la chaîne du Roi) et il rentre en courant dans sa zone d'habitat. Un Pion qui vole un
//   Collier à Laisse le détruit et devient un Pion Dominateur.
// - Pion Nerveux (ID 13, 100 de dégâts) : au lieu de sa première attaque, et dès que sa cible change, il sort de sa poche un fusil à pompe plus grand que
//   lui, tenu dans la main gauche (Sortir_Gun), reste curieux 4 à 8 s, puis tire (Shotgun) si le joueur est à moins de 7 m, et range son arme (Sortir_Gun
//   plus grave). S'il sort de l'état curieux, il range son fusil.
// La variante, l'arme sortie et le nombre de tirs voyagent dans les données propres de l'entité (aucun nouveau message réseau).
// V0.7.30 : délai en état curieux de 6 s (Dominateur, Nerveux, Hypnotiseur) ou 10 s (Roi des Canards) ; le Pion Nerveux vise 3 à 5 s ;
// le Pion Dominateur traîne le joueur soumis 2 fois plus vite. Deux nouvelles variantes (10 % chacune) :
// - Pion Hypnotiseur (ID 14, 30 de dégâts) : au lieu d'attaquer, il sort une pendule d'hypnotiseur (Meshy, PendulePion) et la
//   balance (Metronome à chaque balancement). Chaque joueur qui la regarde à moins de 15 m voit sa caméra balancer à son rythme et
//   zoomer peu à peu (retour deux fois plus lent quand il détourne le regard ; GameSession.UpdateHypnosis). Regardée 7 s de suite :
//   il range la pendule et fonce sur ce joueur (dégâts, sans vol). Plus personne ne la regarde (2 s de grâce) : il la range et
//   part "en recherche" du joueur le plus proche dans sa zone d'habitat (pas celui qu'il vient d'attaquer), se place devant
//   lui, dans son champ de vision, et ressort la pendule.
// - Pion Roi des Canards (ID 15, 60 de dégâts) : couronne noire (Meshy, CouronnePion), sans pagne rouge, assis sur un canard coloré à 4 roulettes
//   de bois (Meshy, RouePion) qui tournent quand il roule (Pion_Roulette en boucle). Comportement d'un Pion. Le canard est un objet
//   interactif (RollingDuck) : le joueur qui le prend reçoit le Canard en Plastique Coloré de la zone ; le Roi, à pied, saute 3 fois
//   mâchoire ouverte (Pion_Ralliement) et 8 Pions apparaissent à 20 m du voleur, l'attaquent sans passer par l'état curieux et,
//   faute de l'avoir touché en 12 s, retournent dans la zone d'habitat du Roi. À pied, le Roi agit comme un Pion.
public class Pion : Entity
{
    public enum State : byte { Idle = 0, Approach = 1, Curious = 2, Rush = 3, Flee = 4, Rest = 5, Fetch = 6, Lead = 7, Return = 8, Hypnotize = 9, Seek = 10 }
    public enum Variant : byte { Normal = 0, Dominateur = 1, Nerveux = 2, Hypnotiseur = 3, RoiCanards = 4 }

    const float Height = 1.15f;
    const float TouchDistance = 0.75f;
    const float RushTimeout = 6f, RestDuration = 3f;

    public override EntityKind Kind => EntityKind.Pion;
    public override string DisplayName
    {
        get
        {
            switch (Breed)
            {
                case Variant.Dominateur: return "Le Pion Dominateur";
                case Variant.Nerveux: return "Le Pion Nerveux";
                case Variant.Hypnotiseur: return "Le Pion Hypnotiseur";
                case Variant.RoiCanards: return "Le Pion Roi des Canards";
                default: return "Le Pion";
            }
        }
    }

    // V0.7.30 : le Roi des Canards est sur son canard à roulettes tant qu'aucun joueur ne le lui a pris.
    bool dismounted;
    public bool Mounted => Breed == Variant.RoiCanards && !dismounted;
    // Pion Hypnotiseur : pendule sortie ; joueurs qui la regardent (depuis quand, hôte) ; dernier joueur attaqué.
    bool pendulumOut;
    public bool PendulumOut => pendulumOut;
    readonly Dictionary<string, float> lookers = new Dictionary<string, float>();
    float unwatched;
    string lastVictim = "";
    bool seekAfterRest;
    // Pions ralliés par le Roi des Canards : ils chassent le voleur jusqu'à cette heure (-1 : pas en ralliement).
    float rallyUntil = -1f;

    int AttackDamage => Breed == Variant.RoiCanards ? GameRules.RoiCanardsDamage : Breed == Variant.Hypnotiseur ? GameRules.HypnoDamage : GameRules.PionDamage;

    // V0.7.30 : délai en état curieux (le Roi des Canards à pied redevient un Pion ordinaire).
    float CuriousDelay()
    {
        switch (Breed)
        {
            case Variant.Dominateur: return GameRules.DominateurCuriousDelay;
            case Variant.Nerveux: return GameRules.NerveuxCuriousDelay;
            case Variant.Hypnotiseur: return GameRules.HypnoCuriousDelay;
            case Variant.RoiCanards when !dismounted: return GameRules.RoiCanardsCuriousDelay;
            default: return Range(GameRules.PionCuriousMin, GameRules.PionCuriousMax);
        }
    }

    // V0.7.29 : variante (fixée par l'hôte à la génération, ou Dominateur après le vol d'un Collier à Laisse).
    public Variant Breed { get; set; }
    // Pion Nerveux : fusil sorti, nombre de tirs (chaque tir est joué une fois chez tous), dernier joueur visé au fusil (V0.7.29 :
    // il ressort son fusil dès que sa cible change, même pour un joueur déjà visé auparavant ; la même cible juste après un tir
    // est attaquée normalement).
    bool gunOut;
    int shots;
    string lastShotPlayer = "";
    float aimTimer = -1f, holsterTimer = -1f;
    // V0.9.2 : le joueur visé est déjà figé, le regard tourné vers le Pion (les 0,4 dernières secondes avant le tir).
    bool aimLocked;
    public override float ChestHeight => 0.6f;
    public State Current { get => (State)state; private set => state = (byte)value; }

    public Vector3 Home { get; set; }
    public ItemType Carried { get; private set; }
    // Point où il tient l'objet volé (V0.7.2 : une Cloche Décorative portée obnubile encore).
    public Vector3 CarriedPoint => carriedVisual != null ? carriedVisual.position + Vector3.up * 0.15f : transform.position + Vector3.up * (Height + 0.1f);

    float curiousTimer, stateTimer;
    Vector3 fleeGoal;
    bool stealPending;
    // Objet posé qu'il va chercher (Fetch).
    int fetchDevice = -1;
    Vector3 fetchPos;
    const float FetchReach = 0.7f, FetchTimeout = 6f;

    // V0.7 : un double aboiement l'a effrayé : il redevient normal et ne peut plus être curieux pendant 1 minute.
    float calmUntil = -1f;

    public void Scare()
    {
        if (Breed != Variant.Normal) return;   // V0.7.29 : les Pions Améliorés ne fuient pas
        Calm();
        calmUntil = Time.time + GameRules.PionScareCooldown;
    }

    // Hôte : un objet vient d'être posé près de lui. Il ne s'y intéresse qu'en état curieux, les mains (la tête) vides.
    public bool OfferPlaced(int deviceId, Vector3 position)
    {
        if (Current != State.Curious || Carried != ItemType.None || gunOut || pendulumOut) return false;
        if (Horizontal(position - transform.position).magnitude > GameRules.PionWatchDistance) return false;
        fetchDevice = deviceId;
        fetchPos = position;
        Current = State.Fetch;
        stateTimer = 0f;
        ClearPath();
        Pulse++; // cri : il s'élance
        return true;
    }

    // Affichage : jambes animées en code, objet volé sur la tête.
    Transform body, head, legL, legR, carriedVisual, windKey;
    // Clef de jouet : longueur, hauteur et enfoncement dans le dos (non précisés dans le GDD). Rotation : 120°/s à l'arrêt, plus
    // 180°/s par m/s de déplacement (elle tourne nettement plus vite quand il marche, et plus encore quand il court).
    const float KeyLength = 0.38f, KeyHeight = 0.38f, KeyDepth = -0.08f, KeySpin = 120f, KeySpinPerSpeed = 180f, KeySpinMax = 1440f;
    float keyAngle;
    ItemType shownCarried;
    float walkPhase, hopTimer = -1f, hopNext;
    const float HopDuration = 0.45f, HopHeight = 0.35f;

    protected override void Init() => Home = transform.position;

    // V0.7.28 : modèle Meshy découpé en pièces (PionSetup) ; la mâchoire s'ouvre et se referme toutes les 4 à 6 secondes.
    Transform armL, armR, jaw;
    Vector3 headBase = new Vector3(0f, 0.46f, 0f);
    float jawNext = -1f, jawTime = -1f;
    const float JawOpen = 0.22f, JawHold = 0.15f, JawClose = 0.3f, JawAngle = 22f;

    protected override void BuildVisual()
    {
        // Tout le corps sous un nœud qui peut sauter sans toucher à la position de l'entité.
        body = new GameObject("Corps").transform;
        body.SetParent(transform, false);
        var prefab = Resources.Load<GameObject>("PionModele");
        if (prefab != null)
        {
            var model = Instantiate(prefab, body).transform;
            model.name = "PionModele";
            legL = model.Find("JambeG");
            legR = model.Find("JambeD");
            armL = model.Find("BrasG");
            armR = model.Find("BrasD");
            head = model.Find("Tete");
            jaw = head != null ? head.Find("Machoire") : null;
            Transform keyMark = model.Find("Clef");
            if (head != null && legL != null && legR != null)
            {
                headBase = head.localPosition;
                BuildWindKey(keyMark != null ? keyMark.localPosition : new Vector3(0f, KeyHeight, KeyDepth));
                jawNext = Random.Range(4f, 6f);
                LoadJump(model);
                foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return;
            }
            Destroy(model.gameObject);
        }
        BuildPrimitiveBody();
        BuildWindKey(new Vector3(0f, KeyHeight, KeyDepth));
        foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------- Saut animé (V0.7.28) ----------
    // Animation Meshy "Regular Jump" (Resources/PionSaut, échantillonnée par PionSetup) : élan genoux fléchis, impulsion,
    // jambes repliées en l'air, réception amortie. Elle anime les os des jambes et le corps (hauteur et inclinaison des
    // hanches) ; elle se fond dans la pose normale au début et à la fin.
    // V0.7.28 (retouche) : petite flexion seulement (35 % des rotations du clip : le genou ne sort plus du pagne), et un
    // Pion lourd : la phase en l'air (hanches au-dessus de leur hauteur de départ) est jouée 2,4 fois plus vite et moins
    // haut (55 %), il retombe vite au sol ; l'élan et la réception gardent leur rythme (x1,3).
    const float JumpSpeed = 1.3f, AirSpeed = 2.4f, JumpBlend = 0.12f, JumpLean = 0.35f;
    const float LegBend = 0.35f, AirHeight = 0.55f, AirThreshold = 0.03f;
    PionSaut jump;
    Transform[] jumpBones;
    Quaternion[] jumpRest;
    float airStart, airEnd, jumpLength;

    // Temps du clip pour 'time' secondes de saut (phase en l'air accélérée).
    float ClipTime(float time)
    {
        float d1 = airStart / JumpSpeed, d2 = (airEnd - airStart) / AirSpeed;
        if (time < d1) return time * JumpSpeed;
        if (time < d1 + d2) return airStart + (time - d1) * AirSpeed;
        return airEnd + (time - d1 - d2) * JumpSpeed;
    }

    void LoadJump(Transform model)
    {
        var data = Resources.Load<PionSaut>("PionSaut");
        if (data == null || data.frames < 2) return;
        var found = new Transform[data.bones.Length];
        var byName = new Dictionary<string, Transform>();
        foreach (var t in model.GetComponentsInChildren<Transform>()) byName[t.name] = t;
        for (int b = 0; b < found.Length; b++)
            if (!byName.TryGetValue(data.bones[b], out found[b])) return;
        jump = data;
        jumpModel = model;
        jumpBones = found;
        jumpRest = found.Select(t => t.localRotation).ToArray();
        jumpRestModel = found.Select(t => Quaternion.Inverse(model.rotation) * t.rotation).ToArray();
        // Phase en l'air : des premières aux dernières images où les hanches dépassent leur hauteur de départ.
        float startY = data.hipsPos[0].y, step = data.duration / (data.frames - 1);
        int first = -1, last = -1;
        for (int f = 0; f < data.frames; f++)
            if (data.hipsPos[f].y > startY + AirThreshold) { if (first < 0) first = f; last = f; }
        airStart = first < 0 ? data.duration : first * step;
        airEnd = first < 0 ? data.duration : last * step;
        jumpLength = airStart / JumpSpeed + (airEnd - airStart) / AirSpeed + (data.duration - airEnd) / JumpSpeed;
    }

    Transform jumpModel;
    Quaternion[] jumpRestModel;

    // Pose du saut à 'time' secondes ; faux une fois le saut fini (pose normale rétablie).
    bool PoseJump(float time)
    {
        float t = ClipTime(time);
        if (time >= jumpLength || t >= jump.duration)
        {
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            for (int b = 0; b < jumpBones.Length; b++) jumpBones[b].localRotation = jumpRest[b];
            return false;
        }
        float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(t / JumpBlend, (jump.duration - t) / JumpBlend));
        int f = jump.Frame(t, out float k);
        int n = jump.bones.Length;
        // Avec sa grosse tête, l'inclinaison complète des hanches le ferait basculer : on n'en garde qu'une partie. Le corps
        // tourne autour des hanches, qui suivent la hauteur du saut.
        Quaternion lean = Quaternion.Slerp(Quaternion.identity, Quaternion.Slerp(jump.bodyTurn[f], jump.bodyTurn[f + 1], k), w * JumpLean);
        Vector3 rise = Vector3.Lerp(jump.hipsPos[f], jump.hipsPos[f + 1], k) - jump.hipsBind;
        // Accroupi : d'autant moins que les genoux plient moins ; en l'air : moins haut.
        rise.y *= rise.y < 0f ? LegBend : AirHeight;
        body.localRotation = lean;
        body.localPosition = rise * w + jump.hipsBind - lean * jump.hipsBind;
        // Les os (cuisse, tibia, pied, de haut en bas) prennent l'orientation du clip, depuis leur repos, dans le repère du
        // corps avant inclinaison : les jambes gardent l'orientation du clip quelle que soit la part d'inclinaison gardée.
        legL.localRotation = Quaternion.identity;
        legR.localRotation = Quaternion.identity;
        Quaternion frame = jumpModel.rotation * Quaternion.Inverse(lean);
        for (int b = 0; b < n; b++)
        {
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.Slerp(jump.boneTurns[f * n + b], jump.boneTurns[(f + 1) * n + b], k), LegBend);
            Quaternion rest = jumpModel.rotation * jumpRestModel[b];
            jumpBones[b].rotation = Quaternion.Slerp(rest, frame * turn * jumpRestModel[b], w);
        }
        return true;
    }

    // Repli (sans le modèle découpé) : cape rouge, jambes noires et tête Meshy de la V0.4.
    void BuildPrimitiveBody()
    {
        Material cloak = GameArt.Lit("PionCloak", new Color(0.55f, 0.08f, 0.06f), null, 0.1f);
        Material black = GameArt.Lit("PionLeg", new Color(0.04f, 0.04f, 0.04f), null, 0.1f);
        // Cape rouge et deux jambes fines, noires.
        GameArt.Prim(PrimitiveType.Cylinder, body, new Vector3(0f, 0.38f, 0f), new Vector3(0.36f, 0.14f, 0.3f), cloak);
        GameArt.Prim(PrimitiveType.Sphere, body, new Vector3(0f, 0.3f, -0.03f), new Vector3(0.42f, 0.2f, 0.36f), cloak);
        legL = Leg(-0.07f, black);
        legR = Leg(0.07f, black);
        head = new GameObject("Tete").transform;
        head.SetParent(body, false);
        head.localPosition = new Vector3(0f, 0.46f, 0f);
        // Tête à cornes en primitives (V0.7.28 : l'ancienne tête Meshy, PionHead, a été supprimée).
        Material skin = GameArt.Lit("PionSkin", new Color(0.82f, 0.74f, 0.62f), null, 0.2f);
        GameArt.Prim(PrimitiveType.Sphere, head, new Vector3(0f, 0.1f, 0f), new Vector3(0.24f, 0.22f, 0.22f), skin);
        GameArt.Prim(PrimitiveType.Capsule, head, new Vector3(-0.07f, 0.32f, 0f), new Vector3(0.06f, 0.16f, 0.06f), skin);
        GameArt.Prim(PrimitiveType.Capsule, head, new Vector3(0.07f, 0.32f, 0f), new Vector3(0.06f, 0.16f, 0.06f), skin);
    }

    // Clef plantée dans le dos (-Z) : la tige entre dans le dos, l'anneau dépasse derrière et tourne autour de la tige.
    void BuildWindKey(Vector3 at)
    {
        windKey = new GameObject("Clef").transform;
        windKey.SetParent(body, false);
        windKey.localPosition = at;
        var holder = new GameObject("Modele").transform;
        holder.SetParent(windKey, false);
        // Le modèle est debout (anneau en haut) : on couche la tige le long de l'axe avant-arrière, anneau vers l'arrière.
        holder.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        if (GameArt.SpawnModel("ClefPion", holder, KeyLength) == null)
        {
            Material brass = GameArt.Lit("PionKey", new Color(0.62f, 0.6f, 0.55f), null, 0.7f);
            GameArt.Prim(PrimitiveType.Cylinder, holder, new Vector3(0f, KeyLength * 0.35f, 0f), new Vector3(0.025f, KeyLength * 0.35f, 0.025f), brass);
            GameArt.Prim(PrimitiveType.Cube, holder, new Vector3(0f, KeyLength * 0.85f, 0f), new Vector3(0.24f, 0.09f, 0.015f), brass);
        }
    }

    Transform Leg(float x, Material mat)
    {
        var pivot = new GameObject("Jambe").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = new Vector3(x, 0.3f, 0f);
        GameArt.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0f, -0.15f, 0f), new Vector3(0.035f, 0.15f, 0.035f), mat);
        return pivot;
    }

    // ================= Simulation (hôte) =================

    // V0.7.28 : collisions avec les autres entités (Entity.KeepApart) ; petit corps.
    public override float BodyRadius => 0.3f;

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        stateTimer += dt;
        var target = Find(players, TargetId);
        switch (Current)
        {
            case State.Idle:
            {
                Speed = GameRules.BaseSpeed * 0.5f;
                // Le joueur le plus proche dans sa zone d'habitat.
                PlayerPresence intruder = null;
                float best = float.MaxValue;
                foreach (var p in players)
                {
                    if (!Valid(p) || !InHabitat(p.Position)) continue;
                    float d = HorizontalDistance(p);
                    if (d < best) { best = d; intruder = p; }
                }
                if (intruder != null && Time.time >= calmUntil)
                {
                    TargetId = intruder.PlayerId;
                    Current = State.Approach;
                    stateTimer = 0f;
                    repathTimer = 0f;
                    break;
                }
                // Petits tours près de son point d'apparition.
                if (PathDone && stateTimer > 2f)
                {
                    stateTimer = 0f;
                    PlanPath(NodeNear(Home, 8f), 0f);
                }
                FollowPath(dt);
                break;
            }

            case State.Approach:
            case State.Curious:
            {
                if (!Valid(target) || !InHabitat(target.Position)) { Calm(); break; }
                Speed = GameRules.BaseSpeed;
                float d = HorizontalDistance(target);
                if (Current == State.Approach && d <= GameRules.PionWatchDistance + 0.3f)
                {
                    Current = State.Curious;
                    curiousTimer = CuriousDelay();
                }
                // Il garde ses distances : il suit le joueur jusqu'à 5 m, sans s'approcher plus.
                // V0.9.2 : le Pion Nerveux, lui, s'approche aussi tant qu'un mur lui cache le joueur.
                if (d > GameRules.PionWatchDistance || Breed == Variant.Nerveux && Current == State.Curious && LostSight(target, dt)) Pursue(target, dt);
                else Face(target.Position, dt);
                if (Current == State.Curious) UpdateCurious(players, target, dt);
                break;
            }

            case State.Rush:
            {
                // V0.7.30 : un Pion rallié par le Roi des Canards chasse le voleur 12 s, même hors de sa zone d'habitat.
                if (rallyUntil >= 0f && (!Valid(target) || Time.time > rallyUntil)) { EndRally(); break; }
                if (rallyUntil < 0f && (!Valid(target) || stateTimer > RushTimeout)) { Calm(); break; }
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier;
                Pursue(target, dt);
                if (InReach(target, TouchDistance) && Breed == Variant.Dominateur)
                {
                    // V0.7.29 (8.12) : pas de coup ni de vol : il passe le collier au joueur et part en le traînant.
                    if (Host != null && Host.Leash(this, TargetId, true)) BeginLead();
                    else { Current = State.Rest; stateTimer = 0f; ClearPath(); }
                }
                else if (InReach(target, TouchDistance))
                {
                    Host?.Hit(this, TargetId, AttackDamage, GameRules.PionKnockback);
                    rallyUntil = -1f;
                    // Repos en attendant la réponse du joueur (immédiate quand c'est l'hôte : OnStolen peut déjà fuir).
                    Current = State.Rest;
                    stateTimer = 0f;
                    ClearPath();
                    // V0.7.30 : le Pion Hypnotiseur ne vole rien ; il part ensuite chercher un autre joueur.
                    if (Breed == Variant.Hypnotiseur)
                    {
                        lastVictim = TargetId;
                        seekAfterRest = true;
                        break;
                    }
                    stealPending = true;
                    Host?.Steal(this, TargetId, OnStolen);
                }
                break;
            }

            case State.Fetch:
            {
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier;
                MoveTowards(fetchPos, dt);
                if (Horizontal(fetchPos - transform.position).magnitude <= FetchReach)
                {
                    ItemType taken = Host != null ? Host.TakeDevice(this, fetchDevice) : ItemType.None;
                    fetchDevice = -1;
                    if (taken != ItemType.None) OnStolen(taken);
                    else Calm();
                }
                else if (stateTimer > FetchTimeout) { fetchDevice = -1; Calm(); }
                break;
            }

            case State.Flee:
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier;
                FollowPath(dt);
                if (PathDone || stateTimer > 15f)
                {
                    Host?.DropStolen(this, Carried, transform.position);
                    Carried = ItemType.None;
                    Calm();
                }
                break;

            // V0.7.29 (8.12) : le Pion Dominateur court 7 s dans une direction, le joueur soumis traîné derrière lui ; puis le
            // collier et la chaîne se brisent et il rentre en courant dans sa zone d'habitat.
            case State.Lead:
                // V0.7.30 : deux fois plus vite que sa course habituelle, moins 30 % (x 1,4).
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier * GameRules.DominateurLeadSpeed;
                if (PathDone) PlanPath(NodeAround(leadDirection, 12f, 40f), 0f);
                FollowPath(dt);
                if (stateTimer >= GameRules.DominateurLeadTime || !Valid(target)) EndLead();
                break;

            case State.Return:
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier;
                FollowPath(dt);
                if (PathDone || Horizontal(transform.position - Home).magnitude < 8f || stateTimer > 20f) Calm();
                break;

            case State.Rest:
                Speed = 0f;
                // Sans réponse du joueur (déconnecté), il n'attend pas indéfiniment.
                if (stateTimer >= RestDuration && (!stealPending || stateTimer > RestDuration * 3f))
                {
                    stealPending = false;
                    if (seekAfterRest) BeginSeek();
                    else Calm();
                }
                break;

            case State.Hypnotize:
                UpdateHypnotize(players, target, dt);
                break;

            case State.Seek:
                UpdateSeek(players, dt);
                break;
        }
    }

    void OnStolen(ItemType type)
    {
        stealPending = false;
        if (type == ItemType.None || this == null) return;
        // V0.7.29 (8.12) : un Collier à Laisse volé est détruit, et le Pion devient un Pion Dominateur.
        if (type == ItemType.Collier)
        {
            Breed = Variant.Dominateur;
            Calm();
            return;
        }
        Carried = type;
        // Il part loin du joueur, dans les limites de sa zone d'habitat.
        Current = State.Flee;
        stateTimer = 0f;
        TargetId = "";
        Vector3 away = Horizontal(transform.position - Home);
        PlanPath(NodeNear(Home + (away.sqrMagnitude > 1f ? -away.normalized : Random.insideUnitSphere) * 15f, 12f), 0f);
    }

    // Un joueur ramasse l'objet que ce Pion avait volé : il l'attaque sur-le-champ.
    public void Provoke(string playerId) => BeginRush(playerId);

    void BeginRush(string playerId)
    {
        Current = State.Rush;
        TargetId = playerId;
        stateTimer = 0f;
        repathTimer = 0f;
        Pulse++; // cri
    }

    // V0.8.9 (8, Note 04) : proie partie : il se calme et reprend sa ronde (rapporter ou rendre un objet continue sans elle).
    public override void PreyGone()
    {
        if (Current == State.Fetch || Current == State.Return || Current == State.Flee || Current == State.Rest) { TargetId = ""; return; }
        Calm();
    }

    void Calm()
    {
        if (Current == State.Lead) EndLead();
        Holster();
        PutAwayPendulum();
        seekAfterRest = false;
        rallyUntil = -1f;
        Current = State.Idle;
        TargetId = "";
        stateTimer = 0f;
        ClearPath();
    }

    // ---------- Pion Nerveux (V0.7.29, 8.13) ----------

    // Du canon de son arme à la poitrine du joueur : la ligne de tir.
    bool HasShot(PlayerPresence target) => ClearLine(transform.position + Vector3.up * 0.55f, target.Position + Vector3.up * 0.3f);

    // Un mur lui cache le joueur : il avance vers lui jusqu'à l'avoir en vue un court instant (sinon il s'arrêterait au ras du coin
    // et le reperdrait au moindre pas).
    float hiddenFor;

    bool LostSight(PlayerPresence target, float dt)
    {
        hiddenFor = HasShot(target) ? Mathf.Max(0f, hiddenFor - dt) : GameRules.NerveuxSightHold;
        return hiddenFor > 0f;
    }

    // État curieux : à la fin du délai, il attaque ; le Pion Nerveux, contre un autre joueur que le dernier visé au fusil, sort
    // plutôt son fusil, reste curieux 4 à 8 s, puis tire si le joueur est à moins de 7 m (et en vue), et range son arme.
    void UpdateCurious(IReadOnlyList<PlayerPresence> players, PlayerPresence target, float dt)
    {
        if (holsterTimer >= 0f)
        {
            holsterTimer -= dt;
            if (holsterTimer < 0f)
            {
                Holster();
                curiousTimer = CuriousDelay();
            }
            return;
        }
        if (gunOut)
        {
            aimTimer -= dt;
            bool inReach = HorizontalDistance(target) < GameRules.NerveuxRange && HasShot(target);
            // V0.9.2 : peu avant le tir (s'il peut toucher), le joueur visé est immobilisé et regarde le Pion malgré lui, jusqu'au tir.
            if (!aimLocked && aimTimer <= GameRules.NerveuxLockTime && inReach)
            {
                aimLocked = true;
                float lockFor = Mathf.Max(aimTimer, 0f) + 0.05f;
                Host?.Immobilize(this, target.PlayerId, lockFor);
                Host?.LockLook(this, target.PlayerId, lockFor);
            }
            if (aimTimer > 0f) return;
            aimLocked = false;
            if (inReach)
            {
                shots++;
                lastShotPlayer = target.PlayerId;
                Host?.Hit(this, target.PlayerId, GameRules.NerveuxDamage, GameRules.NerveuxKnockback);
                // Il garde l'arme en main un instant après le tir, puis la range.
                holsterTimer = GameRules.NerveuxHolsterDelay;
            }
            else
            {
                Holster();
                curiousTimer = CuriousDelay();
            }
            return;
        }
        curiousTimer -= dt;
        if (curiousTimer > 0f) return;
        if (Breed == Variant.Nerveux && target.PlayerId != lastShotPlayer)
        {
            gunOut = true;
            aimLocked = false;
            aimTimer = Range(GameRules.NerveuxAimMin, GameRules.NerveuxAimMax);
            // V0.9.2 : l'arme sortie attire le regard de tous les joueurs à moins de 8 m (même derrière un mur).
            foreach (var p in players)
                if (Valid(p) && Vector3.Distance(p.Position, transform.position) < GameRules.NerveuxGlanceRange)
                    Host?.LockLook(this, p.PlayerId, GameRules.NerveuxGlanceMax, true);
        }
        else if (Breed == Variant.Hypnotiseur) BeginHypnosis(target.PlayerId);
        else BeginRush(target.PlayerId);
    }

    // ---------- Pion Hypnotiseur (V0.7.30, 8.14) ----------

    void BeginHypnosis(string playerId)
    {
        Current = State.Hypnotize;
        TargetId = playerId;
        stateTimer = 0f;
        unwatched = 0f;
        pendulumOut = true;
        lookers.Clear();
        ClearPath();
    }

    void PutAwayPendulum()
    {
        pendulumOut = false;
        lookers.Clear();
    }

    // Hôte : un joueur signale qu'il regarde (ou ne regarde plus) la pendule.
    public void SetLooking(string playerId, bool looking)
    {
        if (!looking) lookers.Remove(playerId);
        else if (pendulumOut && !lookers.ContainsKey(playerId)) lookers[playerId] = Time.time;
    }

    readonly List<string> lostLookers = new List<string>();

    void UpdateHypnotize(IReadOnlyList<PlayerPresence> players, PlayerPresence target, float dt)
    {
        Speed = 0f;
        string victim = null;
        PlayerPresence focus = Valid(target) ? target : null;
        lostLookers.Clear();
        foreach (var kv in lookers)
        {
            var p = Find(players, kv.Key);
            if (!Valid(p) || HorizontalDistance(p) > GameRules.HypnoRange + 2f) { lostLookers.Add(kv.Key); continue; }
            if (focus == null) focus = p;
            if (Time.time - kv.Value >= GameRules.HypnoAttackLook) victim = kv.Key;
        }
        foreach (string id in lostLookers) lookers.Remove(id);
        if (focus != null) Face(focus.Position, dt);
        // Regardée 7 secondes de suite : il range la pendule et fonce sur ce joueur.
        if (victim != null)
        {
            PutAwayPendulum();
            BeginRush(victim);
            return;
        }
        unwatched = lookers.Count > 0 ? 0f : unwatched + dt;
        if (unwatched < GameRules.HypnoUnwatchedDelay) return;
        // Plus personne ne la regarde : il la range et part chercher un joueur.
        PutAwayPendulum();
        BeginSeek();
    }

    void BeginSeek()
    {
        seekAfterRest = false;
        Current = State.Seek;
        stateTimer = 0f;
        repathTimer = 0f;
        ClearPath();
    }

    // En recherche : vers le joueur le plus proche dans sa zone d'habitat (pas le dernier attaqué), pour se placer devant lui,
    // dans le champ de sa caméra, puis ressortir la pendule.
    void UpdateSeek(IReadOnlyList<PlayerPresence> players, float dt)
    {
        Speed = GameRules.BaseSpeed;
        PlayerPresence prey = null;
        float best = float.MaxValue;
        foreach (var p in players)
        {
            if (!Valid(p) || !InHabitat(p.Position) || p.PlayerId == lastVictim) continue;
            float d = HorizontalDistance(p);
            if (d < best) { best = d; prey = p; }
        }
        if (prey == null || stateTimer > GameRules.HypnoSeekTimeout)
        {
            lastVictim = "";
            Calm();
            return;
        }
        TargetId = prey.PlayerId;
        Vector3 look = Horizontal(prey.transform.forward);
        if (look.sqrMagnitude < 0.01f) look = Horizontal(transform.position - prey.Position);
        look.Normalize();
        Vector3 fromPrey = Horizontal(transform.position - prey.Position);
        bool seen = fromPrey.magnitude < GameRules.HypnoRange - 3f && Vector3.Angle(look, fromPrey) < GameRules.HypnoShowAngle
            && ClearLine(prey.Position + Vector3.up * 0.6f, transform.position + Vector3.up * 0.6f);
        if (seen)
        {
            lastVictim = "";
            BeginHypnosis(prey.PlayerId);
            return;
        }
        // Un point devant lui, sur la grille (sinon, droit sur lui).
        repathTimer -= dt;
        if (repathTimer <= 0f || PathDone)
        {
            repathTimer = 0.8f;
            int node = nav.NodeAt(prey.Position + look * GameRules.HypnoShowDistance);
            if (node >= 0) PlanPath(node, 0f, 8000);
        }
        if (PathDone) Pursue(prey, dt);
        else FollowPath(dt);
    }

    // ---------- Pion Roi des Canards (V0.7.30, 8.15) ----------

    // Hôte : un joueur lui a pris son canard à roulettes : il se retrouve à pied et saute 3 fois sur place.
    public void Dismount()
    {
        if (!Mounted) return;
        dismounted = true;
        Holster();
        Current = State.Rest;
        stateTimer = 0f;
        TargetId = "";
        ClearPath();
    }

    // Hôte : Pion rallié par le Roi des Canards : il fonce sur le voleur, sans passer par l'état curieux.
    public void Rally(string playerId)
    {
        BeginRush(playerId);
        rallyUntil = Time.time + GameRules.RallyChaseTime;
    }

    // Faute d'avoir touché le voleur à temps, il retourne dans sa zone d'habitat et redevient un Pion ordinaire.
    void EndRally()
    {
        rallyUntil = -1f;
        Current = State.Return;
        stateTimer = 0f;
        TargetId = "";
        PlanPath(NodeNear(Home, 6f), 0f);
    }

    void Holster()
    {
        gunOut = false;
        aimTimer = -1f;
        holsterTimer = -1f;
    }

    // ---------- Pion Dominateur (V0.7.29, 8.12) ----------

    Vector3 leadDirection;

    void BeginLead()
    {
        Current = State.Lead;
        stateTimer = 0f;
        float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
        leadDirection = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        ClearPath();
        PlanPath(NodeAround(leadDirection, 12f, 40f), 0f);
    }

    void EndLead()
    {
        if (Current != State.Lead) return;
        Host?.Leash(this, TargetId, false);
        Current = State.Return;
        stateTimer = 0f;
        TargetId = "";
        PlanPath(NodeNear(Home, 6f), 0f);
    }

    // Point d'attache de la chaîne : la main droite.
    public Vector3 LeashPoint
    {
        get
        {
            if (armR != null) return armR.position + Vector3.down * 0.22f + transform.forward * 0.05f;
            return transform.position + Vector3.up * 0.45f + transform.right * 0.2f;
        }
    }

    bool InHabitat(Vector3 p) => Horizontal(p - Home).magnitude <= GameRules.PionHabitat;

    int NodeNear(Vector3 center, float radius)
    {
        int here = nav.NodeAt(transform.position);
        int zone = here >= 0 ? nav.ZoneOfNode(here) : 0;
        int best = -1;
        float bestDist = float.MaxValue;
        for (int k = 0; k < 16; k++)
        {
            int node = nav.RandomNode(zone, rnd, transform.position, 2f, GameRules.PionHabitat * 2f);
            if (node < 0) continue;
            float d = Horizontal(nav.Position(node) - center).magnitude;
            if (d < bestDist) { bestDist = d; best = node; }
            if (d < radius && Horizontal(nav.Position(node) - Home).magnitude <= GameRules.PionHabitat) return node;
        }
        return best;
    }

    // Objet porté : variante : fusil sorti : nombre de tirs : pendule sortie : à pied (Roi des Canards).
    public override string Extra => (int)Carried + ":" + (int)Breed + ":" + (gunOut ? 1 : 0) + ":" + shots + ":" + (pendulumOut ? 1 : 0) + ":" + (dismounted ? 1 : 0);
    protected override void ApplyExtra(string extra)
    {
        string[] p = extra.Split(':');
        Carried = (ItemType)NetworkGame.I(p[0]);
        if (p.Length < 4) return;
        Breed = (Variant)NetworkGame.I(p[1]);
        gunOut = p[2] == "1";
        shots = NetworkGame.I(p[3]);
        if (p.Length < 6) return;
        pendulumOut = p[4] == "1";
        dismounted = p[5] == "1";
    }

    // ================= Affichage =================

    // Il s'élance vers le joueur (Pion_Alerte).
    // V0.7.28 : il ouvre grand la bouche en criant, et la referme à la fin du cri.
    protected override void OnPulse()
    {
        GameAudio.Play3D("pion_cry", transform.position + Vector3.up * 0.7f, 1f, 30f, 0.1f);
        AudioClip cry = SoundBank.Get("pion_cry");
        jawHold = Mathf.Clamp((cry != null ? cry.length : 0.8f) - JawOpen - JawClose, JawHold, CryHoldMax);
        jawAngle = CryAngle;
        jawTime = 0f;
    }

    // V0.4.9 : Pion_Attaque quand il blesse un joueur (joué chez tous). V0.7.29 : pas pour le tir du Pion Nerveux (Shotgun).
    public override string HurtSound => gunOut ? null : "pion_attack";

    // Toutes les 4 à 6 secondes, la mâchoire s'ouvre d'un coup, reste ouverte un instant et se referme ; au cri d'attaque,
    // elle s'ouvre plus grand et reste ouverte le temps du cri.
    const float CryAngle = 34f, CryHoldMax = 1.5f;
    float jawHold = JawHold, jawAngle = JawAngle;

    void AnimateJaw(float dt)
    {
        if (jaw == null) return;
        if (jawTime < 0f)
        {
            jawNext -= dt;
            if (jawNext > 0f) return;
            jawTime = 0f;
        }
        jawTime += dt;
        float open;
        if (jawTime < JawOpen) open = Mathf.SmoothStep(0f, 1f, jawTime / JawOpen);
        else if (jawTime < JawOpen + jawHold) open = 1f;
        else open = 1f - Mathf.SmoothStep(0f, 1f, (jawTime - JawOpen - jawHold) / JawClose);
        float angle = jawAngle;
        if (jawTime >= JawOpen + jawHold + JawClose)
        {
            open = 0f;
            jawTime = -1f;
            jawNext = Random.Range(4f, 6f);
            jawHold = JawHold;
            jawAngle = JawAngle;
        }
        jaw.localRotation = Quaternion.Euler(open * angle, 0f, 0f);
    }

    protected override void Animate(float dt)
    {
        // Cadence des pas : avant, la phase avançait de 9 rad par mètre (8 pas complets par seconde à la course, 5,6 m/s) et
        // les jambes changeaient presque de côté à chaque image : elles semblaient clignoter. Désormais, la cadence croît
        // lentement avec la vitesse (2,8 pas complets par seconde à 4 m/s, 3,5 à la course) et l'enjambée s'allonge à la course.
        float cadence = (1f + 0.45f * visualSpeed) * Mathf.Clamp01(visualSpeed / 0.6f);
        walkPhase = Mathf.Repeat(walkPhase + dt * cadence * 2f * Mathf.PI, 4f * Mathf.PI);
        float stride = 35f + 8f * Mathf.Clamp01((visualSpeed - 4f) / 1.6f);
        float swing = Mathf.Sin(walkPhase) * Mathf.Clamp01(visualSpeed / 1.5f) * stride;
        // V0.7.30 : assis sur son canard à roulettes, le Roi des Canards ne marche pas.
        AnimateRide(dt);
        bool riding = ride != null;
        if (riding) swing = 0f;

        // Curieux et presque immobile : de temps en temps, un petit saut sur place, jambes repliées.
        if (hopTimer >= 0f)
        {
            hopTimer += dt;
            if (jump != null)
            {
                // V0.7.28 : vrai saut (Meshy) ; les jambes ne balancent pas.
                swing = 0f;
                if (!PoseJump(hopTimer)) hopTimer = -1f;
            }
            else
            {
                float k = hopTimer / HopDuration;
                body.localPosition = Vector3.up * (4f * k * (1f - k) * HopHeight);
                swing = Mathf.Sin(k * Mathf.PI) * 40f;
                if (k >= 1f) { hopTimer = -1f; body.localPosition = Vector3.zero; }
            }
        }
        else if (!riding && Current == State.Curious && visualSpeed < 1f && !gunOut && gunShown <= 0f && !pendulumOut && pendShown <= 0f)
        {
            hopNext -= dt;
            if (hopNext <= 0f)
            {
                hopNext = Random.Range(1.5f, 4f);
                if (Random.value < 0.5f) hopTimer = 0f;
            }
        }
        // V0.7.30 : trois sauts de suite, mâchoire ouverte, quand on lui prend son canard.
        if (hopTimer < 0f && hopsLeft > 0)
        {
            hopsLeft--;
            hopTimer = 0f;
        }
        if (hopTimer < 0f)
        {
            // Assis sur le dos du canard, derrière sa tête, un peu penché en arrière.
            body.localPosition = riding ? new Vector3(0f, SeatLift, SeatBack) : Vector3.zero;
            body.localRotation = riding ? Quaternion.Euler(-SeatLean, 0f, 0f) : Quaternion.identity;
        }
        if (windKey != null)
        {
            keyAngle = Mathf.Repeat(keyAngle + Mathf.Min(KeySpin + KeySpinPerSpeed * visualSpeed, KeySpinMax) * dt, 360f);
            windKey.localRotation = Quaternion.Euler(0f, 0f, keyAngle);
        }
        if (riding)
        {
            // Jambes tendues vers l'avant et écartées, le long des flancs du canard, de part et d'autre de sa tête.
            legL.localRotation = Quaternion.Euler(SitLegs, 0f, -SitSpread);
            legR.localRotation = Quaternion.Euler(SitLegs, 0f, SitSpread);
        }
        else
        {
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        }
        // Les bras balancent à l'opposé des jambes (modèle V0.7.28) ; V0.7.29 : fusil en main gauche, bras tendu devant lui
        // (il remonte un peu au recul) ; le bras droit continue de balancer. V0.7.30 : pendule de l'Hypnotiseur dans la main droite.
        AnimateGun(dt);
        AnimatePendulum(dt);
        if (armL != null) armL.localRotation = Quaternion.Slerp(Quaternion.Euler(-swing * 0.6f, 0f, 0f), Quaternion.Euler(GunArmL + Vector3.left * (recoil * 150f)), gunShown);
        if (armR != null) armR.localRotation = Quaternion.Slerp(Quaternion.Euler(swing * 0.6f, 0f, 0f), Quaternion.Euler(PendulumArmR), pendShown);
        if (riding && armL != null && armR != null)
        {
            // Bras un peu écartés, au-dessus des flancs du canard.
            armL.localRotation = Quaternion.Euler(0f, 0f, -SitArms);
            armR.localRotation = Quaternion.Euler(0f, 0f, SitArms);
        }
        PlaceGun();
        PlacePendulum();
        // La grosse tête dodeline en marchant.
        head.localPosition = headBase + Vector3.up * (Mathf.Abs(Mathf.Sin(walkPhase)) * 0.03f * Mathf.Clamp01(visualSpeed));
        head.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(walkPhase * 0.5f) * 4f * Mathf.Clamp01(visualSpeed));
        AnimateJaw(dt);

        if (shownCarried != Carried)
        {
            shownCarried = Carried;
            if (carriedVisual != null) Destroy(carriedVisual.gameObject);
            carriedVisual = null;
            if (Carried != ItemType.None)
            {
                carriedVisual = new GameObject("ObjetVole").transform;
                carriedVisual.SetParent(head, false);
                // Au-dessus de la couronne du Roi des Canards.
                carriedVisual.localPosition = new Vector3(0f, Height + 0.06f - headBase.y + (Breed == Variant.RoiCanards ? CrownHeight * 0.7f : 0f), 0f);
                if (GameArt.SpawnModel(Items.ModelName(Carried), carriedVisual, 0.3f) == null)
                    GameArt.Prim(PrimitiveType.Sphere, carriedVisual, new Vector3(0f, 0.12f, 0f), Vector3.one * 0.22f,
                        GameArt.Lit("Item" + Carried, Items.Get(Carried).color, null, 0.8f));
                else Items.ApplyLook(carriedVisual, Carried);
            }
        }
    }
    // ================= Pendule du Pion Hypnotiseur (V0.7.30, affichage) =================
    // Pendule d'hypnotiseur (modèle Meshy Resources/Art/PendulePion ; à défaut, une chaîne et une boule de métal), tenue au bout du
    // bras droit levé devant lui (la boule à hauteur de poitrine). Elle balance de gauche à droite, un balancement toutes les 0,9 s, avec le son du Métronome à
    // chaque balancement (chez chacun, au rythme de son propre affichage : c'est ce rythme que suit sa caméra).
    static readonly Vector3 PendulumArmR = new Vector3(-125f, 0f, 0f);
    static readonly Vector3 HandLocalR = new Vector3(0.023f, -0.27f, 0.03f);
    const float PendulumLength = 0.32f, PendulumAngle = 32f, PendulumDrawTime = 0.35f;
    Transform pendulum;
    float pendShown, pendClock;
    int pendTicks;
    bool pendWasOut;

    // -1 à 1 : position de la pendule dans son balancement (0 rangée).
    public float PendulumSwing => pendShown <= 0f ? 0f : Mathf.Sin(pendClock * Mathf.PI / GameRules.HypnoSwingTime) * pendShown;
    public Vector3 PendulumPoint => pendulum != null && pendulum.gameObject.activeSelf ? pendulum.position + Vector3.down * PendulumLength * 0.8f : transform.position + Vector3.up * 0.6f;

    void AnimatePendulum(float dt)
    {
        if (pendulumOut != pendWasOut)
        {
            pendWasOut = pendulumOut;
            if (pendulumOut) { pendClock = 0f; pendTicks = 0; }
        }
        pendShown = Mathf.MoveTowards(pendShown, pendulumOut ? 1f : 0f, dt / PendulumDrawTime);
        if (pendShown > 0f && pendulum == null) BuildPendulum();
        if (!pendulumOut) return;
        pendClock += dt;
        // Un "tic" à chaque bout de course (sin = ±1).
        int ticks = Mathf.FloorToInt(pendClock / GameRules.HypnoSwingTime + 0.5f);
        if (ticks != pendTicks)
        {
            pendTicks = ticks;
            GameAudio.Play3D("metronome", PendulumPoint, 0.75f, 20f, 0.02f);
        }
    }

    void PlacePendulum()
    {
        if (pendulum == null) return;
        pendulum.gameObject.SetActive(pendShown > 0.001f);
        if (!pendulum.gameObject.activeSelf) return;
        float k = Mathf.SmoothStep(0f, 1f, pendShown);
        pendulum.localPosition = armR != null ? body.InverseTransformPoint(armR.TransformPoint(HandLocalR)) : new Vector3(0.15f, 0.5f, 0.3f);
        pendulum.localRotation = Quaternion.Euler(0f, 0f, PendulumSwing * PendulumAngle);
        pendulum.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, k);
    }

    void BuildPendulum()
    {
        // Pivot au bout des doigts ; la chaîne pend vers le bas.
        pendulum = new GameObject("Pendule").transform;
        pendulum.SetParent(body, false);
        var holder = new GameObject("Modele").transform;
        holder.SetParent(pendulum, false);
        holder.localPosition = Vector3.down * PendulumLength * 0.5f;
        if (GameArt.SpawnModelFit("PendulePion", holder, PendulumLength) == null)
        {
            Material steel = GameArt.Lit("PenduleAcier", new Color(0.6f, 0.6f, 0.62f), null, 0.85f);
            GameArt.Prim(PrimitiveType.Cylinder, holder, Vector3.up * 0.05f, new Vector3(0.008f, PendulumLength * 0.4f, 0.008f), steel);
            GameArt.Prim(PrimitiveType.Sphere, holder, Vector3.down * (PendulumLength * 0.4f), Vector3.one * 0.08f, steel);
        }
        foreach (var c in pendulum.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in pendulum.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pendulum.gameObject.SetActive(false);
    }

    // ================= Canard à roulettes et couronne du Roi des Canards (V0.7.30, affichage) =================
    // Couronne noire à pointes (Meshy, CouronnePion) sur le haut de la tête. Monture : le modèle du Canard en Plastique Coloré, à la
    // couleur de la zone (Items.ApplyLook), sur 4 roulettes de bois (Meshy, RouePion) qui tournent avec la vitesse ; le Pion est
    // assis dessus, jambes repliées vers l'avant. Pion_Roulette en boucle tant qu'il roule. Quand un joueur prend le canard, la
    // monture disparaît, le Pion saute 3 fois mâchoire ouverte et Pion_Ralliement retentit (chez chacun, au changement d'état).
    const float CrownWidth = 0.36f, CrownHeight = 0.33f, CrownSink = 0.1f;
    const float DuckRideHeight = 0.62f, WheelSize = 0.17f;
    // Assise (relevée sur le canard DuckSolo, en comptant les sommets du Pion qui entrent dans le canard) : la tête du canard
    // occupe le milieu de la monture ; le Pion est assis sur son dos, tout le bassin en appui (pas au-delà de la queue), reculé
    // (SeatBack) et penché en arrière (SeatLean) pour que sa grosse tête passe derrière celle du canard ; jambes tendues vers
    // l'avant et écartées (SitLegs, SitSpread), bras un peu écartés (SitArms).
    const float SeatLift = 0.06f, SeatBack = -0.18f, SeatLean = 16f, SitLegs = -50f, SitSpread = 40f, SitArms = 20f;
    // Roues deux fois plus épaisses que le modèle ; collées au flanc du canard (WheelGap entre les deux), sans y entrer.
    const float WheelZ = 0.2f, WheelThicken = 2f, WheelGap = 0.004f;
    Transform ride, crown;
    readonly List<Transform> wheels = new List<Transform>();
    float wheelAngle;
    bool seenMounted;
    int hopsLeft;
    GameAudio.FadedLoop rollLoop;

    void AnimateRide(float dt)
    {
        if (Breed != Variant.RoiCanards) return;
        if (crown == null && head != null) BuildCrown();
        if (!loinclothRemoved) RemoveLoincloth();
        if (Mounted && ride == null) BuildRide();
        if (!Mounted && ride != null)
        {
            Destroy(ride.gameObject);
            ride = null;
            wheels.Clear();
            // Vu sur son canard puis à pied : on vient de le lui prendre.
            if (seenMounted)
            {
                hopsLeft = GameRules.RoiCanardsJumps;
                jawAngle = CryAngle;
                jawHold = 1.8f;
                jawTime = 0f;
                GameAudio.Play3D("pion_rally", transform.position + Vector3.up * 0.7f, 1f, 60f, 0.05f);
            }
        }
        seenMounted |= Mounted;
        if (ride != null)
        {
            wheelAngle = Mathf.Repeat(wheelAngle + visualSpeed * dt / (WheelSize * 0.5f) * Mathf.Rad2Deg, 360f);
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);
        }
        if (rollLoop == null) rollLoop = new GameAudio.FadedLoop("pion_roll", 0.8f, 20f, 0.25f);
        rollLoop.Update(transform, Vector3.up * 0.2f, ride != null && visualSpeed > 0.15f, Mathf.Lerp(0.9f, 1.15f, Mathf.Clamp01(visualSpeed / 3f)), dt);
    }

    // Le Roi des Canards n'a pas de pagne rouge : torse sans pagne (Resources/PionCorpsSansPagne, tiré du modèle par
    // "FunGame/Pion Roi des Canards : torse sans pagne").
    bool loinclothRemoved;

    void RemoveLoincloth()
    {
        loinclothRemoved = true;
        var torso = body != null ? body.Find("PionModele/Corps/Forme") : null;
        var bare = Resources.Load<Mesh>("PionCorpsSansPagne");
        if (torso != null && bare != null && torso.TryGetComponent(out MeshFilter mf)) mf.sharedMesh = bare;
    }

    void BuildCrown()
    {
        crown = new GameObject("Couronne").transform;
        crown.SetParent(head, false);
        crown.localPosition = new Vector3(0f, Height - headBase.y + CrownHeight * 0.5f - CrownSink, 0f);
        if (GameArt.SpawnModelFit("CouronnePion", crown, CrownWidth) == null)
        {
            Material black = GameArt.Lit("CouronneNoire", new Color(0.05f, 0.05f, 0.06f), null, 0.6f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                GameArt.Prim(PrimitiveType.Cube, crown, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * CrownWidth * 0.45f,
                    new Vector3(0.03f, CrownHeight, 0.03f), black);
            }
        }
        foreach (var c in crown.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in crown.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void BuildRide()
    {
        ride = new GameObject("CanardRoulettes").transform;
        ride.SetParent(transform, false);
        int zone = Zone > 0 ? Zone : Mathf.Max(1, WorldBuilder.ZoneAt(transform.position));
        ItemType duck = Items.ColoredDuckOf(zone);
        var duckHolder = new GameObject("Canard").transform;
        duckHolder.SetParent(ride, false);
        duckHolder.localPosition = Vector3.up * WheelSize * 0.45f;
        if (GameArt.SpawnModel(Items.ModelName(duck), duckHolder, DuckRideHeight) != null) Items.ApplyLook(duckHolder, duck);
        else GameArt.Prim(PrimitiveType.Sphere, duckHolder, new Vector3(0f, DuckRideHeight * 0.4f, 0f), new Vector3(0.4f, DuckRideHeight * 0.6f, 0.6f),
            GameArt.Lit("Item" + duck, Items.ColoredDuckTint(Items.DuckTier(duck)), null, 0.6f));
        // Points du canard dans le repère de la monture (flancs mesurés à l'emplacement de chaque roue).
        var duckPoints = new List<Vector3>();
        foreach (var mf in duckHolder.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            foreach (var v in mf.sharedMesh.vertices) duckPoints.Add(ride.InverseTransformPoint(mf.transform.TransformPoint(v)));
        }
        float zFront = 0f, zBack = 0f;
        foreach (var q in duckPoints) { zFront = Mathf.Max(zFront, q.z); zBack = Mathf.Min(zBack, q.z); }
        foreach (int side in new[] { -1, 1 })
            foreach (float zWanted in new[] { -WheelZ, WheelZ })
            {
                // Sous le canard, jamais au-delà de 70 % de sa longueur vers l'avant ou l'arrière.
                float z = Mathf.Clamp(zWanted, zBack * 0.7f, zFront * 0.7f);
                var axle = new GameObject("Roulette").transform;
                axle.SetParent(ride, false);
                var wheel = new GameObject("Roue").transform;
                wheel.SetParent(axle, false);
                if (GameArt.SpawnModelFit("RouePion", wheel, WheelSize) == null)
                {
                    var disc = GameArt.Prim(PrimitiveType.Cylinder, wheel, Vector3.zero, new Vector3(WheelSize, 0.02f, WheelSize),
                        GameArt.Lit("RoueBois", new Color(0.5f, 0.32f, 0.18f), null, 0.2f));
                    disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                wheel.localScale = new Vector3(WheelThicken, 1f, 1f);
                float half = GameArt.LocalBounds(wheel).extents.x * WheelThicken;
                // Flanc du canard dans la tranche qu'occupe la roue (sa hauteur et sa largeur avant-arrière).
                float flank = 0f;
                foreach (var q in duckPoints)
                    if (q.y <= WheelSize && Mathf.Abs(q.z - z) <= WheelSize * 0.5f) flank = Mathf.Max(flank, q.x * side);
                axle.localPosition = new Vector3(side * (flank + half + WheelGap), WheelSize * 0.5f, z);
                wheels.Add(axle);
            }
        foreach (var c in ride.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in ride.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        RollingDuck.Attach(ride, this);
    }

    // ================= Fusil à pompe du Pion Nerveux (V0.7.29, affichage) =================
    // Fusil à pompe noir (modèle Meshy Resources/Art/FusilPion, d'après l'image du GDD ; à défaut, crosse, carcasse, canon, tube
    // magasin et pompe en formes simples), plus long que le Pion n'est haut (1,5 m). Il sort de la poche (côté gauche du
    // pagne) en grandissant et monte dans la main gauche, tenu par la poignée, bras tendu, canon vers l'avant ; il y
    // retourne de même. Sortir_Gun à la sortie, plus grave au rangement ; Shotgun et éclair de bouche à chaque tir, chez tous.
    static readonly Vector3 GunArmL = new Vector3(-78f, 0f, 0f);
    const float GunLength = 1.5f, GunDrawTime = 0.35f, GunRecoil = 0.12f;
    // Main gauche dans le repère du bras (bout de BrasG) ; poignée du fusil : 20 % de sa longueur derrière son centre.
    static readonly Vector3 HandLocal = new Vector3(-0.023f, -0.27f, 0.03f);
    const float GripBack = 0.2f, GripDown = -0.01f;
    static readonly Vector3 GunHold = new Vector3(-0.17f, 0.46f, 0.5f), GunPocket = new Vector3(-0.2f, 0.28f, 0f);
    Transform gun, gunMuzzle;
    float gunShown, recoil;
    bool gunWasOut;
    int shotsShown = -1;

    void AnimateGun(float dt)
    {
        if (shotsShown < 0) shotsShown = shots;
        if (gunOut != gunWasOut)
        {
            gunWasOut = gunOut;
            GameAudio.Play3D("gun_draw", transform.position + Vector3.up * 0.4f, 1f, 25f, 0f, gunOut ? 1f : 0.8f);
        }
        gunShown = Mathf.MoveTowards(gunShown, gunOut ? 1f : 0f, dt / GunDrawTime);
        if (gunShown > 0f && gun == null) BuildGun();
        if (shots != shotsShown)
        {
            shotsShown = shots;
            Fire();
        }
        recoil = Mathf.MoveTowards(recoil, 0f, dt * 1.5f);
    }

    // Après la pose des bras : le fusil suit la main gauche (poignée dans la main), canon vers l'avant.
    void PlaceGun()
    {
        if (gun == null) return;
        gun.gameObject.SetActive(gunShown > 0.001f);
        if (!gun.gameObject.activeSelf) return;
        float k = Mathf.SmoothStep(0f, 1f, gunShown);
        Quaternion aim = Quaternion.Euler(-recoil * 120f, 0f, 0f);
        Vector3 hold = GunHold;
        if (armL != null)
            hold = body.InverseTransformPoint(armL.TransformPoint(HandLocal)) + aim * new Vector3(0f, GripDown * GunLength, GripBack * GunLength);
        gun.localPosition = Vector3.Lerp(GunPocket, hold, k);
        gun.localRotation = Quaternion.Slerp(Quaternion.Euler(80f, 0f, 0f), aim, k);
        gun.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, k);
    }

    void Fire()
    {
        Vector3 at = gunMuzzle != null && gun != null && gun.gameObject.activeInHierarchy ? gunMuzzle.position : transform.position + Vector3.up * 0.5f + transform.forward * 0.8f;
        GameAudio.Play3D("shotgun", at, 1f, 45f, 0.05f);
        recoil = GunRecoil;
        // Éclair de bouche : une boule lumineuse et une lumière brève.
        var flash = new GameObject("EclairFusil");
        flash.transform.position = at;
        var light = flash.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.78f, 0.4f);
        light.range = 7f;
        light.intensity = 4f;
        var ball = GameArt.Prim(PrimitiveType.Sphere, flash.transform, Vector3.zero, Vector3.one * 0.16f,
            GameArt.Glow("EclairFusil", new Color(1f, 0.85f, 0.5f), 3f));
        ball.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(flash, 0.07f);
    }

    void BuildGun()
    {
        gun = new GameObject("Fusil").transform;
        gun.SetParent(body, false);
        // Modèle Meshy : canon le long de +X (crosse en -X), dessus en +Y ; tourné pour pointer vers l'avant (+Z).
        var holder = new GameObject("Modele").transform;
        holder.SetParent(gun, false);
        holder.localRotation = Quaternion.Euler(0f, -90f, 0f);
        if (GameArt.SpawnModelFit("FusilPion", holder, GunLength) != null)
        {
            gunMuzzle = new GameObject("Bouche").transform;
            gunMuzzle.SetParent(gun, false);
            gunMuzzle.localPosition = new Vector3(0f, 0.05f, GunLength * 0.5f);
            foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            gun.gameObject.SetActive(false);
            return;
        }
        Destroy(holder.gameObject);
        // Repli : construit le long de l'axe Y d'un pivot couché vers l'avant (Y local -> avant ; -Z local -> haut).
        var pivot = new GameObject("Axe").transform;
        pivot.SetParent(gun, false);
        pivot.localRotation = Quaternion.Euler(90f, 0f, 0f);
        const float L = GunLength;
        Material synth = GameArt.Lit("FusilCrosse", new Color(0.07f, 0.07f, 0.075f), null, 0.15f);
        Material steel = GameArt.Lit("FusilAcier", new Color(0.12f, 0.12f, 0.13f), null, 0.75f);
        Material grip = GameArt.Lit("FusilPompe", new Color(0.09f, 0.09f, 0.09f), null, 0.25f);
        // Crosse (un peu tombante), plaque de couche, poignée pistolet, carcasse, canon, tube magasin, pompe, pontet, guidon.
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, -0.38f * L, 0.03f), new Vector3(0.05f, 0.26f * L, 0.1f), synth);
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, -0.5f * L + 0.01f, 0.05f), new Vector3(0.055f, 0.02f, 0.13f), grip);
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, -0.22f * L, 0.07f), new Vector3(0.045f, 0.06f, 0.11f), synth);
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, -0.12f * L, 0f), new Vector3(0.05f, 0.18f * L, 0.065f), steel);
        GameArt.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0f, 0.2f * L, -0.012f), new Vector3(0.028f, 0.3f * L, 0.028f), steel);
        GameArt.Prim(PrimitiveType.Cylinder, pivot, new Vector3(0f, 0.14f * L, 0.022f), new Vector3(0.03f, 0.24f * L, 0.03f), steel);
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, 0.13f * L, 0.025f), new Vector3(0.05f, 0.11f * L, 0.055f), grip);
        GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, -0.14f * L, 0.045f), new Vector3(0.012f, 0.05f, 0.03f), steel);
        GameArt.Prim(PrimitiveType.Sphere, pivot, new Vector3(0f, 0.49f * L, -0.03f), Vector3.one * 0.012f, steel);
        gunMuzzle = new GameObject("Bouche").transform;
        gunMuzzle.SetParent(pivot, false);
        gunMuzzle.localPosition = new Vector3(0f, 0.52f * L, -0.012f);
        foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        gun.gameObject.SetActive(false);
    }
}

// V0.7.30 (8.15) : canard à roulettes du Pion Roi des Canards, objet interactif (contour blanc) : le joueur qui clique dessus
// reçoit un Canard en Plastique Coloré de la même couleur (GameSession.StealRollingDuck).
public class RollingDuck : Interactable
{
    Pion pion;

    public static void Attach(Transform ride, Pion owner)
    {
        var duck = ride.gameObject.AddComponent<RollingDuck>();
        duck.pion = owner;
        duck.FitTrigger(new Vector3(0.6f, 0.5f, 0.7f));
    }

    public override float Range => GameRules.RollingDuckRange;
    public override bool CanInteract => pion != null && pion.Mounted;
    public override string Prompt => Loc.F("Ramasser {0}", Loc.T(Items.Get(ItemType.CanardColore + 1).name));
    public override void Interact() => GameSession.Instance.StealRollingDuck(pion.Id);
}
