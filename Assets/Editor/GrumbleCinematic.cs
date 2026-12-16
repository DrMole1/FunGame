using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : en mode Play, une fois la partie lancée, le personnage local est assis
// au sol, se relève au ralenti, et la caméra tourne autour de lui en se rapprochant jusqu'à un gros plan sur son visage.
// Enregistré en .mp4 avec Unity Recorder, à cadence fixe (le rendu reste fluide même si l'éditeur rame).
// Pas de MonoBehaviour (une classe d'un dossier Editor ne peut pas être ajoutée en jeu) : la caméra est placée juste avant
// son rendu (Camera.onPreCull), après tous les LateUpdate du jeu.
public static class GrumbleCinematic
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Grumble_Lever";
    public static string StillsFolder = "";
    public static bool Running { get; private set; }
    public static string Log = "";
    // Relevé image par image de l'éclairage (diagnostic), écrit dans StillsFolder/diag.csv à la fin.
    public static bool Diagnose;
    static readonly System.Text.StringBuilder Diag = new System.Text.StringBuilder();

    const int Fps = 30;
    public static float SeatedUntil = 2.2f;   // secondes de vidéo assis
    public static float SlowMo = 0.5f;        // ralenti pendant qu'il se relève
    public static float OrbitEnd = 8.5f;      // fin du mouvement de caméra
    public static float Duration = 10f;       // durée totale de la vidéo
    public static float Sweep = 300f;         // degrés parcourus autour de lui
    public static float StartDist = 4.8f, EndDist = 1.0f, StartHeight = 2.4f;
    // Visage : part de la hauteur entre l'os de la tête (au niveau du menton) et le haut du modèle (oreilles comprises).
    public static float FaceUp = 0.38f;

    static CharacterAvatar avatar;
    static Transform head, chest;
    static Camera cam;
    static OrbitCamera orbit;
    static RecorderController recorder;
    static int frame, lastFrame;
    static float startFov, ground, faceOffset;
    static readonly float[] stills = { 0f, 1.5f, 3f, 4.5f, 6f, 7.5f, 9.5f };
    static int nextStill;
    static bool stillWanted;
    static readonly System.Reflection.FieldInfo IdleTimer = typeof(CharacterAvatar).GetField("nextIdleAt",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    public static void Begin(CharacterAvatar target, bool record)
    {
        avatar = target;
        var anim = avatar.GetComponentInChildren<Animator>();
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Spine);
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        if (orbit != null) orbit.enabled = false;
        startFov = cam.fieldOfView;
        cam.fieldOfView = 45f;
        ground = Physics.Raycast(avatar.transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit g, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && g.collider.GetComponentInParent<CharacterAvatar>() == null ? g.point.y : avatar.transform.position.y - 0.9f;
        float top = head.position.y;
        foreach (var r in avatar.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
        faceOffset = (top - head.position.y) * FaceUp;
        // Assis dès la première image filmée.
        avatar.PlaySitUp();
        frame = 0;
        lastFrame = -1;
        nextStill = 0;
        stillWanted = false;
        Log = "";
        Diag.Clear();
        Running = true;
        Time.captureFramerate = Fps;
        if (record) StartRecorder();
        Camera.onPreCull += PreCull;
        EditorApplication.update += EditorTick;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static void StartRecorder() => recorder = CreateRecorder(OutputPath, Fps);

    // Enregistreur .mp4 (1920x1080, cadence fixe, son du jeu) de la caméra principale ; déjà lancé.
    public static RecorderController CreateRecorder(string outputPath, int fps)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "Tournage";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.ImageInputSettings = new CameraInputSettings
        {
            Source = ImageSource.MainCamera,
            OutputWidth = 1920,
            OutputHeight = 1080
        };
        movie.AudioInputSettings.PreserveAudio = true;
        movie.OutputFile = outputPath;
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRate = fps;
        settings.FrameRatePlayback = FrameRatePlayback.Constant;
        settings.CapFrameRate = true;
        var controller = new RecorderController(settings);
        controller.PrepareRecording();
        controller.StartRecording();
        return controller;
    }

    static void PreCull(Camera c)
    {
        if (!Running || c != cam || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (avatar == null || head == null) { Stop("personnage disparu"); return; }
        float vt = frame / (float)Fps;

        // Assis tant que vt < SeatedUntil (le poids de la pose assise reste à 1), puis il se relève au ralenti.
        if (vt < SeatedUntil) avatar.PlaySitUp();
        // Pas de variante d'attente (il regarde autour de lui et se retourne) pendant la prise : l'idle principal seulement.
        HoldMainIdle(avatar);
        Time.timeScale = vt >= SeatedUntil && vt < SeatedUntil + 1.3f / SlowMo ? SlowMo : 1f;

        Transform root = avatar.transform;
        Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
        Vector3 headPos = head.position + Vector3.up * faceOffset;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(vt / OrbitEnd));
        float angle = Sweep * (1f - k);                      // 0 = face à lui
        float dist = Mathf.Lerp(StartDist, EndDist, k);
        Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * fwd;
        Vector3 look = Vector3.Lerp(chest.position, headPos, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((vt - OrbitEnd * 0.235f) / (OrbitEnd * 0.59f))));
        float height = Mathf.Lerp(ground + StartHeight, headPos.y + 0.03f, k);
        Vector3 pivot = new Vector3(look.x, height, look.z);
        Vector3 offset = dir * dist;
        // Pas de caméra dans un mur : on la rapproche si quelque chose se trouve entre lui et elle.
        if (Physics.SphereCast(pivot, 0.2f, dir, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<CharacterAvatar>() == null)
            offset = dir * Mathf.Max(0.4f, hit.distance - 0.1f);
        Vector3 pos = pivot + offset;
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));

        if (Diagnose)
        {
            int lit = 0;
            float sum = 0f;
            foreach (var l in Object.FindObjectsOfType<Light>()) if (l.isActiveAndEnabled) { lit++; sum += l.intensity; }
            var lamp = GameObject.Find("LampeJoueur");
            Diag.AppendLine(frame + ";" + vt.ToString("0.00") + ";" + RenderSettings.ambientLight + ";" + RenderSettings.fogDensity.ToString("0.0000")
                + ";camHub=" + WorldBuilder.HubAt(pos) + ";playerHub=" + WorldBuilder.HubAt(root.position) + ";lights=" + lit + ";sum=" + sum.ToString("0.0")
                + ";lamp=" + (lamp != null && lamp.GetComponent<Light>().enabled) + ";cam=" + pos + ";ts=" + Time.timeScale);
        }
        if (!string.IsNullOrEmpty(StillsFolder) && nextStill < stills.Length && vt >= stills[nextStill]) stillWanted = true;
        frame++;
    }

    static void EditorTick()
    {
        if (!Running) return;
        if (stillWanted && cam != null)
        {
            stillWanted = false;
            Log += " face=" + faceOffset.ToString("0.00");
            SaveStill(Path.Combine(StillsFolder, "still_" + nextStill + "_" + stills[nextStill].ToString("0.0") + "s.png"));
            nextStill++;
        }
        if (frame / (float)Fps >= Duration) Stop("fini, " + frame + " images");
    }

    // Pas de variante d'attente (il regarde autour de lui et se retourne) : l'idle principal seulement.
    public static void HoldMainIdle(CharacterAvatar who) => IdleTimer.SetValue(who, Time.time + 60f);

    static void SaveStill(string path) => SaveStillFrom(cam, path);

    // Image fixe (960x540) de ce que voit la caméra, pour vérifier un cadrage.
    public static void SaveStillFrom(Camera cam, string path)
    {
        var rt = RenderTexture.GetTemporary(960, 540, 24);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.ExitingPlayMode) Stop("sortie du mode Play");
    }

    public static void Stop(string why)
    {
        if (!Running) return;
        Running = false;
        Log = why;
        if (Diagnose && !string.IsNullOrEmpty(StillsFolder)) File.WriteAllText(Path.Combine(StillsFolder, "diag.csv"), Diag.ToString());
        Camera.onPreCull -= PreCull;
        EditorApplication.update -= EditorTick;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
        recorder = null;
        Time.timeScale = 1f;
        Time.captureFramerate = 0;
        if (cam != null) cam.fieldOfView = startFov;
        if (orbit != null) orbit.enabled = true;
    }
}
