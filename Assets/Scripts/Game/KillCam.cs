using System.Collections.Generic;
using UnityEngine;

// Visage filmé pendant une mise à mort (entité Cauchemar ou Sanction, Rasput).
public interface IKillFace
{
    Transform FaceRoot { get; }
    // Visage tel qu'il est affiché à cette image (os compris) : centre, direction vers laquelle il est tourné, hauteur (m).
    void GetFace(out Vector3 center, out Vector3 forward, out float height);
    // Éclairage par rapport aux autres (1) : les visages de métal sombre en demandent plus.
    float FaceLight { get; }
    // Os (ou objet) de la tête, secoué pendant le face-à-face.
    Transform FaceHead { get; }
    // Distance de la caméra par rapport aux autres (1 ; moins : plus près).
    float FaceZoom { get; }
    // Rotation de la caméra autour du visage pendant le face-à-face (degrés, positif : sens anti-horaire).
    float FaceRoll { get; }
    // La caméra filme d'abord l'exécution du joueur, de côté, puis seulement le visage.
    bool FilmsExecution { get; }
    // Chez la victime seulement : la caméra filme son visage (on), ou plus (off).
    void SetFilmed(bool on);
}

// Un Cauchemar, une Sanction ou Rasput tue le joueur local : du moment où il est immobilisé jusqu'à la fin du face-à-face, la caméra
// zoome sur le visage de l'entité et ne le quitte plus. Placée après tous les mouvements d'os de l'image (LateUpdate tardif), elle
// vise le vrai centre du visage et reste devant lui, même quand l'entité tourne ou baisse la tête, ou s'en va.
// L'entité est éclairée par trois lampes que seule cette caméra possède, sur un calque réservé (Layer) : le décor reste dans le noir,
// et rien ne passe par le réseau : les autres joueurs la voient comme d'habitude.
// Pendant le face-à-face, l'entité saccade frénétiquement (chez sa victime seulement, le temps du rendu de l'image).
// Le Roi, Le Cavalier et La Tête de Cloche : la caméra filme d'abord l'exécution, de côté, et les néons alentour s'affolent
// (Flashing) jusqu'à ce que le corps s'effondre.
[DefaultExecutionOrder(900)]
public class KillCam : MonoBehaviour
{
    // Calque de l'entité filmée (libre : voir WorldBuilder.StoreyLayerBase, ControlWing.TunnelFloorLayer).
    public const int Layer = 24;

    const float ZoomIn = 0.18f, ZoomOut = 0.35f;
    // Distance au visage, en fois sa hauteur : au début, puis à la fin (la caméra avance encore, lentement).
    const float FarFraming = 1.35f, NearFraming = 1.12f, PushTime = 1.6f;
    // Écart le plus grand entre la caméra et l'axe du visage : ses secousses se voient, mais il reste de face.
    const float MaxAngle = 16f, Follow = 12f;
    const float WallRadius = 0.12f, MinFraming = 0.72f;
    // Rien ne passe devant le visage (bras levé, arme, joueur) : ce qui est plus près de la caméra que l'avant du visage (cette part de
    // sa hauteur, devant son centre) n'est pas dessiné.
    const float FrontDepth = 0.72f;
    // Au-delà, la caméra coupe d'un point de vue à l'autre au lieu de traverser le décor.
    const float CutDistance = 4f;
    // Éclairage de l'entité : devinée dans la pénombre plus que montrée en pleine lumière.
    const float LightLevel = 0.62f;
    // Exécution : distance au début, puis à la fin, hauteur visée (m), et passage de cette vue au visage.
    const float FarExecution = 3.8f, NearExecution = 2.7f, ExecutionPush = 1.3f, ExecutionHeight = 1.65f, ExecutionTurn = 0.2f;
    const float MinExecution = 0.7f;
    // Pas la place de reculer (couloir) : le champ de vision s'élargit d'autant, jusqu'à cet angle.
    const float MaxExecutionFov = 82f, BaseFov = 60f;

