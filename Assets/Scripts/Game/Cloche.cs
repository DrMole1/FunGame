using System.Collections.Generic;
using UnityEngine;

// La Cloche (entité ID 5, type Normal) : petite cloche de bronze sur pattes, de la vitesse d'un joueur qui marche.
// Immobile au départ, elle "obnubile" tout joueur qui entre dans son champ de vision (360°, 25 m) : sa caméra est forcée
// de la regarder jusqu'à ce qu'un mur coupe la ligne de vue (V0.6 : chaque fois, 20 de sérénité en moins, plus de dégâts
// toutes les 2 secondes). Elle scintille (animation et son) en obnubilant. Elle marche ensuite vers le premier joueur
// obnubilé (ou vers un autre joueur obnubilé s'il lui échappe) ; V0.6 : arrivée à 0,4 m de lui, elle explose (animation
// et particules) et tue les joueurs à moins de 2 m. Sans plus personne d'obnubilé, elle part en courant (x1,5) vers un
// endroit de sa zone à 50-70 m ("en recherche", sans obnubiler), puis redevient immobile.
// V0.7.28 (19, Note 01) : nouveau modèle Meshy (cloche de bronze au grand sourire, anneau au sommet, bras et jambes
// mécaniques ; Cloche_Nouveau.fbx), avec les mêmes animations de marche et de course. Elle est 30 % plus grande (1,3 m),
// et sa cloche-tête a la couleur de la Cloche Décorative (laiton doré, ClocheSetup).
public class Cloche : Entity
{
    public enum State : byte { Idle = 0, Approach = 1, Search = 2, Explode = 3, Alert = 4, Punch = 5 }

    // V0.7.28 : 30 % plus grande (modèle de 1 m agrandi en jeu ; hauteurs ci-dessous à cette taille).
    protected const float Size = 1.3f;
    protected virtual float EyeHeight => 0.7f * Size;
    protected override float ModelScale => Size;

    public override EntityKind Kind => EntityKind.Cloche;
    public override string DisplayName => "La Cloche";
    public override float ChestHeight => 0.65f * Size;
    public State Current { get => (State)state; protected set => state = (byte)value; }

    // Joueurs obnubilés, dans l'ordre où ils l'ont été.
    protected readonly List<string> obsessed = new List<string>();
    protected readonly List<string> scratch = new List<string>();
    protected float searchTimer, explodeTimer;

    // V0.7.32 : Cloches Améliorées (ClochesAmeliorees.cs) : point que leurs proies sont forcées de regarder ; chaque tintement
    // (Pulse) frappe de nouveau un joueur déjà obnubilé (Cloche d'Alerte, Cloche de Combat).
    public virtual Vector3 LookPoint => transform.position + Vector3.up * ChestHeight;
    public virtual bool RingsAgain => false;
    protected virtual string RingClip => "cloche_ring";
    protected virtual float RingPitch => 1.35f;
    protected virtual int BlastDamage => GameRules.ClocheDamage;
    protected virtual Vector3 BlastCenter => transform.position + Vector3.up * 0.5f * Size;


    public bool Obsesses(string playerId) => obsessed.Contains(playerId);

    // V0.7.11 (Note 01) : un joueur qui en appelle deux fois un autre par ses aboiements n'est plus obnubilé ; il ne l'est plus
    // pendant quelques secondes (sinon la cloche le reprendrait aussitôt).
    public const float ReleaseImmunity = 5f;
    readonly Dictionary<string, float> released = new Dictionary<string, float>();

    public void Release(string playerId)
    {
        obsessed.Remove(playerId);
        released[playerId] = Time.time + ReleaseImmunity;
    }

    protected bool Released(string playerId) => released.TryGetValue(playerId, out float until) && Time.time < until;



    // Scintillement.
    protected Light flash;
    Renderer[] bodies;
    MaterialPropertyBlock block;
    protected float shimmer;

    protected override void BuildVisual()
    {
        BuildModel();
        bodies = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();
        flash = new GameObject("Scintillement").AddComponent<Light>();
        flash.transform.SetParent(transform, false);
        flash.transform.localPosition = new Vector3(0f, 0.8f, 0.4f) * Size;
        flash.type = LightType.Point;
        flash.color = new Color(1f, 0.85f, 0.5f);
        flash.range = 5f;
        flash.shadows = LightShadows.None;
        flash.enabled = false;
    }

