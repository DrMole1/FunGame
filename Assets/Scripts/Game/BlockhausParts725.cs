using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (11.4) : objets du Blockhaus.
// - SwingingBulb : ampoule nue pendue au plafond par son câble, qui se balance légèrement de droite à gauche (visuel, local).
// - BlockClock : vieille horloge (Meshy), heure figée sur 19h45, balancier qui bat toutes les 2 secondes (tic-tac : Pendule_Sonne).
//   Un joueur qui la regarde en vision directe à moins de 15 m voit sa caméra balancer au rythme du balancier (comme le Métronome).
//   Un joueur resté plus de 7 secondes de suite à moins de 7 m d'une horloge : elle a 50 % de chance de se figer (l'hôte tire au sort
//   et prévient tout le monde : GameSession, WC -> WF ; un message par séjour : négligeable).
//   Quand une entité Cauchemar approche (moins de 25 m), le balancier s'affole : il bat jusqu'à 2,5 fois plus vite (tic-tac compris).
//   Purement local : chaque joueur voit les entités que l'hôte lui envoie, rien de plus sur le réseau.
// - TrappedPhone (EE5) : téléphone piégé. Il vibre et sonne (Telephone_Sonne, rejouée 2 s après la fin de chaque sonnerie) dès qu'un
//   joueur passe à moins de 15 m ; on peut alors
//   cliquer dessus : il se tait et explose (GameSession, WP -> WQ).
public class SwingingBulb : MonoBehaviour
{
    float amplitude, period, phase;

    public void Init(System.Random rnd)
    {
        amplitude = 4f + (float)rnd.NextDouble() * 3f;
        period = 2.8f + (float)rnd.NextDouble() * 1.4f;
        phase = (float)rnd.NextDouble() * Mathf.PI * 2f;
    }

    void Update() => transform.localRotation = Quaternion.AngleAxis(amplitude * Mathf.Sin(Time.time * Mathf.PI * 2f / period + phase), Vector3.forward);
}

public class BlockClock : MonoBehaviour
{
    public static readonly List<BlockClock> All = new List<BlockClock>();
    public const float Period = 2f, SwingAngle = 9f, LookRange = 15f, StayRange = 7f, StaySeconds = 7f;
    const float SoundRange = 12f;
    // Accélération à l'approche d'un Cauchemar : de 1 (à 25 m et au-delà) à 2,5 (à 5 m et moins), atteinte en douceur.
    public const float PanicRange = 25f, PanicNear = 5f, PanicMax = 2.5f;
    double phase;
    float pace = 1f;

    public int Id { get; private set; }
    public bool Frozen { get; private set; }
    Transform pendulum;
    Vector3 face;          // point visé (le cadran)
    float frozenAngle;
    int lastBeat = -1;
    // Joueur local : depuis quand il est resté près de l'horloge, et s'il a déjà demandé le tirage pour ce séjour.
    float stayStart = -1f;
    bool asked;

    public static BlockClock Attach(GameObject holder, int id, Transform pendulumPivot, Vector3 faceWorld)
    {
        var c = holder.AddComponent<BlockClock>();
        c.Id = id;
        c.pendulum = pendulumPivot;
        c.face = faceWorld;
        All.Add(c);
        return c;
    }

    void OnDestroy() => All.Remove(this);

    // De -1 à 1 : position du balancier (le même pour toutes les horloges, sur l'horloge du jeu).
    public float Swing => Frozen ? 0f : Mathf.Sin((float)(phase * Mathf.PI * 2.0));

    // Rythme voulu près du point 'p' : 1 sans Cauchemar à moins de 25 m, jusqu'à 2,5 à 5 m et moins (aussi le Métronome).
    public static float PanicPace(Vector3 p) => Mathf.Lerp(PanicMax, 1f, Mathf.InverseLerp(PanicNear, PanicRange, NearestNightmare(p)));

    // Distance au Cauchemar le plus proche (même étage à 4 m près), ou l'infini.
    static float NearestNightmare(Vector3 p)
    {
        float best = float.PositiveInfinity;
        foreach (var e in Entity.Live)
        {
            if (e == null || !e.Nightmare) continue;
            Vector3 d = e.transform.position - p;
            if (Mathf.Abs(d.y) > 4f) continue;
            best = Mathf.Min(best, d.magnitude);
        }
        return best;
    }

    public void Freeze()
    {
        if (Frozen) return;
        Frozen = true;
        frozenAngle = pendulum != null ? pendulum.localEulerAngles.z : 0f;
    }