    static KillCam instance;

    IKillFace face;
    float startedAt, endAt;
    bool killed, leaving, cutIn;
    bool executing;
    float faceAt, killedAt;
    Transform victim;
    Vector3 executionSide, executionFocus, shotPosition;
    Quaternion shotRotation;
    bool fromShot;
    Vector3 direction;
    Vector2 dodge;
    float currentDistance;
    Vector3 lastPosition;
    Camera view;
    float nearBefore = -1f;
    Quaternion lastRotation;
    Light[] lamps;
    readonly List<(GameObject go, int layer)> layers = new List<(GameObject, int)>(), victimLayers = new List<(GameObject, int)>();

    // La caméra est sur le visage (le corps du joueur, entre les deux, est masqué).
    public static bool Active => instance != null && instance.face != null && !instance.leaving;
    // La caméra filme l'exécution : le corps du joueur se voit, même s'il jouait à la première personne.
    public static bool Executing => Active && (instance.executing || instance.fromShot && Time.time - instance.faceAt < ExecutionTurn * 0.6f);
    // Les néons autour de la victime s'affolent, de l'exécution à la mort du personnage.
    public static bool Flashing => Active && instance.face.FilmsExecution;
    // Points de contrôle (vérifications dans l'éditeur).
    public static IKillFace Filming => instance != null ? instance.face : null;

    // Immobilisé par l'entité, sur le point d'être tué : la caméra se jette sur son visage. Sans coup mortel au bout de 'seconds', elle
    // revient au joueur.
    public static void Capture(IKillFace face, float seconds, Transform victim) => Begin(face, seconds, false, victim);

    // Coup mortel : le face-à-face dure encore 'seconds'.
    public static void Kill(IKillFace face, float seconds, Transform victim) => Begin(face, seconds, true, victim);

    static void Begin(IKillFace face, float seconds, bool killed, Transform victim)
    {
        Camera cam = Camera.main;
        if (cam == null || face == null || face.FaceRoot == null) return;
        if (instance == null && !cam.TryGetComponent(out instance)) instance = cam.gameObject.AddComponent<KillCam>();
        if (instance.face != face || instance.leaving) instance.Open(face, victim);
        if (killed && !instance.killed) instance.Struck();
        instance.killed = killed;
        instance.endAt = Time.time + seconds;
    }

    // Réanimé, partie quittée... : tout revient en place.
    public static void Stop()
    {
        if (instance != null) instance.Close();
    }

    void Open(IKillFace target, Transform prey)
    {
        Close();
        face = target;
        victim = prey;
        startedAt = faceAt = Time.time;
        killedAt = -10f;
        executing = face.FilmsExecution && victim != null;
        fromShot = false;
        dodge = Vector2.zero;
        face.SetFilmed(true);
        Light(face.FaceRoot, layers);
        if (executing)
        {
            Light(victim, victimLayers);
            executionFocus = ExecutionFocus();
            executionSide = ExecutionSide();
        }
        face.GetFace(out Vector3 center, out direction, out float height);
        currentDistance = height * FarFraming;
        cutIn = (center - transform.position).magnitude > CutDistance;
        if (lamps == null)
        {
            // Lampe principale (un peu au-dessus), débouchage de l'autre côté, contour par-derrière.
            lamps = new[] { Lamp("Face", new Color(1f, 0.96f, 0.9f)), Lamp("Debouchage", new Color(0.8f, 0.88f, 1f)), Lamp("Contour", new Color(0.75f, 0.85f, 1f)) };
        }
    }

