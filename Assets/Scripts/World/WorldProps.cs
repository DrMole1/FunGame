using System.Collections.Generic;
using UnityEngine;

// Présence d'un personnage (local ou distant) dans le monde : utilisée par les pièges, les yeux et les chenils.
public class PlayerPresence : MonoBehaviour
{
    public static readonly List<PlayerPresence> All = new List<PlayerPresence>();

    public string PlayerId;
    public bool IsLocal;
    public bool Alive = true;
    public bool Sneaking;
    // Dans un Canon (V0.5, note 02 du 7.5) : aucune entité ne peut le prendre pour cible.
    public bool InCannon;
    // En téléportation : aucune entité ne peut le prendre pour cible (les poursuites s'arrêtent) et il n'allume pas les Lasers.
    public bool Teleporting;

    // Autres joueurs : dernière position reçue du réseau, en avance sur celle affichée (lissée avec retard).
    [System.NonSerialized] public bool HasNetPosition;
    [System.NonSerialized] public Vector3 NetPosition;

    public Vector3 Position => HasNetPosition ? NetPosition : transform.position;

    // Immobile : n'a pas bougé de plus de 10 cm depuis un quart de seconde (l'Araignée ne le voit pas).
    const float StillDistance = 0.1f, StillDelay = 0.25f;
    Vector3 stillAnchor;
    float lastMove;
    public bool Still => Time.time - lastMove > StillDelay;

    void Update()
    {
        Vector3 pos = Position;
        if ((pos - stillAnchor).sqrMagnitude > StillDistance * StillDistance)
        {
            stillAnchor = pos;
            lastMove = Time.time;
        }
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}

// Piège Laser : deux embouts face à face, faisceau visible quand un joueur s'approche à moins de 4 m (2 m s'il marche
// discrètement) et voit au moins un embout : derrière un mur, dans le couloir d'à côté, il ne l'allume pas.
// Chaque client applique les dégâts à son propre personnage.
public class Laser : MonoBehaviour
{
    const float RepeatDelay = 1f;
    const float PlayerRadius = 0.35f, PlayerHalfHeight = 0.9f;
    // Hauteur du regard au-dessus du centre du personnage, et point visé juste devant l'embout, encastré au ras du mur.
    const float ViewHeight = 0.4f, TipInset = 0.2f;

    Vector3 a, b;
    GameObject beam;
    ParticleSystem[] sparks;
    AudioSource hum;
    bool touching;
    float repeatTimer;

    public bool Active { get; private set; }

    public void Init(Vector3 from, Vector3 to, GameObject beamObject, ParticleSystem[] sparkSystems)
    {
        a = from;
        b = to;
        beam = beamObject;
        sparks = sparkSystems;
        beam.SetActive(false);
    }

    void Update()
    {
        bool active = false;
        foreach (var p in PlayerPresence.All)
        {
            if (!p.Alive || p.Teleporting) continue;
            float range = GameRules.LaserTriggerDistance * (p.Sneaking ? 0.5f : 1f);
            if (DistancePointSegment(p.Position, a, b) <= range && SeesTip(p)) { active = true; break; }
        }
        if (active != Active)
        {
            Active = active;
            beam.SetActive(active);
            foreach (var s in sparks)
            {
                if (active) s.Play();
                else s.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            Vector3 mid = (a + b) * 0.5f;
            if (active)
            {
                GameAudio.Play3D("laser_on", mid, 0.6f, 16f);
                if (hum == null) hum = GameAudio.Loop3D("laser_hum", transform, mid, 0.6f, 12f);
                if (hum != null) hum.Play();
            }
            else if (hum != null) hum.Stop();
        }

        // Dégâts : à l'entrée dans le faisceau, puis toutes les secondes si le joueur y reste.
        var session = GameSession.Instance;
        PlayerPresence local = session != null ? session.LocalPresence : null;
        bool hit = false;
        if (Active && local != null && local.Alive && local.isActiveAndEnabled && !local.Teleporting)
        {
            Vector3 c = local.Position;
            Vector3 lo = c + Vector3.down * (PlayerHalfHeight - PlayerRadius);
            Vector3 hi = c + Vector3.up * (PlayerHalfHeight - PlayerRadius);
            hit = DistanceSegments(lo, hi, a, b) < PlayerRadius;
        }
        repeatTimer -= Time.deltaTime;
        if (hit && (!touching || repeatTimer <= 0f))
        {
            repeatTimer = RepeatDelay;
            GameAudio.Play3D("laser_hit", local.Position, 0.8f, 10f);
            session.DamageLocal(GameRules.LaserDamage, "Laser");
        }
        touching = hit;
    }

    bool SeesTip(PlayerPresence p)
    {
        Vector3 eye = p.Position + Vector3.up * ViewHeight;
        Vector3 inset = (b - a).normalized * TipInset;
        return ClearLine(eye, a + inset) || ClearLine(eye, b - inset);
    }

    static bool ClearLine(Vector3 from, Vector3 to) =>
        !Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    public static float DistancePointSegment(Vector3 p, Vector3 s0, Vector3 s1)
    {
        Vector3 d = s1 - s0;
        float t = Mathf.Clamp01(Vector3.Dot(p - s0, d) / d.sqrMagnitude);
        return Vector3.Distance(p, s0 + d * t);
    }

    static float DistanceSegments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2);
        float denom = a * e - b * b;
        float s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
        float t = (b * s + f) / e;
        if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
        else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
        return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
    }
}