    void Update()
    {
        if (pendulum == null) return;
        if (Frozen)
        {
            pendulum.localRotation = Quaternion.Euler(0f, 0f, frozenAngle);
            return;
        }
        float wanted = PanicPace(transform.position);
        pace = Mathf.MoveTowards(pace, wanted, Time.deltaTime * 0.8f);
        phase += Time.deltaTime * pace / Period;
        pendulum.localRotation = Quaternion.Euler(0f, 0f, SwingAngle * Swing);
        Camera cam = Camera.main;
        bool near = cam != null && (cam.transform.position - transform.position).sqrMagnitude < SoundRange * SoundRange;
        // Tic-tac : une fois par battement complet (le son contient le tic et le tac).
        int beat = (int)System.Math.Floor(phase);
        if (beat != lastBeat)
        {
            lastBeat = beat;
            // Plus pressé, le tic-tac monte un peu dans les aigus.
            if (near) GameAudio.Play3D("pendulum", face, 0.8f, SoundRange, 0.02f, Mathf.Lerp(1f, 1.25f, (pace - 1f) / (PanicMax - 1f)));
        }
        // Séjour du joueur local près de l'horloge.
        PlayerPresence me = null;
        foreach (var p in PlayerPresence.All) if (p.IsLocal) me = p;
        bool close = me != null && me.Alive && (me.Position - transform.position).sqrMagnitude < StayRange * StayRange
            && Mathf.Abs(me.Position.y - transform.position.y) < 3f;
        if (!close) { stayStart = -1f; asked = false; return; }
        if (stayStart < 0f) stayStart = Time.time;
        if (!asked && Time.time - stayStart > StaySeconds)
        {
            asked = true;
            GameSession.Instance?.AskClockFreeze(this);
        }
    }

    // L'horloge regardée en vision directe à moins de 15 m (pour le balancement de la caméra), ou null.
    public static BlockClock Watched(Camera cam)
    {
        if (cam == null) return null;
        foreach (var c in All)
        {
            if (c == null || c.Frozen) continue;
            Vector3 d = c.face - cam.transform.position;
            if (d.sqrMagnitude > LookRange * LookRange) continue;
            Vector3 v = cam.WorldToViewportPoint(c.face);
            if (v.z <= 0f || v.x < 0.2f || v.x > 0.8f || v.y < 0.15f || v.y > 0.85f) continue;
            if (Physics.Linecast(cam.transform.position, c.face, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(c.transform) && hit.collider.GetComponentInParent<PlayerController>() == null) continue;
            return c;
        }
        return null;
    }
}

public class TrappedPhone : Interactable
{
    public static readonly Dictionary<int, TrappedPhone> All = new Dictionary<int, TrappedPhone>();
    public const float RingRange = 15f;
    public int Id { get; private set; }
    Transform body;
    Vector3 rest;
    AudioSource ring;
    bool ringing, gone;
    // Silence entre deux sonneries ; heure de la prochaine (-1 : la sonnerie joue, ou la pause n'a pas commencé).
    const float RingPause = 2f;
    float nextRing = -1f;

    public static TrappedPhone Attach(GameObject phone, int id)
    {
        var p = phone.AddComponent<TrappedPhone>();
        p.Id = id;
        p.body = phone.transform.childCount > 0 ? phone.transform.GetChild(0) : phone.transform;
        p.rest = p.body.localPosition;
        p.FitTrigger(new Vector3(0.6f, 0.5f, 0.6f));
        All[id] = p;
        return p;
    }

    void OnDestroy()
    {
        if (All.TryGetValue(Id, out var p) && p == this) All.Remove(Id);
        StopRing();
    }

    public override string Prompt => "";
    public override bool CanInteract => ringing && !gone;
    protected override bool OutlineVisible => ringing && !gone;
    public override void Interact() => GameSession.Instance?.AnswerTrappedPhone(this);

    void Update()
    {
        if (gone) return;
        bool anyone = false;
        foreach (var p in PlayerPresence.All)
            if (p.Alive && (p.Position - transform.position).sqrMagnitude < RingRange * RingRange) { anyone = true; break; }
        if (anyone != ringing)
        {
            ringing = anyone;
            if (ringing)
            {
                // Sonnerie jouée en entier, puis rejouée 2 s après sa fin, tant qu'il sonne. (Avant, la source était créée sans être
                // lancée : le téléphone vibrait sans bruit.)
                ring = GameAudio.Loop3D("phone_ring", transform, Vector3.up * 0.1f, 1f, 20f);
                if (ring != null)
                {
                    ring.loop = false;
                    ring.Play();
                }
                nextRing = -1f;
            }
            else StopRing();
            UpdateOutline();
        }
        if (ringing && ring != null && ring.clip != null && !ring.isPlaying)
        {
            if (nextRing < 0f) nextRing = Time.time + RingPause;
            else if (Time.time >= nextRing)
            {
                ring.Play();
                nextRing = -1f;
            }
        }
        // Vibration : le combiné et le socle tremblent par saccades.
        if (body != null)
            body.localPosition = ringing ? rest + new Vector3(Mathf.Sin(Time.time * 83f), 0f, Mathf.Cos(Time.time * 71f)) * 0.004f * (Mathf.Sin(Time.time * 9f) > 0f ? 1f : 0.3f) : rest;
    }

    void StopRing()
    {
        if (ring != null) GameAudio.ReleaseLoop(ring);
        ring = null;
    }

    // Il se tait et explose (chez tous).
    public void Explode()
    {
        if (gone) return;
        gone = true;
        StopRing();
        Vector3 at = transform.position + Vector3.up * 0.15f;
        Fx.Explosion(at, transform.position, GameArt.Lit("EclatsTelephone", new Color(0.05f, 0.05f, 0.05f), null, 0.5f));
        GameAudio.Play3D("explosion", at, 1f, 40f, 0.05f);   // V0.7.26 (14) : son Explosion
        gameObject.SetActive(false);
    }
}
