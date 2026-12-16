using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEngine;
using UnityEngine.Rendering;

// Tournage (outil d'éditeur, absent des builds) : le personnage local marche jusqu'au Protocole posé au sol du Hub de départ, le
// ramasse, puis la caméra s'avance progressivement jusqu'à ses yeux : en première personne, le Protocole tenu en main apparaît.
// Même principe que GrumbleCinematic : caméra placée juste avant son rendu, cadence fixe, enregistrement par Unity Recorder.
public static class ProtocolShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Grumble_Protocole";
    public static string StillsFolder = "";
    public static bool Running { get; private set; }
    public static string Log = "";

    const int Fps = 30;
    public static float WalkAt = 0.3f;        // il se met en marche
    public static float StopShort = 0.6f;     // s'arrête à cette distance du Protocole
    public static float ZoomDelay = 0.45f;    // après le ramassage, avant que la caméra s'avance
    public static float ZoomTime = 1.7f;      // durée de l'avancée jusqu'aux yeux
    public static float Hold = 1.0f;          // première personne, Protocole en main, jusqu'à la fin
    public static float MaxDuration = 4.9f;
    public static float EyePitch = 8f;        // regard légèrement vers le bas en première personne
    // Distance aux yeux où l'on passe en première personne (corps caché) : avant que la tête ne bouche l'image.
    public static float FirstPersonAt = 1.3f;

    static PlayerController player;
    static CharacterAvatar avatar;
    static GameSession session;
    static Beacon protocol;
    static Camera cam;
    static OrbitCamera orbit;
    static RecorderController recorder;
    static Renderer[] bodyRenderers;
    static ShadowCastingMode[] bodyShadows;
    static int frame, lastFrame, nextStill;
    static float startFov, eyeHeight, arrivedAt, zoomFrom, facingYaw;
    static bool picked, selected, hidden, stillWanted;
    static Pose thirdPose;
    static readonly float[] stills = { 0f, 0.8f, 1.6f, 2.4f, 3.0f, 3.6f, 4.2f, 4.8f };

    static readonly PropertyInfo FirstPersonProp = typeof(OrbitCamera).GetProperty("FirstPerson", BindingFlags.Public | BindingFlags.Static);
    static readonly PropertyInfo YawProp = typeof(OrbitCamera).GetProperty("Yaw", BindingFlags.Public | BindingFlags.Static);
    static readonly FieldInfo StatusField = typeof(GameSession).GetField("status", BindingFlags.NonPublic | BindingFlags.Instance);

    static float Now => frame / (float)Fps;

    public static void Begin(PlayerController who, Beacon target, bool record)
    {
        player = who;
        avatar = who.GetComponent<CharacterAvatar>();
        session = Object.FindObjectOfType<GameSession>();
        protocol = target;
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        eyeHeight = orbit != null ? orbit.eyeHeight : 0.62f;
        if (orbit != null) orbit.enabled = false;
        startFov = cam.fieldOfView;
        cam.fieldOfView = 55f;
        bodyRenderers = avatar.GetComponentsInChildren<Renderer>(true);
        bodyShadows = new ShadowCastingMode[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++) bodyShadows[i] = bodyRenderers[i].shadowCastingMode;
        frame = 0;
        lastFrame = -1;
        nextStill = 0;
        arrivedAt = zoomFrom = -1f;
        picked = selected = hidden = stillWanted = false;
        Log = "";
        Running = true;
        Time.captureFramerate = Fps;
        if (record) recorder = GrumbleCinematic.CreateRecorder(OutputPath, Fps);
        Camera.onPreCull += PreCull;
        EditorApplication.update += EditorTick;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void PreCull(Camera c)
    {
        if (!Running || c != cam || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (player == null || protocol == null && !picked) { Stop("personnage ou Protocole disparu"); return; }
        float vt = Now;
        Transform root = player.transform;
        Vector3 p = root.position;
        // Pas de variante d'attente (il regarde autour de lui) pendant la prise.
        GrumbleCinematic.HoldMainIdle(avatar);

        // Marche (pas de course) jusqu'au Protocole, puis ramassage.
        if (!picked)
        {
            Vector3 goal = protocol.transform.position;
            Vector3 flat = goal - p;
            flat.y = 0f;
            Vector3 stop = p + flat - flat.normalized * StopShort;
            if (vt >= WalkAt)
            {
                player.RunBlocked = true;
                player.WalkTarget = new Vector3(stop.x, p.y, stop.z);
            }
            if (vt >= WalkAt && flat.magnitude <= StopShort + 0.06f)
            {
                player.WalkTarget = null;
                arrivedAt = vt;
                facingYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                picked = true;
                session.InteractBeacon(protocol);
                Log += " ramassé à " + vt.ToString("0.00") + "s";
            }
        }
        // Arrivé : il reste tourné vers l'endroit où était le Protocole (sinon le déplacement automatique, à l'arrêt, le fait
        // pivoter vers un écart de quelques centimètres).
        if (arrivedAt >= 0f)
        {
            var body = player.GetComponent<Rigidbody>();
            var face = Quaternion.Euler(0f, facingYaw, 0f);
            body.angularVelocity = Vector3.zero;
            body.rotation = face;
            root.rotation = face;
        }
        // Le Protocole arrivé dans l'inventaire : on le prend en main.
        if (picked && !selected)
        {
            var status = (PlayerStatus)StatusField.GetValue(session);
            for (int i = 0; i < status.Capacity; i++)
                if (status[i] == ItemType.Protocole) { status.Select(i); selected = true; Log += " en main à " + vt.ToString("0.00") + "s"; break; }
        }

        // Caméra : derrière lui pendant la marche, puis elle s'avance jusqu'à ses yeux.
        Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 behind = p - fwd * 2.6f + right * 0.75f + Vector3.up * 0.75f;
        Vector3 lookAt = p + fwd * 1.4f - Vector3.up * 0.35f;
        var third = new Pose(behind, Quaternion.LookRotation(lookAt - behind, Vector3.up));
        Vector3 eye = p + Vector3.up * eyeHeight;
        var first = new Pose(eye, Quaternion.Euler(EyePitch, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 0f));

        float k = 0f;
        if (arrivedAt >= 0f) k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((vt - arrivedAt - ZoomDelay) / ZoomTime));
        Vector3 pos = Vector3.Lerp(third.position, first.position, k);
        Quaternion rot = Quaternion.Slerp(third.rotation, first.rotation, k);
        cam.transform.SetPositionAndRotation(pos, rot);

        // Assez près des yeux : le corps n'est plus rendu (son ombre reste) et le jeu passe en première personne (Protocole en main).
        bool fp = arrivedAt >= 0f && Vector3.Distance(pos, eye) < FirstPersonAt;
        if (fp != hidden)
        {
            hidden = fp;
            for (int i = 0; i < bodyRenderers.Length; i++)
                if (bodyRenderers[i] != null) bodyRenderers[i].shadowCastingMode = fp ? ShadowCastingMode.ShadowsOnly : bodyShadows[i];
            if (fp) Log += " 1re personne à " + vt.ToString("0.00") + "s";
        }
        FirstPersonProp.GetSetMethod(true).Invoke(null, new object[] { fp });
        YawProp.GetSetMethod(true).Invoke(null, new object[] { Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg });

        if (!string.IsNullOrEmpty(StillsFolder) && nextStill < stills.Length && vt >= stills[nextStill]) stillWanted = true;
        frame++;
    }

    static void EditorTick()
    {
        if (!Running) return;
        if (stillWanted && cam != null)
        {
            stillWanted = false;
            GrumbleCinematic.SaveStillFrom(cam, Path.Combine(StillsFolder, "p_" + nextStill + "_" + stills[nextStill].ToString("0.0") + "s.png"));
            nextStill++;
        }
        float end = arrivedAt >= 0f ? arrivedAt + ZoomDelay + ZoomTime + Hold : float.MaxValue;
        if (Now >= Mathf.Min(end, MaxDuration)) Stop("fini, " + frame + " images");
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode) Stop("sortie du mode Play");
    }

    public static void Stop(string why)
    {
        if (!Running) return;
        Running = false;
        Log += " | " + why;
        Camera.onPreCull -= PreCull;
        EditorApplication.update -= EditorTick;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
        recorder = null;
        Time.captureFramerate = 0;
        if (player != null)
        {
            player.WalkTarget = null;
            player.RunBlocked = false;
        }
        if (bodyRenderers != null)
            for (int i = 0; i < bodyRenderers.Length; i++)
                if (bodyRenderers[i] != null) bodyRenderers[i].shadowCastingMode = bodyShadows[i];
        if (cam != null) cam.fieldOfView = startFov;
        if (orbit != null) orbit.enabled = true;
    }
}