// Gros œil encastré qui fixe le joueur le plus proche (V0.6.9 : il ne projette plus de faisceau).
public class Eye : MonoBehaviour
{
    const float FollowRange = 30f;
    const float WatchRange = 16f;
    const float MaxAngle = 65f;

    Transform ball;
    Vector3 restDir;
    float blinkTimer;
    Transform lid;
    const float BlinkTime = 0.15f, BlinkHold = 0.2f, LidSize = 1.25f;

    // V0.8 : œil qui sert de caméra face au chien secret (17.7) : il ne regarde plus que lui (null : il suit de nouveau les joueurs).
    Vector3? fixedOn;

    public void FixOn(Vector3? target)
    {
        fixedOn = target;
        if (target.HasValue && ball != null) ball.rotation = Quaternion.LookRotation(target.Value - transform.position, Vector3.up);
    }

    public void Init(Transform eyeBall, Transform eyeLid)
    {
        ball = eyeBall;
        lid = eyeLid;
        restDir = transform.forward;
        blinkTimer = Random.Range(2f, 9f);
    }

    void Update()
    {
        Camera cam = Camera.main;
        float cameraDistance = cam != null ? (cam.transform.position - transform.position).sqrMagnitude : 0f;
        if (cameraDistance > FollowRange * FollowRange) return;

        PlayerPresence target = null;
        float best = WatchRange * WatchRange;
        foreach (var p in PlayerPresence.All)
        {
            if (!p.Alive) continue;
            float d = (p.Position - transform.position).sqrMagnitude;
            if (d < best) { best = d; target = p; }
        }

        Vector3 dir = restDir;
        if (fixedOn.HasValue) dir = (fixedOn.Value - transform.position).normalized;
        else if (target != null)
        {
            dir = (target.Position + Vector3.up * 0.5f - transform.position).normalized;
            float angle = Vector3.Angle(restDir, dir);
            if (angle > MaxAngle) dir = Vector3.Slerp(restDir, dir, MaxAngle / angle);
        }
        float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
        ball.rotation = Quaternion.Slerp(ball.rotation, Quaternion.LookRotation(dir, Vector3.up), k);

        // Clignement occasionnel.
        blinkTimer -= Time.deltaTime;
        if (lid != null)
        {
            // V0.7.22 (Note 08) : la paupière, nettement plus grande que le globe (iris et pupille compris), le recouvre tout entier
            // pendant le clignement : plus de blanc d'œil ni de pupille qui la traversent (avant : 1,08 fois le globe, à facettes, que
            // l'iris et la pupille perçaient). Elle reste fermée un court instant au milieu du clignement.
            float open = blinkTimer < BlinkTime ? Mathf.Clamp01((Mathf.Abs(blinkTimer / BlinkTime * 2f - 1f) - BlinkHold) / (1f - BlinkHold)) : 1f;
            lid.localScale = new Vector3(LidSize, Mathf.Lerp(LidSize, 0.02f, open), LidSize);
            lid.gameObject.SetActive(open < 0.98f);
        }
        if (blinkTimer <= 0f)
        {
            blinkTimer = Random.Range(3f, 10f);
            GameAudio.Play3D("blink", transform.position, 0.26f, 8f, 0.15f);
        }
    }

}

