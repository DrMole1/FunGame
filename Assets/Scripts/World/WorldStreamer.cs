using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// Étale sur plusieurs images ce qui figerait le jeu d'un coup à la création d'une zone (décor purement visuel, captures de
// reflets), et éteint les lampes trop loin de la caméra pour éclairer quoi que ce soit de visible.
public class WorldStreamer : MonoBehaviour
{
    // Temps consacré à la construction à chaque image.
    const long BudgetMs = 3;
    // Reflets : capturés seulement près de la caméra, le plus proche d'abord, une image sur deux (chacun rend 6 vues). La caméra
    // voit à 45 m : à 70 m, le reflet est prêt avant d'être visible.
    const float ProbeRange = 70f;
    const int ProbeFrameInterval = 2;
    // Portée utile d'une capture : sa distance de vue (30 m) et la portée des lampes qu'elle montre.
    const float ProbeLampRange = 50f;
    // Caméra trop rapide (téléportation, boulet de Canon, toboggan) : on ne capture plus rien en route, chaque endroit
    // traversé coûterait 6 rendus pour un reflet aussitôt dépassé. Les captures reprennent un instant après le ralentissement.
    const float FastCameraSpeed = 15f, FastCameraCooldown = 0.5f;
    Vector3 lastEye;
    bool hasEye;
    float fastUntil;

    // La caméra voit à 45 m (V0.7.23 : jusqu'à 80 m quand le brouillard est léger, 50 m désormais, GameSession.UpdateAtmosphere) et une lampe porte à
    // moins de 10 m : au-delà, elle n'éclaire rien de visible.
    const float LampRange = 90f;
    const int LampsPerFrame = 64;
    // V0.8.8 (performances, point 6) : une lampe s'allume si la caméra peut voir ce qu'elle éclaire (distance de vue + sa portée,
    // plus une marge) ; parcourues deux fois plus vite, pour suivre la vue qui s'allonge en sortant dans un ravin ou une cour.
    const float LampViewMargin = 3f;
    const int LampsPerFrameByView = 128;

    static WorldStreamer instance;
    readonly Queue<Action> work = new Queue<Action>();
    readonly List<ReflectionProbe> probes = new List<ReflectionProbe>();
    readonly List<ReflectionProbe> allProbes = new List<ReflectionProbe>();
    readonly List<FlickerLight> lamps = new List<FlickerLight>();
    readonly Stopwatch watch = new Stopwatch();
    int nextLamp;
    // V0.8.6 (performances, point 4) : capture en cours, étalée sur plusieurs images (une face par image) ; ses lampes restent
    // allumées jusqu'à la fin.
    ReflectionProbe capturing;
    int captureId;
    float captureStart;
    // Au-delà, la capture est abandonnée (sonde désactivée en route : elle ne finirait jamais).
    const float CaptureTimeout = 1.5f;

