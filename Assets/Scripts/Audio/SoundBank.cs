using System.Collections.Generic;
using UnityEngine;

// Effets sonores et ambiances synthétisés au lancement (aucun fichier audio) : oscillateurs, bruit, filtres
// et enveloppes. Rendu volontairement rétro et un peu sale, dans l'esprit horreur low-poly du jeu.
public static class SoundBank
{
    const int Rate = 22050;
    const float TwoPi = Mathf.PI * 2f;

    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static readonly string[] All =
    {
        "button", "door", "tick", "tock", "fanfare", "gameover", "laser_on", "laser_hum", "laser_hit",
        "hurt", "death", "revive", "duck", "pop", "skin", "eat", "key", "beep", "error", "register", "sell_bell",
        "hub_music", "maze_drone", "neon", "blink", "step_tile", "step_dirt",
        "generator_off", "postit", "orb_on", "orb_break", "zone_door",
        "dame_scream", "dame_attack", "jack_open", "jack_bells", "jack_growl", "jack_hit",
        "tour_step", "tour_breath", "tour_charge", "tour_channel", "tour_impact", "tour_alert", "pion_cry", "cloche_ring",
        "spider_hiss", "spider_attack", "teleport", "teleport_charge", "heartbeat", "heart_thump",
        "fou_bells", "fou_alert", "fou_attack", "fou_dance", "fou_poof", "roi_laugh", "roi_chain", "roi_break", "roi_slash", "roi_clink",
        "dig", "dame_step", "cannon_fire", "cannon_impact",
        // V0.4.7 : objets uniques, cri de souffrance de La Reine, Le Cavalier, Le Réveil.
        "tv_static", "tinnitus", "spring", "bell_deco", "dame_wail", "cavalier_gallop", "cavalier_alert", "cavalier_terror",
        "cavalier_strike", "cavalier_stomp", "reveil_alarm", "reveil_boom",
        // V0.6 : glyphes (alertes terrifiantes, moins de 2 secondes) et La Tête de Cloche.
        "glyph_sit", "glyph_kennel", "glyph_bark", "tete_bell", "tete_kill", "tete_vue",
        // Musique disco d'une Boule de Disco posée (V0.7.2 : plus d'Arcades).
        "disco_music",
        // Sons enregistrés seulement (GDD 12), sans équivalent synthétisé.
        "dame_kill", "tour_kill", "fou_kill", "roi_flash", "roi_kill",
        "doom",
        // V0.6.7 : fin de l'écran de chargement.
        "zipper",
        "slide_rub",
        // V0.6.11 : recharge du Téléporteur Inversé terminée, apparition des Cauchemars de la manche (enregistrés seulement).
        "teleporter_ready", "round_spawn",
        // V0.6.14 (chapitre 15.3) : étincelles du cadavre de Tête de Cloche, porte du laboratoire secret.
        "spark", "lab_door",
        // V0.7.2 (GDD 12) : statue de Pavlov approchée, première entrée dans le labyrinthe, première entrée dans la
        // Zone 2 (V0.7.5) (enregistrés seulement).
        "ambience_statue", "ambience_entrance", "ambience_opening",
        // V0.7.11 : Métronome, musique douce des Lunettes PEACE (oiseaux), onde de choc du Mégaphone, porte poussée des
        // Blockhaus.
        "metronome", "peace_music", "shockwave", "door_push",
        // V0.7.19 (11.4) : goutte d'eau d'une fuite qui tombe dans sa flaque, eau qui jaillit d'un pommeau de douche (boucle).
        "ploc", "shower",
        // V0.7.23 (GDD 12) : Jeton Noir qui casse, se déplace, blesse (enregistrés seulement).
        "jeton_break", "jeton_move", "jeton_hit",
        // V0.7.24 (17.4) : enregistrement de la Cassette lu par une Télévision (français, ou anglais pour les autres langues).
        "cassette_fr", "cassette_en",
        // V0.7.25 : sonnerie du téléphone piégé (EE5), tic-tac du pendule des horloges du Blockhaus.
        "phone_ring", "pendulum",
        // V0.7.26 (14) : explosion d'un Réveil ou d'un téléphone piégé, casier ouvert, porte fermée du Blockhaus ouverte ou porte
        // L.I.V. poussée (enregistrés seulement).
        "explosion", "locker_open", "door_open",
        // V0.7.28 (14, Chaine_Brise) : chaîne du Roi qui se brise, maillons qui tombent (enregistré seulement).
        "roi_chain_break",
        // V0.7.29 (14) : tir du Pion Nerveux (Shotgun), fusil sorti ou rangé, plus grave (Sortir_Gun) (enregistrés seulement).
        "shotgun", "gun_draw",
        // V0.7.30 (14) : Pion Roi des Canards sur son canard à roulettes (boucle), canard volé (enregistrés seulement).
        "pion_roll", "pion_rally",
        // V0.7.32 (14) : Cloches Améliorées (enregistrés seulement).
        "cloche_wing", "cloche_spring", "cloche_combat", "cloche_punch",
        // V0.7.33 (14) : portrait de Pavlov qui touche le sol, Sacoche utilisée (enregistrés seulement).
        "simple_hit", "sacoche",
        // V0.7.34 : Peluche Singe du Bureau L.I.V. ramassée (enregistré seulement).
        "verre_brise",
        // V0.8.2 (14) : boulon retiré (ou barre de fer, plus grave), boîtier d'ascenseur désactivé, téléportation d'un ascenseur à
        // l'autre (enregistrés seulement).
        "boulon", "ascenseur_off", "ascenseur_on",
        // V0.8.3 (14) : Intro (début du chargement), Baba_Tuer (enregistrés seulement).
        "intro", "baba_tuer",
        // V0.8.4 : appui sur un Bouton Rouge (enregistré seulement).
        "bouton_rouge",
        // V0.8.5 (14) : flèches du tableau de bord de la Control Room (enregistré seulement).
        "simple_bouton",
        // V0.8.5 (14) : ampoule suspendue qui grésille (enregistré seulement ; son volume règle les coupures de la lumière).
        "ampoule_clignote",
        // V0.8.6 (14) : musique du Vestiaire, des ascenseurs, du Bureau L.I.V. et du Bureau SYM (enregistrée seulement).
        "ambiance_secret",
        // V0.8.6 (14) : dégâts de chute (enregistré seulement). Le son Creuser remplace le "dig" synthétisé (GameSetup).
        "chute",
        // V0.8.8 (14) : mort lointaine d'un autre joueur, Canon arrivé contre une surface, entrée dans le Canon (enregistrés
        // seulement). Canon_Tir remplace le "cannon_fire" synthétisé (GameSetup).
        "chien_mort_lointain", "cannon_arrive", "cannon_charge",
        // V0.9.2 (14) : dégâts de faim ou de sérénité à zéro, coup mortel de Rasput (enregistrés seulement).
        "degat_etat", "rasput_tuer",
        // Monstres V1 : cou de La Reine qui craque quand sa tête fait un tour complet (synthétisé).
        "reine_crack",
    };

    // Volume du son enregistré 'name' (GameSounds.EnvelopeRate fois par seconde, de 0 à 1), ou null s'il n'a pas été relevé.
    public static float[] Envelope(string name)
    {
        if (recorded == null) recorded = Resources.Load<GameSounds>("GameSounds");
        return recorded != null ? recorded.FindEnvelope(name) : null;
    }

    // Synthèse des sons étalée sur les premières images : le jeu ne se fige pas au lancement. Un son demandé avant son tour est
    // simplement préparé à ce moment-là.
    const long PreloadBudgetMs = 6;