// Néon du labyrinthe : suit le réglage de luminosité ; certains grésillent. V0.4.7 : à moins de 30 m d'un Roi, tous
// clignotent frénétiquement. V0.6.8 : éteints pendant le Couvre Feu.
public class FlickerLight : MonoBehaviour
{
    // Courant du labyrinthe (WorldStreamer.SetPower) : 1 normal, 0 Couvre Feu.
    public static float Power { get; set; } = 1f;
    // Avertissement (GameSession) : pendant les 2 secondes qui précèdent le Couvre Feu, tous les néons clignotent.
    public static bool CurfewWarning { get; set; }
    // Positions des Rois (mises à jour par GameSession chez chaque joueur).
    public static readonly System.Collections.Generic.List<Vector3> Frenzy = new System.Collections.Generic.List<Vector3>();
    // Le joueur local se fait exécuter (KillCam.Flashing) : coupures sans répit autour de lui, même pendant le Couvre Feu.
    public static bool Surge { get; set; }
    // V0.7.12 : lumière d'une Balise, qui reste allumée pendant le Couvre Feu ; Gate dit si elle doit briller (chargée, hors du Hub).
    public bool IgnoreCurfew;
    public System.Func<bool> Gate;
    // V0.8.3 (10.3) : zones à Lumière Rouge (bit n : zone n, GameSession) : néons et lumières du décor y deviennent rouges (pas les
    // Balises, ni les Hubs). Le Couvre Feu les éteint comme les autres.
    public static int RedZoneMask { get; set; }
    int zone = -1;
    bool red;
    Color baseColor;
    static MaterialPropertyBlock redBlock;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), ColorId = Shader.PropertyToID("_Color"), BaseColorId = Shader.PropertyToID("_BaseColor");

    Light lightSource;
    Renderer bulb;
    // Néon : forte lumière au ras du tube (WorldBuilder.Neon), allumée, éteinte et teintée avec lui.
    Renderer[] glows = System.Array.Empty<Renderer>();

    void ShowBulb(bool on)
    {
        if (bulb == null || bulb.enabled == on) return;
        bulb.enabled = on;
        foreach (var g in glows) if (g != null) g.enabled = on;
    }

    void TintBulb(MaterialPropertyBlock block)
    {
        bulb.SetPropertyBlock(block);
        foreach (var g in glows) if (g != null) g.SetPropertyBlock(block);
    }
    float baseIntensity, timer, level = 1f;
    bool off, flickers;
    // V0.7.20 : lumière de bougie (Château : torches et lustres) : elle vacille sans cesse, doucement et de manière irrégulière,
    // la source tremble de quelques centimètres et un souffle la fait parfois baisser un instant ; jamais de coupure de néon.
    bool candle;
    float seed;
    Vector3 lightHome;

    public void Candle()
    {
        candle = true;
        flickers = false;
        seed = Random.Range(0f, 1000f);
        lightHome = lightSource.transform.localPosition;
    }

    // Niveau d'une flamme : une ondulation lente, un frémissement rapide, et de temps en temps un souffle (baisse brève).
    float CandleLevel()
    {
        float t = Time.time;
        float slow = Mathf.PerlinNoise(seed, t * 1.3f) - 0.5f;
        float quick = Mathf.PerlinNoise(seed + 17.3f, t * 7.5f) - 0.5f;
        float tremble = Mathf.PerlinNoise(seed + 41.9f, t * 19f) - 0.5f;
        float gust = Mathf.Clamp01((0.32f - Mathf.PerlinNoise(seed + 83.1f, t * 0.6f)) * 4f);
        return Mathf.Clamp(0.86f + slow * 0.3f + quick * 0.22f + tremble * 0.1f - gust * 0.3f, 0.45f, 1.1f);
    }

    // V0.7.22 : lampe gardée pour son ampoule (néon, flamme) mais sans lumière : elle aurait fait dépasser à un mur ou un sol le nombre de
    // lampes calculées au pixel (WorldBuilder.ThinLights), d'où une coupure nette de l'éclairage d'un bloc à l'autre.
    bool lightless;
    public bool Lightless => lightless;
    public float BaseIntensity => baseIntensity;
    public bool Lights(Light l) => l != null && l == lightSource;

    public void MakeLightless()
    {
        lightless = true;
        if (lightSource != null) lightSource.enabled = false;
    }

    public void Init(Light l, Renderer bulbRenderer, bool flicker, Renderer[] nearGlows = null)
    {
        if (nearGlows != null) glows = nearGlows;
        lightSource = l;
        bulb = bulbRenderer;
        baseIntensity = l.intensity;
        baseColor = l.color;
        flickers = flicker;
        WorldStreamer.Register(this);
    }

    // V0.8.8 (performances, point 6) : portée de sa lumière (0 : lampe sans lumière, gardée pour son ampoule).
    public float Range => lightSource != null && !lightless ? lightSource.range : 0f;

    // Traits de craie (ChalkLight) : éclat et position de sa lumière, et sa case dans la texture des niveaux (prise à la demande).
    int chalkSlot = -1;
    public float BaseBrightness => baseIntensity * baseColor.linear.grayscale;
    public Vector3 LightPosition => lightSource.transform.position;
    public int ChalkSlot => chalkSlot >= 0 ? chalkSlot : chalkSlot = ChalkLight.Take();

    void OnDestroy() => ChalkLight.Release(chalkSlot);

    // V0.8.8 (performances, point 7) : lampe qui n'éclaire rien à moins de FarDecorRange de la caméra (seulement du décor lointain,
    // presque caché par le brouillard) : calculée par sommet, sans passe de rendu en plus pour chaque objet qu'elle touche.
    bool distant;

    // (Seulement une lampe ordinaire : jamais une lumière forcée au pixel. WorldBuilder.Lighting compte les lampes par sommet
    // comme les autres : != ForcePixel.)
    public void SetDistant(bool value)
    {
        if (distant == value || lightSource == null || lightSource.renderMode == LightRenderMode.ForcePixel) return;
        distant = value;
        lightSource.renderMode = value ? LightRenderMode.ForceVertex : LightRenderMode.Auto;
    }

    // V0.8.6 (performances, point 3) : lampe d'une zone masquée : éteinte et sans mise à jour, quelle que soit la distance de la caméra.
    public bool Parked { get; private set; }

    public void Park(bool value)
    {
        Parked = value;
        if (value) SetLit(false);
    }

    // Lampe trop loin de la caméra : éteinte, et plus aucune mise à jour (WorldStreamer).
    public void SetLit(bool lit)
    {
        if (lit && Parked) return;
        if (enabled == lit) return;
        enabled = lit;
        lightSource.enabled = lit && !lightless;
    }

    // Néons qui clignotent ensemble (les quatre d'une salle unique de l'Échiquier) : dès que le Roi est assez près de l'un d'eux, le
    // premier allumé tire les coupures et les donne aux autres dans la même image.
    FlickerLight[] group;

    public static void Link(FlickerLight[] lamps)
    {
        foreach (var lamp in lamps) lamp.group = lamps;
    }

    bool NearFrenzy
    {
        get
        {
            foreach (Vector3 p in Frenzy)
                if ((p - transform.position).sqrMagnitude < GameRules.RoiLightRange * GameRules.RoiLightRange) return true;
            return false;
        }
    }

    bool Frantic
    {
        get
        {
            if (group == null) return NearFrenzy;
            foreach (var lamp in group) if (lamp != null && lamp.NearFrenzy) return true;
            return false;
        }
    }

    bool LeadsGroup
    {
        get
        {
            foreach (var lamp in group) if (lamp != null && lamp.isActiveAndEnabled) return lamp == this;
            return true;
        }
    }

    void ShareFlicker(float power)
    {
        foreach (var lamp in group)
        {
            if (lamp == null || !lamp.isActiveAndEnabled) continue;
            lamp.level = level;
            lamp.off = off;
            lamp.timer = timer;
            lamp.burstLeft = burstLeft;
            lamp.ShowLevel(power);
            lamp.ShowBulb(level > 0.2f);
        }
    }

    // V0.9.2 : néons de l'Échiquier et du Tutoriel : leur lumière s'intensifie et diminue lentement (3 s pour monter, 3 s pour
    // redescendre, adouci aux deux bouts ; deux fois plus lent que les ombres du lobby). Tous ensemble, en phase.
    // Au plus bas : l'intensité d'avant ; au plus haut : BreathPeak fois plus. Rien pendant le Couvre Feu (lumières éteintes),
    // ni pendant les coupures près du Roi ou de l'avertissement du Couvre Feu.
    const float BreathPeak = 1.3f, BreathHalf = 3f;
    bool breathes;
    static int breathFrame = -1;
    static float breath = 1f;

    static readonly int NeonBreathId = Shader.PropertyToID("_NeonBreath");

    // Sa lueur au ras du tube (shader NeonGlow) respire avec elle.
    public void Breathe()
    {
        breathes = true;
        foreach (var g in glows)
            if (g != null) g.sharedMaterial = GameArt.BreathingGlow(g.sharedMaterial);
    }
    // V0.9.2 (Tutoriel) : jamais de coupures au hasard.
    public void Steady() => flickers = false;

    static float Breath
    {
        get
        {
            if (breathFrame == Time.frameCount) return breath;
            breathFrame = Time.frameCount;
            float half = BreathHalf;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Time.time, half) / half);
            Shader.SetGlobalFloat(NeonBreathId, t);
            return breath = Mathf.Lerp(1f, BreathPeak, t);
        }
    }

    void ShowLevel(float power)
    {
        float shown = level * Brightness.Factor * power * (breathes && !frantic ? Breath : 1f);
        lightSource.intensity = baseIntensity * shown;
        ChalkLight.Set(chalkSlot, shown);
    }

    bool frantic, blackout;
    int burstLeft;

    // V0.8.5 (14) : ampoule nue suspendue au plafond (Blockhaus, Bureaux L.I.V. et SYM). Quand elle grésille, le son Ampoule_Clignote
    // part de l'ampoule (spatialisé) et sa lumière se coupe sur chacun des pics de volume du son, puis elle reste allumée 3 à 10 s
    // (avant : coupures au hasard avec le son du néon). Chaque joueur voit et entend ses propres grésillements : aucun message réseau.
    const float BuzzCut = 0.45f, BuzzCalmMin = 3f, BuzzCalmMax = 10f, BuzzVolume = 0.55f, BuzzRange = 15f;
    // V0.8.5 : deux grésillements sur trois sont plus graves (son plus lent : les coupures suivent, étirées d'autant).
    const float BuzzLowChance = 2f / 3f, BuzzLowPitch = 0.8f;
    float buzzPitch = 1f;
    static float[] buzzEnvelope;
    static bool buzzLoaded;
    bool isBulb;
    float buzzStart = -1f;

    public void MakeBulb()
    {
        isBulb = true;
        timer = Random.Range(0.5f, BuzzCalmMax);
    }

    // Retourne false si le volume du son n'a pas été relevé (les coupures se font alors comme pour un néon).
    bool BulbBuzz()
    {
        if (!buzzLoaded)
        {
            buzzLoaded = true;
            buzzEnvelope = SoundBank.Envelope("ampoule_clignote");
        }
        float[] env = buzzEnvelope;
        if (env == null) return false;
        if (buzzStart >= 0f)
        {
            float t = (Time.time - buzzStart) * GameSounds.EnvelopeRate * buzzPitch;
            int i = Mathf.Max(0, (int)t);
            if (i >= env.Length)
            {
                buzzStart = -1f;
                timer = Random.Range(BuzzCalmMin, BuzzCalmMax);
                off = false;
                level = 1f;
                ShowBulb(true);
                return true;
            }
            float e = Mathf.Lerp(env[i], env[Mathf.Min(i + 1, env.Length - 1)], t - i);
            off = e >= BuzzCut;
            level = off ? 0.06f : Mathf.Lerp(1f, 0.55f, e / BuzzCut);
            ShowBulb(!off);
            return true;
        }
        timer -= Time.deltaTime;
        if (timer > 0f) return true;
        buzzStart = Time.time;
        buzzPitch = Random.value < BuzzLowChance ? BuzzLowPitch : 1f;
        GameAudio.Play3D("ampoule_clignote", transform.position, BuzzVolume, BuzzRange, 0f, buzzPitch);
        return true;
    }

    // Lumière Rouge : la lampe et son ampoule passent au rouge (et reviennent à leur couleur) quand sa zone change d'état.
    void UpdateRed()
    {
        if (IgnoreCurfew) return;
        if (zone < 0) zone = WorldBuilder.IsInHub(transform.position) ? 0 : WorldBuilder.ZoneAt(transform.position);
        bool want = zone > 0 && zone < 31 && (RedZoneMask & (1 << zone)) != 0;
        if (want == red) return;
        red = want;
        lightSource.color = red ? GameRules.RedLightColor : baseColor;
        if (bulb == null) return;
        if (!red)
        {
            TintBulb(null);
            return;
        }
        if (redBlock == null)
        {
            redBlock = new MaterialPropertyBlock();
            redBlock.SetColor(EmissionId, GameRules.RedLightColor * 2.2f);
            redBlock.SetColor(ColorId, GameRules.RedLightColor);
            redBlock.SetColor(BaseColorId, GameRules.RedLightColor);
        }
        TintBulb(redBlock);
    }

    // Près du Roi : des rafales imprévisibles de 1 à 5 coupures (extinctions franches ou simples baisses, de durées
    // variables), séparées par des moments allumés, plus ou moins longs, où la lumière tremble légèrement.
    void FranticFlicker()
    {
        timer -= Time.deltaTime;
        if (!off && burstLeft == 0) level = Mathf.Clamp(level + Random.Range(-0.04f, 0.04f), 0.75f, Surge ? 1.8f : 1.15f);
        if (timer > 0f) return;
        if (off)
        {
            // Rallumage, puis la coupure suivante de la rafale, ou une accalmie.
            off = false;
            level = Surge ? Random.Range(1.1f, 1.8f) : Random.Range(0.7f, 1.2f);
            timer = burstLeft > 0 ? Random.Range(0.04f, Surge ? 0.1f : 0.25f) : Surge ? Random.Range(0.03f, 0.1f) : CurfewWarning ? Random.Range(0.05f, 0.2f) : Random.Range(0.25f, 1.6f);
        }
        else
        {
            if (burstLeft == 0) burstLeft = Random.Range(1, 6);
            burstLeft--;
            off = true;
            level = Random.value < 0.35f ? Random.Range(0.15f, 0.45f) : Random.Range(0.01f, 0.06f);
            timer = Surge ? Random.Range(0.03f, 0.09f) : Random.Range(0.03f, 0.15f);
            if (Random.value < (Surge ? 0.04f : 0.1f)) GameAudio.Play3D("neon", transform.position, 0.25f, 14f, 0.2f);
        }
        ShowBulb(level > 0.2f);
    }

    void Update()
    {
        float power = IgnoreCurfew || Surge && Power < 1f && NearFrenzy ? 1f : Power;
        if (power <= 0f || Gate != null && !Gate())
        {
            lightSource.enabled = false;
            ShowBulb(false);
            blackout = true;
            ChalkLight.Set(chalkSlot, 0f);
            return;
        }
        if (blackout)
        {
            blackout = false;
            lightSource.enabled = !lightless;
            off = false;
            level = 1f;
            ShowBulb(true);
        }
        ShowLevel(power);
        UpdateRed();
        bool wasFrantic = frantic;
        frantic = CurfewWarning || Frenzy.Count > 0 && Frantic;
        // (Un néon qui grésille peut attendre 2,5 s sa prochaine coupure : l'avertissement commence tout de suite.)
        if ((CurfewWarning || Surge) && !wasFrantic) timer = 0f;
        if (frantic)
        {
            if (group == null) FranticFlicker();
            else if (LeadsGroup)
            {
                FranticFlicker();
                ShareFlicker(power);
            }
            return;
        }
        if (wasFrantic)
        {
            off = false;
            burstLeft = 0;
            level = 1f;
            timer = 0f;
            ShowBulb(true);
        }
        if (candle)
        {
            level = CandleLevel();
            float t = Time.time * 2.2f;
            lightSource.transform.localPosition = lightHome + new Vector3(Mathf.PerlinNoise(seed + 5f, t) - 0.5f, Mathf.PerlinNoise(seed + 9f, t) - 0.5f, Mathf.PerlinNoise(seed + 13f, t) - 0.5f) * 0.08f;
            return;
        }
        if (!flickers) return;
        if (isBulb && BulbBuzz()) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        off = !off && Random.value < 0.35f;
        timer = off ? Random.Range(0.03f, 0.18f) : Random.Range(0.05f, 2.5f);
        level = off ? 0.08f : Random.Range(0.75f, 1.05f);
        ShowBulb(!off);
        if (off) GameAudio.Play3D("neon", transform.position, 0.3f, 14f, 0.15f);
    }
}

