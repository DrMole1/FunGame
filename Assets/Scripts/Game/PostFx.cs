using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Effets post-process (GDD chapitre 12, V0.6.13), toujours actifs et superposés. Chaque effet tient dans sa propre partie de
// code, pour pouvoir le retirer sans toucher au reste :
//   FX1 vignette irrégulière, FX4 image qui tremble (pulsations cardiaques), FX5 couleurs qui se séparent (près d'un
//   Cauchemar) : shader plein écran FunGame/OldFilm (PostFxCamera).
//   FX6 écrans du Hub façon vieux moniteur (CrtScreen) ; FX7 poussière en suspension (PostFxCamera) ; FX8 bandes noires de
//   cinéma pendant les cinématiques de Game Over (PostFxCamera).
public static class PostFx
{
    // Réglés par GameSession : proximité du Cauchemar le plus proche (0 à 1, FX5) et cinématique de Game Over (FX8).
    public static float NightmareProximity;
    public static bool GameOverCinematic;
    // V0.7.8 : FX10 Cell Shading appliqué en permanence (les commandes "/fx10" et "/fx11" ont été retirées). FX11 Soft Shading
    // reste dans le shader (passe 1) mais n'est plus activable en jeu.
    public static bool CellShading = true, SoftShading;

    // ---------- FX6 : texture de vieux moniteur (lignes de balayage, bords bombés assombris) ----------

    static Texture2D crtTexture;

    public static Texture2D CrtTexture()
    {
        if (crtTexture != null) return crtTexture;
        const int w = 128, h = 256;
        crtTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "VieuxMoniteur", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                // Ligne de balayage : une rangée sombre sur trois.
                float scan = y % 3 == 0 ? 0.42f : y % 3 == 1 ? 0.12f : 0f;
                // Bords bombés : l'écran s'assombrit en s'arrondissant vers les coins.
                float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
                float bulge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, r)) * 0.85f;
                float a = Mathf.Clamp01(scan + bulge - scan * bulge);
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
        crtTexture.SetPixels32(px);
        crtTexture.Apply();
        return crtTexture;
    }

    // Écran du Hub aux coins arrondis ('size' et 'corner' en mètres) : le calque suit l'arrondi de l'écran (transparent hors de
    // l'écran, sans pointe noire aux angles) et ses bords s'assombrissent le long de cet arrondi.
    static readonly Dictionary<string, Material> roundedCrt = new Dictionary<string, Material>();

    public static Material CrtMaterial(Vector2 size, float corner)
    {
        string key = size.x.ToString("F2") + "x" + size.y.ToString("F2") + "r" + corner.ToString("F2");
        if (roundedCrt.TryGetValue(key, out var cached) && cached != null) return cached;
        const int h = 256;
        int w = Mathf.Clamp(Mathf.RoundToInt(h * size.x / Mathf.Max(0.01f, size.y)), 32, 1024);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "VieuxMoniteur" + key, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        float pixel = size.y / h, fade = Mathf.Min(size.x, size.y) * 0.18f;
        Vector2 half = size * 0.5f;
        corner = Mathf.Min(corner, Mathf.Min(half.x, half.y));
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Point en mètres depuis le centre ; distance au bord du rectangle arrondi (positive à l'intérieur).
                var p = new Vector2(((x + 0.5f) / w - 0.5f) * size.x, ((y + 0.5f) / h - 0.5f) * size.y);
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - (half - Vector2.one * corner);
                float outside = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
                float inside = -outside;
                float mask = Mathf.Clamp01(inside / pixel + 0.5f);
                float scan = y % 3 == 0 ? 0.42f : y % 3 == 1 ? 0.12f : 0f;
                float bulge = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inside / fade))) * 0.85f;
                float a = Mathf.Clamp01(scan + bulge - scan * bulge) * mask;
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        var m = new Material(Shader.Find("Sprites/Default")) { name = "VieuxMoniteur", mainTexture = tex, color = Color.white };
        return roundedCrt[key] = m;
    }
}

// FX6 : écran d'un Hub (Logs, quota, gamelle, timer, Tableau de Manche...) façon vieux moniteur : lignes de balayage, bords
// bombés et image fantôme (une copie du texte, légèrement décalée et pâle).
public class CrtScreen : MonoBehaviour
{
    TextMesh main, ghost;
    GameObject overlay;

    public void Init(TextMesh text, Vector2 size, float corner)
    {
        main = text;
        // Calque posé juste devant le texte (on lit l'écran depuis son -Z), aux mêmes coins arrondis que l'écran.
        overlay = GameArt.Prim(PrimitiveType.Quad, transform, new Vector3(0f, 0f, -0.02f), new Vector3(size.x, size.y, 1f), PostFx.CrtMaterial(size, corner));
        overlay.name = "VieuxMoniteur";
        foreach (var c in overlay.GetComponentsInChildren<Collider>()) Destroy(c);
        overlay.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ghost = Instantiate(text.gameObject, text.transform.parent).GetComponent<TextMesh>();
        ghost.name = "TexteFantome";
        ghost.transform.localPosition = text.transform.localPosition + new Vector3(0.025f, -0.012f, 0.004f);
    }

