using System.Collections.Generic;
using UnityEngine;

// V0.8.3 (16.4) : chat vocal de proximité, entre joueurs du navigateur et du .exe (pas en Solo).
// - Chaque joueur capte son micro (navigateur : getUserMedia dans PeerNet.jslib ; .exe et éditeur : Microphone d'Unity), le réduit à
//   8 kHz, le code en G.711 µ-law (8 bits par échantillon) par paquets de 60 ms, et ne l'envoie que lorsqu'il parle (seuil de volume,
//   avec 0,4 s de maintien). Format commun : "V|<orateur>|<base64>" ; un client envoie "V||<base64>" à l'hôte.
// - Topologie en étoile : l'hôte relaie chaque paquet, par le canal rapide (non fiable), aux seuls joueurs qui peuvent l'entendre :
//   à moins de 32 m de l'orateur, ou morts (ils écoutent le joueur qu'ils regardent, où qu'il soit), et qui n'ont pas désactivé le
//   chat ("VO|0" : désactivé, "VO|1" : activé).
// - Chez chacun, la voix d'un joueur est à plein volume jusqu'à 15 m, baisse jusqu'à 30 m et ne s'entend plus au-delà ; un joueur mort
//   n'a plus de voix, et entend le joueur qu'il regarde et ceux qui sont près de lui. Le réglage "Chat Vocal" du menu pause (100 %
//   à 10 %) règle ce volume ; "Désactivé" coupe tout (ni micro, ni voix des autres).
// Coût réseau : environ 11 ko/s par joueur qui parle, multiplié par ses auditeurs à l'envoi de l'hôte ; rien quand personne ne parle.
public class VoiceChat : MonoBehaviour
{
    public const int SampleRate = 8000, ChunkSamples = 480;
    const float FullRange = 15f, SilentRange = 30f, RouteRange = 32f;
    const float SpeakThreshold = 0.012f, SpeakHold = 0.4f;

    // ---------- Réglage (menu pause) ----------

    const string PrefKey = "VoiceVolume";
    static float volume = -1f;

