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
public class Pion : Entity
{
    public enum State : byte { Idle = 0, Approach = 1, Curious = 2, Rush = 3, Flee = 4, Rest = 5, Fetch = 6 }

    const float Height = 1.15f;
    const float TouchDistance = 0.75f;
    const float RushTimeout = 6f, RestDuration = 3f;

    public override EntityKind Kind => EntityKind.Pion;
    public override string DisplayName => "Le Pion";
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
        Calm();
        calmUntil = Time.time + GameRules.PionScareCooldown;
    }

    // Hôte : un objet vient d'être posé près de lui. Il ne s'y intéresse qu'en état curieux, les mains (la tête) vides.
    public bool OfferPlaced(int deviceId, Vector3 position)
    {
        if (Current != State.Curious || Carried != ItemType.None) return false;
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
                    curiousTimer = Range(GameRules.PionCuriousMin, GameRules.PionCuriousMax);
                }
                // Il garde ses distances : il suit le joueur jusqu'à 5 m, sans s'approcher plus.
                if (d > GameRules.PionWatchDistance) Pursue(target, dt);
                else Face(target.Position, dt);
                if (Current == State.Curious)
                {
                    curiousTimer -= dt;
                    if (curiousTimer <= 0f) BeginRush(target.PlayerId);
                }
                break;
            }

            case State.Rush:
            {
                if (!Valid(target) || stateTimer > RushTimeout) { Calm(); break; }
                Speed = GameRules.BaseSpeed * GameRules.PionRushMultiplier;
                Pursue(target, dt);
                if (InReach(target, TouchDistance))
                {
                    Host?.Hit(this, TargetId, GameRules.PionDamage, GameRules.PionKnockback);
                    // Repos en attendant la réponse du joueur (immédiate quand c'est l'hôte : OnStolen peut déjà fuir).
                    Current = State.Rest;
                    stateTimer = 0f;
                    ClearPath();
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

            case State.Rest:
                Speed = 0f;
                // Sans réponse du joueur (déconnecté), il n'attend pas indéfiniment.
                if (stateTimer >= RestDuration && (!stealPending || stateTimer > RestDuration * 3f)) { stealPending = false; Calm(); }
                break;
        }
    }

    void OnStolen(ItemType type)
    {
        stealPending = false;
        if (type == ItemType.None || this == null) return;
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

    void Calm()
    {
        Current = State.Idle;
        TargetId = "";
        stateTimer = 0f;
        ClearPath();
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

    public override string Extra => ((int)Carried).ToString();
    protected override void ApplyExtra(string extra) => Carried = (ItemType)NetworkGame.I(extra);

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

    // V0.4.9 : Pion_Attaque quand il blesse un joueur (joué chez tous).
    public override string HurtSound => "pion_attack";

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
        walkPhase += dt * visualSpeed * 9f;
        float swing = Mathf.Sin(walkPhase) * Mathf.Clamp01(visualSpeed / 1.5f) * 35f;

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
        else if (Current == State.Curious && visualSpeed < 1f)
        {
            hopNext -= dt;
            if (hopNext <= 0f)
            {
                hopNext = Random.Range(1.5f, 4f);
                if (Random.value < 0.5f) hopTimer = 0f;
            }
        }
        if (windKey != null)
        {
            keyAngle = Mathf.Repeat(keyAngle + Mathf.Min(KeySpin + KeySpinPerSpeed * visualSpeed, KeySpinMax) * dt, 360f);
            windKey.localRotation = Quaternion.Euler(0f, 0f, keyAngle);
        }
        legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
        legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        // Les bras balancent à l'opposé des jambes (modèle V0.7.28).
        if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.6f, 0f, 0f);
        if (armR != null) armR.localRotation = Quaternion.Euler(swing * 0.6f, 0f, 0f);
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
                carriedVisual.localPosition = new Vector3(0f, Height + 0.06f - headBase.y, 0f);
                if (GameArt.SpawnModel(Items.ModelName(Carried), carriedVisual, 0.3f) == null)
                    GameArt.Prim(PrimitiveType.Sphere, carriedVisual, new Vector3(0f, 0.12f, 0f), Vector3.one * 0.22f,
                        GameArt.Lit("Item" + Carried, Items.Get(Carried).color, null, 0.8f));
                else Items.ApplyLook(carriedVisual, Carried);
            }
        }
    }
}