// Note 06 du chapitre 16 (V0.7) : les portes qu'on peut ouvrir ont un encadrement noir. Note temporaire 01 : il est sur le
// même axe que la porte (dans son plan, au creux du passage), plus sur la face du mur. Cadre de 'band' de large, plaqué
// contre les côtés et le haut de l'ouverture, 'depth' d'épaisseur : les bords de la porte disparaissent dedans.
// Sans collision (il ne rétrécit pas le passage des personnages ni des entités).
// Repère : 'parent' ; 'origin' : pied de l'ouverture, dans le plan de la porte, Z perpendiculaire au mur.
public static class DoorFrame
{
    // 'topBand' : épaisseur de la bande du haut, si elle diffère de celle des côtés.
    public static void Inset(Transform parent, Vector3 origin, float halfWidth, float height, float band, float depth, float topBand = -1f)
    {
        if (topBand < 0f) topBand = band;
        Material black = GameArt.Lit("EncadrementPorte", new Color(0.015f, 0.015f, 0.015f), null, 0.15f);
        var holder = new GameObject("EncadrementNoir").transform;
        holder.SetParent(parent, false);
        holder.localPosition = origin;
        foreach (float s in new[] { -1f, 1f })
            Part(holder, new Vector3(s * (halfWidth - band * 0.5f), height * 0.5f, 0f), new Vector3(band, height, depth), black);
        Part(holder, new Vector3(0f, height - topBand * 0.5f, 0f), new Vector3(halfWidth * 2f - band * 2f, topBand, depth), black);
    }

