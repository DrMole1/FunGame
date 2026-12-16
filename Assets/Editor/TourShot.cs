using System.Collections.Generic;
using UnityEngine;

// Tournage (outil d'éditeur, absent des builds) : La Tour s'éloigne de la caméra, filmée en trois plans d'une seconde sous trois
// angles (de dos, de trois quarts arrière en plongée, de trois quarts arrière en contre-plongée), caméras fixes qui la suivent
// du regard : on la voit rapetisser (TrackingShots). Une vraie Tour (Entity.Create) que la partie ne connaît pas : sans simulation, elle avance ici en ligne droite
// à sa vitesse de marche, et son affichage (Present : marche, pas) est mené image par image. Elle marche déjà pendant la
// dernière mise en place, pour être lancée à la première image tournée.
public static class TourShot
{
    public static string OutputPath = "C:/Users/basti/Videos/FunGame/Tour_Echiquier";
    public static float Speed = GameRules.BaseSpeed * GameRules.TourWalkMultiplier;
    public static float PreRoll = 1.3f;          // secondes de marche avant la première image (pendant la mise en place)
    public static string Log = "";

    public static Tour Tower;
    static Vector3 start, dir;
    static int lastFrame, warmFrames;
    static readonly List<TrackingShots.Shot> shots = new List<TrackingShots.Shot>();

    // Position de la Tour 't' secondes après la première image tournée.
    public static Vector3 At(float t) => start + dir * (Speed * t);

    // Pose la Tour en 'from', marchant vers 'direction', et lance les trois plans.
    public static void Begin(Vector3 from, Vector3 direction, bool record) => Begin(from, direction, record, null);

    // Variante : caméras imposées (une par plan, par exemple trouvées par TourSpotSearch), toutes au même champ 'fov'.
    public static void Begin(Vector3 from, Vector3 direction, bool record, Vector3[] cams, float fov = 46f)
    {
        Clear();
        start = from;
        dir = new Vector3(direction.x, 0f, direction.z).normalized;
        Tower = Entity.Create<Tour>(null, 950, At(-PreRoll), Quaternion.LookRotation(dir).eulerAngles.y, null);
        Tower.name = "Tour_Tournage";
        shots.Clear();
        Vector3 up = Vector3.up;
        // Caméras fixes (ni zoom ni avancée) : la Tour (4,3 m de haut, masse comprise) rapetisse en s'éloignant.
        // 1 : de dos, à hauteur d'homme.
        Vector3 c1 = At(0f) - dir * 6.6f + up * 2.0f;
        shots.Add(new TrackingShots.Shot(c1, c1, dir, 46f, 46f));
        // 2 : de trois quarts arrière droit (35°), en plongée.
        Vector3 c2 = At(1f) + (Quaternion.Euler(0f, 35f, 0f) * -dir) * 6.2f + up * 5.0f;
        shots.Add(new TrackingShots.Shot(c2, c2, dir, 48f, 48f));
        // 3 : de trois quarts arrière gauche (-35°), en contre-plongée.
        Vector3 c3 = At(2f) + (Quaternion.Euler(0f, -35f, 0f) * -dir) * 5.4f + up * 0.5f;
        shots.Add(new TrackingShots.Shot(c3, c3, dir, 54f, 54f));
        if (cams != null)
        {
            shots.Clear();
            foreach (var c in cams) shots.Add(new TrackingShots.Shot(c, c, dir, fov, fov));
        }
        // Projecteurs de tournage (sans objet visible), portés par la Tour : l'endroit, sans lampe à 6 m, est sombre.
        AddLight("Projecteur_Principal", new Vector3(2.2f, 4.2f, -3.2f), new Color(1f, 0.93f, 0.82f), 1.9f, 60f, LightShadows.Soft);
        AddLight("Projecteur_Debouchage", new Vector3(-2.8f, 2.2f, -3f), new Color(0.75f, 0.82f, 1f), 0.7f, 70f, LightShadows.None);
        AddLight("Projecteur_ContreJour", new Vector3(0.5f, 4.5f, 3.5f), new Color(1f, 0.85f, 0.7f), 1.3f, 60f, LightShadows.None);
        lastFrame = -1;
        warmFrames = 0;
        Log = "";
        Camera.onPreCull += PreCull;
        Camera.onPreCull += FogOn;
        Camera.onPostRender += FogOff;
        TrackingShots.OutputPath = OutputPath;
        TrackingShots.Begin(shots, record);
        TrackingShots.LookAt = Look;
    }

