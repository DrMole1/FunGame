using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : une suite de travellings en ligne droite (un par plan, 'ShotTime' secondes
// chacun), enchaînés en coupe franche. Avant d'enregistrer, la caméra s'arrête au départ de chaque plan ('WarmFrames' images) :
// lampes, petit décor et reflets de l'endroit se mettent en place (WorldStreamer les règle autour de la caméra). À chaque coupe,
// la caméra saute au plan suivant juste après le rendu de la dernière image du précédent, et les lampes proches sont rallumées
// aussitôt (WorldStreamer.RelightNear). Même principe que GrumbleCinematic (cadence fixe, Unity Recorder).
public static class TrackingShots
{
    public struct Shot
    {
        public Vector3 from, to, look;   // départ et arrivée de la caméra ; direction du regard (fixe pendant le plan)
        public float fovFrom, fovTo;     // champ de vision au départ et à l'arrivée (zoom) ; 0 : celui de 'Fov'
        public Shot(Vector3 from, Vector3 to, Vector3 look) : this(from, to, look, 0f, 0f) { }
        public Shot(Vector3 from, Vector3 to, Vector3 look, float fovFrom, float fovTo)
        {
            this.from = from; this.to = to; this.look = look; this.fovFrom = fovFrom; this.fovTo = fovTo;
        }
    }

    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Travellings";
    public static string StillsFolder = "";
    public static bool Running { get; private set; }
    public static string Log = "";
    public static float ShotTime = 1f;
    public static int WarmFrames = 40;
    public static float Fov = 60f;

    const int Fps = 30;
    static readonly List<Shot> shots = new List<Shot>();
    static Camera cam;
    static OrbitCamera orbit;
    static RecorderController recorder;
    static bool record, recording;
    // Image à partir de laquelle l'enregistreur capte (il ne prend pas celle qui suit sa création : sans cette attente, la
    // première image tournée était perdue, et chaque coupe arrivait une image trop tôt).
    static int recordFrom;
    static bool Holding => record && (!recording || Time.frameCount < recordFrom);
    static int warmShot, warmFrame, shotIndex, shotFrame, lastFrame, lastPost;
    static float startFov;
    static string pendingStill;

    static int FramesPerShot => Mathf.RoundToInt(ShotTime * Fps);

    public static void Begin(IList<Shot> list, bool withRecording)
    {
        shots.Clear();
        shots.AddRange(list);
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        if (orbit != null) orbit.enabled = false;
        startFov = cam.fieldOfView;
        cam.fieldOfView = Fov;
        record = withRecording;
        recording = false;
        warmShot = warmFrame = shotIndex = shotFrame = 0;
        lastFrame = lastPost = -1;
        pendingStill = null;
        Log = "";
        Running = true;
        Time.captureFramerate = Fps;
        Camera.onPreCull += PreCull;
        Camera.onPostRender += PostRender;
        EditorApplication.update += EditorTick;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static bool Warming => warmShot < shots.Count;
    // Vrai dès la première image tournée (mise en place finie, enregistreur lancé).
    public static bool Rolling => Running && !Warming && !Holding;

    // Facultatif : point visé (plan, avancée 0..1), à la place de la direction fixe du plan ; nul hors d'un tournage qui le règle.
    public static System.Func<int, float, Vector3> LookAt;
    // Plan tourné (ou mis en place) et avancée dans ce plan (0..1).
    public static int ShotIndex => Warming ? (warmShot < shots.Count - 1 ? warmShot + 1 : 0) : shotIndex;
    public static float ShotProgress => Warming ? 0f : shotFrame / (float)FramesPerShot;

    static void Place(Vector3 pos, Vector3 look)
    {
        if (LookAt != null) look = LookAt(ShotIndex, ShotProgress) - pos;
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look, Vector3.up));
    }

    static void Zoom(Shot s, float k)
    {
        float a = s.fovFrom > 0f ? s.fovFrom : Fov, b = s.fovTo > 0f ? s.fovTo : a;
        cam.fieldOfView = Mathf.Lerp(a, b, k);
    }

    static void PreCull(Camera c)
    {
        if (!Running || c != cam || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (Warming)
        {
            // Mise en place : immobile au départ de chaque plan (le dernier arrêt est le premier plan, prêt à tourner).
            int order = warmShot < shots.Count - 1 ? warmShot + 1 : 0;
            Shot w = shots[order];
            Place(w.from, w.look);
            Zoom(w, 0f);
            if (++warmFrame >= WarmFrames)
            {
                warmFrame = 0;
                warmShot++;
                if (!Warming) Log += " mis en place ;";
            }
            return;
        }
        if (Holding) return;   // l'enregistreur démarre (EditorTick)
        Shot s = shots[shotIndex];
        float k = shotFrame / (float)FramesPerShot;
        Place(Vector3.Lerp(s.from, s.to, k), s.look);
        Zoom(s, k);
        if (!string.IsNullOrEmpty(StillsFolder) && shotFrame == FramesPerShot / 2)
            pendingStill = Path.Combine(StillsFolder, "plan_" + (shotIndex + 1) + ".png");
    }

    static void PostRender(Camera c)
    {
        if (!Running || c != cam || Warming || Holding) return;
        // Une seule fois par image (une image de contrôle rend la caméra une seconde fois).
        if (Time.frameCount != lastFrame || Time.frameCount == lastPost) return;
        lastPost = Time.frameCount;
        shotFrame++;
        if (shotFrame < FramesPerShot) return;
        shotFrame = 0;
        shotIndex++;
        if (shotIndex >= shots.Count) return;
        // Coupe : la caméra est au départ du plan suivant avant la prochaine image ; ses lampes s'allument tout de suite.
        Place(shots[shotIndex].from, shots[shotIndex].look);
        Zoom(shots[shotIndex], 0f);
        RelightAll();
    }

    static void RelightAll()
    {
        var streamer = typeof(WorldStreamer).GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        var lamps = streamer == null ? null : typeof(WorldStreamer).GetField("lamps", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(streamer) as IEnumerable<FlickerLight>;
        if (lamps != null) WorldStreamer.RelightNear(new List<FlickerLight>(lamps).ToArray());
    }

    static void EditorTick()
    {
        if (!Running) return;
        if (!Warming && record && !recording)
        {
            recorder = GrumbleCinematic.CreateRecorder(OutputPath, Fps);
            recording = true;
            recordFrom = Time.frameCount + 2;
            RelightAll();
            Log += " enregistrement ;";
        }
        if (pendingStill != null && cam != null)
        {
            GrumbleCinematic.SaveStillFrom(cam, pendingStill);
            pendingStill = null;
        }
        if (!Warming && shotIndex >= shots.Count) Stop("fini, " + shots.Count + " plans");
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode) Stop("sortie du mode Play");
    }

    public static void Stop(string why)
    {
        if (!Running) return;
        Running = false;
        Log += " " + why;
        Camera.onPreCull -= PreCull;
        Camera.onPostRender -= PostRender;
        EditorApplication.update -= EditorTick;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
        recorder = null;
        Time.captureFramerate = 0;
        LookAt = null;
        if (cam != null) cam.fieldOfView = startFov;
        if (orbit != null) orbit.enabled = true;
    }
}
