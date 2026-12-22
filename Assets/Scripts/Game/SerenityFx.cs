using System.Collections.Generic;
using UnityEngine;

// GDD 3.7 (V0.9.2) : effets liés au manque de sérénité, chez le seul joueur concerné (rien sur le réseau). Moins il a de sérénité,
// plus il subit d'effets : grain (FilmGrain), traits gris gribouillés (shader ChalkLine, WorldBuilder.ChalkTiles), lettres de
// l'interface (TextShake), miasme noir autour des yeux du décor et pupilles agrandies (shaders Miasma et SlimePupil), voix des
// autres joueurs plus graves (VoiceChat), vision latérale élargie (ici).
// - Jamais dans le menu du lobby ni dans le Tutoriel ; retirés progressivement à la mort du joueur et en fin de partie ; aucun
//   pendant les 10 secondes qui suivent une réanimation (GameSession.SerenityFxTarget).
// - Progressifs : le niveau suit la sérénité en douceur (constante de temps Ease), jamais par à-coups.
[DefaultExecutionOrder(1000)]
public class SerenityFx : MonoBehaviour
{
    const float Ease = 1.2f;
    // Effet 7 : sous 50 de sérénité, champ de vision horizontal élargi jusqu'à 45 % de plus (à 0 de sérénité).
    const float WideView = 0.45f;
    // Effet 3 : tremblement des lettres jusqu'à 6 fois plus ample, et 2 fois plus rapide, à 0 de sérénité.
    public const float TextAmplitudeBoost = 5f, TextRateBoost = 1f;
    // Effet 2 : traits gris jusqu'à 3 fois plus rapides à 0 de sérénité.
    const float ChalkSpeedBoost = 2f;
    // Effet 6 : sous 20 de sérénité, voix jusqu'à 40 % plus graves (rapport de hauteur 0,6 à 0 de sérénité).
    const float LowestVoice = 0.6f;
    // Effet 8 (V0.9.2) : sous 50 de sérénité, musiques plus graves, jusqu'au rapport 0,75 à 0 de sérénité.
    const float LowestMusic = 0.75f;

    // 0 (sérénité pleine, ou aucun effet) à 1 (0 de sérénité), lissé.
    public static float Level { get; private set; }
    // Sous 50 de sérénité : 0 à 50, 1 à 0.
    public static float Below50 => Mathf.Clamp01((Level - 0.5f) * 2f);
    // Sous 20 de sérénité : 0 à 20, 1 à 0.
    public static float Below20 => Mathf.Clamp01((Level - 0.8f) / 0.2f);
    // Effet 1 : grain augmenté de 200 % à 0 de sérénité (multiplicateur du réglage du joueur).
    public static float GrainBoost => 1f + 2f * Level;
    // Effet 6 : rapport de hauteur des voix des autres joueurs (1 : inchangées).
    public static float VoicePitch => Mathf.Lerp(1f, LowestVoice, Below20);
    // Effet 8 : rapport de hauteur de toutes les musiques (1 : inchangées).
    public static float MusicPitch => Mathf.Lerp(1f, LowestMusic, Below50);
    // Effet 3 : avance supplémentaire de l'horloge des lettres (en pas de TextShake).
    public static float TextClock { get; private set; }

    static readonly int ChalkTimeId = Shader.PropertyToID("_ChalkExtraTime"), ChalkDreadId = Shader.PropertyToID("_ChalkDread"),
        ChalkRevealId = Shader.PropertyToID("_ChalkReveal"), MiasmaId = Shader.PropertyToID("_Miasma"), PupilId = Shader.PropertyToID("_PupilDread");

    // Effet 4 : miasmes des yeux, affichés seulement quand ils peuvent se voir (sous 50 de sérénité).
    static readonly List<Renderer> miasmas = new List<Renderer>();
    static bool miasmaShown;

    public static void RegisterMiasma(Renderer r)
    {
        if (r == null) return;
        miasmas.Add(r);
        r.enabled = miasmaShown;
    }

    float chalkTime;
    Camera widened;

    public static void Attach(GameObject host) => host.AddComponent<SerenityFx>();

    void Update()
    {
        float target = 0f;
        var session = GameSession.Instance;
        var net = NetworkGame.Instance;
        if (session != null && net != null && net.InGame) target = session.SerenityFxTarget;
        float dt = Time.deltaTime;
        Level = Mathf.Lerp(Level, target, 1f - Mathf.Exp(-dt / Ease));
        if (target <= 0f && Level < 0.002f) Level = 0f;

        chalkTime += dt * ChalkSpeedBoost * Level;
        TextClock += Time.unscaledDeltaTime * TextShake.Rate * TextRateBoost * Level;
        Shader.SetGlobalFloat(ChalkTimeId, chalkTime);
        Shader.SetGlobalFloat(ChalkDreadId, Level);
        Shader.SetGlobalFloat(ChalkRevealId, Below50);
        Shader.SetGlobalFloat(MiasmaId, Below50);
        Shader.SetGlobalFloat(PupilId, Level);

        bool show = Below50 > 0.001f;
        if (show != miasmaShown)
        {
            miasmaShown = show;
            miasmas.RemoveAll(r => r == null);
            foreach (var r in miasmas) r.enabled = show;
        }
    }

    // Effet 7 : après tous les réglages de la caméra (OrbitCamera), son champ horizontal est élargi (la hauteur ne change pas).
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (widened != null && widened != cam) widened.ResetProjectionMatrix();
        widened = null;
        if (cam == null) return;
        cam.ResetProjectionMatrix();
        float wide = WideView * Below50;
        if (wide <= 0.0005f) return;
        Matrix4x4 p = cam.projectionMatrix;
        p.m00 /= 1f + wide;
        cam.projectionMatrix = p;
        widened = cam;
    }
}