    // V0.7.5 : autres textes du même écran (écran de la Control Room), chacun avec son image fantôme.
    readonly System.Collections.Generic.List<(TextMesh main, TextMesh ghost)> extras = new System.Collections.Generic.List<(TextMesh, TextMesh)>();

    public void AddText(TextMesh text)
    {
        var g = Instantiate(text.gameObject, text.transform.parent).GetComponent<TextMesh>();
        g.name = text.name + "Fantome";
        g.transform.localPosition = text.transform.localPosition + new Vector3(0.025f, -0.012f, 0.004f);
        extras.Add((text, g));
    }

    // V0.7.35 : lire TextMesh.text crée une nouvelle chaîne à chaque fois (environ 60 lectures par image sur tous les écrans, la
    // première source de déchets mémoire, donc des passages du ramasse-miettes qui figeaient le jeu dans le navigateur). Le texte
    // fantôme n'est recopié que si l'écran est visible, et au plus tous les 3 images (décalage invisible à l'œil).
    const int SyncEvery = 3;
    MeshRenderer mainRenderer;
    readonly System.Collections.Generic.List<MeshRenderer> extraRenderers = new System.Collections.Generic.List<MeshRenderer>();
    // Dernier texte recopié sur chaque fantôme (relire le fantôme créerait aussi une chaîne).
    string mainCopied;
    readonly System.Collections.Generic.List<string> extraCopied = new System.Collections.Generic.List<string>();

    static bool Seen(MeshRenderer r) => r != null && r.isVisible;

    static void SyncText(TextMesh from, TextMesh to, ref string copied)
    {
        string t = from.text;
        if (t == copied) return;
        copied = t;
        to.text = t;
    }

    void LateUpdate()
    {
        bool sync = Time.frameCount % SyncEvery == 0;
        for (int i = 0; i < extras.Count; i++)
        {
            var (m, g) = extras[i];
            if (m == null || g == null) continue;
            bool on = m.gameObject.activeSelf;
            if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on);
            if (!on) continue;
            if (extraRenderers.Count <= i) { extraRenderers.Add(null); extraCopied.Add(null); }
            if (extraRenderers[i] == null) extraRenderers[i] = m.GetComponent<MeshRenderer>();
            if (sync && Seen(extraRenderers[i]))
            {
                string copied = extraCopied[i];
                SyncText(m, g, ref copied);
                extraCopied[i] = copied;
            }
            Color e = m.color;
            g.color = new Color(e.r * 0.8f, e.g, e.b, e.a * (0.2f + 0.06f * Mathf.Sin(Time.time * 9f)));
        }
        if (ghost == null || !ghost.gameObject.activeSelf || main == null) return;
        if (mainRenderer == null) mainRenderer = main.GetComponent<MeshRenderer>();
        if (sync && Seen(mainRenderer)) SyncText(main, ghost, ref mainCopied);
        Color c = main.color;
        // L'image fantôme tremble à peine.
        ghost.color = new Color(c.r * 0.8f, c.g, c.b, c.a * (0.2f + 0.06f * Mathf.Sin(Time.time * 9f)));
    }
}

// Sur la caméra du jeu : FX10 / FX11 puis FX1, FX4 et FX5 (OnRenderImage), FX7 (poussière en suspension) et FX8 (bandes noires de cinéma).
[RequireComponent(typeof(Camera))]
public class PostFxCamera : MonoBehaviour
{
    static readonly int VignetteId = Shader.PropertyToID("_Vignette"), ShakeId = Shader.PropertyToID("_Shake"), SplitId = Shader.PropertyToID("_Split");
    Material film, shading;
    bool filmLooked, shadingLooked;
    const float LobbyVignette = 1.3f;
    // Menu du lobby, souris hors du panneau : les bords s'assombrissent puis s'éclaircissent en boucle, 1,5 s dans chaque sens.
    // Souris sur le panneau : retour progressif à la vignette normale du lobby, d'où la boucle repart ensuite.
    const float LobbyVignetteDark = 1.8f;
    // (V0.9.2 : aussi la demi-période de la respiration des néons de l'Échiquier, FlickerLight.)
    public const float LobbyPulseTime = 1.5f;
    float lobbyPulse;
    bool lobbyDarkening = true;

    static bool InLobby => NetworkGame.Instance != null && !NetworkGame.Instance.InGame;

