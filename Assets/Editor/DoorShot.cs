using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : la caméra part du centre du Hub de départ, face à la porte, et s'avance
// lentement vers elle ; en chemin, le Bouton Rouge est enclenché (GameSession.PressButton) : la porte s'ouvre et le Compteur
// de Temps se met à décroître. Même principe que GrumbleCinematic (caméra placée avant son rendu, cadence fixe, Unity Recorder).
public static class DoorShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Hub_Porte";
    public static string StillsFolder = "";
    public static bool Running { get; private set; }
    public static string Log = "";

    const int Fps = 30;
    public static float PressAt = 0.9f;       // appui sur le Bouton Rouge
    public static float Duration = 3.8f;
    public static float EyeHeight = 1.7f;
    public static float LookHeight = 2.4f;    // hauteur visée sur la porte (le Compteur de Temps est au-dessus)

    static Camera cam;
    static OrbitCamera orbit;
    static GameSession session;
    static RecorderController recorder;
    static Vector3 from, to, door;
    static int frame, lastFrame, nextStill;
    static float startFov;
    static bool pressed, stillWanted;
    static float pressedAt;
    // La porte du Hub monte en temps réel (HubDoor, calée sur le son BoutonRouge). Pendant un tournage, l'éditeur met plus de
    // temps réel que 1/30 s à calculer chaque image : la porte bondissait d'une image à l'autre. On la fait monter ici en temps de
    // la vidéo, avec la même durée et le même mouvement (vitesse constante).
    static HubDoor hubDoor;
    const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly FieldInfo ClosedField = typeof(HubDoor).GetField("closedPos", Inst), OpenField = typeof(HubDoor).GetField("openPos", Inst);
    static readonly MethodInfo FitMethod = typeof(HubDoor).GetMethod("FitBelowTop", Inst);
    static readonly MethodInfo RiseTimeMethod = typeof(HubDoor).GetMethod("RiseTime", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly float[] stills = { 0f, 0.8f, 1.2f, 1.8f, 2.6f, 3.6f };

    // 'doorPos' : la porte (au sol) ; la caméra part de 'start' (au sol) et parcourt 'travel' mètres vers elle.
    public static void Begin(Vector3 start, Vector3 doorPos, float travel, bool record)
    {
        session = Object.FindObjectOfType<GameSession>();
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        if (orbit != null) orbit.enabled = false;
        startFov = cam.fieldOfView;
        cam.fieldOfView = 55f;
        door = doorPos;
        hubDoor = null;
        foreach (var d in Object.FindObjectsOfType<HubDoor>())
            if (hubDoor == null || (d.transform.position - doorPos).sqrMagnitude < (hubDoor.transform.position - doorPos).sqrMagnitude) hubDoor = d;
        Vector3 dir = Vector3.ProjectOnPlane(doorPos - start, Vector3.up).normalized;
        from = start + Vector3.up * EyeHeight;
        to = from + dir * travel;
        frame = 0;
        lastFrame = -1;
        nextStill = 0;
        pressed = stillWanted = false;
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
        float vt = frame / (float)Fps;
        if (!pressed && vt >= PressAt)
        {
            pressed = true;
            session.PressButton(1);
            pressedAt = vt;
            Log += " bouton à " + vt.ToString("0.00") + "s";
        }
        if (pressed && hubDoor != null)
        {
            float rise = Mathf.Clamp01((vt - pressedAt) / (float)RiseTimeMethod.Invoke(null, null));
            hubDoor.transform.localPosition = Vector3.Lerp((Vector3)ClosedField.GetValue(hubDoor), (Vector3)OpenField.GetValue(hubDoor), rise);
            FitMethod.Invoke(hubDoor, null);
        }
        // Avancée lente et régulière : départ en douceur, sans arrêt brusque à la fin.
        float k = Mathf.Clamp01(vt / Duration);
        float eased = k < 0.25f ? 2f * k * k : k - 0.125f;
        eased /= 0.875f;
        Vector3 pos = Vector3.Lerp(from, to, eased);
        Vector3 look = new Vector3(door.x, door.y + LookHeight, door.z);
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        if (!string.IsNullOrEmpty(StillsFolder) && nextStill < stills.Length && vt >= stills[nextStill]) stillWanted = true;
        frame++;
    }

    static void EditorTick()
    {
        if (!Running) return;
        if (stillWanted && cam != null)
        {
            stillWanted = false;
            GrumbleCinematic.SaveStillFrom(cam, Path.Combine(StillsFolder, "d_" + nextStill + "_" + stills[nextStill].ToString("0.0") + "s.png"));
            nextStill++;
        }
        if (frame / (float)Fps >= Duration) Stop("fini, " + frame + " images");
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
        if (cam != null) cam.fieldOfView = startFov;
        if (orbit != null) orbit.enabled = true;
    }
}
