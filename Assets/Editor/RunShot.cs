using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : un personnage court en ligne droite, filmé de dos (caméra qui le suit).
// Variante avec un Monticule au bout : à l'approche, la caméra se rapproche et tourne de côté (zoom), il creuse, l'Os sort, il
// le ramasse. Images en JPEG et son en WAV (Unity Recorder), pour un montage hors de Unity ; Encode() refait un .mp4 (H.264 et
// son) à partir des images montées.
public static class RunShot
{
    public static bool Running { get; private set; }
    public static string Log = "";
    public static int PreRoll = 15;          // images de course avant l'enregistrement (déjà lancé)
    public static int RunFrames = 135;       // durée enregistrée sans Monticule
    public static float Dist = 2.6f, Height = 1.15f, Fov = 55f;
    public static float SideAngle = 70f, SideDist = 2.4f, SideHeight = 1.1f, SideFov = 44f, ZoomFrames = 30, ZoomAt = 3.8f;
    public static int RecordStartFrame, ZoomFrame, ArriveFrame, OpenFrame, PickFrame, EndFrame;

    const int Fps = 30;
    static Camera cam;
    static OrbitCamera orbit;
    static PlayerController pc;
    static GameSession session;
    static Vector3 dir;
    static Mound mound;
    static int moundId;
    static bool record, recording;
    static RecorderController recorder;
    static int frame, lastFrame;
    static float startFov;
    static ItemPickup bone;

    static readonly BindingFlags Priv = BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Begin(PlayerController player, Vector3 start, Vector3 direction, bool withMound, float moundDistance, string folder, bool withRecording)
    {
        pc = player;
        session = Object.FindObjectOfType<GameSession>();
        dir = direction.normalized;
        cam = Camera.main;
        orbit = cam.GetComponent<OrbitCamera>();
        if (orbit != null) orbit.enabled = false;
        startFov = cam.fieldOfView;
        cam.fieldOfView = Fov;
        pc.Teleport(start, Quaternion.LookRotation(dir).eulerAngles.y);
        pc.RunBlocked = false;
        mound = null;
        bone = null;
        if (withMound)
        {
            moundId = 987654;
            Vector3 pos = start + dir * moundDistance;
            if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            mound = Mound.Create(null, moundId, ItemType.Os, pos, Quaternion.LookRotation(-dir).eulerAngles.y + 20f);
            var mounds = (Dictionary<int, Mound>)typeof(GameSession).GetField("mounds", Priv).GetValue(session);
            var loot = (Dictionary<int, (ItemType, Vector3)>)typeof(GameSession).GetField("moundLoot", Priv).GetValue(session);
            mounds[moundId] = mound;
            loot[moundId] = (ItemType.Os, pos + Vector3.up * 0.05f);
            pc.WalkTarget = new Vector3(pos.x, start.y, pos.z);
        }
        else pc.WalkTarget = start + dir * 80f;
        record = withRecording;
        recording = false;
        frame = 0;
        lastFrame = -1;
        zoomRadius = -1f;
        RecordStartFrame = ZoomFrame = ArriveFrame = OpenFrame = PickFrame = EndFrame = -1;
        Log = "";
        Running = true;
        Time.captureFramerate = Fps;
        Camera.onPreCull += PreCull;
        EditorApplication.update += EditorTick;
        EditorApplication.playModeStateChanged += OnPlayMode;
        if (record) Directory.CreateDirectory(folder);
        Folder = folder;
    }

    static string Folder;