    public static System.Collections.IEnumerator Preload()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (string name in All)
        {
            Get(name);
            if (watch.ElapsedMilliseconds < PreloadBudgetMs) continue;
            yield return null;
            watch.Restart();
        }
    }

    static GameSounds recorded;

    public static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out var clip) && clip != null) return clip;
        // Un son enregistré (Assets/Sounds) remplace le son synthétisé de même clé.
        if (recorded == null) recorded = Resources.Load<GameSounds>("GameSounds");
        clip = recorded != null ? recorded.Find(name) : null;
        if (clip != null) return clips[name] = clip;
        float[] data = Build(name, new System.Random(name.GetHashCode()));
        if (data == null) return null;
        Normalize(data, 0.9f);
        clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clips[name] = clip;
    }

    static float[] Build(string name, System.Random rnd)
    {
        switch (name)
        {
            case "button": return Button();
            case "door": return Door(rnd);
            case "tick": return Click(rnd, 3200f, 1800f, 0.06f);
            case "metronome": return Click(rnd, 2400f, 1250f, 0.05f);
            case "peace_music": return PeaceMusic(rnd);
            case "shockwave": return Shockwave(rnd);
            case "door_push": return DoorPush(rnd);
            case "tock": return Click(rnd, 1400f, 900f, 0.08f);
            case "fanfare": return Fanfare(rnd);
            case "gameover": return GameOver();
            case "doom": return Doom(rnd);
            case "laser_on": return LaserOn(rnd);
            case "laser_hum": return LaserHum(rnd);
            case "laser_hit": return LaserHit(rnd);
            case "hurt": return Hurt(rnd);
            case "death": return Death(rnd);
            case "revive": return Revive();
            case "duck": return Duck(rnd);
            case "pop": return Pop();
            case "ploc": return Ploc(rnd);
            case "shower": return Shower(rnd);
            case "skin": return Skin(rnd);
            case "roi_clink": return RoiClink(rnd);
            case "eat": return Eat(rnd);
            case "key": return Click(rnd, 2600f, 1200f, 0.045f);
            case "beep": return Beep(880f, 0.12f);
            case "spark": return Spark(rnd);
            case "reine_crack": return ReineCrack(rnd);
            case "lab_door": return LabDoor(rnd);
            case "error": return ErrorBeep();
            case "register": return Register(rnd);
            case "sell_bell": return SellBell(rnd);
            case "hub_music": return HubMusic(rnd);
            case "maze_drone": return MazeDrone(rnd);
            case "neon": return Neon(rnd);
            case "blink": return Blink(rnd);
            case "step_tile": return StepTile(rnd);
            case "step_dirt": return StepDirt(rnd);
            case "dig": return Dig(rnd);
            case "dame_step": return DameStep(rnd);
            case "cannon_fire": return CannonFire(rnd);
            case "cannon_impact": return CannonImpact(rnd);
            case "generator_off": return GeneratorOff(rnd);
            case "postit": return PostIt(rnd);
            case "orb_on": return OrbOn(rnd);
            case "orb_break": return OrbBreak(rnd);
            case "zone_door": return ZoneDoor(rnd);
            case "dame_scream": return DameScream(rnd);
            case "dame_attack": return DameAttack(rnd);
            case "jack_open": return JackOpen(rnd);
            case "jack_bells": return JackBells(rnd);
            case "jack_growl": return JackGrowl(rnd);
            case "jack_hit": return JackHit(rnd);
            case "tour_step": return TourStep(rnd);
            case "tour_breath": return TourBreath(rnd);
            case "tour_charge": return TourCharge(rnd);
            // Repli si Tour_Canalisation manque : la montée en charge synthétisée.
            case "tour_channel": return TourCharge(rnd);
            case "tour_impact": return TourImpact(rnd);
            case "tour_alert": return TourAlert();
            case "pion_cry": return PionCry(rnd);
            case "cloche_ring": return ClocheRing(rnd);
            case "spider_hiss": return SpiderHiss(rnd);
            case "spider_attack": return SpiderAttack(rnd);
            case "teleport": return Teleport(rnd);
            case "teleport_charge": return TeleportCharge(rnd);
            case "heartbeat": return Heartbeat();
            case "heart_thump": return HeartThump();
            case "fou_bells": return FouBells(rnd);
            case "fou_alert": return FouAlert(rnd);
            case "fou_attack": return FouAttack(rnd);
            case "fou_dance": return FouDance(rnd);
            case "roi_laugh": return RoiLaugh(rnd);
            case "roi_chain": return RoiChain(rnd);
            case "roi_break": return RoiBreak(rnd);
            case "roi_slash": return RoiSlash(rnd);
            case "tv_static": return TvStatic(rnd);
            case "zipper": return Zipper(rnd);
            case "slide_rub": return SlideRub(rnd);
            case "fou_poof": return FouPoof(rnd);
            case "tinnitus": return Tinnitus();
            case "spring": return Spring(rnd);
            case "bell_deco": return BellDeco(rnd);
            case "dame_wail": return DameWail(rnd);
            case "cavalier_gallop": return CavalierGallop(rnd);
            case "cavalier_alert": return CavalierCry(rnd, false);
            case "cavalier_terror": return CavalierCry(rnd, true);
            case "cavalier_strike": return CavalierStrike(rnd);
            case "cavalier_stomp": return CavalierStomp(rnd);
            case "reveil_alarm": return ReveilAlarm(rnd);
            case "reveil_boom": return ReveilBoom(rnd);
            case "glyph_sit": return GlyphAlert(rnd, 0);
            case "glyph_kennel": return GlyphAlert(rnd, 1);
            case "glyph_bark": return GlyphAlert(rnd, 2);
            case "tete_bell": return TeteBell(rnd);
            case "disco_music": return DiscoMusic(rnd);
        }
        return null;
    }

    // ---------- Boule de Disco ----------

    // Musique disco d'une boule à facettes : grosse caisse à chaque temps, charleston ouvert entre les temps, basse en octaves
    // et accords plaqués, 4 mesures en boucle.
    static float[] DiscoMusic(System.Random rnd)
    {
        const float beat = 60f / 118f;
        float loop = beat * 16f;
        var d = Buffer(loop);
        int[] roots = { 45, 45, 50, 52 };
        int[][] chords = { new[] { 69, 72, 76 }, new[] { 69, 72, 76 }, new[] { 69, 74, 77 }, new[] { 68, 71, 76 } };
        void Add(int start, int n, System.Func<float, float> f)
        {
            for (int i = 0; i < n; i++) d[(start + i) % d.Length] += f((float)i / Rate);
        }
        for (int b = 0; b < 16; b++)
        {
            int at = Mathf.RoundToInt(b * beat * Rate);
            // Grosse caisse : sinus dont la hauteur chute.
            Add(at, Mathf.RoundToInt(0.3f * Rate), t => Sine(50f * t + 90f * (1f - Mathf.Exp(-t / 0.03f)) * 0.03f) * AD(t, 0.002f, 0.12f) * 0.9f);
            // Charleston ouvert, entre les temps.
            int off = Mathf.RoundToInt((b + 0.5f) * beat * Rate);
            float prev = 0f;
            Add(off, Mathf.RoundToInt(0.18f * Rate), t =>
            {
                float n = Noise(rnd);
                float h = n - prev;
                prev = n;
                return h * AD(t, 0.001f, 0.06f) * 0.18f;
            });
            int bar = b / 4;
            // Basse en octaves sur chaque demi-temps.
            for (int half = 0; half < 2; half++)
            {
                float f = Midi(roots[bar] - 12 + (half == 1 ? 12 : 0));
                Add(at + Mathf.RoundToInt(half * beat * 0.5f * Rate), Mathf.RoundToInt(beat * 0.45f * Rate),
                    t => (Saw(f * t) * 0.5f + Sine(f * t)) * ASR(t, 0.004f, 0.05f, beat * 0.45f) * 0.32f);
            }
            // Accords plaqués sur les contretemps.
            foreach (int c in chords[bar])
            {
                float f = Midi(c);
                Add(off, Mathf.RoundToInt(beat * 0.3f * Rate), t => Saw(f * t) * ASR(t, 0.005f, 0.08f, beat * 0.3f) * 0.07f);
            }
        }
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++) d[i] = lp.Process(d[i], 5000f);
        return d;
    }

    // ---------- V0.7.11 ----------

    // Lunettes PEACE (7.15) : musique douce et joyeuse (arpèges de boîte à musique sur des accords majeurs), avec de petits
    // gazouillis d'oiseaux ; 8 mesures en boucle.
    static float[] PeaceMusic(System.Random rnd)
    {
        const float beat = 60f / 84f;
        float loop = beat * 32f;
        var d = Buffer(loop);
        int[][] chords = { new[] { 60, 64, 67, 72 }, new[] { 65, 69, 72, 77 }, new[] { 67, 71, 74, 79 }, new[] { 60, 64, 67, 72 },
                           new[] { 57, 60, 64, 69 }, new[] { 65, 69, 72, 77 }, new[] { 67, 71, 74, 79 }, new[] { 60, 64, 67, 72 } };
        void Add(int start, int n, System.Func<float, float> f)
        {
            for (int i = 0; i < n; i++) d[(start + i) % d.Length] += f((float)i / Rate);
        }
        for (int bar = 0; bar < 8; bar++)
            for (int k = 0; k < 8; k++)
            {
                int note = chords[bar][k % 4] + (k >= 4 ? 12 : 0);
                float f = Midi(note);
                int at = Mathf.RoundToInt((bar * 4 + k * 0.5f) * beat * Rate);
                Add(at, Mathf.RoundToInt(1.2f * Rate), t => (Sine(f * t) + 0.3f * Sine(2f * f * t)) * AD(t, 0.004f, 0.5f) * 0.22f);
                if (k == 0)
                {
                    float bass = Midi(chords[bar][0] - 24);
                    Add(at, Mathf.RoundToInt(beat * 3.8f * Rate), t => Sine(bass * t) * AD(t, 0.02f, 1.4f) * 0.25f);
                }
            }
        // Gazouillis : petits glissandos aigus, par deux ou trois.
        for (int c = 0; c < 10; c++)
        {
            int at = (int)(rnd.NextDouble() * d.Length);
            int chirps = 2 + rnd.Next(2);
            float baseF = 2600f + (float)rnd.NextDouble() * 1400f;
            for (int k = 0; k < chirps; k++)
            {
                float phase = 0f;
                Add(at + Mathf.RoundToInt(k * 0.13f * Rate), Mathf.RoundToInt(0.09f * Rate), t =>
                {
                    phase += (baseF + 1800f * t / 0.09f) / Rate;
                    return Sine(phase) * Mathf.Sin(Mathf.PI * t / 0.09f) * 0.12f;
                });
            }
        }
        return d;
    }

    // Mégaphone (7.11) : souffle grave qui part vers l'avant.
    static float[] Shockwave(System.Random rnd)
    {
        var d = Buffer(0.7f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = (lp.Process(Noise(rnd), 400f + 1400f * Mathf.Exp(-t / 0.1f)) * 1.4f + Sine((70f - 30f * t) * t) * 0.6f) * AD(t, 0.01f, 0.22f);
        }
        return d;
    }

    // Porte poussée (Blockhaus) : gonds qui grincent.
    static float[] DoorPush(System.Random rnd)
    {
        var d = Buffer(1.1f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 260f + 160f * Mathf.Sin(t * 5f) + 40f * Mathf.Sin(t * 37f);
            d[i] = lp.Process(Saw(f * t) * 0.35f + Noise(rnd) * 0.05f, 2200f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.1f));
        }
        return d;
    }

    // ---------- Outils ----------

    static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];
    static float Noise(System.Random rnd) => (float)rnd.NextDouble() * 2f - 1f;
    static float Square(float phase) => Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;
    static float Saw(float phase) => Mathf.Repeat(phase, 1f) * 2f - 1f;
    static float Sine(float phase) => Mathf.Sin(phase * TwoPi);
    static float Decay(float t, float time) => Mathf.Exp(-t / time);
    // Attaque linéaire puis décroissance exponentielle.
    static float AD(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);
    // Montée, palier puis relâchement sur une durée totale.
    static float ASR(float t, float attack, float release, float length) =>
        t < 0f || t > length ? 0f : Mathf.Min(1f, t / attack) * Mathf.Clamp01((length - t) / release);
    static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

    class LowPass
    {
        float y;
        public float Process(float x, float cutoff)
        {
            y += (1f - Mathf.Exp(-TwoPi * cutoff / Rate)) * (x - y);
            return y;
        }
    }

    // Filtre à variables d'état (passe-bande résonant, 'damping' petit = très résonant).
    class BandPass
    {
        float low, band;
        public float Process(float x, float cutoff, float damping)
        {
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, Rate * 0.2f) / Rate);
            low += f * band;
            float high = x - low - damping * band;
            band += f * high;
            return band;
        }
    }

    static void Normalize(float[] data, float peak)
    {
        float max = 0f;
        foreach (float s in data) max = Mathf.Max(max, Mathf.Abs(s));
        if (max < 1e-5f) return;
        float k = peak / max;
        for (int i = 0; i < data.Length; i++) data[i] *= k;
    }

    // Boucle sans couture : la fin du tampon (plus long que 'loopSeconds') est fondue dans le début.
    static float[] MakeLoop(float[] longer, float loopSeconds, float fadeSeconds)
    {
        int length = Mathf.RoundToInt(loopSeconds * Rate), fade = Mathf.RoundToInt(fadeSeconds * Rate);
        var loop = new float[length];
        for (int i = 0; i < length; i++)
        {
            float s = longer[i];
            if (i < fade && length + i < longer.Length)
            {
                float k = (float)i / fade;
                s = s * k + longer[length + i] * (1f - k);
            }
            loop[i] = s;
        }
        return loop;
    }

    // ---------- Hub et manches ----------

    // Gros buzzer de cirque.
    static float[] Button()
    {
        var d = Buffer(0.75f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = Square(98f * t) * 0.5f + Square(103.5f * t) * 0.4f + Saw(196.5f * t) * 0.2f;
            d[i] = lp.Process(s, 2400f) * ASR(t, 0.01f, 0.15f, 0.72f);
        }
        return d;
    }

    // Porte métallique qui grince en montant, puis s'arrête dans un choc sourd.
    static float[] Door(System.Random rnd)
    {
        var d = Buffer(1.7f);
        var creak = new BandPass();
        var grind = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float rate = 32f + 14f * Mathf.Sin(TwoPi * 0.7f * t) + Noise(rnd) * 6f;
            phase += rate / Rate;
            float impulse = 0f;
            if (phase >= 1f) { phase -= 1f; impulse = 1f; }
            float s = creak.Process(impulse, 820f + 220f * Mathf.Sin(TwoPi * 0.45f * t), 0.04f) * 0.9f;
            s += grind.Process(Noise(rnd), 480f, 0.6f) * 0.25f;
            s += Sine(46f * t) * 0.25f;
            s *= ASR(t, 0.05f, 0.25f, 1.38f);
            if (t > 1.36f)
            {
                float k = t - 1.36f;
                s += Sine((72f - 30f * k) * k) * Decay(k, 0.12f) * 0.9f;
            }
            d[i] = s;
        }
        return d;
    }

    // Tic-tac, touche de clavier : petit clic résonant.
    static float[] Click(System.Random rnd, float noiseFreq, float toneFreq, float length)
    {
        var d = Buffer(length);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = bp.Process(Noise(rnd), noiseFreq, 0.3f) * Decay(t, 0.006f) + Sine(toneFreq * t) * Decay(t, 0.012f) * 0.6f;
        }
        return d;
    }

    // Fanfare de cirque désaccordée (quota validé).
    static float[] Fanfare(System.Random rnd)
    {
        var d = Buffer(2.5f);
        (int note, float start, float length)[] melody =
        {
            (67, 0f, 0.15f), (72, 0.16f, 0.15f), (76, 0.32f, 0.15f), (79, 0.48f, 0.5f),
            (76, 1.0f, 0.15f), (79, 1.16f, 1f),
        };
        foreach (var (note, start, length) in melody)
        {
            float detune = 1f + Noise(rnd) * 0.025f;
            float f = Midi(note) * detune;
            var lp = new LowPass();
            int i0 = Mathf.RoundToInt(start * Rate), n = Mathf.RoundToInt((length + 0.1f) * Rate);
            for (int i = 0; i < n && i0 + i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float vib = 1f + 0.008f * Mathf.Sin(TwoPi * 6f * t);
                float s = Saw(f * vib * t) + Saw(f * 1.012f * vib * t) * 0.7f + Square(f * 0.5f * t) * 0.3f;
                d[i0 + i] += lp.Process(s, 3000f) * ASR(t, 0.01f, 0.08f, length + 0.1f) * 0.5f;
            }
        }
        // Coup de cymbale sur la note tenue.
        var hp = new LowPass();
        int c0 = Mathf.RoundToInt(0.48f * Rate);
        for (int i = c0; i < d.Length; i++)
        {
            float t = (float)(i - c0) / Rate;
            float x = Noise(rnd);
            d[i] += (x - hp.Process(x, 5000f)) * Decay(t, 0.35f) * 0.35f;
        }
        return d;
    }

    // Accord grave et dissonant qui s'effondre (game over).
    static float[] GameOver()
    {
        var d = Buffer(3.4f);
        float[] voices = { 110f, 116.5f, 164.8f, 55f };
        var lp = new LowPass();
        float[] phases = new float[voices.Length];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float glide = Mathf.Lerp(1f, 0.72f, Mathf.SmoothStep(0f, 1f, t / 3.2f));
            float s = 0f;
            for (int v = 0; v < voices.Length; v++)
            {
                phases[v] += voices[v] * glide / Rate;
                s += Saw(phases[v]) * (v == 3 ? 0.6f : 0.4f);
            }
            s *= 0.75f + 0.25f * Mathf.Sin(TwoPi * 5f * t);
            s = lp.Process(s, Mathf.Lerp(1400f, 250f, t / 3.4f)) * ASR(t, 0.05f, 1.2f, 3.4f);
            s += Sine(55f * t - 8f * t * t) * Decay(t, 0.7f) * 0.7f;
            d[i] = s;
        }
        return d;
    }

    // Tous les joueurs sont morts : coup sourd, énorme cloche funèbre qui résonne longtemps dans une nef,
    // et chœur grave qui monte puis s'éteint.
    static float[] Doom(System.Random rnd)
    {
        const float len = 8f, f = 55f;
        var d = Buffer(len);
        (float ratio, float amp, float decay)[] partials =
        {
            (0.5f, 0.6f, 5f), (1f, 0.9f, 3.8f), (1.19f, 0.7f, 2.6f), (1.5f, 0.4f, 2f),
            (2f, 0.45f, 1.6f), (2.52f, 0.3f, 1.1f), (3.01f, 0.2f, 0.8f), (4.1f, 0.12f, 0.5f),
        };
        float[] choir = { 82.4f, 110f, 110.7f, 130.8f, 164.8f };
        float[] phases = new float[choir.Length];
        var lp = new LowPass();
        var choirLp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = 0f;
            foreach (var (ratio, amp, decay) in partials)
                s += Sine(f * ratio * t * (1f + 0.001f * Mathf.Sin(TwoPi * 1.3f * t))) * amp * Decay(t, decay);
            // Choc du battant et grondement qui plonge.
            s += lp.Process(Noise(rnd), 900f) * Decay(t, 0.05f) * 2f;
            s += Sine(40f * t - 5f * t * t) * Decay(t, 0.9f) * 0.9f;
            float c = 0f;
            for (int v = 0; v < choir.Length; v++)
            {
                phases[v] += choir[v] * (1f + 0.004f * Mathf.Sin(TwoPi * (0.2f + v * 0.07f) * t)) / Rate;
                c += Saw(phases[v]);
            }
            c = choirLp.Process(c, 600f) * 0.12f * ASR(t - 0.6f, 2.5f, 3.5f, len - 0.8f);
            d[i] = (s + c) * Mathf.Clamp01((len - t) / 1.2f);
        }
        // Échos tardifs de la nef.
        var dry = (float[])d.Clone();
        (float delay, float gain)[] taps = { (0.11f, 0.35f), (0.23f, 0.25f), (0.37f, 0.15f) };
        foreach (var (delay, gain) in taps)
        {
            int offset = Mathf.RoundToInt(delay * Rate);
            for (int i = offset; i < d.Length; i++) d[i] += dry[i - offset] * gain;
        }
        return d;
    }

    // ---------- Pièges, dégâts, mort ----------

    static float[] LaserOn(System.Random rnd)
    {
        var d = Buffer(0.32f);
        float phase = 0f;
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 300f * Mathf.Pow(7f, Mathf.Min(1f, t / 0.18f));
            phase += f / Rate;
            float s = Square(phase) * 0.4f + Sine(phase) * 0.4f + bp.Process(Noise(rnd), 4000f, 0.5f) * 0.4f;
            d[i] = s * AD(t, 0.005f, 0.09f);
        }
        return d;
    }

    // Bourdonnement électrique du faisceau (boucle d'une seconde).
    static float[] LaserHum(System.Random rnd)
    {
        var d = Buffer(1f);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = Saw(100f * t) * 0.35f + Sine(200f * t) * 0.3f + Square(300f * t) * 0.08f;
            s *= 0.8f + 0.2f * Mathf.Sin(TwoPi * 4f * t);
            float crackle = rnd.NextDouble() < 0.0015 ? Noise(rnd) * 3f : 0f;
            s += bp.Process(crackle, 4200f, 0.2f) * 0.5f;
            d[i] = s;
        }
        return d;
    }

    // Grésillement quand le faisceau traverse le personnage.
    static float[] LaserHit(System.Random rnd)
    {
        var d = Buffer(0.45f);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float ripple = 0.6f + 0.4f * Square(38f * t);
            float s = bp.Process(Noise(rnd), 3000f, 0.4f) * 0.8f + Square(60f * t) * 0.35f;
            d[i] = s * ripple * AD(t, 0.004f, 0.12f);
        }
        return d;
    }

    // Impact sourd des dégâts.
    static float[] Hurt(System.Random rnd)
    {
        var d = Buffer(0.4f);
        var lp = new LowPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            phase += Mathf.Lerp(150f, 45f, Mathf.Min(1f, t / 0.2f)) / Rate;
            d[i] = Sine(phase) * AD(t, 0.003f, 0.12f) + lp.Process(Noise(rnd), 900f) * Decay(t, 0.015f) * 1.5f;
        }
        return d;
    }

    // Râle (voyelle qui glisse vers le grave) puis chute.
    static float[] Death(System.Random rnd)
    {
        var d = Buffer(1.5f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float k = Mathf.Min(1f, t / 1.1f);
            float pitch = 170f * Mathf.Pow(80f / 170f, k) * (1f + 0.03f * Mathf.Sin(TwoPi * 7f * t)) * (1f + Noise(rnd) * 0.01f);
            phase += pitch / Rate;
            float source = Saw(phase) + Noise(rnd) * 0.15f;
            float s = f1.Process(source, Mathf.Lerp(700f, 400f, k), 0.15f) + f2.Process(source, Mathf.Lerp(1150f, 800f, k), 0.2f) * 0.6f;
            s *= ASR(t, 0.05f, 0.3f, 1.15f);
            if (t > 1.1f)
            {
                float u = t - 1.1f;
                s += Sine((80f - 40f * u) * u) * Decay(u, 0.1f) * 1.2f;
            }
            d[i] = s;
        }
        return d;
    }

    // Petit carillon montant (réanimation).
    static float[] Revive()
    {
        var d = Buffer(1.6f);
        int[] notes = { 72, 76, 79, 84 };
        for (int n = 0; n < notes.Length; n++)
        {
            float f = Midi(notes[n]);
            int i0 = Mathf.RoundToInt(n * 0.12f * Rate);
            for (int i = i0; i < d.Length; i++)
            {
                float t = (float)(i - i0) / Rate;
                d[i] += (Sine(f * t) + Sine(f * 2.76f * t) * 0.35f + Sine(f * 5.4f * t) * 0.15f) * AD(t, 0.002f, 0.45f) * 0.4f;
            }
        }
        return d;
    }

    // ---------- Objets et Terminal ----------

    // Couinement de canard en plastique.
    static float[] Duck(System.Random rnd)
    {
        var d = Buffer(0.3f);
        var bp = new BandPass();
        var lp = new LowPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = t < 0.12f ? Mathf.Lerp(950f, 1300f, t / 0.12f) : Mathf.Lerp(1300f, 1050f, (t - 0.12f) / 0.16f);
            phase += f / Rate;
            float pulse = Mathf.Repeat(phase, 1f) < 0.28f ? 1f : -0.4f;
            float s = bp.Process(pulse, 2400f, 0.5f) + lp.Process(pulse, 1800f) * 0.5f + Noise(rnd) * 0.05f;
            d[i] = s * ASR(t, 0.015f, 0.06f, 0.28f);
        }
        return d;
    }

    static float[] Pop()
    {
        var d = Buffer(0.16f);
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            phase += Mathf.Lerp(650f, 200f, Mathf.Min(1f, t / 0.08f)) / Rate;
            d[i] = Sine(phase) * AD(t, 0.002f, 0.04f);
        }
        return d;
    }

    // Changement de skin dans les menus : froissement de tissu montant puis petit tintement à deux notes.
    static float[] Skin(System.Random rnd)
    {
        var d = Buffer(0.4f);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float swish = bp.Process(Noise(rnd), Mathf.Lerp(900f, 3200f, Mathf.Min(1f, t / 0.12f)), 0.6f) * ASR(t, 0.04f, 0.06f, 0.14f) * 0.6f;
            float chime = 0f;
            if (t >= 0.08f) chime += Sine(Midi(79) * (t - 0.08f)) * AD(t - 0.08f, 0.002f, 0.08f);
            if (t >= 0.15f) chime += Sine(Midi(84) * (t - 0.15f)) * AD(t - 0.15f, 0.002f, 0.12f);
            d[i] = swish + chime * 0.45f;
        }
        return d;
    }

    // Maillon de la chaîne brisée qui heurte le sol : petit choc sec puis tintement métallique inharmonique, très court.
    static float[] RoiClink(System.Random rnd)
    {
        var d = Buffer(0.25f);
        var bp = new BandPass();
        float f = 2300f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float hit = bp.Process(Noise(rnd), 4200f, 0.4f) * Decay(t, 0.004f);
            float ring = Sine(f * t) * Decay(t, 0.05f) + Sine(f * 2.32f * t) * Decay(t, 0.03f) * 0.6f
                + Sine(f * 3.86f * t) * Decay(t, 0.02f) * 0.35f;
            d[i] = hit + ring * 0.5f;
        }
        return d;
    }

    // Croquette croquée : trois craquements.
    static float[] Eat(System.Random rnd)
    {
        var d = Buffer(0.5f);
        var lp = new LowPass();
        var bp = new BandPass();
        foreach (float start in new[] { 0f, 0.15f, 0.31f })
        {
            int i0 = Mathf.RoundToInt(start * Rate);
            for (int i = i0; i < d.Length; i++)
            {
                float t = (float)(i - i0) / Rate;
                float grain = rnd.NextDouble() < 0.08 ? Noise(rnd) * 2f : Noise(rnd) * 0.3f;
                d[i] += (lp.Process(grain, 1800f) + bp.Process(grain, 900f, 0.5f) * 0.5f) * AD(t, 0.003f, 0.04f);
            }
        }
        return d;
    }

    // Court-circuit : salve de claquements secs et d'arcs électriques grésillants.
    // Vertèbres qui craquent : une rafale de claquements secs et sourds, de plus en plus serrés, puis un dernier plus fort.
    static float[] ReineCrack(System.Random rnd)
    {
        var d = Buffer(0.6f);
        float[] at = { 0f, 0.09f, 0.16f, 0.215f, 0.26f, 0.3f, 0.335f, 0.42f };
        for (int k = 0; k < at.Length; k++)
        {
            var bone = new BandPass();
            var click = new BandPass();
            float gain = k == at.Length - 1 ? 1.3f : 0.55f + 0.35f * (float)rnd.NextDouble();
            float tone = 520f + 700f * (float)rnd.NextDouble();
            int start = (int)(at[k] * Rate);
            for (int i = start; i < d.Length && i < start + (int)(0.16f * Rate); i++)
            {
                float t = (float)(i - start) / Rate;
                d[i] += gain * (bone.Process(Noise(rnd), tone, 0.12f) * Mathf.Exp(-t * 55f) * 1.6f + click.Process(Noise(rnd), 3200f, 0.4f) * Mathf.Exp(-t * 260f));
            }
        }
        return d;
    }

    static float[] Spark(System.Random rnd)
    {
        var d = Buffer(0.45f);
        var bp = new BandPass();
        var hp = new BandPass();
        float arc = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            // Claquements : impulsions espacées au hasard, plus denses au début.
            if (rnd.NextDouble() < 0.004 * (1f - t / 0.45f)) arc = 1f;
            arc *= 0.996f;
            float crack = rnd.NextDouble() < 0.0015 ? Noise(rnd) * 4f : 0f;
            float buzz = Square(120f * t + Noise(rnd) * 0.05f) * 0.15f + hp.Process(Noise(rnd), 5200f, 0.5f) * 0.9f;
            d[i] = (bp.Process(Noise(rnd), 2600f, 0.35f) * arc * 1.4f + buzz * arc + crack) * ASR(t, 0.002f, 0.08f, 0.45f);
        }
        return d;
    }

    // Porte coulissante de laboratoire : déclic du verrou, souffle pneumatique et roulement métallique, butée.
    static float[] LabDoor(System.Random rnd)
    {
        var d = Buffer(1.6f);
        var hiss = new BandPass();
        var rumble = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = 0f;
            // Déclic du verrou.
            if (t < 0.06f) s += Square(1400f * t) * Decay(t, 0.012f) * 0.5f + Noise(rnd) * Decay(t, 0.01f) * 0.6f;
            // Souffle pneumatique.
            s += hiss.Process(Noise(rnd), 3200f, 0.7f) * ASR(t - 0.08f, 0.05f, 0.5f, 0.9f) * 0.7f;
            // Roulement du battant sur son rail.
            s += rumble.Process(Noise(rnd), 180f) * ASR(t - 0.12f, 0.1f, 0.2f, 1.1f) * 2.2f + Sine(62f * t) * ASR(t - 0.12f, 0.1f, 0.2f, 1.1f) * 0.2f;
            // Butée métallique.
            if (t > 1.25f)
            {
                float k = t - 1.25f;
                s += (Sine(180f * k) * 0.6f + Sine(437f * k) * 0.3f) * Decay(k, 0.08f) + Noise(rnd) * Decay(k, 0.01f) * 0.4f;
            }
            d[i] = s;
        }
        return d;
    }

    static float[] Beep(float freq, float length)
    {
        var d = Buffer(length);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = lp.Process(Square(freq * t), 3000f) * ASR(t, 0.005f, 0.03f, length);
        }
        return d;
    }

    static float[] ErrorBeep()
    {
        var d = Buffer(0.34f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float env = ASR(t, 0.005f, 0.02f, 0.12f) + ASR(t - 0.18f, 0.005f, 0.02f, 0.14f);
            d[i] = lp.Process(Square(196f * t) + Square(207f * t) * 0.6f, 2000f) * env;
        }
        return d;
    }

    // Caisse enregistreuse : mécanisme puis « ding ».
    static float[] Register(System.Random rnd)
    {
        var d = Buffer(1f);
        var bp = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float impulse = 0f;
            if (t < 0.24f)
            {
                phase += 28f / Rate;
                if (phase >= 1f) { phase -= 1f; impulse = 1f + Noise(rnd) * 0.3f; }
            }
            float s = bp.Process(impulse, 1500f, 0.08f) * 0.8f;
            if (t > 0.24f)
            {
                float u = t - 0.24f;
                s += (Sine(1568f * u) + Sine(2093f * u) * 0.6f + Sine(4320f * u) * 0.2f) * AD(u, 0.002f, 0.3f) * 0.6f;
            }
            d[i] = s;
        }
        return d;
    }

    // Vente à Rasput : petite clochette qui tinte deux fois, en même temps que la caisse enregistreuse.
    static float[] SellBell(System.Random rnd)
    {
        var d = Buffer(1.1f);
        // Partiels inharmoniques d'une clochette en laiton.
        (float ratio, float amp, float decay)[] partials = { (1f, 1f, 0.45f), (2.32f, 0.5f, 0.3f), (4.25f, 0.25f, 0.18f), (6.63f, 0.12f, 0.1f) };
        (float start, float f, float amp)[] strikes = { (0f, 1975f, 1f), (0.13f, 2093f, 0.7f) };
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            foreach (var (start, f, amp) in strikes)
            {
                float u = t - start;
                if (u < 0f) continue;
                foreach (var (ratio, pa, decay) in partials)
                    v += Sine(f * ratio * u) * pa * amp * AD(u, 0.001f, decay);
                v += Noise(rnd) * 0.15f * amp * Decay(u, 0.004f);
            }
            d[i] = v * 0.4f;
        }
        return d;
    }

    // ---------- Ambiances ----------

    // Valse de cirque étouffée (orgue de barbarie), 8 mesures à 3 temps en boucle.
    static float[] HubMusic(System.Random rnd)
    {
        const float beat = 60f / 168f;
        float loop = beat * 24f;
        var d = Buffer(loop);
        int[][] melody =
        {
            new[] { 72, 76, 79 }, new[] { 81, 81, 79 }, new[] { 77, 81, 77 }, new[] { 76, 76, 72 },
            new[] { 74, 77, 81 }, new[] { 79, 77, 74 }, new[] { 76, 79, 71 }, new[] { 72, 72, 72 },
        };
        int[] roots = { 48, 53, 53, 48, 50, 55, 55, 48 };
        int[][] chords = { new[] { 64, 67 }, new[] { 65, 69 }, new[] { 65, 69 }, new[] { 64, 67 }, new[] { 65, 69 }, new[] { 62, 65 }, new[] { 62, 65 }, new[] { 64, 67 } };

        void Note(float f, float start, float length, float volume, bool pipe)
        {
            int i0 = Mathf.RoundToInt(start * Rate), n = Mathf.RoundToInt(length * Rate);
            for (int i = 0; i < n; i++)
            {
                int idx = (i0 + i) % d.Length;
                float t = (float)i / Rate, abs = (float)(i0 + i) / Rate;
                // Pleurage de bande (période multiple de la boucle).
                float wow = 1f + 0.006f * Mathf.Sin(TwoPi * 3f / loop * abs);
                float s = pipe ? Sine(f * wow * t) + Sine(2f * f * wow * t) * 0.5f + Sine(3f * f * 1.004f * t) * 0.25f
                               : Square(f * wow * t) * 0.5f + Sine(f * wow * t);
                d[idx] += s * ASR(t, 0.012f, 0.05f, length) * volume;
            }
        }

        for (int bar = 0; bar < 8; bar++)
        {
            float b0 = bar * 3f * beat;
            for (int k = 0; k < 3; k++)
            {
                bool held = bar == 7;
                if (held && k > 0) continue;
                Note(Midi(melody[bar][k]) * (1f + Noise(rnd) * 0.004f), b0 + k * beat, held ? beat * 2.9f : beat * 0.9f, 0.35f, true);
            }
            Note(Midi(roots[bar] - 12), b0, beat * 0.8f, 0.5f, false);
            for (int k = 1; k < 3; k++)
                foreach (int c in chords[bar]) Note(Midi(c - 12), b0 + k * beat, beat * 0.45f, 0.15f, false);
        }

        // Étouffé (joué derrière une toile) avec un léger écho.
        var lp1 = new LowPass();
        var lp2 = new LowPass();
        var dry = (float[])d.Clone();
        int delay = Mathf.RoundToInt(0.11f * Rate);
        for (int i = 0; i < d.Length; i++)
        {
            float s = dry[i] + dry[(i - delay + d.Length) % d.Length] * 0.3f + Noise(rnd) * 0.01f;
            d[i] = lp2.Process(lp1.Process(s, 1500f), 1800f);
        }
        return d;
    }

    // Nappe grave du labyrinthe : basses qui battent, souffle, grincements métalliques lointains.
    // V0.7.12 (Note 14) : le va-et-vient grave, hors du Hub, 30 % moins fort (0,5 -> 0,35).
    const float BassLevel = 0.35f;

    static float[] MazeDrone(System.Random rnd)
    {
        const float loop = 12f;
        var d = Buffer(loop + 1.5f);
        var wind = new BandPass();
        var metal = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            // V0.6.14 : basses qui battent (le va-et-vient grave) deux fois moins fortes ; souffle et grincements inchangés.
            float s = (Sine(41f * t) * 0.35f + Sine(43.5f * t) * 0.3f + Sine(61.5f * t) * 0.12f * (0.5f + 0.5f * Sine(t / 6f))) * BassLevel;
            float gust = 0.5f + 0.5f * Sine(t / 4f + 0.2f);
            s += wind.Process(Noise(rnd), 350f + 250f * Sine(t / 12f), 0.3f) * 0.18f * gust;
            float impulse = 0f;
            foreach (float at in new[] { 3.7f, 8.9f })
                if (t > at && t < at + 0.6f && rnd.NextDouble() < 0.02) impulse = Noise(rnd);
            s += metal.Process(impulse, 620f, 0.02f) * 0.5f;
            d[i] = s;
        }
        return MakeLoop(d, loop, 1.2f);
    }

    // Néon qui grésille en s'éteignant.
    static float[] Neon(System.Random rnd)
    {
        var d = Buffer(0.25f);
        var bp = new BandPass();
        float gate = 1f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            if (i % (Rate / 50) == 0) gate = rnd.NextDouble() < 0.65 ? 1f : 0.1f;
            float s = Square(120f * t) * 0.4f + Saw(240f * t) * 0.2f + bp.Process(Noise(rnd), 3500f, 0.4f) * 0.6f;
            d[i] = s * gate * ASR(t, 0.005f, 0.05f, 0.25f);
        }
        return d;
    }

    // Clignement humide d'un œil.
    static float[] Blink(System.Random rnd)
    {
        var d = Buffer(0.2f);
        var lp = new LowPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            phase += (Mathf.Lerp(240f, 110f, t / 0.2f) * (1f + 0.15f * Mathf.Sin(TwoPi * 45f * t))) / Rate;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f));
            d[i] = (Sine(phase) * 0.6f + lp.Process(Noise(rnd), 600f) * 1.2f) * env * env;
        }
        return d;
    }

    // ---------- Pas ----------

    static float[] StepTile(System.Random rnd)
    {
        var d = Buffer(0.09f);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = bp.Process(Noise(rnd), 2400f, 0.4f) * Decay(t, 0.007f) + Sine(170f * t) * Decay(t, 0.02f) * 0.7f;
        }
        return d;
    }

    static float[] StepDirt(System.Random rnd)
    {
        var d = Buffer(0.13f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float grain = rnd.NextDouble() < 0.1 ? Noise(rnd) * 2f : Noise(rnd) * 0.4f;
            d[i] = lp.Process(grain, 1300f) * AD(t, 0.005f, 0.035f);
        }
        return d;
    }

    // Creuser un monticule (V0.4.6) : griffes qui raclent la terre, par à-coups rapides, pendant 1,2 seconde.
    static float[] Dig(System.Random rnd)
    {
        var d = Buffer(GameRules.DigDuration);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float u = Mathf.Repeat(t, 0.17f);
            float grain = rnd.NextDouble() < 0.08 ? Noise(rnd) * 2.2f : Noise(rnd) * 0.5f;
            float scrape = bp.Process(grain, 1500f + 700f * Mathf.Sin(t * 23f), 0.6f) * AD(u, 0.01f, 0.07f);
            float clod = lp.Process(Noise(rnd), 300f) * AD(Mathf.Repeat(t + 0.08f, 0.34f), 0.004f, 0.05f) * 1.5f;
            d[i] = (scrape + clod) * Mathf.Clamp01((GameRules.DigDuration - t) / 0.2f);
        }
        return d;
    }

    // ---------- Couvre Feu ----------

    // Générateur qui s'éteint (V0.6.8) : claquement du disjoncteur, ronflement électrique qui ralentit et s'effondre, dernier à-coup.
    static float[] GeneratorOff(System.Random rnd)
    {
        const float length = 3.2f, fall = 2.6f;
        var d = Buffer(length);
        var rattle = new LowPass();
        var clack = new LowPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float run = Mathf.Clamp01(1f - t / fall);
            float f = 8f + 92f * run * run;
            phase += f / Rate;
            float hum = (Saw(phase) * 0.5f + Sine(phase * 2f) * 0.3f + Sine(phase * 3f) * 0.15f) * Mathf.Sqrt(run);
            float chatter = rattle.Process(Noise(rnd), 700f) * run * (Square(phase * 0.5f) * 0.5f + 0.5f) * 1.2f;
            float breaker = clack.Process(Noise(rnd), 3000f) * Decay(t, 0.02f) * 2.2f;
            float last = Sine(38f * Mathf.Max(0f, t - fall)) * AD(Mathf.Max(0f, t - fall), 0.01f, 0.12f) * (t > fall ? 0.7f : 0f);
            d[i] = (hum + chatter) * 0.6f + breaker + last;
            d[i] *= Mathf.Clamp01((length - t) / 0.15f);
        }
        return d;
    }

    // ---------- Post-It, orbes, porte ----------

    // Papier qu'on décolle ou qu'on colle.
    static float[] PostIt(System.Random rnd)
    {
        var d = Buffer(0.18f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float x = Noise(rnd) * (rnd.NextDouble() < 0.3 ? 1.5f : 0.5f);
            d[i] = (x - lp.Process(x, 1800f)) * AD(t, 0.01f, 0.05f);
        }
        return d;
    }

    // Orbe qui s'éveille : souffle qui monte et carillon de verre.
    static float[] OrbOn(System.Random rnd)
    {
        var d = Buffer(1.8f);
        var bp = new BandPass();
        int[] notes = { 74, 81, 86, 93 };
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = bp.Process(Noise(rnd), 300f + 1800f * Mathf.Min(1f, t / 1.2f), 0.3f) * ASR(t, 0.6f, 0.6f, 1.8f) * 0.5f;
            for (int n = 0; n < notes.Length; n++)
            {
                float u = t - 0.5f - n * 0.12f;
                if (u > 0f) s += Sine(Midi(notes[n]) * u) * AD(u, 0.003f, 0.6f) * 0.25f;
            }
            d[i] = s;
        }
        return d;
    }

    // Orbe qui se brise : éclats de verre et soupir qui s'échappe.
    static float[] OrbBreak(System.Random rnd)
    {
        var d = Buffer(1.4f);
        var hp = new LowPass();
        var pings = new (float t, float f)[10];
        for (int k = 0; k < pings.Length; k++) pings[k] = ((float)rnd.NextDouble() * 0.5f, 2500f + (float)rnd.NextDouble() * 4500f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float x = Noise(rnd);
            float s = (x - hp.Process(x, 3000f)) * Decay(t, 0.08f) * 1.2f;
            foreach (var (pt, pf) in pings)
                if (t > pt) s += Sine(pf * (t - pt)) * Decay(t - pt, 0.15f) * 0.2f;
            s += Sine(Mathf.Lerp(330f, 110f, t / 1.4f) * t) * ASR(t - 0.2f, 0.2f, 0.6f, 1.1f) * 0.25f;
            d[i] = s;
        }
        return d;
    }

    // Porte de la Zone 2 qui s'ouvre : grondement de pierre et chœur fantomatique.
    static float[] ZoneDoor(System.Random rnd)
    {
        var d = Buffer(4.2f);
        var rumble = new LowPass();
        var choir1 = new BandPass();
        var choir2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = rumble.Process(Noise(rnd), 120f) * 3f * ASR(t, 0.3f, 1.2f, 4f);
            phase += (110f + 20f * Mathf.Min(1f, t / 3f)) / Rate;
            float voice = Saw(phase) + Saw(phase * 1.5f) * 0.6f + Saw(phase * 2.01f) * 0.4f;
            s += (choir1.Process(voice, 700f, 0.15f) + choir2.Process(voice, 1100f, 0.2f) * 0.6f) * ASR(t, 1f, 1.5f, 4.2f) * 0.4f;
            d[i] = s;
        }
        return d;
    }

    // ---------- La Reine ----------

    // Cri strident quand elle prend un joueur en chasse.
    static float[] DameScream(System.Random rnd)
    {
        var d = Buffer(1.6f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(420f, 780f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.5f))) * (1f + 0.04f * Mathf.Sin(TwoPi * 9f * t));
            phase += pitch / Rate;
            float src = Saw(phase) + Noise(rnd) * 0.35f;
            float s = f1.Process(src, 1100f, 0.12f) + f2.Process(src, 2900f, 0.15f) * 0.7f;
            d[i] = s * ASR(t, 0.03f, 0.6f, 1.6f);
        }
        return d;
    }

    // Attaque : souffle et râle aigu.
    // ---------- Rasput ----------

    // Ouverture de la boîte : ritournelle de boîte à musique un peu faussée, puis le "pop" du ressort.
    static float[] JackOpen(System.Random rnd)
    {
        int[] notes = { 72, 72, 74, 74, 76, 79, 76, 72 };
        const float step = 0.13f;
        float pop = notes.Length * step + 0.05f;
        var d = Buffer(pop + 0.6f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                float tn = t - n * step;
                if (tn < 0f || tn > 0.5f) continue;
                float f = Midi(notes[n]) * (1f + 0.006f * Mathf.Sin(t * 5f)); // mécanique fatiguée
                v += (Sine(f * tn) + 0.35f * Sine(f * 3.01f * tn)) * AD(tn, 0.003f, 0.12f) * 0.5f;
            }
            float tp = t - pop;
            if (tp >= 0f)
            {
                // Ressort : glissando montant et vibrant, avec un claquement.
                float f = 180f + 520f * (1f - Mathf.Exp(-tp * 9f));
                v += Sine(f * tp + 0.3f * Sine(28f * tp)) * AD(tp, 0.005f, 0.18f) * 0.8f;
                v += Noise(rnd) * AD(tp, 0.001f, 0.03f) * 0.6f;
            }
            d[i] = v;
        }
        return d;
    }

    // Sourire : grelots du bonnet qui tintent.
    static float[] JackBells(System.Random rnd)
    {
        var d = Buffer(1.2f);
        float[] starts = { 0f, 0.09f, 0.17f, 0.3f, 0.41f, 0.55f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            for (int k = 0; k < starts.Length; k++)
            {
                float tk = t - starts[k];
                if (tk < 0f) continue;
                float f = 2350f + 180f * k;
                v += (Sine(f * tk) + 0.6f * Sine(f * 2.76f * tk) + 0.3f * Sine(f * 5.4f * tk)) * AD(tk, 0.001f, 0.16f);
            }
            d[i] = v + Noise(rnd) * 0.02f * Decay(t, 0.3f);
        }
        return d;
    }

    // Colère : grondement grave et râpeux.
    static float[] JackGrowl(System.Random rnd)
    {
        var d = Buffer(1.1f);
        var lp = new LowPass();
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 70f + 12f * Mathf.Sin(t * 23f);
            float buzz = Saw(f * t) * (0.6f + 0.4f * Square(t * 31f));
            float rasp = bp.Process(Noise(rnd), 420f, 0.5f);
            d[i] = lp.Process(buzz + rasp * 0.8f, 900f) * ASR(t, 0.08f, 0.35f, 1.1f);
        }
        return d;
    }

    // Coup de tête : choc sourd et craquement.
    static float[] JackHit(System.Random rnd)
    {
        var d = Buffer(0.6f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float thump = Sine((95f - 50f * t) * t) * AD(t, 0.002f, 0.12f);
            float crack = lp.Process(Noise(rnd), 2600f) * AD(t, 0.001f, 0.05f);
            d[i] = thump * 1.2f + crack;
        }
        return d;
    }

    static float[] DameAttack(System.Random rnd)
    {
        var d = Buffer(1f);
        var bp = new BandPass();
        var f1 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = bp.Process(Noise(rnd), Mathf.Lerp(400f, 2200f, t), 0.4f) * ASR(t, 0.15f, 0.4f, 0.9f) * 0.8f;
            phase += Mathf.Lerp(600f, 300f, t) / Rate;
            s += f1.Process(Saw(phase) + Noise(rnd) * 0.4f, 1500f, 0.15f) * ASR(t - 0.35f, 0.02f, 0.35f, 0.6f);
            d[i] = s;
        }
        return d;
    }

    // ---------- Entités de la V0.4 ----------

    // Pas de La Reine (V0.4.6) : talon sourd sur la pierre, qui résonne en écho dans les couloirs.
    static float[] DameStep(System.Random rnd)
    {
        var d = Buffer(0.9f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float knock = Sine((180f - 60f * t) * t) * Decay(t, 0.03f) + Noise(rnd) * Decay(t, 0.012f) * 0.6f;
            d[i] = lp.Process(knock, 1800f);
        }
        var dry = (float[])d.Clone();
        (float delay, float gain)[] taps = { (0.13f, 0.45f), (0.27f, 0.3f), (0.42f, 0.18f), (0.6f, 0.1f) };
        foreach (var (delay, gain) in taps)
        {
            int offset = Mathf.RoundToInt(delay * Rate);
            for (int i = offset; i < d.Length; i++) d[i] += dry[i - offset] * gain;
        }
        return d;
    }

    // Canon de cirque (V0.4.6) : détonation sourde et "boing" de ressort cartoon.
    static float[] CannonFire(System.Random rnd)
    {
        var d = Buffer(1.1f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float boom = lp.Process(Noise(rnd), 500f) * Decay(t, 0.12f) * 2.2f + Sine((70f - 30f * t) * t) * Decay(t, 0.25f);
            float boing = Sine((220f + 260f * Mathf.Sin(t * 30f) * Decay(t, 0.3f)) * t) * Decay(t, 0.35f) * 0.35f;
            d[i] = boom + boing;
        }
        return d;
    }

    // Atterrissage du boulet : choc mat et éclats.
    static float[] CannonImpact(System.Random rnd)
    {
        var d = Buffer(0.6f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = lp.Process(Noise(rnd), 900f) * Decay(t, 0.08f) * 1.8f + Sine((90f - 40f * t) * t) * Decay(t, 0.15f);
        }
        return d;
    }

    // Pas lourd de La Tour : bloc de pierre posé, grave et granuleux.
    static float[] TourStep(System.Random rnd)
    {
        var d = Buffer(0.45f);
        var lp = new LowPass();
        var grit = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float thud = Sine((58f - 20f * t) * t) * Decay(t, 0.09f);
            float rubble = grit.Process(Noise(rnd), 900f, 0.7f) * Decay(t, 0.05f) * 0.6f;
            d[i] = lp.Process(thud + Noise(rnd) * Decay(t, 0.02f), 600f) * 1.4f + rubble;
        }
        return d;
    }

    // Respiration forte, caverneuse (état de surveillance) : inspiration puis expiration.
    static float[] TourBreath(System.Random rnd)
    {
        var d = Buffer(1.9f);
        var bp = new BandPass();
        var low = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float env = ASR(t, 0.35f, 0.3f, 0.85f) * 0.7f + ASR(t - 0.95f, 0.1f, 0.6f, 0.95f);
            float cutoff = t < 0.9f ? 700f + 500f * t : 520f;
            float s = bp.Process(Noise(rnd), cutoff, 0.5f) + low.Process(Noise(rnd), 180f) * 1.5f;
            d[i] = s * env;
        }
        return d;
    }

    // La Tour se prépare à charger : grondement qui monte, raclement métallique.
    static float[] TourCharge(System.Random rnd)
    {
        var d = Buffer(3f);
        var bp = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 45f + 20f * t * t;
            phase += f / Rate;
            float rumble = Saw(phase) * 0.6f + Saw(phase * 1.01f) * 0.4f;
            float scrape = bp.Process(Noise(rnd), 1800f + 900f * t, 0.15f) * 0.3f;
            d[i] = (rumble + scrape) * Mathf.Min(1f, t / 2.6f) * Mathf.Clamp01((3f - t) / 0.08f);
        }
        return d;
    }

    // Impact de la charge : choc énorme et éboulis.
    static float[] TourImpact(System.Random rnd)
    {
        var d = Buffer(1.2f);
        var lp = new LowPass();
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float boom = Sine((70f - 40f * Mathf.Min(t, 0.5f)) * t) * Decay(t, 0.25f) * 1.2f;
            float crack = lp.Process(Noise(rnd), 3000f) * Decay(t, 0.03f) * 1.5f;
            float debris = bp.Process(rnd.NextDouble() < 0.02 ? Noise(rnd) * 6f : 0f, 1400f, 0.3f) * Decay(t, 0.5f);
            d[i] = boom + crack + debris;
        }
        return d;
    }

    // Alerte (joueur repéré par La Tour) : deux coups de cloche métallique, aigus et dissonants.
    static float[] TourAlert()
    {
        var d = Buffer(0.9f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, s = 0f;
            for (int k = 0; k < 2; k++)
            {
                float u = t - k * 0.22f;
                if (u < 0f) continue;
                s += (Sine(988f * u) + Sine(1047f * u) * 0.8f + Sine(2310f * u) * 0.3f) * Decay(u, 0.18f);
            }
            d[i] = s;
        }
        return d;
    }

    // Cri du Pion : glapissement nasillard qui grimpe.
    static float[] PionCry(System.Random rnd)
    {
        var d = Buffer(0.7f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(520f, 1150f, Mathf.SmoothStep(0f, 1f, t / 0.45f)) * (1f + 0.06f * Mathf.Sin(TwoPi * 14f * t));
            phase += pitch / Rate;
            float src = Square(phase) * 0.6f + Saw(phase * 2f) * 0.4f + Noise(rnd) * 0.15f;
            d[i] = (f1.Process(src, 1600f, 0.2f) + f2.Process(src, 3200f, 0.25f) * 0.6f) * ASR(t, 0.02f, 0.25f, 0.7f);
        }
        return d;
    }

    // Scintillement de La Cloche : tintement clair, inharmonique, qui vibre longtemps.
    static float[] ClocheRing(System.Random rnd)
    {
        var d = Buffer(2.2f);
        float f = 660f;
        (float ratio, float amp, float decay)[] partials =
        {
            (1f, 0.9f, 1.1f), (2.4f, 0.5f, 0.6f), (3.1f, 0.35f, 0.45f), (4.6f, 0.25f, 0.3f), (6.2f, 0.15f, 0.2f),
        };
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, s = 0f;
            foreach (var (ratio, amp, decay) in partials)
                s += Sine(f * ratio * t) * amp * Decay(t, decay) * (1f + 0.25f * Sine(5.5f * t));
            s += lp.Process(Noise(rnd), 6000f) * Decay(t, 0.006f);
            d[i] = s * Mathf.Clamp01((2.2f - t) / 0.3f);
        }
        return d;
    }

    // Sifflement de l'Araignée qui repère sa proie.
    static float[] SpiderHiss(System.Random rnd)
    {
        var d = Buffer(0.9f);
        var bp = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float chatter = 0.6f + 0.4f * Square(t * 32f);
            d[i] = bp.Process(Noise(rnd), 4200f - 1500f * t, 0.35f) * chatter * ASR(t, 0.04f, 0.4f, 0.9f);
        }
        return d;
    }

    // Morsure de l'Araignée : claquement de crochets et râle humide.
    static float[] SpiderAttack(System.Random rnd)
    {
        var d = Buffer(0.6f);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float clack = 0f;
            for (int k = 0; k < 3; k++)
            {
                float u = t - k * 0.06f;
                if (u >= 0f) clack += bp.Process(Noise(rnd), 2600f, 0.3f) * Decay(u, 0.01f);
            }
            float gurgle = lp.Process(Noise(rnd), 400f) * (0.6f + 0.4f * Sine(23f * t)) * ASR(t, 0.05f, 0.3f, 0.6f) * 2f;
            d[i] = clack * 2f + gurgle;
        }
        return d;
    }

    // Téléporteur : canalisation qui monte, puis aspiration de la boule d'énergie.
    static float[] Teleport(System.Random rnd)
    {
        var d = Buffer(1.2f);
        var bp = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 220f * Mathf.Pow(2f, t * 2.5f);
            phase += f / Rate;
            float s = Sine(phase) * 0.6f + Sine(phase * 1.5f) * 0.3f + bp.Process(Noise(rnd), f * 2f, 0.2f) * 0.5f;
            d[i] = s * ASR(t, 0.05f, 0.35f, 1.2f);
        }
        return d;
    }

    // Canalisation du Téléporteur (dure exactement GameRules.TeleportChannel) : un bourdonnement qui monte,
    // pulse de plus en plus vite et se charge de grésillements jusqu'au départ.
    static float[] TeleportCharge(System.Random rnd)
    {
        float length = GameRules.TeleportChannel;
        var d = Buffer(length);
        var bp = new BandPass();
        float phase = 0f, pulse = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, k = t / length;
            float f = 110f * Mathf.Pow(2f, k * 2f);
            phase += f / Rate;
            pulse += Mathf.Lerp(3f, 16f, k * k) / Rate;
            float tremolo = 0.65f + 0.35f * Sine(pulse);
            float s = (Sine(phase) * 0.5f + Saw(phase * 0.5f) * 0.25f + Sine(phase * 2.01f) * 0.2f) * tremolo;
            s += bp.Process(Noise(rnd), 600f + 3400f * k, 0.25f) * (0.15f + 0.5f * k * k);
            d[i] = s * Mathf.Lerp(0.35f, 1f, k) * Mathf.Min(1f, t / 0.15f) * Mathf.Clamp01((length - t) / 0.05f);
        }
        return d;
    }

    // Mort : un cœur qui bat de plus en plus lentement et faiblement, puis s'arrête.
    static float[] Heartbeat()
    {
        float[] gaps = { 0.85f, 1f, 1.2f, 1.5f };
        float total = 0.4f;
        foreach (float g in gaps) total += g;
        var d = Buffer(total + 0.6f);
        float start = 0.05f;
        for (int b = 0; b < gaps.Length; b++)
        {
            float gain = 1f - b * 0.2f;
            for (int k = 0; k < 2; k++)
            {
                // "Boum-boum" : deux chocs sourds rapprochés, le second plus faible.
                float at = start + k * 0.26f;
                int from = Mathf.RoundToInt(at * Rate);
                for (int i = from; i < d.Length && i < from + Rate / 3; i++)
                {
                    float t = (float)(i - from) / Rate;
                    d[i] += (Sine((62f - 30f * t) * t) + Sine(118f * t) * 0.25f) * Decay(t, 0.07f) * gain * (k == 0 ? 1f : 0.65f);
                }
            }
            start += gaps[b];
        }
        return d;
    }

    // Battement « poum-poum » des pulsations cardiaques. Le fondamental (58 Hz) se sent au casque, mais les haut-parleurs
    // d'ordinateur portable ou de téléphone ne rendent presque rien sous 150-200 Hz : harmoniques (118, 180, 240 Hz),
    // choc sourd de bruit filtré à l'attaque et légère saturation lui donnent un corps audible partout.
    static float[] HeartThump()
    {
        var d = Buffer(0.5f);
        var rnd = new System.Random(7);
        for (int k = 0; k < 2; k++)
        {
            int from = Mathf.RoundToInt(k * 0.15f * Rate);
            // Bruit lissé (moyenne glissante sur 8 échantillons) : un « tap » mat plutôt qu'un souffle.
            float acc = 0f;
            var window = new float[8];
            for (int i = from; i < d.Length; i++)
            {
                float t = (float)(i - from) / Rate;
                float n = Noise(rnd);
                acc += n - window[i % 8];
                window[i % 8] = n;
                float tap = acc / 8f * Decay(t, 0.015f) * 2.2f;
                float body = Sine((58f - 22f * t) * t) + 0.7f * Sine((118f - 30f * t) * t) + 0.55f * Sine((180f - 40f * t) * t)
                    + 0.3f * Sine(240f * t) * Decay(t, 0.04f);
                float env = Decay(t, 0.09f) * Mathf.Min(1f, t / 0.003f);
                d[i] += (float)System.Math.Tanh(2.2f * (body * env + tap)) * (k == 0 ? 1f : 0.65f);
            }
        }
        return d;
    }

    // ---------- Le Fou ----------

    // Course : grelots secoués en cadence (joués en boucle tant qu'il court).
    static float[] FouBells(System.Random rnd)
    {
        var d = Buffer(0.8f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            for (int k = 0; k < 8; k++)
            {
                float tk = t - k * 0.1f - (k % 2) * 0.012f;
                if (tk < 0f) continue;
                float f = 2600f + 210f * (k % 3);
                v += (Sine(f * tk) + 0.6f * Sine(f * 2.76f * tk) + 0.25f * Sine(f * 5.4f * tk)) * AD(tk, 0.001f, 0.07f) * (k % 2 == 0 ? 1f : 0.7f);
            }
            d[i] = v + Noise(rnd) * 0.03f * AD(Mathf.Repeat(t, 0.1f), 0.001f, 0.02f);
        }
        return d;
    }

    // Alerte : rire aigu et haché, qui s'étrangle.
    static float[] FouAlert(System.Random rnd)
    {
        var d = Buffer(1.3f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(380f, 620f, t / 1.3f) * (1f + 0.05f * Mathf.Sin(TwoPi * 7f * t));
            phase += pitch / Rate;
            // "Ha-ha-ha" : la voix s'ouvre et se ferme 7 fois par seconde.
            float gate = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(TwoPi * 7f * t)), 0.6f);
            float src = Saw(phase) + Noise(rnd) * 0.25f;
            float s = f1.Process(src, 900f, 0.14f) + f2.Process(src, 2400f, 0.16f) * 0.8f;
            d[i] = s * gate * ASR(t, 0.02f, 0.3f, 1.3f);
        }
        return d;
    }

    // Attaque : hurlement strident qui plonge, mêlé de grelots.
    static float[] FouAttack(System.Random rnd)
    {
        var d = Buffer(1.1f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(1250f, 260f, Mathf.SmoothStep(0f, 1f, t / 1.1f)) * (1f + 0.09f * Mathf.Sin(TwoPi * 23f * t));
            phase += pitch / Rate;
            float src = Saw(phase) * 0.7f + Square(phase * 1.01f) * 0.3f + Noise(rnd) * 0.5f;
            float s = f1.Process(src, 1500f, 0.18f) + f2.Process(src, 3400f, 0.2f) * 0.7f;
            float bells = Sine(2900f * t) * AD(Mathf.Repeat(t, 0.06f), 0.001f, 0.02f) * 0.3f;
            d[i] = (s + bells) * ASR(t, 0.01f, 0.4f, 1.1f);
        }
        return d;
    }

    // Danse : 3 secondes de ritournelle de fête foraine, un peu faussée, sur un pas de grelots.
    static float[] FouDance(System.Random rnd)
    {
        int[] notes = { 76, 79, 84, 79, 76, 72, 74, 76, 79, 77, 74, 71 };
        const float step = 0.25f;
        var d = Buffer(3f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            int n = Mathf.Min(notes.Length - 1, (int)(t / step));
            float tn = t - n * step;
            float f = Midi(notes[n]) * (1f + 0.01f * Mathf.Sin(t * 4f));
            v += (Square(f * tn) * 0.25f + Sine(f * 2f * tn) * 0.4f) * AD(tn, 0.005f, 0.14f);
            float beat = Mathf.Repeat(t, 0.5f);
            v += Sine((110f - 60f * beat) * beat) * AD(beat, 0.002f, 0.08f) * 0.8f;
            float off = Mathf.Repeat(t - 0.25f, 0.5f);
            v += Sine(2700f * off) * AD(off, 0.001f, 0.05f) * 0.3f + Noise(rnd) * AD(off, 0.001f, 0.02f) * 0.1f;
            d[i] = v * ASR(t, 0.02f, 0.2f, 3f);
        }
        return d;
    }

    // ---------- Le Roi ----------

    // Rire grave et lent, qui traîne et s'effrite.
    static float[] RoiLaugh(System.Random rnd)
    {
        var d = Buffer(2f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(150f, 95f, t / 2f) * (1f + 0.03f * Mathf.Sin(TwoPi * 5f * t));
            phase += pitch / Rate;
            // "Ho... ho... ho" : 3 éclats par seconde, de plus en plus espacés.
            float gate = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(TwoPi * Mathf.Lerp(3.2f, 2.2f, t / 2f) * t)), 0.8f);
            float src = Saw(phase) + Noise(rnd) * 0.4f;
            float s = f1.Process(src, 600f, 0.18f) + f2.Process(src, 1500f, 0.25f) * 0.5f;
            d[i] = s * gate * ASR(t, 0.05f, 0.5f, 2f);
        }
        return d;
    }

    // Chaîne lancée : cliquetis de maillons métalliques qui file.
    static float[] RoiChain(System.Random rnd)
    {
        var d = Buffer(0.9f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate, v = 0f;
            // Clics de plus en plus serrés.
            float rate = Mathf.Lerp(18f, 40f, t / 0.9f);
            float u = Mathf.Repeat(t * rate, 1f) / rate;
            float f = 3100f + 400f * Mathf.Sin(t * 37f);
            v += (Sine(f * u) + 0.5f * Sine(f * 1.73f * u)) * AD(u, 0.0005f, 0.012f);
            v += Noise(rnd) * AD(u, 0.0005f, 0.004f) * 0.5f;
            d[i] = v * ASR(t, 0.01f, 0.25f, 0.9f);
        }
        return d;
    }

    // Chaîne rompue : claquement sec, puis maillons qui tombent.
    static float[] RoiBreak(System.Random rnd)
    {
        var d = Buffer(1f);
        var lp = new LowPass();
        float[] drops = { 0.12f, 0.2f, 0.31f, 0.38f, 0.52f, 0.66f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float v = (Sine(2600f * t) + Sine(4100f * t) * 0.6f) * AD(t, 0.0005f, 0.05f) + lp.Process(Noise(rnd), 3500f) * AD(t, 0.0005f, 0.03f) * 1.5f;
            foreach (float s in drops)
            {
                float u = t - s;
                if (u >= 0f) v += (Sine(2900f * u) + 0.5f * Sine(4700f * u)) * AD(u, 0.0005f, 0.03f) * 0.5f;
            }
            d[i] = v;
        }
        return d;
    }

    // ---------- V0.4.7 ----------

    // Grésillement de télévision sans signal (boucle) : souffle large bande, bourdonnement de ligne et petits craquements.
    // Fermeture éclair qu'on ferme (1,5 seconde) : des dents qui s'enclenchent de plus en plus vite, puis le curseur qui arrive en butée.
    // Glissade dans un toboggan (boucle) : frottement sur le tube, souffle, grondement et petites secousses aux raccords du tube.
    static float[] SlideRub(System.Random rnd)
    {
        const float loop = 2.97f, seam = 0.33f;
        var d = Buffer(loop + 0.6f);
        var rub = new BandPass();
        var hiss = new BandPass();
        var rumble = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float flutter = 0.72f + 0.2f * Sine(t * 5.3f) + 0.08f * Sine(t * 13.1f);
            float s = rub.Process(Noise(rnd), 950f + 300f * Sine(t * 0.67f), 0.45f) * 0.75f * flutter;
            s += hiss.Process(Noise(rnd), 3400f, 0.3f) * 0.22f;
            s += rumble.Process(Noise(rnd), 130f) * 1.1f * (0.8f + 0.2f * Sine(t * 2.1f));
            float sinceSeam = Mathf.Repeat(t, seam);
            s += Sine(82f * sinceSeam) * 0.28f * Mathf.Exp(-sinceSeam * 32f);
            d[i] = s;
        }
        return MakeLoop(d, loop, 0.5f);
    }

    static float[] Zipper(System.Random rnd)
    {
        var data = new float[Mathf.RoundToInt(1.5f * Rate)];
        const float end = 1.42f;
        float t = 0.02f;
        while (t < end)
        {
            float progress = t / end;
            float amplitude = Mathf.Lerp(0.35f, 0.75f, progress) * (0.85f + (float)rnd.NextDouble() * 0.3f);
            int start = Mathf.RoundToInt(t * Rate), length = Mathf.RoundToInt(0.006f * Rate);
            float low = 0f;
            for (int k = 0; k < length && start + k < data.Length; k++)
            {
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.45f;
                data[start + k] += (noise - low) * amplitude * Mathf.Exp(-k / (length * 0.3f));
            }
            t += Mathf.Lerp(0.03f, 0.011f, progress * progress) * (0.9f + (float)rnd.NextDouble() * 0.2f);
        }
        // Le curseur arrive en butée.
        int stop = Mathf.RoundToInt(end * Rate);
        for (int k = stop; k < data.Length; k++)
        {
            float time = (k - stop) / (float)Rate;
            data[k] += ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-time * 90f) + Mathf.Sin(TwoPi * 310f * time) * 0.6f * Mathf.Exp(-time * 45f);
        }
        return data;
    }

    static float[] TvStatic(System.Random rnd)
    {
        var longer = Buffer(2.4f);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < longer.Length; i++)
        {
            float t = (float)i / Rate;
            float hiss = bp.Process(Noise(rnd), 3800f, 0.9f) * 0.6f + lp.Process(Noise(rnd), 7000f) * 0.4f;
            float hum = (Sine(50f * t) * 0.5f + Saw(15734f / 128f * t) * 0.1f) * 0.25f;
            float crackle = rnd.NextDouble() < 0.0008 ? Noise(rnd) * 3f : 0f;
            longer[i] = hiss * (0.8f + 0.2f * Sine(0.7f * t)) + hum + crackle;
        }
        return MakeLoop(longer, 2f, 0.3f);
    }

    // V0.7.19 : "ploc" d'une goutte qui tombe dans une flaque : un petit claquement, puis une bulle dont la note monte vite.
    static float[] Ploc(System.Random rnd)
    {
        var d = Buffer(0.22f);
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            phase += Mathf.Lerp(700f, 2100f, Mathf.Min(1f, t / 0.035f)) / Rate;
            float click = t < 0.004f ? Noise(rnd) * (1f - t / 0.004f) * 0.5f : 0f;
            d[i] = Sine(phase) * AD(t, 0.002f, 0.045f) * 0.8f + click;
        }
        return d;
    }

    // V0.7.19 : eau qui jaillit d'un pommeau (boucle) : souffle filtré, quelques éclaboussures.
    static float[] Shower(System.Random rnd)
    {
        var longer = Buffer(2.4f);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < longer.Length; i++)
        {
            float t = (float)i / Rate;
            float hiss = bp.Process(Noise(rnd), 2600f, 1.2f) * 0.55f + lp.Process(Noise(rnd), 5000f) * 0.35f;
            float splash = rnd.NextDouble() < 0.002 ? Noise(rnd) * 1.5f : 0f;
            longer[i] = hiss * (0.85f + 0.15f * Sine(1.3f * t)) + splash;
        }
        return MakeLoop(longer, 2f, 0.3f);
    }

    // Oreilles qui sifflent après une explosion toute proche : sifflement aigu, légèrement battant, qui s'éteint lentement.
    static float[] Tinnitus()
    {
        var d = Buffer(4f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Min(1f, t / 0.05f) * Mathf.Pow(Mathf.Clamp01(1f - t / 4f), 1.6f);
            d[i] = (Sine(3900f * t) + 0.35f * Sine(3912f * t)) * env;
        }
        return d;
    }

    // Pouf de cirque du Fou : bouffée d'air feutrée, sifflet à coulisse qui monte et petit coup de klaxon de clown.
    static float[] FouPoof(System.Random rnd)
    {
        var d = Buffer(0.75f);
        var lp = new LowPass();
        var hornLp = new LowPass();
        var bp = new BandPass();
        float whistle = 0f, horn = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float puff = lp.Process(Noise(rnd), Mathf.Lerp(2500f, 400f, Mathf.Min(1f, t / 0.25f))) * AD(t, 0.004f, 0.18f) * 1.6f;
            // Sifflet : glissando de 600 à 1900 Hz, avec un léger vibrato.
            float wf = Mathf.Lerp(600f, 1900f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.03f) / 0.3f))) * (1f + 0.012f * Mathf.Sin(TwoPi * 7f * t));
            whistle += wf / Rate;
            float whistleEnv = ASR(t - 0.03f, 0.02f, 0.08f, 0.36f);
            float flute = (Sine(whistle) + 0.08f * Sine(whistle * 2f) + bp.Process(Noise(rnd), wf, 0.15f) * 0.15f) * whistleEnv * 0.45f;
            // Klaxon « pouet » nasillard en fin de son.
            horn += 330f / Rate;
            float honk = hornLp.Process(Saw(horn) + Square(horn * 1.005f) * 0.5f, 1800f) * ASR(t - 0.42f, 0.01f, 0.06f, 0.22f) * 0.35f;
            d[i] = puff + flute + honk;
        }
        return d;
    }

    // Ressort cartoon : "boïng" qui monte puis vibre.
    static float[] Spring(System.Random rnd)
    {
        var d = Buffer(0.7f);
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = Mathf.Lerp(140f, 520f, Mathf.Min(1f, t / 0.12f)) * (1f + 0.18f * Mathf.Sin(TwoPi * 22f * t) * Decay(t, 0.3f));
            phase += f / Rate;
            d[i] = (Sine(phase) + 0.35f * Sine(phase * 2.01f)) * AD(t, 0.005f, 0.28f) + Noise(rnd) * AD(t, 0.001f, 0.01f) * 0.3f;
        }
        return d;
    }

    // Cloche Décorative : tintement clair et cristallin, distinct de La Cloche (plus aigu, deux coups rapprochés).
    static float[] BellDeco(System.Random rnd)
    {
        var d = Buffer(2.6f);
        (float ratio, float amp, float decay)[] partials = { (1f, 0.8f, 1.4f), (2.76f, 0.45f, 0.7f), (5.4f, 0.25f, 0.35f), (8.93f, 0.12f, 0.2f) };
        foreach (float start in new[] { 0f, 0.22f })
        {
            float f = start == 0f ? 1320f : 1480f;
            int from = Mathf.RoundToInt(start * Rate);
            for (int i = from; i < d.Length; i++)
            {
                float t = (float)(i - from) / Rate, s = 0f;
                foreach (var (ratio, amp, decay) in partials) s += Sine(f * ratio * t) * amp * Decay(t, decay);
                s += Noise(rnd) * Decay(t, 0.003f) * 0.3f;
                d[i] += s * (start == 0f ? 1f : 0.7f);
            }
        }
        return d;
    }

    // Cri de souffrance de La Reine : long gémissement qui monte puis se brise, voix éraillée.
    static float[] DameWail(System.Random rnd)
    {
        var d = Buffer(1.6f);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = Mathf.Lerp(260f, 520f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.7f))) - Mathf.Max(0f, t - 1f) * 300f;
            pitch *= 1f + 0.07f * Mathf.Sin(TwoPi * 6.5f * t) + 0.02f * Noise(rnd);
            phase += pitch / Rate;
            float src = Saw(phase) + Noise(rnd) * 0.5f;
            float s = f1.Process(src, 800f, 0.15f) + f2.Process(src, 2300f, 0.2f) * 0.6f;
            d[i] = s * ASR(t, 0.08f, 0.5f, 1.6f);
        }
        return d;
    }

    // Galop : trois sabots qui frappent le sol, sourds et claquants.
    static float[] CavalierGallop(System.Random rnd)
    {
        var d = Buffer(0.45f);
        var lp = new LowPass();
        foreach (float start in new[] { 0f, 0.09f, 0.2f })
        {
            int from = Mathf.RoundToInt(start * Rate);
            for (int i = from; i < d.Length; i++)
            {
                float t = (float)(i - from) / Rate;
                d[i] += Sine((95f - 40f * t) * t) * AD(t, 0.001f, 0.05f) + lp.Process(Noise(rnd), 1800f) * AD(t, 0.0005f, 0.02f) * 1.4f
                    + Sine(820f * t) * AD(t, 0.0005f, 0.012f) * 0.4f;
            }
        }
        return d;
    }

    // Cris du Cavalier : hennissement rauque (alerte), ou hurlement strident qui monte (terreur).
    static float[] CavalierCry(System.Random rnd, bool terror)
    {
        float length = terror ? 1.3f : 1.1f;
        var d = Buffer(length);
        var f1 = new BandPass();
        var f2 = new BandPass();
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float pitch = terror
                ? Mathf.Lerp(380f, 1100f, Mathf.SmoothStep(0f, 1f, t / length)) * (1f + 0.03f * Mathf.Sin(TwoPi * 11f * t))
                : (480f + 220f * Mathf.Abs(Mathf.Sin(TwoPi * 7f * t)) * Mathf.Clamp01(1f - t / length)) * (1f - 0.3f * t / length);
            phase += pitch / Rate;
            float src = Saw(phase) + Square(phase * 0.5f) * 0.3f + Noise(rnd) * (terror ? 0.3f : 0.6f);
            float s = f1.Process(src, terror ? 1800f : 900f, 0.15f) + f2.Process(src, terror ? 3600f : 2200f, 0.2f) * 0.6f;
            d[i] = s * ASR(t, 0.03f, 0.35f, length);
        }
        return d;
    }

    // Masse d'armes qui s'abat : souffle, puis choc lourd et sourd.
    static float[] CavalierStrike(System.Random rnd)
    {
        var d = Buffer(0.7f);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float whoosh = bp.Process(Noise(rnd), Mathf.Lerp(500f, 1600f, Mathf.Clamp01(t / 0.15f)), 0.4f) * ASR(t, 0.06f, 0.05f, 0.15f);
            float u = t - 0.15f;
            float hit = u < 0f ? 0f : Sine((60f - 25f * u) * u) * AD(u, 0.002f, 0.18f) * 1.4f + lp.Process(Noise(rnd), 1200f) * AD(u, 0.001f, 0.08f);
            d[i] = whoosh + hit;
        }
        return d;
    }

    // Masse qui frappe le sol : impact grave et terre qui retombe.
    static float[] CavalierStomp(System.Random rnd)
    {
        var d = Buffer(0.8f);
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            d[i] = Sine((55f - 20f * t) * t) * AD(t, 0.002f, 0.2f) * 1.3f + lp.Process(Noise(rnd), 900f) * AD(t, 0.001f, 0.12f)
                + lp.Process(Noise(rnd), 2500f) * ASR(t - 0.1f, 0.05f, 0.3f, 0.6f) * 0.25f;
        }
        return d;
    }

    // Sonnerie du Réveil (boucle) : marteau qui frappe deux cymbales par saccades, très vite.
    static float[] ReveilAlarm(System.Random rnd)
    {
        var d = Buffer(1f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            // Rafales de frappes (18 par seconde), coupées brièvement : le mécanisme accroche.
            float u = Mathf.Repeat(t * 18f, 1f) / 18f;
            int strike = Mathf.FloorToInt(t * 18f);
            bool gap = Mathf.Repeat(t, 0.5f) > 0.42f;
            float f = strike % 2 == 0 ? 2350f : 2620f;
            float ring = Sine(f * u) * Decay(u, 0.03f) + Sine(f * 2.7f * u) * Decay(u, 0.015f) * 0.5f + Noise(rnd) * Decay(u, 0.002f) * 0.4f;
            d[i] = gap ? 0f : ring;
        }
        return d;
    }

    // Explosion du Réveil : déflagration grave, éclats métalliques et ressorts qui sautent.
    static float[] ReveilBoom(System.Random rnd)
    {
        var d = Buffer(1.6f);
        var lp = new LowPass();
        var lp2 = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float blast = lp.Process(Noise(rnd), Mathf.Lerp(3000f, 300f, Mathf.Min(1f, t / 0.6f))) * AD(t, 0.002f, 0.35f) * 1.8f;
            float thump = Sine((70f - 35f * t) * t) * AD(t, 0.002f, 0.3f) * 1.2f;
            float shards = rnd.NextDouble() < 0.004 * Decay(t, 0.4f) ? Noise(rnd) * 2f : 0f;
            float boing = t > 0.25f ? Sine((300f + 120f * Mathf.Sin(TwoPi * 18f * t)) * t) * AD(t - 0.25f, 0.005f, 0.25f) * 0.25f : 0f;
            d[i] = blast + thump + lp2.Process(shards, 6000f) + boing;
        }
        return d;
    }

    // Coup d'épée : sifflement de la lame qui fend l'air, puis choc sourd et tranchant.
    static float[] RoiSlash(System.Random rnd)
    {
        var d = Buffer(0.8f);
        var bp = new BandPass();
        var lp = new LowPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float whoosh = bp.Process(Noise(rnd), Mathf.Lerp(900f, 3200f, Mathf.Clamp01(t / 0.2f)), 0.3f) * ASR(t, 0.08f, 0.06f, 0.22f);
            float u = t - 0.2f;
            float hit = u < 0f ? 0f : Sine((80f - 30f * u) * u) * AD(u, 0.002f, 0.12f) * 1.2f
                + lp.Process(Noise(rnd), 2200f) * AD(u, 0.001f, 0.06f) + Sine(1900f * u) * AD(u, 0.001f, 0.08f) * 0.3f;
            d[i] = whoosh * 1.4f + hit;
        }
        return d;
    }

    // ---------- Glyphes et Tête de Cloche (V0.6) ----------

    // Alerte terrifiante propre à chaque glyphe (moins de 2 secondes) :
    // 0 "Assis !" : sirène qui s'effondre en grinçant, accord métallique dissonant ;
    // 1 "A la niche !" : hurlement d'alarme qui monte et retombe, glas désaccordé ;
    // 2 "Aboie !" : trois aboiements rauques et saturés, de plus en plus aigus.
    static float[] GlyphAlert(System.Random rnd, int type)
    {
        float length = type == 1 ? 1.9f : type == 0 ? 1.7f : 1.5f;
        var d = Buffer(length);
        var bp = new BandPass();
        var bp2 = new BandPass();
        var lp = new LowPass();
        float phaseA = 0f, phaseB = 0f, phaseC = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float k = t / length;
            float s = 0f;
            switch (type)
            {
                case 0:
                {
                    float f = Mathf.Lerp(1350f, 260f, Mathf.Pow(k, 0.7f)) * (1f + 0.04f * Sine(7f * t));
                    phaseA += f / Rate; phaseB += f * 1.06f / Rate; phaseC += f * 1.41f / Rate;
                    s = (Saw(phaseA) + Saw(phaseB) * 0.8f + Square(phaseC) * 0.35f) * 0.4f;
                    s = bp.Process(s, f * 2.2f, 0.35f) * 1.4f + s * 0.4f;
                    s += lp.Process(Noise(rnd), 180f) * Decay(t, 0.08f) * 3f;
                    s *= ASR(t, 0.01f, 0.35f, length);
                    break;
                }
                case 1:
                {
                    float sweep = Mathf.Sin(Mathf.PI * k);
                    float f = 320f + 620f * sweep;
                    phaseA += f * (1f + 0.012f * Sine(5.5f * t)) / Rate;
                    phaseB += f * 0.5f * 1.013f / Rate;
                    s = (Sine(phaseA) + Sine(phaseA * 2f) * 0.35f + Saw(phaseB) * 0.3f) * 0.6f;
                    // Glas désaccordé au départ.
                    s += (Sine(146.8f * t) + Sine(155.6f * 1.19f * t) * 0.6f + Sine(146.8f * 2.76f * t) * 0.3f) * Decay(t, 0.6f) * 0.5f;
                    s += bp.Process(Noise(rnd), f * 3f, 0.6f) * 0.15f * sweep;
                    s *= ASR(t, 0.04f, 0.4f, length);
                    break;
                }
                default:
                {
                    // Trois aboiements : attaque brutale, voix rauque (carré grave filtré) et souffle bruité.
                    float local = Mathf.Repeat(t, 0.5f);
                    int bark = Mathf.Min(2, Mathf.FloorToInt(t / 0.5f));
                    float env = local < 0.32f ? AD(local, 0.008f, 0.09f) : 0f;
                    float f = (170f + bark * 45f) * (1f + 0.6f * Decay(local, 0.05f));
                    phaseA += f / Rate;
                    float voice = Square(phaseA) * 0.7f + Saw(phaseA * 2.02f) * 0.4f;
                    voice = bp.Process(voice, 900f + bark * 250f, 0.5f) * 1.6f + bp2.Process(voice, 2400f, 0.7f) * 0.6f;
                    s = (voice + lp.Process(Noise(rnd), 3500f) * 0.5f) * env;
                    s = Mathf.Clamp(s * 2.5f, -1f, 1f);
                    break;
                }
            }
            d[i] = s;
        }
        return d;
    }

    // La Tête de Cloche frappe sa tête : choc sourd du marteau, puis une grosse cloche fêlée (partiels graves inharmoniques,
    // battements), qui résonne longtemps.
    static float[] TeteBell(System.Random rnd)
    {
        var d = Buffer(2.6f);
        const float f = 74f;
        (float ratio, float amp, float decay)[] partials =
        {
            (0.5f, 0.6f, 1.8f), (1f, 0.9f, 1.4f), (1.18f, 0.7f, 1.1f), (1.53f, 0.45f, 0.8f),
            (2.03f, 0.5f, 0.7f), (2.61f, 0.3f, 0.45f), (3.27f, 0.22f, 0.3f), (4.43f, 0.12f, 0.2f),
        };
        var lp = new LowPass();
        var crack = new BandPass();
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float s = 0f;
            foreach (var (ratio, amp, decay) in partials)
                s += Sine(f * ratio * t * (1f + 0.003f * Sine(3.1f * t))) * amp * Decay(t, decay) * (0.8f + 0.2f * Sine(2.3f * ratio * t));
            // Fêlure : bruit métallique qui grésille dans la résonance.
            s += crack.Process(Noise(rnd), 1900f, 0.15f) * Decay(t, 0.5f) * 0.25f;
            // Coup de marteau.
            s += lp.Process(Noise(rnd), 900f) * Decay(t, 0.02f) * 2.5f;
            d[i] = s * Mathf.Clamp01((2.6f - t) / 0.4f);
        }
        return d;
    }
}