    void UpdateLobbyPulse()
    {
        if (!InLobby || FilmGrain.MenuHover) lobbyDarkening = false;
        else if (lobbyPulse <= 0f) lobbyDarkening = true;
        else if (lobbyPulse >= 1f) lobbyDarkening = false;
        lobbyPulse = Mathf.MoveTowards(lobbyPulse, lobbyDarkening ? 1f : 0f, Time.unscaledDeltaTime / LobbyPulseTime);
    }

    float split;

    void Start()
    {
        BuildDust();
        BuildBars();
    }

    Material FilmMaterial
    {
        get
        {
            if (filmLooked) return film;
            filmLooked = true;
            var template = Resources.Load<Material>("Materials/OldFilm");
            Shader shader = template != null ? template.shader : Shader.Find("FunGame/OldFilm");
            if (shader != null && shader.isSupported) film = new Material(shader) { name = "VieuxFilm" };
            return film;
        }
    }

    // V0.7.8 : FX10 (passe 0) et FX11 (passe 1).
    Material Shading
    {
        get
        {
            if (shadingLooked) return shading;
            shadingLooked = true;
            var template = Resources.Load<Material>("Materials/Shading");
            Shader shader = template != null ? template.shader : Shader.Find("FunGame/Shading");
            if (shader != null && shader.isSupported) shading = new Material(shader) { name = "Shading" };
            return shading;
        }
    }

    void Update()
    {
        split = Mathf.MoveTowards(split, PostFx.NightmareProximity, Time.deltaTime * 1.5f);
        UpdateLobbyPulse();
        UpdateDust();
        UpdateBars();
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        // FX10 / FX11 d'abord : les effets de vieux film se posent par-dessus.
        int pass = PostFx.CellShading ? 0 : PostFx.SoftShading ? 1 : -1;
        if (pass >= 0 && Shading != null)
        {
            var shaded = RenderTexture.GetTemporary(src.descriptor);
            Graphics.Blit(src, shaded, shading, pass);
            Film(shaded, dst);
            RenderTexture.ReleaseTemporary(shaded);
            return;
        }
        Film(src, dst);
    }

    void Film(RenderTexture src, RenderTexture dst)
    {
        if (FilmMaterial == null)
        {
            Graphics.Blit(src, dst);
            return;
        }
        // Dans le menu du lobby (aucune partie en cours), la vignette est un peu plus marquée.
        film.SetFloat(VignetteId, InLobby ? Mathf.Lerp(LobbyVignette, LobbyVignetteDark, Mathf.SmoothStep(0f, 1f, lobbyPulse)) : 1f);
        // FX4 : seulement pendant les pulsations cardiaques, d'un pixel à deux selon la tension.
        float tension = OrbitCamera.HeartTension;
        film.SetFloat(ShakeId, tension > 0.05f ? Mathf.Lerp(1f, 2f, tension) : 0f);
        film.SetFloat(SplitId, split);
        Graphics.Blit(src, dst, film);
    }

    // ---------- FX7 : poussière en suspension ----------

    // Fines particules qui flottent autour du joueur ; elles ne brillent que dans la lumière des lampes (chaque particule
    // prend l'éclairage des lampes proches, mesuré quelques fois par seconde).
    const int DustCount = 220;
    const float DustBox = 9f, DustLightRefresh = 0.75f;
    ParticleSystem dust;
    ParticleSystem.Particle[] motes;
    readonly List<Light> nearLights = new List<Light>();
    float lightsAt = -10f;
    const float AllLightsRefresh = 5f;
    Light[] allLights;
    float allLightsAt = -10f;

    void BuildDust()
    {
        var go = new GameObject("PoussiereEnSuspension");
        go.transform.SetParent(transform, false);
        dust = go.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dust.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
        main.startColor = new Color(1f, 0.96f, 0.85f, 0f);
        main.maxParticles = DustCount;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.002f;
        var emission = dust.emission;
        emission.rateOverTime = DustCount / 8f;
        var shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(DustBox, DustBox * 0.5f, DustBox);
        shape.position = new Vector3(0f, 0f, DustBox * 0.35f);
        var noise = dust.noise;
        noise.enabled = true;
        noise.strength = 0.08f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.05f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GameArt.Spark;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        motes = new ParticleSystem.Particle[DustCount];
        ApplyDustDensity();
        ParticleDensity.Changed += ApplyDustDensity;
        dust.Play();
    }

    // V0.7.23 (Note 01) : réglage "Particules" (moins de poussière en "Peu" et "Très Peu").
    void ApplyDustDensity()
    {
        if (dust == null) return;
        int count = Mathf.Max(1, Mathf.RoundToInt(DustCount * ParticleDensity.DustFactor));
        var main = dust.main;
        main.maxParticles = count;
        var emission = dust.emission;
        emission.rateOverTime = count / 8f;
    }

    void OnDestroy() => ParticleDensity.Changed -= ApplyDustDensity;