    static void Part(Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameArt.Prim(PrimitiveType.Cube, parent, pos, size, mat);
        go.name = "Bande";
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}

// Unique porte du Hub : coulisse vers le haut une fois le Bouton Rouge enclenché.
public class HubDoor : MonoBehaviour
{
    Vector3 closedPos, openPos;
    bool open;
    // V0.8.6 : le visuel de la porte (support au bas de la porte, WorldBuilder.BuildHubDoor) se tasse vers le bas pour que son sommet ne
    // dépasse jamais 'topLimit' (repère du Hub : haut du mur du chapiteau) ; la partie tassée reste cachée dans le linteau.
    public const string PivotName = "VisuelPorte";
    Transform pivot;
    float height, topLimit = float.PositiveInfinity;

    public void Init(float lift, float doorHeight = 0f, float top = float.PositiveInfinity)
    {
        closedPos = transform.localPosition;
        openPos = closedPos + Vector3.up * lift;
        height = doorHeight;
        topLimit = top;
        pivot = transform.Find(PivotName);
    }

    // Visuel tassé si le haut de la porte passerait au-dessus de la limite.
    void FitBelowTop()
    {
        if (pivot == null || height <= 0f) return;
        float bottom = transform.localPosition.y - height * 0.5f;
        float visible = Mathf.Clamp(topLimit - bottom, 0.01f, height);
        pivot.localScale = new Vector3(1f, visible / height, 1f);
    }