    protected virtual void BuildModel()
    {
        if (!LoadCreature("ClocheArt"))
        {
            Material bronze = GameArt.Lit("ClocheBronze", new Color(0.72f, 0.6f, 0.32f), null, 0.7f);
            GameArt.Prim(PrimitiveType.Sphere, transform, new Vector3(0f, 0.7f, 0f), new Vector3(0.5f, 0.55f, 0.5f), bronze);
            GameArt.Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.12f, 0.25f, 0.12f), bronze);
        }
    }

    // ================= Simulation (hôte) =================

    public override void Simulate(float dt, IReadOnlyList<PlayerPresence> players)
    {
        if (Current == State.Explode)
        {
            // Le temps que tous les joueurs voient l'explosion, puis elle quitte la partie.
            Speed = 0f;
            obsessed.Clear();
            explodeTimer += dt;
            if (explodeTimer > 0.5f) Expired = true;
            return;
        }
        if (Current == State.Search)
        {
            obsessed.Clear();
            TargetId = "";
            Speed = GameRules.BaseSpeed * GameRules.ClocheSearchMultiplier;
            searchTimer += dt;
            FollowPath(dt);
            if (PathDone || searchTimer > 30f)
            {
                Current = State.Idle;
                Speed = 0f;
            }
            return;
        }

        // Qui la voit (et qu'elle voit) : 360°, 25 m ; seul un mur coupe la vision, même en marche discrète.
        scratch.Clear();
        foreach (var p in players)
            if (Valid(p) && !Released(p.PlayerId) && Sees(p, EyeHeight, GameRules.ClocheSightRange, 360f, false)) scratch.Add(p.PlayerId);
        obsessed.RemoveAll(id => !scratch.Contains(id));
        bool newcomer = false;
        foreach (string id in scratch)
            if (!obsessed.Contains(id)) { obsessed.Add(id); newcomer = true; }
        if (newcomer) Pulse++;

        if (obsessed.Count == 0)
        {
            if (Current == State.Approach) BeginSearch();
            return;
        }
        // Elle va vers le premier joueur obnubilé (ou le suivant, si le premier lui a échappé).
        if (Current == State.Idle || !obsessed.Contains(TargetId))
        {
            Current = State.Approach;
            TargetId = obsessed[0];
            repathTimer = 0f;
        }
        var target = Find(players, TargetId);
        if (target == null) return;
        Speed = GameRules.BaseSpeed;
        if (HorizontalDistance(target) > GameRules.ClocheStopDistance || Mathf.Abs(Feet(target).y - transform.position.y) > 1.2f)
        {
            Pursue(target, dt);
            return;
        }
        // Tout contre sa proie : elle explose. V0.7.10 (Note 01) : comme Le Réveil, son explosion fait disparaître les objets au sol.
        Detonate();
    }

    protected void Detonate()
    {
        Current = State.Explode;
        Speed = 0f;
        explodeTimer = 0f;
        Host?.Explode(this, BlastCenter, GameRules.ClocheBlastRadius, BlastDamage, GameRules.ClocheKnockback);
    }

    // V0.8.9 (8, Note 04) : proie partie : elle repart en recherche (une explosion en cours va à son terme).
    public override void PreyGone()
    {
        if (Current == State.Explode) return;
        obsessed.Remove(TargetId);
        if (Current == State.Idle || Current == State.Search) { TargetId = ""; return; }
        LoseQuarry();
    }

    protected virtual void LoseQuarry() => BeginSearch();

    void BeginSearch()
    {
        Current = State.Search;
        TargetId = "";
        searchTimer = 0f;
        int here = nav.NodeAt(transform.position);
        int zone = here >= 0 ? nav.ZoneOfNode(here) : 0;
        PlanPath(nav.RandomNode(zone, rnd, transform.position, GameRules.ClocheSearchMin, GameRules.ClocheSearchMax), 0f);
    }

    public override string Extra => string.Join("+", obsessed);

    protected override void ApplyExtra(string extra)
    {
        obsessed.Clear();
        if (extra.Length > 0) obsessed.AddRange(extra.Split('+'));
    }

    // ================= Affichage =================

    // Toutes Cloches confondues : jamais deux tintements à moins d'1 seconde d'intervalle.
    const float RingInterval = 1f;
    static float lastRing = float.NegativeInfinity;

    // Explosion vue et entendue par tous (comme Le Réveil), éclats de bronze.
    protected override void OnStateChanged(byte previous, byte next)
    {
        if ((State)next != State.Explode) return;
        Vector3 at = BlastCenter;
        GameAudio.Play3D("explosion", at, 1f, 40f, 0.05f);   // V0.7.28 : son Explosion, comme Le Réveil
        Vector3 ground = Physics.Raycast(at, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : transform.position;
        Fx.Explosion(at, ground, GameArt.Lit("EclatsBronze", new Color(0.72f, 0.6f, 0.32f), null, 0.7f));
        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, at);
            if (d < 10f) OrbitCamera.Shake(Mathf.Lerp(0.9f, 0.15f, d / 10f));
        }
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        if (flash != null) flash.enabled = false;
    }

    protected override void OnPulse()
    {
        shimmer = 1f;
        if (Time.time - lastRing < RingInterval) return;
        lastRing = Time.time;
        // GDD 12 (V0.6.1) : le son de cloche, tiré vers les aigus.
        GameAudio.Play3D(RingClip, LookPoint, 1f, 40f, 0.04f, RingPitch);
    }

    protected override void Animate(float dt)
    {
        if (Current == State.Explode) return;
        if (shimmer > 0f || flash.enabled)
        {
            shimmer = Mathf.Max(0f, shimmer - dt / 0.9f);
            float k = shimmer * (0.6f + 0.4f * Mathf.Sin(Time.time * 40f));
            flash.enabled = shimmer > 0f;
            flash.intensity = 3f * k;
            block.SetColor("_Color", Color.Lerp(Color.white, new Color(2.2f, 1.9f, 1.3f), k));
            foreach (var r in bodies) if (r != null) r.SetPropertyBlock(block);
        }
        AnimateBody(dt);
    }

    protected virtual void AnimateBody(float dt)
    {
        if (animator == null) return;
        string wanted = visualSpeed < 0.3f ? "Idle" : Current == State.Search ? "Run" : "Walk";
        PlayAnim(wanted);
        animator.speed = wanted == "Walk" ? Mathf.Clamp(visualSpeed / 1.4f, 0.6f, 2f) : wanted == "Run" ? Mathf.Clamp(visualSpeed / 4f, 0.8f, 2f) : 1f;
    }
}