    static WorldStreamer Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("WorldStreamer");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<WorldStreamer>();
            }
            return instance;
        }
    }

    // Du décor reste à poser.
    public static bool Busy => instance != null && instance.work.Count > 0;
    // Pendant l'écran de chargement, le décor se pose beaucoup plus vite.
    public static bool Loading;
    // Temps de génération par image derrière l'écran de chargement, commun aux trois tâches (zone, navigation, décor) : le chien
    // au galop (LoadingDog) reste fluide. Avant : environ 30 ms pour chacune, soit 10 images par seconde.
    // 'share' : part de ce temps où la tâche doit avoir fini, pour en laisser aux suivantes.
    const double LoadingFrameMs = 28.0;
    static readonly Stopwatch loadingWatch = new Stopwatch();
    static int loadingFrame = -1;

    public static bool LoadingTimeLeft(double share)
    {
        if (loadingFrame != Time.frameCount)
        {
            loadingFrame = Time.frameCount;
            loadingWatch.Restart();
        }
        return loadingWatch.Elapsed.TotalMilliseconds < LoadingFrameMs * share;
    }

    // Hors du jeu (outils de l'éditeur), le travail est fait tout de suite.
    public static void Enqueue(Action action)
    {
        if (Application.isPlaying) Instance.work.Enqueue(action);
        else action();
    }

    public static void EnqueueProbe(ReflectionProbe probe)
    {
        if (Application.isPlaying)
        {
            Instance.probes.Add(probe);
            Instance.allProbes.Add(probe);
        }
        else probe.RenderProbe();
    }

    // Courant du labyrinthe (1 : normal ; 0 : Couvre Feu) : néons, reflets déjà capturés (le damier ne reflète plus de lampes
    // éteintes) et fenêtres allumées.
    public static void SetPower(float power)
    {
        if (Mathf.Approximately(power, FlickerLight.Power)) return;
        FlickerLight.Power = power;
        GameArt.WindowLit.color = Color.Lerp(GameArt.WindowDark.color, Color.white, power);
        if (instance == null) return;
        instance.allProbes.RemoveAll(p => p == null);
        foreach (var probe in instance.allProbes) probe.intensity = power;
    }

    // V0.7.5 : autres points de vue dont les lampes proches restent allumées (caméras de sécurité de la Control Room).
    public static readonly List<Vector3> ExtraEyes = new List<Vector3>();
    const float ExtraEyeLampRange = 30f;

    public static void Register(FlickerLight lamp)
    {
        if (Application.isPlaying) Instance.lamps.Add(lamp);
    }

    void Update()
    {
        TrackCameraSpeed();
        CullFarDecor();
        watch.Restart();
        // (Au moins un élément par image : le décor avance même quand les autres tâches ont pris tout le temps.)
        bool first = Loading;
        while (work.Count > 0 && (first || (Loading ? LoadingTimeLeft(1.0) : watch.ElapsedMilliseconds < BudgetMs)))
        {
            first = false;
            work.Dequeue()();
        }
        // Les reflets montrent le décor et les lampes : ils attendent que tout soit en place.
        // (Pas pendant le Couvre Feu : le reflet garderait des lampes éteintes une fois le courant revenu.)
        if (capturing != null && (!capturing.isActiveAndEnabled || capturing.IsFinishedRendering(captureId) || Time.unscaledTime - captureStart > CaptureTimeout))
            capturing = null;
        bool busyCapture = capturing != null;
        bool captured = !busyCapture && work.Count == 0 && probes.Count > 0 && FlickerLight.Power >= 1f && Time.frameCount % ProbeFrameInterval == 0
            && Time.unscaledTime >= fastUntil && CaptureNearestProbe();
        if (busyCapture) return;
        // La capture se fait plus tard dans l'image : ses lampes doivent rester allumées jusque-là.
        if (!captured) CullLamps();
    }

    // Après la mise à jour des lampes : leurs niveaux, pour les traits de craie.
    void LateUpdate() => ChalkLight.Flush();

    // Un saut de caméra isolé (changement de joueur regardé, sortie de téléportation) compte aussi comme rapide : la zone
    // d'arrivée attend son demi-seconde avant ses captures.
    void TrackCameraSpeed()
    {
        Camera cam = Camera.main;
        if (cam == null) { hasEye = false; return; }
        Vector3 eye = cam.transform.position;
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
        if (hasEye && (eye - lastEye).sqrMagnitude > FastCameraSpeed * FastCameraSpeed * dt * dt) fastUntil = Time.unscaledTime + FastCameraCooldown;
        // Saut de caméra (téléportation, changement de joueur regardé) : tout le petit décor est revu tout de suite.
        if (hasEye && (eye - lastEye).sqrMagnitude > DecorJump * DecorJump) decorFullSweep = true;
        lastEye = eye;
        hasEye = true;
    }

    bool CaptureNearestProbe()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 eye = cam.transform.position;
        int best = -1;
        float bestDist = ProbeRange * ProbeRange;
        for (int k = probes.Count - 1; k >= 0; k--)
        {
            ReflectionProbe candidate = probes[k];
            if (candidate == null)
            {
                probes[k] = probes[probes.Count - 1];
                probes.RemoveAt(probes.Count - 1);
                if (best == probes.Count) best = k;
                continue;
            }
            if (!candidate.isActiveAndEnabled) continue;
            float d = (candidate.transform.position - eye).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = k; }
        }
        if (best < 0) return false;

        ReflectionProbe probe = probes[best];
        probes[best] = probes[probes.Count - 1];
        probes.RemoveAt(probes.Count - 1);
        // Seules les lampes autour du reflet : les autres restent éteintes.
        Vector3 at = probe.transform.position;
        float range = ProbeLampRange * ProbeLampRange;
        foreach (var lamp in lamps)
            if (lamp != null && (lamp.transform.position - at).sqrMagnitude < range) lamp.SetLit(true);
        if (GameRules.PerfProbeSlicing)
        {
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            captureId = probe.RenderProbe();
            capturing = probe;
            captureStart = Time.unscaledTime;
        }
        else probe.RenderProbe();
        return true;
    }

    // V0.8.6 (performances, point 3) : zone réaffichée : ses lampes proches de la caméra se rallument tout de suite (sans attendre le
    // balayage de CullLamps, quelques images plus tard).
    public static void RelightNear(FlickerLight[] zoneLamps)
    {
        Camera cam = Camera.main;
        if (zoneLamps == null || cam == null) return;
        Vector3 eye = cam.transform.position;
        foreach (var lamp in zoneLamps)
            if (lamp != null)
            {
                lamp.SetLit(LampReaches(lamp, eye, cam.farClipPlane));
                float close = GameRules.FarDecorRange + lamp.Range;
                lamp.SetDistant(GameRules.PerfDistantLampsVertex && (lamp.transform.position - eye).sqrMagnitude > close * close);
            }
    }

    // La lampe peut-elle éclairer quelque chose que voit la caméra ?
    static bool LampReaches(FlickerLight lamp, Vector3 eye, float far)
    {
        float reach = GameRules.PerfLampByView ? Mathf.Min(LampRange, far + lamp.Range + LampViewMargin) : LampRange;
        return (lamp.transform.position - eye).sqrMagnitude < reach * reach;
    }

    void CullLamps()
    {
        Camera cam = Camera.main;
        if (cam == null || lamps.Count == 0) return;
        Vector3 eye = cam.transform.position;
        float far = cam.farClipPlane;
        int perFrame = GameRules.PerfLampByView ? LampsPerFrameByView : LampsPerFrame;
        for (int k = 0; k < perFrame && lamps.Count > 0; k++)
        {
            if (nextLamp >= lamps.Count) nextLamp = 0;
            FlickerLight lamp = lamps[nextLamp];
            if (lamp == null)
            {
                lamps[nextLamp] = lamps[lamps.Count - 1];
                lamps.RemoveAt(lamps.Count - 1);
                continue;
            }
            Vector3 at = lamp.transform.position;
            bool lit = LampReaches(lamp, eye, far);
            bool extra = false;
            for (int e = 0; !extra && e < ExtraEyes.Count; e++) extra = (at - ExtraEyes[e]).sqrMagnitude < ExtraEyeLampRange * ExtraEyeLampRange;
            lamp.SetLit(lit || extra);
            // V0.8.8 (performances, point 7) : lampe dont la lumière s'arrête avant FarDecorRange (ni caméra de la Control Room près
            // d'elle) : calculée par sommet.
            float close = GameRules.FarDecorRange + lamp.Range;
            lamp.SetDistant(GameRules.PerfDistantLampsVertex && !extra && (at - eye).sqrMagnitude > close * close);
            nextLamp++;
        }
    }

    // ================= V0.8.8 (performances, point 5) : petit décor lointain =================
    // Dans un ravin ou une cour, la vue passait de 45 à 80 m (GameSession.UpdateAtmosphere ; 50 m désormais) : la caméra dessinait alors 2 à 3 fois plus
    // d'objets, surtout du petit décor (chaises, flammes, yeux, blocs...) que le brouillard cachait déjà presque entièrement. Au-delà
    // de FarDecorRange (de la caméra, ou des caméras de la Control Room), il n'est plus dessiné (forceRenderingOff : sa collision
    // reste, et l'affichage des zones masquées, qui passe par enabled, n'est pas touché). Revu par morceaux à chaque image, en entier
    // après un saut de caméra.
    struct FarDecor
    {
        public Renderer renderer;
        public Vector3 center;
        public float radius;
        public bool off;
    }

    const float DecorMaxSize = 5f, DecorMargin = 1f, DecorJump = 5f;
    // Les caméras de la Control Room voient à 35 m.
    const float DecorExtraEyeRange = 40f;
    const int DecorPerFrame = 3000;
    readonly List<FarDecor> decor = new List<FarDecor>();
    int nextDecor;
    bool decorFullSweep;

    // Scripts qui animent leur objet sur place (le reste peut le déplacer : on n'y touche pas).
    static bool InPlaceScript(MonoBehaviour b) => b is FlickerLight || b is Bobbing || b is SwingingBulb || b is ChandelierSwing
        || b is CandleFlameDance || b is DollEyes || b is DiscoBall || b is Eye || b is Laser;

    // À la fin de la génération d'une zone (après la fusion du décor). Jamais : les morceaux du bâti, ce qui peut se déplacer
    // (Rigidbody, Animator, script), le Hub 0.
    public static void RegisterFarDecor(Transform zoneRoot, Transform exclude)
    {
        if (!Application.isPlaying || !GameRules.PerfFarDecorCull || zoneRoot == null) return;
        var self = Instance;
        self.decor.RemoveAll(d => d.renderer == null);
        var still = new Dictionary<Transform, bool>();
        bool Still(Transform t)
        {
            if (t == null || t == zoneRoot) return true;
            if (still.TryGetValue(t, out bool known)) return known;
            bool ok = t != exclude && t.GetComponent<Rigidbody>() == null && t.GetComponent<Animator>() == null;
            if (ok)
                foreach (var b in t.GetComponents<MonoBehaviour>())
                    if (b != null && !InPlaceScript(b)) { ok = false; break; }
            ok = ok && Still(t.parent);
            still[t] = ok;
            return ok;
        }
        foreach (var r in zoneRoot.GetComponentsInChildren<Renderer>(false))
        {
            if (r == null || WorldBuilder.IsMergedSource(r) || WorldBuilder.IsArchitectureName(r.name)) continue;
            Bounds b = r.bounds;
            if (r.name != WorldBuilder.MergedName && (b.size.x > DecorMaxSize || b.size.y > DecorMaxSize || b.size.z > DecorMaxSize)) continue;
            if (!Still(r.transform)) continue;
            self.decor.Add(new FarDecor { renderer = r, center = b.center, radius = b.extents.magnitude + DecorMargin });
        }
        self.decorFullSweep = true;
    }

    void CullFarDecor()
    {
        if (decor.Count == 0) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        int count = decorFullSweep ? decor.Count : Mathf.Min(DecorPerFrame, decor.Count);
        decorFullSweep = false;
        for (int k = 0; k < count && decor.Count > 0; k++)
        {
            if (nextDecor >= decor.Count) nextDecor = 0;
            FarDecor d = decor[nextDecor];
            if (d.renderer == null)
            {
                decor[nextDecor] = decor[decor.Count - 1];
                decor.RemoveAt(decor.Count - 1);
                continue;
            }
            float near = GameRules.FarDecorRange + d.radius;
            bool seen = (d.center - eye).sqrMagnitude < near * near;
            if (!seen)
            {
                float extra = DecorExtraEyeRange + d.radius;
                for (int e = 0; !seen && e < ExtraEyes.Count; e++) seen = (d.center - ExtraEyes[e]).sqrMagnitude < extra * extra;
            }
            if (d.off == seen)
            {
                d.off = !seen;
                d.renderer.forceRenderingOff = d.off;
                decor[nextDecor] = d;
            }
            nextDecor++;
        }
    }
}