    public void SetOpen(bool value, bool instant = false)
    {
        if (!instant && value != open) GameAudio.Play3D("door", transform.position, 1f, 35f, 0f);
        if (value != open) BeaconNetwork.SightChanged();
        // Montée : partie de là où elle est, au moment de l'appui (même image que le son BoutonRouge).
        if (value && !open && !instant)
        {
            riseFrom = transform.localPosition;
            riseStart = Time.unscaledTime;
        }
        open = value;
        if (instant) transform.localPosition = open ? openPos : closedPos;
        FitBelowTop();
    }

    // V0.8.4 : la porte finit de se lever en même temps que le son BoutonRouge, joué à l'appui sur le Bouton Rouge (elle se
    // referme toujours à 2 m/s). Sa hauteur suit le temps réel écoulé depuis l'appui, comme le son : une saccade ne la met pas
    // en retard (Time.deltaTime, plafonné, la ferait traîner derrière le son).
    const float CloseSpeed = 2f, FallbackRiseTime = 3.23f;
    static float riseTime = -1f;
    Vector3 riseFrom;
    float riseStart = float.NegativeInfinity;

    static float RiseTime()
    {
        if (riseTime < 0f)
        {
            var clip = SoundBank.Get("bouton_rouge");
            riseTime = clip != null && clip.length > 0.5f ? clip.length : FallbackRiseTime;
        }
        return riseTime;
    }

    void Update()
    {
        if (!open)
        {
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, closedPos, CloseSpeed * Time.deltaTime);
            FitBelowTop();
            return;
        }
        // Vitesse constante, de bas en haut en RiseTime secondes (partie à mi-hauteur, elle arrive d'autant plus tôt).
        float lift = Vector3.Distance(closedPos, openPos);
        float done = lift > 0.001f ? (riseFrom - closedPos).magnitude / lift : 1f;
        float k = Mathf.Clamp01(done + (Time.unscaledTime - riseStart) / RiseTime());
        transform.localPosition = Vector3.Lerp(closedPos, openPos, k);
        FitBelowTop();
    }
}

// Légère animation des objets ramassables.
public class Bobbing : MonoBehaviour
{
    Vector3 basePos;
    float phase;

