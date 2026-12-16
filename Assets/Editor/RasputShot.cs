using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : le personnage s'avance vers la boîte de Rasput du Hub I et l'active ; la boîte
// s'ouvre et Rasput en jaillit. Caméra de trois quarts arrière qui avance doucement. Enregistrement direct en .mp4 (avec le son).
public static class RasputShot
{
    public static bool Running { get; private set; }
    public static string Log = "";
    public static float StartDist = 5.2f, StopDist = 1.95f;   // distance au centre de la boîte : départ, arrêt
    public static int PreRoll = 6, AfterOpen = 32, Fps = 30;
    public static float CamBack = 2.1f, CamSide = 1.5f, CamHeight = 1.45f, Fov = 50f;
    public static float FinalFront = 3.0f, FinalSide = 2.6f, FinalHeight = 1.5f;
    static Vector3 followAtOpen;
    static Behaviour interactor;
    public static int RecordStartFrame, OpenFrame, EndFrame;
    public static float WalkSpeed;

    static Camera cam;
    static OrbitCamera orbit;
    static PlayerController pc;
    static GameSession session;
    static Rasput rasput;
    static Vector3 box, front, side, start;
    static bool record, recording, opened;
    static RecorderController recorder;
    static int frame, lastFrame, stopFrame;
    static string output;

    static readonly BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

    // 'sideSign' : la caméra se tient à droite (1) ou à gauche (-1) du personnage.
    public static void Begin(PlayerController player, float sideSign, string outPath, bool withRecording)
    {
        pc = player;
        session = Object.FindObjectOfType<GameSession>();
        var list = (List<Rasput>)typeof(GameSession).GetField("rasputs", Priv).GetValue(session);
        rasput = list[0];
        box = rasput.transform.position;
        front = rasput.transform.forward; front.y = 0f; front.Normalize();
        side = Vector3.Cross(Vector3.up, front) * sideSign;
        start = box + front * StartDist;
        if (Physics.Raycast(start + Vector3.up * 2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) start.y = hit.point.y;
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        if (orbit != null) orbit.enabled = false;
        cam.fieldOfView = Fov;
        pc.Teleport(start + Vector3.up * 0.95f, Quaternion.LookRotation(-front).eulerAngles.y);
        pc.RunBlocked = true;
        pc.WalkTarget = new Vector3(box.x, start.y, box.z);
        // Pas de contour de sélection autour de la boîte pendant le tournage.
        interactor = pc.GetComponent<PlayerInteractor>();
        if (interactor == null) interactor = Object.FindObjectOfType<PlayerInteractor>();
        if (interactor != null) interactor.enabled = false;
        followAtOpen = Vector3.zero;
        record = withRecording;
        recording = false;
        opened = false;
        frame = 0;
        lastFrame = -1;
        stopFrame = -1;
        RecordStartFrame = OpenFrame = EndFrame = -1;
        output = outPath;
        Log = "";
        Running = true;
        Time.captureFramerate = Fps;
        Camera.onPreCull += PreCull;
        EditorApplication.update += EditorTick;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    static void PreCull(Camera c)
    {
        if (!Running || c != cam || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        frame++;
        Vector3 p = pc.transform.position;
        float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(box.x, 0f, box.z));
        if (!opened && d <= StopDist)
        {
            pc.WalkTarget = null;
            opened = true;
            OpenFrame = Time.frameCount;
            WalkSpeed = (StartDist - d) / Mathf.Max(1, frame) * Fps;
            typeof(GameSession).GetMethod("Gesture", Priv).Invoke(session, new object[] { PlayerGesture.Use });
            // L'état de l'hôte reste « fermé » : la boîte ne se referme pas d'elle-même (hors manche).
            rasput.SetState(Rasput.Mood.Open, false, "");
            Log += " ouvre ;";
        }
        // Caméra : de trois quarts arrière, elle suit le personnage, puis glisse de côté et lève le regard quand Rasput sort.
        float after = OpenFrame < 0 ? 0f : Smooth((Time.frameCount - OpenFrame) / 24f);
        Vector3 flatP = new Vector3(p.x, start.y, p.z);
        Vector3 follow = flatP + front * CamBack + side * CamSide + Vector3.up * CamHeight;
        Vector3 final = box + front * FinalFront + side * FinalSide + Vector3.up * FinalHeight;
        if (OpenFrame >= 0 && followAtOpen == Vector3.zero) followAtOpen = follow;
        Vector3 pos = OpenFrame < 0 ? follow : Vector3.Lerp(followAtOpen, final, after);
        Vector3 lookWalk = Vector3.Lerp(flatP, box, 0.5f) + Vector3.up * 1.4f;
        Vector3 lookEnd = Vector3.Lerp(flatP, box, 0.6f) + Vector3.up * 2.0f;
        Vector3 look = Vector3.Lerp(lookWalk, lookEnd, after);
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        cam.fieldOfView = Fov;
    }

    static void EditorTick()
    {
        if (!Running) return;
        if (record && !recording && frame >= PreRoll)
        {
            recorder = GrumbleCinematic.CreateRecorder(output, Fps);
            recording = true;
            RecordStartFrame = Time.frameCount;
            Log += " enregistrement ;";
        }
        if (OpenFrame >= 0 && Time.frameCount - OpenFrame >= AfterOpen) Stop("fini");
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode) Stop("sortie du mode Play");
    }

    public static void Stop(string why)
    {
        if (!Running) return;
        Running = false;
        EndFrame = Time.frameCount;
        Log += " " + why;
        Camera.onPreCull -= PreCull;
        EditorApplication.update -= EditorTick;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
        recorder = null;
        Time.captureFramerate = 0;
        if (pc != null) { pc.WalkTarget = null; pc.RunBlocked = false; }
        if (orbit != null) orbit.enabled = true;
        if (interactor != null) interactor.enabled = true;
    }
}