    // 1 : 100 % (par défaut) ... 0,1 : 10 % ; 0 : désactivé.
    public static float Volume
    {
        get
        {
            if (volume < 0f) volume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKey, 1f));
            return volume;
        }
        set
        {
            volume = Mathf.Clamp01(Mathf.Round(value * 10f) / 10f);
            PlayerPrefs.SetFloat(PrefKey, volume);
        }
    }

    public static string Label => Volume <= 0f ? Loc.T("Désactivé") : Mathf.RoundToInt(Volume * 100f) + " %";

    // ---------- État ----------

    NetworkGame net;
    bool capturing, enabledSent = true;
    float speakingUntil;
    readonly HashSet<string> optedOut = new HashSet<string>();
    readonly Dictionary<string, VoicePlayback> voices = new Dictionary<string, VoicePlayback>();
    static VoiceChat instance;

    public static void Attach(NetworkGame network)
    {
        instance = network.gameObject.AddComponent<VoiceChat>();
        instance.net = network;
    }

    bool InMultiplayer => net != null && net.InGame && !string.IsNullOrEmpty(net.RoomCode);
    bool Active => InMultiplayer && Volume > 0f;

    void Update()
    {
        bool active = Active;
        if (active != capturing)
        {
            capturing = active;
            if (active) VoiceIO.StartCapture(); else VoiceIO.StopCapture();
        }
        // Le choix "Désactivé" est transmis à l'hôte : il ne relaie plus de voix à ce joueur.
        if (InMultiplayer && !net.IsHost && enabledSent != active)
        {
            enabledSent = active;
            net.ToHost("VO|" + (active ? 1 : 0));
        }
        if (!InMultiplayer)
        {
            enabledSent = true;
            optedOut.Clear();
            if (voices.Count > 0) ClearVoices();
            return;
        }
        if (active) VoiceIO.PumpCapture(this);
        UpdateGains(active);
        // GDD 3.7 (V0.9.2, effet 6) : sous 20 de sérénité, les voix des autres joueurs deviennent plus graves (SerenityFx).
        VoicePlayback.SetPitch(SerenityFx.VoicePitch);
    }

    void OnDestroy()
    {
        VoiceIO.StopCapture();
        ClearVoices();
    }

    void ClearVoices()
    {
        foreach (var v in voices.Values) v.Dispose();
        voices.Clear();
    }

    // ---------- Envoi ----------

    // Un paquet de 60 ms capté (µ-law, déjà en base64) et son volume (RMS, 0 à 1).
    public void OnCaptured(string data, float rms)
    {
        if (!Active) return;
        var session = GameSession.Instance;
        if (session == null || session.LocalDead) return;
        if (rms >= SpeakThreshold) speakingUntil = Time.unscaledTime + SpeakHold;
        if (Time.unscaledTime > speakingUntil) return;
        if (net.IsHost) Relay(net.MyId, data);
        else PeerNet.SendFast(net.HostId, "V||" + data);
    }

    // ---------- Réception ----------

    // Messages "V" et "VO" (NetworkGame.Dispatch).
    public static bool Handle(string from, string[] f, string raw)
    {
        if (instance == null) return false;
        switch (f[0])
        {
            case "V" when f.Length >= 3:
                if (instance.net.IsHost)
                {
                    if (from == instance.net.MyId) return true;
                    instance.Relay(from, f[2]);
                }
                else if (f[1].Length > 0) instance.Play(f[1], f[2]);
                return true;
            case "VO" when f.Length >= 2:
                if (!instance.net.IsHost) return true;
                if (f[1] == "0") instance.optedOut.Add(from); else instance.optedOut.Remove(from);
                return true;
        }
        return false;
    }

    // Hôte : le paquet de 'speaker' part vers chaque joueur qui peut l'entendre (et se joue chez l'hôte s'il l'entend).
    void Relay(string speaker, string data)
    {
        PlayerPresence from = Find(speaker);
        if (from == null || !from.Alive) return;
        Vector3 at = from.Position;
        string msg = null;
        foreach (var p in PlayerPresence.All)
        {
            if (p == null || p == from || string.IsNullOrEmpty(p.PlayerId) || optedOut.Contains(p.PlayerId)) continue;
            if (p.Alive && (p.Position - at).sqrMagnitude > RouteRange * RouteRange) continue;
            if (p.PlayerId == net.MyId)
            {
                if (Active) Play(speaker, data);
                continue;
            }
            if (msg == null) msg = "V|" + speaker + "|" + data;
            PeerNet.SendFast(p.PlayerId, msg);
        }
    }

    void Play(string speaker, string data)
    {
        if (!Active) return;
        if (!voices.TryGetValue(speaker, out var v) || v == null)
        {
            v = new VoicePlayback(speaker, transform);
            voices[speaker] = v;
        }
        v.Push(data);
    }

    static PlayerPresence Find(string id)
    {
        foreach (var p in PlayerPresence.All) if (p != null && p.PlayerId == id) return p;
        return null;
    }

    // Volume de chaque voix selon la distance entre l'orateur et l'auditeur (le joueur, ou celui qu'il regarde s'il est mort).
    void UpdateGains(bool active)
    {
        var session = GameSession.Instance;
        Vector3 ear = session != null ? session.VoiceListener : Vector3.zero;
        List<string> gone = null;
        foreach (var kv in voices)
        {
            PlayerPresence p = Find(kv.Key);
            if (p == null)
            {
                (gone ??= new List<string>()).Add(kv.Key);
                continue;
            }
            float d = (p.Position - ear).magnitude;
            float g = d <= FullRange ? 1f : d >= SilentRange ? 0f : 1f - (d - FullRange) / (SilentRange - FullRange);
            kv.Value.SetGain(active && p.Alive ? g * Volume : 0f);
        }
        if (gone == null) return;
        foreach (string id in gone)
        {
            voices[id].Dispose();
            voices.Remove(id);
        }
    }

    // ---------- G.711 µ-law ----------

    public static byte LinearToMuLaw(float sample)
    {
        int pcm = Mathf.Clamp(Mathf.RoundToInt(sample * 32767f), -32768, 32767);
        const int Bias = 0x84, Clip = 32635;
        int sign = (pcm >> 8) & 0x80;
        if (sign != 0) pcm = -pcm;
        if (pcm > Clip) pcm = Clip;
        pcm += Bias;
        int exponent = 7;
        for (int mask = 0x4000; (pcm & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
        int mantissa = (pcm >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    public static float MuLawToLinear(byte value)
    {
        int u = ~value & 0xFF;
        int sign = u & 0x80, exponent = (u >> 4) & 0x07, mantissa = u & 0x0F;
        int sample = (((mantissa << 3) + 0x84) << exponent) - 0x84;
        return (sign != 0 ? -sample : sample) / 32768f;
    }
}

// Captation du micro et lecture des voix : navigateur (PeerNet.jslib) ou .exe / éditeur (Microphone et AudioSource d'Unity).
public static class VoiceIO
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoiceStart();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoiceStop();

    public static void StartCapture() => PeerNet_VoiceStart();
    public static void StopCapture() => PeerNet_VoiceStop();
    // Les paquets arrivent par NetworkGame.OnVoiceChunk (SendMessage depuis le navigateur).
    public static void PumpCapture(VoiceChat chat) { }
#else
    static string device;
    static AudioClip mic;
    static int readPos, micRate;
    static float[] pending = new float[VoiceChat.ChunkSamples];
    static int pendingCount;
    static float phase, acc;
    static int accCount;
    static float[] buffer = new float[0];

    public static void StartCapture()
    {
        if (mic != null) return;
        if (Microphone.devices.Length == 0) { Debug.LogWarning("Chat vocal : aucun micro."); return; }
        device = Microphone.devices[0];
        Microphone.GetDeviceCaps(device, out int minRate, out int maxRate);
        micRate = maxRate == 0 ? 16000 : Mathf.Clamp(16000, Mathf.Max(minRate, 8000), maxRate);
        mic = Microphone.Start(device, true, 1, micRate);
        readPos = 0;
        pendingCount = 0;
        phase = acc = 0f;
        accCount = 0;
    }

    public static void StopCapture()
    {
        if (mic == null) return;
        Microphone.End(device);
        Object.Destroy(mic);
        mic = null;
    }

    // Échantillons captés depuis la dernière image, ramenés à 8 kHz (moyenne de chaque groupe), puis découpés en paquets de 60 ms.
    public static void PumpCapture(VoiceChat chat)
    {
        if (mic == null) return;
        int pos = Microphone.GetPosition(device);
        int total = mic.samples;
        int count = (pos - readPos + total) % total;
        if (count <= 0) return;
        if (buffer.Length < count) buffer = new float[count];
        if (readPos + count <= total) mic.GetData(buffer, readPos);
        else
        {
            var head = new float[total - readPos];
            mic.GetData(head, readPos);
            var tail = new float[count - head.Length];
            mic.GetData(tail, 0);
            System.Array.Copy(head, buffer, head.Length);
            System.Array.Copy(tail, 0, buffer, head.Length, tail.Length);
        }
        readPos = pos;
        float step = VoiceChat.SampleRate / (float)micRate;
        for (int i = 0; i < count; i++)
        {
            acc += buffer[i];
            accCount++;
            phase += step;
            if (phase < 1f) continue;
            phase -= 1f;
            pending[pendingCount++] = acc / accCount;
            acc = 0f;
            accCount = 0;
            if (pendingCount < pending.Length) continue;
            pendingCount = 0;
            var bytes = new byte[pending.Length];
            float sum = 0f;
            for (int k = 0; k < pending.Length; k++)
            {
                sum += pending[k] * pending[k];
                bytes[k] = VoiceChat.LinearToMuLaw(pending[k]);
            }
            chat.OnCaptured(System.Convert.ToBase64String(bytes), Mathf.Sqrt(sum / pending.Length));
        }
    }
#endif
}

// Voix d'un joueur, chez celui qui l'écoute : tampon de 120 ms au départ (les paquets arrivent par à-coups), puis lecture continue.
public class VoicePlayback
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoicePlay(string id, string data);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoiceGain(string id, float gain);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoiceRemove(string id);

    readonly string id;
    float gain = -1f;

    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PeerNet_VoicePitch(float ratio);

    static float pitch = 1f;

    // Rapport de hauteur de toutes les voix (1 : inchangées ; plus petit : plus graves), appliqué dans PeerNet.jslib.
    public static void SetPitch(float ratio)
    {
        if (Mathf.Abs(ratio - pitch) < 0.003f) return;
        pitch = ratio;
        PeerNet_VoicePitch(ratio);
    }

    public VoicePlayback(string speaker, Transform parent) => id = speaker;
    public void Push(string data) => PeerNet_VoicePlay(id, data);

    public void SetGain(float g)
    {
        if (Mathf.Abs(g - gain) < 0.01f) return;
        gain = g;
        PeerNet_VoiceGain(id, g);
    }

    public void Dispose() => PeerNet_VoiceRemove(id);
#else
    const int Capacity = VoiceChat.SampleRate * 2, StartDelay = VoiceChat.SampleRate * 12 / 100, MaxDelay = VoiceChat.SampleRate / 2;
    readonly float[] ring = new float[Capacity];
    readonly object gate = new object();
    int write, read, buffered;
    bool started;
    readonly AudioSource source;
    readonly VoicePitchShift shift = new VoicePitchShift();
    static float pitch = 1f;

    // Rapport de hauteur de toutes les voix (1 : inchangées ; plus petit : plus graves).
    public static void SetPitch(float ratio) => pitch = ratio;

    public VoicePlayback(string speaker, Transform parent)
    {
        var go = new GameObject("Voix_" + speaker);
        go.transform.SetParent(parent, false);
        source = go.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.loop = true;
        source.volume = 0f;
        source.clip = AudioClip.Create("Voix_" + speaker, VoiceChat.SampleRate, 1, VoiceChat.SampleRate, true, Read);
        source.Play();
    }

    public void Push(string data)
    {
        byte[] bytes;
        try { bytes = System.Convert.FromBase64String(data); } catch { return; }
        lock (gate)
        {
            // Trop de retard accumulé : on repart d'un tampon court plutôt que de laisser la voix traîner.
            if (buffered > MaxDelay) { read = (write - StartDelay + Capacity) % Capacity; buffered = StartDelay; }
            foreach (byte b in bytes)
            {
                ring[write] = shift.Process(VoiceChat.MuLawToLinear(b), pitch);
                write = (write + 1) % Capacity;
                if (buffered < Capacity) buffered++; else read = (read + 1) % Capacity;
            }
        }
    }

    // Fil audio d'Unity : lit le tampon ; silence s'il est vide (et on attend de nouveau 120 ms avant de reprendre).
    void Read(float[] data)
    {
        lock (gate)
        {
            if (!started && buffered >= StartDelay) started = true;
            for (int i = 0; i < data.Length; i++)
            {
                if (!started || buffered == 0)
                {
                    started = false;
                    data[i] = 0f;
                    continue;
                }
                data[i] = ring[read];
                read = (read + 1) % Capacity;
                buffered--;
            }
        }
    }

    public void SetGain(float g)
    {
        if (source != null) source.volume = g;
    }

    public void Dispose()
    {
        if (source == null) return;
        Object.Destroy(source.clip);
        Object.Destroy(source.gameObject);
    }
#endif
}

// GDD 3.7 (V0.9.2, effet 6) : décaleur de hauteur en temps réel, sans changer la durée (la voix ne traîne ni n'accélère) : deux
// lectures d'une ligne à retard dont le retard grandit peu à peu, l'une prenant le relais de l'autre en fondu (fenêtre de 100 ms).
// Même calcul dans PeerNet.jslib pour le navigateur. Rapport 1 : le son passe tel quel.
public class VoicePitchShift
{
    const int Size = 2048;
    const float Window = VoiceChat.SampleRate * 0.1f;
    readonly float[] buffer = new float[Size];
    int write;
    float phase;

    public float Process(float x, float ratio)
    {
        buffer[write] = x;
        float y = x;
        if (ratio < 0.999f)
        {
            phase += 1f - ratio;
            if (phase >= Window) phase -= Window;
            float other = phase + Window * 0.5f;
            if (other >= Window) other -= Window;
            float g = Mathf.Sin(Mathf.PI * phase / Window);
            g *= g;
            y = Tap(phase + 1f) * g + Tap(other + 1f) * (1f - g);
        }
        else phase = 0f;
        write = (write + 1) & (Size - 1);
        return y;
    }

    float Tap(float delay)
    {
        float at = write - delay;
        if (at < 0f) at += Size;
        int i = (int)at;
        float f = at - i;
        return buffer[i & (Size - 1)] * (1f - f) + buffer[(i + 1) & (Size - 1)] * f;
    }
}