    void UpdateDust()
    {
        if (dust == null || !dust.gameObject.activeInHierarchy) return;
        // V0.7.35 : la liste de toutes les lampes du monde (un grand tableau neuf à chaque recherche) n'est refaite que toutes les
        // 5 s, et sans tri ; le tri des lampes proches reste à 0,75 s. Avant, la recherche triée revenait toutes les 0,75 s.
        if (allLights == null || Time.time - allLightsAt > AllLightsRefresh)
        {
            allLightsAt = Time.time;
            allLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        }
        if (Time.time - lightsAt > DustLightRefresh)
        {
            lightsAt = Time.time;
            nearLights.Clear();
            Vector3 me = transform.position;
            foreach (var l in allLights)
                if (l != null && l.type == LightType.Point && l.isActiveAndEnabled && (l.transform.position - me).sqrMagnitude < (l.range + DustBox) * (l.range + DustBox))
                    nearLights.Add(l);
        }
        // Un rechargement des scripts en cours de partie (éditeur) vide ce tableau, qui n'est pas sérialisable, sans
        // rappeler Start : on le recrée au besoin.
        if (motes == null) motes = new ParticleSystem.Particle[DustCount];
        int n = dust.GetParticles(motes);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = motes[i].position;
            float lit = 0f;
            foreach (var l in nearLights)
            {
                if (l == null || !l.enabled) continue;
                float d = Vector3.Distance(p, l.transform.position);
                if (d < l.range) lit += l.intensity * (1f - d / l.range) * (1f - d / l.range);
            }
            // Apparition et disparition en douceur au long de leur vie.
            float life = motes[i].remainingLifetime / Mathf.Max(0.01f, motes[i].startLifetime);
            float fade = Mathf.Sin(Mathf.Clamp01(life) * Mathf.PI);
            float a = Mathf.Clamp01(lit * 0.5f) * fade * 0.85f;
            motes[i].startColor = new Color(1f, 0.95f, 0.82f, a);
        }
        dust.SetParticles(motes, n);
    }

    // ---------- FX8 : bandes noires de cinéma ----------

    const float BarHeight = 0.11f, BarSpeed = 0.6f;
    RectTransform topBar, bottomBar;
    float bars;

    void BuildBars()
    {
        var canvas = UiKit.CreateCanvas(transform, "BandesCinema", 95);
        topBar = Bar(canvas.transform, true);
        bottomBar = Bar(canvas.transform, false);
        UpdateBars();
    }

    // Même texture que les boutons (trace de pinceau aux bords irréguliers), en noir.
    static RectTransform Bar(Transform parent, bool top)
    {
        var go = new GameObject(top ? "BandeHaut" : "BandeBas", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        // Bien plus longue que l'écran : les extrémités du coup de pinceau (pointes noires) restent hors champ.
        rt.anchorMin = new Vector2(-0.35f, top ? 1f : 0f);
        rt.anchorMax = new Vector2(1.35f, top ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, top ? 0f : 1f);
        rt.sizeDelta = new Vector2(0f, 160f);
        UiKit.Paint(go, Color.black, top ? 71 : 73);
        go.GetComponent<Image>().raycastTarget = false;
        // Rectangle plein qui prolonge la bande hors de l'écran (le bord peint reste visible côté image).
        var fill = new GameObject("Plein", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(go.transform, false);
        var frt = (RectTransform)fill.transform;
        frt.anchorMin = new Vector2(0f, top ? 0.5f : -4f);
        frt.anchorMax = new Vector2(1f, top ? 5f : 0.5f);
        frt.offsetMin = frt.offsetMax = Vector2.zero;
        var img = fill.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;
        return rt;
    }

    void UpdateBars()
    {
        if (topBar == null) return;
        bool show = PostFx.GameOverCinematic;
        bars = Mathf.MoveTowards(bars, show ? 1f : 0f, Time.unscaledDeltaTime / BarSpeed);
        // Bandes rangées : rien à recalculer (l'interface n'est plus remise en page à chaque image).
        if (bars <= 0f && !topBar.gameObject.activeSelf) return;
        float k = Mathf.SmoothStep(0f, 1f, bars);
        var canvas = (RectTransform)topBar.parent;
        float h = canvas.rect.height * BarHeight;
        // Hauteur visible de chaque bande ; la bande glisse depuis le bord de l'écran.
        topBar.sizeDelta = new Vector2(0f, h * 1.2f);
        bottomBar.sizeDelta = new Vector2(0f, h * 1.2f);
        topBar.anchoredPosition = new Vector2(0f, -h * k + h * 0.2f * (1f - k));
        bottomBar.anchoredPosition = new Vector2(0f, h * k - h * 0.2f * (1f - k));
        topBar.gameObject.SetActive(k > 0.001f);
        bottomBar.gameObject.SetActive(k > 0.001f);
    }
}