    static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    static void PreCull(Camera c)
    {
        if (!Running || c != cam || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        frame++;
        Vector3 p = pc.transform.position;
        // Tant qu'il court : toujours tout droit (le moteur ne le laisse pas dévier).
        if (mound == null && bone == null && ArriveFrame < 0) pc.WalkTarget = p + dir * 40f;
        Vector3 chasePos = p - dir * Dist + Vector3.up * Height;
        Vector3 chaseLook = p + Vector3.up * 0.45f + dir * 2f;
        Vector3 pos = chasePos, look = chaseLook;
        float fov = Fov;
        if (mound != null || ArriveFrame >= 0)
        {
            Vector3 m = mound != null ? mound.transform.position : lastMound;
            lastMound = m;
            float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(m.x, 0f, m.z));
            if (ZoomFrame < 0 && d < ZoomAt) { ZoomFrame = Time.frameCount; Log += " zoom ;"; }
            if (ArriveFrame < 0 && d < 1.3f && mound != null)
            {
                ArriveFrame = Time.frameCount;
                Log += " creuse ;";
                session.RequestDig(mound);
            }
            float k = ZoomFrame < 0 ? 0f : Smooth((Time.frameCount - ZoomFrame) / ZoomFrames);
            if (k > 0f && zoomRadius < 0f) zoomRadius = d + Dist;
            // En arc autour du Monticule (jamais à travers le personnage) : de derrière lui jusqu'au côté.
            float r = Mathf.Lerp(k > 0f ? zoomRadius : d + Dist, SideDist, k);
            Vector3 flatM = new Vector3(m.x, p.y, m.z);
            Vector3 arc = flatM + Quaternion.AngleAxis(SideAngle * k, Vector3.up) * (-dir) * r + Vector3.up * Mathf.Lerp(Height, SideHeight, k);
            Vector3 sideLook = Vector3.Lerp(p, m, 0.45f) + Vector3.up * 0.3f;
            pos = k > 0f ? arc : chasePos;
            look = Vector3.Lerp(chaseLook, sideLook, k);
            fov = Mathf.Lerp(Fov, SideFov, k);
        }
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
        cam.fieldOfView = fov;
    }

    static Vector3 lastMound;
    static float zoomRadius = -1f;
    public static int PickDelay = 16;

    static void EditorTick()
    {
        if (!Running) return;
        if (record && !recording && frame >= PreRoll)
        {
            recorder = CreateRecorder(Folder, Fps);
            recording = true;
            RecordStartFrame = Time.frameCount;
            Log += " enregistrement ;";
        }
        if (ArriveFrame >= 0)
        {
            if (OpenFrame < 0 && mound == null)
            {
                OpenFrame = Time.frameCount;
                Log += " ouvert ;";
            }
            if (OpenFrame >= 0 && bone == null && PickFrame < 0)
            {
                var items = (System.Collections.IDictionary)typeof(GameSession).GetField("items", Priv).GetValue(session);
                if (items.Contains(moundId)) bone = items[moundId] as ItemPickup;
            }
            if (bone != null && PickFrame < 0 && Time.frameCount - OpenFrame >= PickDelay)
            {
                PickFrame = Time.frameCount;
                Log += " ramasse ;";
                session.RequestPickup(bone);
            }
            if (PickFrame >= 0 && Time.frameCount - PickFrame >= 30) Stop("fini");
        }
        else if (mound == null && RecordStartFrame >= 0 && Time.frameCount - RecordStartFrame >= RunFrames) Stop("fini");
        else if (!record && mound == null && frame >= PreRoll + RunFrames) Stop("fini");
        if (Running && frame > 600) Stop("trop long");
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
        if (pc != null) { pc.WalkTarget = null; }
        if (cam != null) cam.fieldOfView = startFov;
        if (orbit != null) orbit.enabled = true;
    }