    static void Light(Transform root, List<(GameObject go, int layer)> list)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            // (Un objet qui porte aussi une collision garde son calque.)
            if (list.Exists(l => l.go == r.gameObject) || r.TryGetComponent<Collider>(out _)) continue;
            list.Add((r.gameObject, r.gameObject.layer));
            r.gameObject.layer = Layer;
        }
    }

    static void Unlight(List<(GameObject go, int layer)> list)
    {
        foreach (var (go, layer) in list) if (go != null) go.layer = layer;
        list.Clear();
    }

    Light Lamp(string name, Color color)
    {
        var l = new GameObject("LampeMiseAMort_" + name).AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.cullingMask = 1 << Layer;
        l.renderMode = LightRenderMode.ForcePixel;
        l.shadows = LightShadows.None;
        l.enabled = false;
        return l;
    }

    void Close()
    {
        Settle();
        if (face != null && !(face is Object o && o == null)) face.SetFilmed(false);
        face = null;
        victim = null;
        killed = leaving = executing = false;
        RestoreNear();
        Unlight(layers);
        Unlight(victimLayers);
        if (lamps != null) foreach (var l in lamps) if (l != null) l.enabled = false;
    }

    void RestoreNear()
    {
        if (nearBefore >= 0f && view != null) view.nearClipPlane = nearBefore;
        nearBefore = -1f;
    }

    void OnDestroy()
    {
        Close();
        if (lamps != null) foreach (var l in lamps) if (l != null) Destroy(l.gameObject);
    }

    void LateUpdate()
    {
        if (face == null) return;
        Settle();
        if (face is Object o && o == null || face.FaceRoot == null) { Close(); return; }
        face.GetFace(out Vector3 center, out Vector3 forward, out float height);
        float dt = Time.deltaTime;

        // Fin du face-à-face : la caméra du corps prend la suite (ou celle du joueur, s'il a survécu).
        if (!leaving && (killed && OrbitCamera.DeathView >= 0f || Time.time >= endAt + (killed ? 0.25f : 0f)))
        {
            leaving = true;
            executing = false;
            Unlight(victimLayers);
            RestoreNear();
            endAt = Time.time;
        }
        if (leaving)
        {
            float gone = Time.time - endAt;
            // L'entité reste visible de sa victime tant que la caméra regarde le corps.
            float lit = killed ? OrbitCamera.DeathViewDuration : ZoomOut;
            if (gone >= lit) { Close(); return; }
            Light(center, height, Mathf.Clamp01((lit - gone) / 0.4f));
            if (gone < ZoomOut && (lastPosition - transform.position).magnitude < CutDistance)
            {
                float back = 1f - Mathf.SmoothStep(0f, 1f, gone / ZoomOut);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, lastPosition, back), Quaternion.Slerp(transform.rotation, lastRotation, back));
            }
            return;
        }

        if (executing && killed && Time.time >= Mathf.Max(killedAt + GameRules.ExecutionHold, startedAt + MinExecution))
        {
            // Le coup est porté : la caméra vient d'un geste sur son visage.
            executing = false;
            fromShot = true;
            faceAt = Time.time;
            direction = forward;
            currentDistance = height * FarFraming * face.FaceZoom;
        }
        if (executing) { FilmExecution(dt); return; }
        float t = Time.time - faceAt;

        // Devant le visage, en suivant sa direction en douceur, sans jamais s'écarter de plus de MaxAngle de son axe.
        direction = Vector3.Slerp(direction, forward, 1f - Mathf.Exp(-Follow * dt)).normalized;
        float off = Vector3.Angle(forward, direction);
        if (off > MaxAngle) direction = Vector3.Slerp(forward, direction, MaxAngle / off).normalized;

        float wanted = height * face.FaceZoom * Mathf.Lerp(FarFraming, NearFraming, Mathf.SmoothStep(0f, 1f, t / PushTime));
        Vector3 aim = Dodge(center, wanted, dt);
        float free = Free(center, aim, wanted);
        // Un mur la rapproche aussitôt ; elle ne recule ensuite que doucement.
        float distance = Mathf.Max(height * MinFraming, free);
        currentDistance = distance < currentDistance ? distance : Mathf.Lerp(currentDistance, distance, 1f - Mathf.Exp(-6f * dt));

        // Léger tremblement (réglage "Mouv. caméra") : le visage ne quitte pas le centre de l'écran.
        float shake = CameraMotion.Shake;
        Vector3 jitter = new Vector3(Mathf.PerlinNoise(t * 21f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 19f) - 0.5f, Mathf.PerlinNoise(t * 17f, t * 13f) - 0.5f) * shake;
        Vector3 position = center + aim * currentDistance;
        Vector3 up = Mathf.Abs(aim.y) > 0.95f ? Vector3.ProjectOnPlane(face.FaceRoot.forward * Mathf.Sign(aim.y), aim) : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(-aim, up) * Quaternion.Euler(jitter.x * 3f, jitter.y * 3f, jitter.z * 5f + face.FaceRoll * Mathf.Clamp01(t / RollTime));
        lastPosition = position;
        lastRotation = rotation;

        float w = fromShot ? Mathf.SmoothStep(0f, 1f, t / ExecutionTurn) : cutIn ? 1f : Mathf.SmoothStep(0f, 1f, t / ZoomIn);
        Vector3 fromPosition = fromShot ? shotPosition : transform.position;
        Quaternion fromRotation = fromShot ? shotRotation : transform.rotation;
        transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, position, w), Quaternion.Slerp(fromRotation, rotation, w));
        // La victime reste éclairée tant qu'elle est encore dans le champ.
        if (Executing) LightExecution(1f);
        else
        {
            if (victimLayers.Count > 0) Unlight(victimLayers);
            Light(center, height, fromShot ? 1f : Mathf.Clamp01(t / ZoomIn));
        }
        Jerk(dt, w);
        if (w >= 1f)
        {
            if (view == null) view = GetComponent<Camera>();
            if (nearBefore < 0f) nearBefore = view.nearClipPlane;
            view.nearClipPlane = Mathf.Max(nearBefore, currentDistance - height * FrontDepth);
        }
    }

    // ---------- Saccades ----------
    // L'entité est secouée d'à-coups frénétiques, la tête surtout. La caméra vise le visage d'avant la secousse : il s'agite dans le cadre
    // sans en sortir. Le modèle n'est déplacé que pour le rendu de cette image (OnPostRender le remet en place).
    const float RollTime = 1.8f, JerkSpeed = 60f, JerkReach = 0.33f;
    static readonly Vector3 JerkTurn = new Vector3(9f, 15f, 17f);   // hochement, lacet, roulis (degrés)
    static readonly Vector3 JerkShift = new Vector3(0.03f, 0.022f, 0.015f);   // corps (m)
    Vector3 turn, turnGoal, shift, shiftGoal;
    float nextJerk;
    Transform jerkedHead, jerkedRoot;
    Quaternion headBefore;
    Vector3 rootBefore;

    void Jerk(float dt, float strength)
    {
        if (Time.time >= nextJerk)
        {
            nextJerk = Time.time + Random.Range(0.03f, 0.075f);
            float side = turnGoal.z > 0f ? -1f : 1f;
            turnGoal = new Vector3(Random.Range(-1f, 1f) * JerkTurn.x, Random.Range(-1f, 1f) * JerkTurn.y, side * Random.Range(0.35f, 1f) * JerkTurn.z);
            shiftGoal = Vector3.Scale(Random.insideUnitSphere, JerkShift);
        }
        float k = 1f - Mathf.Exp(-JerkSpeed * dt);
        turn = Vector3.Lerp(turn, turnGoal, k);
        shift = Vector3.Lerp(shift, shiftGoal, k);
        jerkedRoot = face.FaceRoot;
        jerkedHead = face.FaceHead;
        // Long museau, visage loin de l'os (Le Cavalier) : la même secousse le jetterait hors du cadre.
        if (jerkedHead != null)
        {
            face.GetFace(out Vector3 center, out _, out _);
            strength *= Mathf.Min(1f, JerkReach / Mathf.Max(0.01f, (center - jerkedHead.position).magnitude));
        }
        rootBefore = jerkedRoot.localPosition;
        jerkedRoot.position += jerkedRoot.rotation * shift * strength;
        if (jerkedHead == null) return;
        headBefore = jerkedHead.localRotation;
        jerkedHead.rotation = Quaternion.AngleAxis(turn.z * strength, jerkedRoot.forward) * Quaternion.AngleAxis(turn.y * strength, jerkedRoot.up)
            * Quaternion.AngleAxis(turn.x * strength, jerkedRoot.right) * jerkedHead.rotation;
    }

    void Settle()
    {
        if (jerkedHead != null) jerkedHead.localRotation = headBefore;
        if (jerkedRoot != null) jerkedRoot.localPosition = rootBefore;
        jerkedHead = jerkedRoot = null;
    }

    void OnPostRender() => Settle();

    // ---------- Exécution ----------

    Vector3 ExecutionFocus()
    {
        Vector3 feet = face.FaceRoot.position;
        Vector3 middle = Vector3.Lerp(victim.position, feet, 0.45f);
        middle.y = feet.y + ExecutionHeight;
        return middle;
    }

    // De côté, un peu devant l'entité : celui des angles où il y a le plus de place, choisi une fois pour toutes.
    static readonly float[] ExecutionAngles = { -68f, 68f, -92f, 92f, -45f, 45f, -120f, 120f };

    Vector3 ExecutionSide()
    {
        Vector3 toVictim = Vector3.ProjectOnPlane(victim.position - face.FaceRoot.position, Vector3.up);
        toVictim = toVictim.sqrMagnitude < 0.01f ? face.FaceRoot.forward : toVictim.normalized;
        Vector3 best = Vector3.zero;
        float bestFree = -1f;
        foreach (float angle in ExecutionAngles)
        {
            Vector3 d = Quaternion.AngleAxis(angle, Vector3.up) * toVictim;
            d = (d + Vector3.up * 0.12f).normalized;
            float free = Free(executionFocus, d, FarExecution);
            if (free <= bestFree + 0.15f) continue;
            best = d;
            bestFree = free;
            if (free >= FarExecution * 0.95f) break;
        }
        return best;
    }

    // Coup mortel : la caméra tressaute et le sang jaillit (chez la victime).
    void Struck()
    {
        killedAt = Time.time;
        if (!executing) return;
        Fx.Burst(victim.position + Vector3.up * 0.35f, GameArt.Emissive("SangExecution", new Color(0.45f, 0.01f, 0.01f), new Color(0.22f, 0.004f, 0.004f)), 60, 4.2f, 0.07f, 0.9f);
    }

    void FilmExecution(float dt)
    {
        float t = Time.time - startedAt;
        if (view == null) view = GetComponent<Camera>();
        executionFocus = Vector3.Lerp(executionFocus, ExecutionFocus(), 1f - Mathf.Exp(-5f * dt));
        float wanted = Mathf.Lerp(FarExecution, NearExecution, t / ExecutionPush);
        float distance = Mathf.Max(0.8f, Free(executionFocus, executionSide, wanted));
        // (OrbitCamera, qui passe avant, ramène ensuite le champ de vision habituel en douceur.)
        if (distance < wanted)
        {
            float wide = 2f * Mathf.Atan(Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad) * wanted / distance) * Mathf.Rad2Deg;
            view.fieldOfView = Mathf.Max(view.fieldOfView, Mathf.Lerp(view.fieldOfView, Mathf.Min(MaxExecutionFov, wide), t / ZoomIn));
        }
        // Tremblement frénétique, plus violent à l'instant du coup.
        float kick = 1f + 2.2f * Mathf.Clamp01(1f - (Time.time - killedAt) / 0.35f);
        float shake = CameraMotion.Shake * kick;
        float n = t * 34f;
        Vector3 j = new Vector3(Mathf.PerlinNoise(n, 3f) - 0.5f, Mathf.PerlinNoise(7f, n) - 0.5f, Mathf.PerlinNoise(n * 0.9f, n * 0.7f) - 0.5f) * shake;
        shotPosition = executionFocus + executionSide * distance + j * 0.09f;
        shotRotation = Quaternion.LookRotation(-executionSide, Vector3.up) * Quaternion.Euler(j.y * 4.5f, j.x * 4.5f, j.z * 6f);
        lastPosition = shotPosition;
        lastRotation = shotRotation;
        float w = cutIn ? 1f : Mathf.SmoothStep(0f, 1f, t / ZoomIn);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, shotPosition, w), Quaternion.Slerp(transform.rotation, shotRotation, w));
        LightExecution(Mathf.Clamp01(t / ZoomIn));
    }

    // Mêmes lampes, à la taille de la scène.
    void LightExecution(float fade)
    {
        float level = LightLevel * fade * Mathf.Lerp(1f, face.FaceLight, 0.5f) * 1.5f;
        Vector3 across = Vector3.Cross(Vector3.up, executionSide).normalized;
        Set(lamps[0], executionFocus + executionSide * 2.2f + across * 1.2f + Vector3.up * 1.3f, 8f, 1.3f * level);
        Set(lamps[1], executionFocus + executionSide * 2f - across * 1.6f, 7f, 0.6f * level);
        Set(lamps[2], executionFocus - executionSide * 1.8f + Vector3.up * 1.6f, 6f, 0.9f * level);
    }

    // Lampes placées autour du visage par rapport à la caméra : il est toujours éclairé de face.
    void Light(Vector3 center, float height, float level)
    {
        level *= face.FaceLight * LightLevel;
        Vector3 toward = direction;
        Vector3 side = Vector3.Cross(Vector3.up, toward);
        side = side.sqrMagnitude < 1e-4f ? face.FaceRoot.right : side.normalized;
        Set(lamps[0], center + (toward * 1.5f + side * 0.75f + Vector3.up * 0.7f) * height, 6f, 1.25f * level);
        Set(lamps[1], center + (toward * 1.4f - side * 1.1f - Vector3.up * 0.2f) * height, 5f, 0.6f * level);
        Set(lamps[2], center + (-toward * 1.3f - side * 0.8f + Vector3.up * 1.1f) * height, 5f, 0.9f * level);
    }

    static void Set(Light l, Vector3 at, float range, float intensity)
    {
        l.transform.position = at;
        l.range = range;
        l.intensity = intensity;
        l.enabled = intensity > 0.001f;
    }

    // ---------- Murs ----------

    // Écarts essayés (lacet, tangage, en degrés) quand un mur bouche la vue de face.
    static readonly Vector2[] Dodges = { new Vector2(0f, 0f), new Vector2(18f, 0f), new Vector2(-18f, 0f), new Vector2(0f, 18f), new Vector2(32f, 0f), new Vector2(-32f, 0f), new Vector2(0f, 32f) };

    static Vector3 Turned(Vector3 d, Vector2 by)
    {
        Vector3 right = Vector3.Cross(Vector3.up, d);
        if (right.sqrMagnitude < 1e-4f) return d;
        return Quaternion.AngleAxis(by.x, Vector3.up) * Quaternion.AngleAxis(-by.y, right.normalized) * d;
    }

    Vector3 Dodge(Vector3 center, float wanted, float dt)
    {
        Vector2 best = Vector2.zero;
        float bestFree = -1f;
        foreach (var by in Dodges)
        {
            float free = Free(center, Turned(direction, by), wanted);
            if (free <= bestFree + 0.05f) continue;
            best = by;
            bestFree = free;
            if (free >= wanted * 0.95f) break;
        }
        dodge = Vector2.MoveTowards(dodge, best, 160f * dt);
        return Turned(direction, dodge);
    }

    static float Free(Vector3 from, Vector3 along, float distance) =>
        Physics.SphereCast(from, WallRadius, along, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : distance;
}