    void Start()
    {
        basePos = transform.localPosition;
        phase = Random.value * 10f;
    }

    void Update()
    {
        float t = Time.time + phase;
        transform.localPosition = basePos + Vector3.up * (0.06f + Mathf.Sin(t * 2f) * 0.05f);
        transform.localRotation = Quaternion.Euler(0f, t * 40f, 0f);
    }
}

// Porte de la Neutral Room d'une zone, vers le Hub suivant (V0.7.11 ; avant : entre une zone impaire et la zone paire suivante). V0.6.1 : porte d'acier blindée de bunker (modèle Meshy
// "PorteBlindee"), sans voile bleu. Elle s'ouvre (elle s'enfonce dans le sol, un gyrophare orange tourne) quand les trois
// glyphes neutres de sa zone sont actionnés (V0.6.5).
public class ZoneDoor : MonoBehaviour
{
    const float CloseDuration = 4f;
    // GDD 20, Note 02 : l'ouverture dure autant que son son (Porte_Blindee).
    static float OpenDuration
    {
        get
        {
            var clip = SoundBank.Get("zone_door");
            return clip != null && clip.length > 0.1f ? clip.length : CloseDuration;
        }
    }
    // Profondeur de la porte (le modèle Meshy, très épais, est aplati pour tenir dans le mur).
    const float Depth = 0.7f;
    // Ouverture du cadre dans le modèle (part de sa hauteur, seuil compris, et de sa largeur), et son léger débord sur celle du mur.
    const float ModelOpeningHeight = 0.919f, ModelOpeningWidth = 0.782f, FrameLap = 0.02f;

    GameObject frame;
    BoxCollider blocker;
    Light warning;
    float height, openAmount;
    bool open;

    public bool IsOpen => open;
    public Collider Blocker => blocker;
    // V0.7.11 : refermée pour de bon (zones scellées, chapitre 9.2) une fois tout à fait remontée.
    public bool FullyClosed => !open && openAmount <= 0.001f;

    // Encadrement noir : largeur des bandes, et jeu laissé autour de la porte blindée quand il l'entoure tout entière (au plus
    // près : la porte ne traverse pas les bandes, sans laisser de noir visible autour d'elle).
    const float FrameBand = 0.18f, RecessClearance = 0.01f;
    // Largeur du corps du cadre du modèle, dans l'épaisseur du mur (part de sa largeur) : seul le seuil, posé au sol devant
    // et derrière le mur, est plus large.
    const float ModelBodyWidth = 0.9686f;
    // Encastrement du Tutoriel : la bande noire passe aussi derrière tout le cadre de la porte blindée, jusqu'à RecessMargin du
    // passage (plus mince que la porte, elle y reste cachée). Le modèle est creux : sans elle, on voyait la salle d'à côté de biais
    // entre l'encastrement et la porte, et à travers le cadre.
    const float RecessMargin = 0.03f;

    // Ouverture (largeur, hauteur) d'un encastrement noir qui borde toute la porte blindée (modèle compris) : elle s'y enfonce
    // sans traverser les bandes. Le mur doit être percé à cette taille.
    public static Vector2 RecessSize(float width, float height) => new Vector2(
        (width - FrameLap * 2f) / ModelOpeningWidth * ModelBodyWidth + RecessClearance * 2f,
        (height - FrameLap) / ModelOpeningHeight + RecessClearance);

    // 'recess' : encastrement noir autour de toute la porte (Tutoriel, mur percé à RecessSize), au lieu de l'encadrement au
    // creux du passage.
    public static ZoneDoor Create(Transform parent, Vector3 pos, Quaternion rot, float width, float height, bool recess = false)
    {
        var go = new GameObject("Porte_Zone");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        var door = go.AddComponent<ZoneDoor>();
        door.height = height;

        // L'avant du modèle Meshy (+Z) regarde la zone impaire. V0.4.6 : la porte est prise dans le mur qui délimite la
        // zone, à moitié dans chaque zone.
        // L'ouverture du cadre tombe sur celle du mur (avant, plus haute et plus large : le mur coupait le haut du battant).
        door.frame = GameArt.SpawnModel("PorteBlindee", go.transform, (height - FrameLap) / ModelOpeningHeight);
        if (door.frame != null)
        {
            Bounds b = GameArt.LocalBounds(door.frame.transform);
            door.frame.transform.localScale = new Vector3((width - FrameLap * 2f) / ModelOpeningWidth / Mathf.Max(0.01f, b.size.x), 1f, Depth / Mathf.Max(0.01f, b.size.z));
            b = GameArt.LocalBounds(door.frame.transform);
            door.frame.transform.localPosition += new Vector3(0f, 0f, -b.center.z);
        }
        else
        {
            door.frame = new GameObject("Cadre");
            door.frame.transform.SetParent(go.transform, false);
            Material steel = GameArt.Lit("PorteAcier", new Color(0.32f, 0.33f, 0.35f), GameArt.Noise("rust", 64, 0.55f, 0.35f, 23), 0.55f);
            foreach (float s in new[] { -1f, 1f })
                GameArt.Prim(PrimitiveType.Cube, door.frame.transform, new Vector3(s * (width * 0.5f + 0.25f), height * 0.5f + 0.1f, 0f), new Vector3(0.5f, height + 0.2f, Depth), steel);
            GameArt.Prim(PrimitiveType.Cube, door.frame.transform, new Vector3(0f, height + 0.35f, 0f), new Vector3(width + 1f, 0.5f, Depth), steel);
            GameArt.Prim(PrimitiveType.Cube, door.frame.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, Depth * 0.6f), steel);
        }