    // Images JPEG (frame_0000.jpg...) et son WAV (son.wav) dans 'folder'.
    static RecorderController CreateRecorder(string folder, int fps)
    {
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var images = ScriptableObject.CreateInstance<ImageRecorderSettings>();
        images.name = "Images";
        images.Enabled = true;
        images.OutputFormat = ImageRecorderSettings.ImageRecorderOutputFormat.JPEG;
        images.JpegQuality = 95;
        images.imageInputSettings = new CameraInputSettings { Source = ImageSource.MainCamera, OutputWidth = 1920, OutputHeight = 1080 };
        images.OutputFile = folder + "/frame_" + DefaultWildcard.Frame;
        settings.AddRecorderSettings(images);
        var audio = ScriptableObject.CreateInstance<AudioRecorderSettings>();
        audio.name = "Son";
        audio.Enabled = true;
        audio.OutputFile = folder + "/son";
        settings.AddRecorderSettings(audio);
        settings.SetRecordModeToManual();
        settings.FrameRate = fps;
        settings.FrameRatePlayback = FrameRatePlayback.Constant;
        settings.CapFrameRate = true;
        var controller = new RecorderController(settings);
        controller.PrepareRecording();
        controller.StartRecording();
        return controller;
    }

    // Montage terminé : images 'folder/m_0000.png...' et son 'wav' (PCM 16 bits) vers un .mp4 H.264 + AAC.
    public static string Encode(string folder, string wavPath, string outPath, int fps)
    {
        var files = Directory.GetFiles(folder, "m_*.png");
        System.Array.Sort(files);
        if (files.Length == 0) return "aucune image";
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(files[0]));
        int w = tex.width, h = tex.height;
        var video = new VideoTrackAttributes
        {
            frameRate = new MediaRational(fps),
            width = (uint)w,
            height = (uint)h,
            includeAlpha = false,
            bitRateMode = VideoBitrateMode.High
        };
        float[] samples = null;
        int channels = 2, rate = 48000;
        if (!string.IsNullOrEmpty(wavPath) && File.Exists(wavPath)) samples = ReadWav(wavPath, out channels, out rate);
        int perFrame = rate / fps;
        using (var encoder = samples != null
            ? new MediaEncoder(outPath, video, new AudioTrackAttributes { sampleRate = new MediaRational(rate), channelCount = (ushort)channels, language = "fr" })
            : new MediaEncoder(outPath, video))
        {
            var rgba = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int i = 0; i < files.Length; i++)
            {
                if (i > 0) tex.LoadImage(File.ReadAllBytes(files[i]));
                // LoadImage donne de l'ARGB32 ; l'encodeur veut du RGBA32.
                rgba.SetPixels32(tex.GetPixels32());
                rgba.Apply(false);
                encoder.AddFrame(rgba);
                if (samples != null)
                {
                    using (var buf = new NativeArray<float>(perFrame * channels, Allocator.Temp))
                    {
                        var b = buf;
                        for (int s = 0; s < perFrame * channels; s++)
                        {
                            int src = i * perFrame * channels + s;
                            b[s] = src < samples.Length ? samples[src] : 0f;
                        }
                        encoder.AddSamples(b);
                    }
                }
            }
            Object.DestroyImmediate(rgba);
        }
        Object.DestroyImmediate(tex);
        return files.Length + " images " + w + "x" + h + (samples != null ? ", son " + rate + " Hz " + channels + " voies" : "");
    }

    static float[] ReadWav(string path, out int channels, out int rate)
    {
        var data = File.ReadAllBytes(path);
        channels = System.BitConverter.ToInt16(data, 22);
        rate = System.BitConverter.ToInt32(data, 24);
        int bits = System.BitConverter.ToInt16(data, 34);
        int pos = 12;
        while (pos + 8 <= data.Length)
        {
            string id = System.Text.Encoding.ASCII.GetString(data, pos, 4);
            int size = System.BitConverter.ToInt32(data, pos + 4);
            if (id == "data")
            {
                int n = size / (bits / 8);
                var outp = new float[n];
                for (int k = 0; k < n; k++)
                    outp[k] = bits == 16 ? System.BitConverter.ToInt16(data, pos + 8 + k * 2) / 32768f : System.BitConverter.ToSingle(data, pos + 8 + k * 4);
                return outp;
            }
            pos += 8 + size;
        }
        return new float[0];
    }
}