    static void AddLight(string name, Vector3 local, Color color, float intensity, float angle, LightShadows shadows)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(Tower.transform, false);
        l.transform.localPosition = local;
        l.transform.rotation = Quaternion.LookRotation(Tower.transform.position + Vector3.up * 2f - l.transform.position);
        l.type = LightType.Spot;
        l.spotAngle = angle;
        l.range = 16f;
        l.color = color;
        l.intensity = intensity;
        l.shadows = shadows;
        l.renderMode = LightRenderMode.ForcePixel;
    }

    // Brouillard du jeu (recalculé à chaque image par GameSession) multiplié par ce facteur le temps du rendu, puis rendu au jeu :
    // filmée de loin, la Tour garde la lisibilité qu'elle aurait de près (à 26 m, le brouillard normal l'efface).
    public static float FogScale = 1f;
    // De même, lumières de la scène (sauf les projecteurs de la Tour) et lumière ambiante multipliées par ce facteur.
    public static float LightScale = 1f;
    static float fogSaved = -1f;
    static Light[] sceneLights;
    static float[] lightSaved;
    static Color ambientSaved;

    static void FogOn(Camera cam)
    {
        if (cam != Camera.main || fogSaved >= 0f) return;
        fogSaved = RenderSettings.fogDensity;
        RenderSettings.fogDensity = fogSaved * FogScale;
        if (LightScale == 1f) return;
        if (sceneLights == null)
        {
            var all = new List<Light>();
            foreach (var l in Object.FindObjectsOfType<Light>()) if (Tower == null || !l.transform.IsChildOf(Tower.transform)) all.Add(l);
            sceneLights = all.ToArray();
            lightSaved = new float[sceneLights.Length];
        }
        for (int i = 0; i < sceneLights.Length; i++)
            if (sceneLights[i] != null) { lightSaved[i] = sceneLights[i].intensity; sceneLights[i].intensity *= LightScale; }
        ambientSaved = RenderSettings.ambientLight;
        RenderSettings.ambientLight = ambientSaved * LightScale;
    }

    static void FogOff(Camera cam)
    {
        if (fogSaved < 0f || cam != Camera.main) return;
        RenderSettings.fogDensity = fogSaved;
        fogSaved = -1f;
        if (LightScale == 1f || sceneLights == null) return;
        for (int i = 0; i < sceneLights.Length; i++) if (sceneLights[i] != null) sceneLights[i].intensity = lightSaved[i];
        RenderSettings.ambientLight = ambientSaved;
    }

    public static void Clear()
    {
        Camera.onPreCull -= PreCull;
        Camera.onPreCull -= FogOn;
        Camera.onPostRender -= FogOff;
        if (fogSaved >= 0f) FogOff(Camera.main);
        fogSaved = -1f;
        sceneLights = null;
        if (Tower != null) Object.Destroy(Tower.gameObject);
        Tower = null;
    }

    // Visée : le haut du corps de la Tour (plus bas en plongée, plus haut en contre-plongée).
    static Vector3 Look(int shot, float k)
    {
        if (Tower == null) return Vector3.zero;
        float h = shot == 0 ? 2.1f : shot == 1 ? 2.0f : 2.4f;
        return Tower.transform.position + Vector3.up * h;
    }

    // Avant TrackingShots (même événement, abonné avant lui) : place la Tour sur sa ligne, puis l'anime.
    static void PreCull(Camera cam)
    {
        if (Tower == null) { Clear(); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        float t;
        if (TrackingShots.Rolling) t = TrackingShots.ShotIndex + TrackingShots.ShotProgress * TrackingShots.ShotTime;
        else if (TrackingShots.Running && TrackingShots.ShotIndex == 0) t = Mathf.Min(0f, -PreRoll + warmFrames++ / 30f);
        else t = -PreRoll;
        Tower.transform.SetPositionAndRotation(At(t), Quaternion.LookRotation(dir));
        Tower.Present(true, 1f / 30f);
        if (!TrackingShots.Running && Log.Length == 0) Log = "fin à " + t.ToString("0.00") + " s";
    }
}