        // Note 06 (V0.7) : encadrement noir au creux de l'ouverture, dans le plan de la porte (au milieu du mur). Caché par la
        // porte blindée fermée, il borde le passage une fois qu'elle s'est enfoncée dans le sol.
        Vector2 hole = recess ? RecessSize(width, height) : new Vector2(width, height);
        if (recess)
            DoorFrame.Inset(go.transform, Vector3.zero, hole.x * 0.5f, hole.y, (hole.x - width) * 0.5f - RecessMargin, WorldBuilder.Wall * 0.6f,
                hole.y - height - RecessMargin);
        else DoorFrame.Inset(go.transform, Vector3.zero, hole.x * 0.5f, hole.y, FrameBand, WorldBuilder.Wall * 0.6f);

        // Gyrophare orange au-dessus de la porte, allumé pendant l'ouverture.
        door.warning = new GameObject("Gyrophare").AddComponent<Light>();
        door.warning.transform.SetParent(go.transform, false);
        door.warning.transform.localPosition = new Vector3(0f, height + 0.9f, Depth * 0.5f + 0.4f);
        door.warning.type = LightType.Spot;
        door.warning.color = new Color(1f, 0.55f, 0.1f);
        door.warning.range = 12f;
        door.warning.spotAngle = 70f;
        door.warning.intensity = 3f;
        door.warning.shadows = LightShadows.None;
        door.warning.enabled = false;

        door.blocker = go.AddComponent<BoxCollider>();
        door.blocker.center = new Vector3(0f, height * 0.5f, 0f);
        door.blocker.size = new Vector3(recess ? hole.x : width + 0.2f, height, 0.6f);
        // Encastrement du Tutoriel : ses bandes sont solides (porte ouverte, on ne passe que par le passage, pas à travers le noir).
        if (recess)
        {
            var edges = new GameObject("BordsEncastrement");
            edges.transform.SetParent(go.transform, false);
            float inner = width * 0.5f + RecessMargin, side = hole.x * 0.5f - inner, top = height + RecessMargin;
            foreach (float s in new[] { -1f, 1f })
            {
                var c = edges.AddComponent<BoxCollider>();
                c.center = new Vector3(s * (inner + side * 0.5f), hole.y * 0.5f, 0f);
                c.size = new Vector3(side, hole.y, WorldBuilder.Wall);
            }
            var lintel = edges.AddComponent<BoxCollider>();
            lintel.center = new Vector3(0f, (top + hole.y) * 0.5f, 0f);
            lintel.size = new Vector3(inner * 2f, hole.y - top, WorldBuilder.Wall);
        }
        return door;
    }

    public void SetOpen(bool value, bool instant)
    {
        if (value && !open && !instant) GameAudio.Play3D("zone_door", transform.position + Vector3.up * 2f, 1f, 60f, 0f);
        if (value != open) BeaconNetwork.SightChanged();
        open = value;
        if (instant) Apply(open ? 1f : 0f);
        else FitBlocker(Sink(openAmount));
    }

    void Update()
    {
        float goal = open ? 1f : 0f;
        if (Mathf.Approximately(openAmount, goal)) return;
        Apply(Mathf.MoveTowards(openAmount, goal, Time.deltaTime / (open ? OpenDuration : CloseDuration)));
    }

    static float Sink(float amount) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((amount - 0.15f) / 0.85f));

    // La collision suit la porte qui s'enfonce : on ne la traverse pas, le passage se libère quand elle a disparu dans le sol.
    // Dès qu'elle se referme, en revanche, tout le passage est bloqué (personne ne se retrouve pris dans la porte qui remonte).
    void FitBlocker(float sink)
    {
        float top = open ? Mathf.Min(height, (height - FrameLap) / ModelOpeningHeight - sink * (height + 1.2f)) : height;
        bool blocks = top > 0.05f;
        if (blocks)
        {
            blocker.center = new Vector3(0f, top * 0.5f, 0f);
            blocker.size = new Vector3(blocker.size.x, top, blocker.size.z);
        }
        if (blocker.enabled == blocks) return;
        blocker.enabled = blocks;
        // Les Balises se voient à travers le passage enfin libre.
        BeaconNetwork.SightChanged();
    }

    void Apply(float amount)
    {
        openAmount = amount;
        // Les verrous sautent, puis la porte s'enfonce lourdement dans le sol.
        float sink = Sink(amount);
        FitBlocker(sink);
        frame.transform.localPosition = new Vector3(frame.transform.localPosition.x, -sink * (height + 1.2f), frame.transform.localPosition.z);
        frame.SetActive(amount < 0.999f);
        warning.enabled = amount > 0.001f && amount < 0.999f;
        if (warning.enabled) warning.transform.localRotation = Quaternion.Euler(35f, Time.time * 360f, 0f);
    }
}
