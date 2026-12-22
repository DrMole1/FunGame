using System.Collections.Generic;
using UnityEngine;

// Matériaux, textures procédurales et modèles 3D du jeu.
// Les matériaux de base sont dans Resources/Materials (créés par "FunGame/Configurer le jeu")
// pour que leurs shaders soient inclus dans le build WebGL.
public static class GameArt
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Material lit, litEmissive, unlit, outline, text3D;
    static Font font;

    // Image du titre dans le menu du lobby.
    public static Sprite TitleImage => Resources.Load<GameFonts>("GameFonts")?.titleImage;

    public static Font Font
    {
        get
        {
            if (font != null) return font;
            var fonts = Resources.Load<GameFonts>("GameFonts");
            font = fonts != null && fonts.main != null ? fonts.main : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    // GDD 19 (Note 01) : pas d'instanciation des matériaux éclairés sur Mac. Dans un navigateur sur puce Apple, la passe de base
    // instanciée et les passes de lampe (non instanciées) peuvent donner des profondeurs légèrement différentes : la lumière
    // manque alors par blocs. En WebGL, le système vient du navigateur ("Mac OS X..." ou "MacOS...").
    public static readonly bool IsMac = SystemInfo.operatingSystem.IndexOf("mac", System.StringComparison.OrdinalIgnoreCase) >= 0;
    static bool LitInstancing => !IsMac;

    static Material Template(ref Material field, string path, string fallbackShader)
    {
        if (field != null) return field;
        field = Resources.Load<Material>("Materials/" + path);
        if (field == null) field = new Material(Shader.Find(fallbackShader));
        return field;
    }

    public static Material Lit(string key, Color color, Texture tex = null, float gloss = 0.2f)
    {
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Template(ref lit, "Lit", "Standard")) { name = key, color = color };
        if (tex != null) m.mainTexture = tex;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = LitInstancing;
        return cache[key] = m;
    }

    public static Material Emissive(string key, Color color, Color emission)
    {
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Template(ref litEmissive, "LitEmissive", "Standard")) { name = key, color = color };
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        return cache[key] = m;
    }

    public static Material Unlit(string key, Color color)
    {
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Template(ref unlit, "Unlit", "Unlit/Color")) { name = key, color = color };
        return cache[key] = m;
    }

    public static Material Outline => Template(ref outline, "Outline", "FunGame/Outline");

    // Contour blanc de tous les objets interactifs visés.
    public static Material WhiteOutline
    {
        get
        {
            if (cache.TryGetValue("WhiteOutline", out var m) && m != null) return m;
            m = new Material(Outline) { name = "WhiteOutline" };
            m.SetColor("_Color", Color.white);
            return cache["WhiteOutline"] = m;
        }
    }

    // Texte 3D masqué par les murs (le matériau par défaut des polices s'affiche à travers tout).
    public static Material TextMaterial
    {
        get
        {
            if (text3D != null) return text3D;
            var template = Resources.Load<Material>("Materials/Text3D");
            text3D = template != null ? new Material(template) : new Material(Font.material);
            text3D.mainTexture = Font.material.mainTexture;
            Font.textureRebuilt -= OnFontRebuilt;
            Font.textureRebuilt += OnFontRebuilt;
            return text3D;
        }
    }

    static void OnFontRebuilt(Font f)
    {
        if (f == Font && text3D != null) text3D.mainTexture = f.material.mainTexture;
    }

    public static TextMesh CreateText(Transform parent, string name, Vector3 localPos, float charSize, Color color,
        TextAnchor anchor = TextAnchor.MiddleCenter, TextAlignment align = TextAlignment.Center)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = Font;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = anchor;
        tm.alignment = align;
        tm.color = color;
        tm.richText = true;
        go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial;
        return tm;
    }

    // ---------- Matériaux du décor ----------

    // Damier astiqué : très lisse, les lampes s'y reflètent.
    public static Material CheckerFloor => Lit("CheckerFloor", Color.white, Checker(256, 2, new Color(0.92f, 0.92f, 0.9f), new Color(0.05f, 0.05f, 0.05f)), 0.88f);
    public static Material CheckerWall => Lit("CheckerWall", new Color(0.85f, 0.85f, 0.85f), Checker(256, 2, Color.white, new Color(0.08f, 0.08f, 0.08f)), 0.8f);
    public static Material Concrete => Lit("Concrete", new Color(0.62f, 0.62f, 0.6f), Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
    // V0.7.14 (11.3) : murs du Château en briques noires et blanches (briques de 0,5 x 0,25 m à joints décalés, joint gris).
    public static Material BrickWall => Lit("BriquesNoirBlanc", new Color(0.85f, 0.85f, 0.85f), Bricks(256), 0.35f);
    // Murs des couloirs : shader d'insectes grouillants (Resources/Materials/InfestedWall, créé par GameSetup).
    public static Material InfestedWall
    {
        get
        {
            if (cache.TryGetValue("InfestedWall", out var m) && m != null) return m;
            var template = Resources.Load<Material>("Materials/InfestedWall");
            if (template == null) return Concrete;
            m = new Material(template) { name = "InfestedWall" };
            m.mainTexture = Noise("concrete", 128, 0.75f, 0.2f, 11);
            return cache["InfestedWall"] = m;
        }
    }
    // Parcelle d'insectes sur un mur en damier (Note 06, V0.4.10) : le même shader, découpé en silhouette de sablier
    // aux bords irréguliers d'après les UV de la parcelle.
    public static Material InsectPatch
    {
        get
        {
            if (cache.TryGetValue("InsectPatch", out var m) && m != null) return m;
            var template = Resources.Load<Material>("Materials/InfestedWall");
            if (template == null) return Concrete;
            m = new Material(template) { name = "InsectPatch" };
            m.mainTexture = Noise("concrete", 128, 0.75f, 0.2f, 11);
            m.SetFloat("_Patch", 1f);
            return cache["InsectPatch"] = m;
        }
    }
    // Faisceau laser animé (Resources/Materials/LaserBeam) : cœur concentré, ou halo diffus autour.
    public static Material LaserBeam(string key, float intensity, float corePower)
    {
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/LaserBeam");
        if (template == null) return Unlit(key, new Color(1f, 0.05f, 0.05f));
        m = new Material(template) { name = key };
        m.SetFloat("_Intensity", intensity);
        m.SetFloat("_CorePower", corePower);
        return cache[key] = m;
    }

    // Membres du décor : plâtre gris poussiéreux (Resources/Materials/DustyLimb).
    public static Material DustyLimb
    {
        get
        {
            if (cache.TryGetValue("DustyLimb", out var m) && m != null) return m;
            var template = Resources.Load<Material>("Materials/DustyLimb");
            m = template != null ? new Material(template) { name = "DustyLimb", enableInstancing = LitInstancing }
                                 : Lit("DustyLimb", new Color(0.4f, 0.39f, 0.37f), null, 0.05f);
            return cache["DustyLimb"] = m;
        }
    }

    // Matériau tiré d'un modèle de Resources/Materials (shader du jeu), avec repli si absent.
    static Material FromTemplate(string name, System.Func<Material> fallback)
    {
        if (cache.TryGetValue(name, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/" + name);
        m = template != null ? new Material(template) { name = name } : fallback();
        return cache[name] = m;
    }

    // Traits de craie animés dans les angles de l'Échiquier (WorldBuilder.Chalk) ; sans le shader, pas de traits.
    public static Material ChalkLine => FromTemplate("ChalkLine", () =>
    {
        var shader = Shader.Find("FunGame/ChalkLine");
        return shader != null ? new Material(shader) { name = "ChalkLine" } : null;
    });

    // Contour à la craie des boutons de menu survolés (ChalkOutline).
    public static Material ChalkUI => FromTemplate("ChalkUI", () =>
    {
        var shader = Shader.Find("FunGame/ChalkUI");
        return shader != null ? new Material(shader) { name = "ChalkUI" } : null;
    });

    // Effet de télévision de l'écran de chargement (LoadingTv) ; sans le shader, pas d'effet.
    public static Material LoadingTv => FromTemplate("LoadingTv", () =>
    {
        var shader = Shader.Find("FunGame/LoadingTv");
        return shader != null ? new Material(shader) { name = "LoadingTv" } : null;
    });

    // Câbles ronds des glyphes (WorldBuilder.Cable).
    public static Material Cable => FromTemplate("Cable", () =>
    {
        var shader = Shader.Find("FunGame/Cable");
        return shader != null ? new Material(shader) { name = "Cable" } : null;
    });

    // Forte lumière au ras des néons du labyrinthe (WorldBuilder.Neon) ; sans le shader, pas de lueur.
    public static Material NeonGlow => FromTemplate("NeonGlow", () => null);
    // Longs néons des salles uniques : quatre par salle, en carré fermé ; leur lueur est plus faible que celle d'un néon court.
    const float StripGlowShare = 0.3f;
    public static Material NeonGlowStrip
    {
        get
        {
            if (cache.TryGetValue("NeonGlowLong", out var m) && m != null) return m;
            Material glow = NeonGlow;
            if (glow == null) return null;
            m = new Material(glow) { name = "NeonGlowLong" };
            m.SetFloat("_Boost", glow.GetFloat("_Boost") * StripGlowShare);
            return cache["NeonGlowLong"] = m;
        }
    }

    // V0.9.2 : la même lueur, pour un néon qui respire (FlickerLight.Breathe) : elle grandit et s'intensifie avec lui.
    public static Material BreathingGlow(Material glow)
    {
        if (glow == null || !glow.HasProperty("_Breathes")) return glow;
        string key = "Respire" + glow.name;
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(glow) { name = glow.name + "Respire" };
        m.SetFloat("_Breathes", 1f);
        return cache[key] = m;
    }

    // Lueur qui se voit dans le noir (ni lumière ni brouillard) : yeux de La Tour.
    public static Material Glow(string key, Color color, float intensity)
    {
        if (cache.TryGetValue("Glow" + key, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/Glow");
        m = template != null ? new Material(template) : Unlit("GlowFallback" + key, color);
        m.name = "Glow" + key;
        m.SetColor("_Color", color);
        m.SetFloat("_Intensity", intensity);
        return cache["Glow" + key] = m;
    }

    // Fenêtres brutalistes (chapitre 10.3, V0.6.8) : vitre noire, ou allumée (s'éteint avec les néons pendant le Couvre Feu).
    public static Material WindowDark => Unlit("FenetreNoire", new Color(0.012f, 0.012f, 0.015f));
    public static Material WindowLit => Unlit("FenetreAllumee", Color.white);
    public static Material WindowStone => Lit("FenetrePierre", new Color(0.5f, 0.5f, 0.49f), Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);

    // Grain d'écran (shader FilmGrain) ; sans lui, pas de grain.
    public static Material FilmGrain => FromTemplate("FilmGrain", () =>
    {
        var shader = Shader.Find("FunGame/FilmGrain");
        return shader != null ? new Material(shader) { name = "FilmGrain" } : null;
    });
    // Battant ectoplasmique de la porte de la Zone 2.
    public static Material Ectoplasm => FromTemplate("Ectoplasm", () => Emissive("EctoFallback", new Color(0.1f, 0.3f, 0.7f), new Color(0.1f, 0.35f, 0.9f)));
    // Aura bleue des orbes activés.
    public static Material GhostAura => FromTemplate("GhostAura", () => Unlit("AuraFallback", new Color(0.2f, 0.5f, 1f)));

    // Matière fantomatique légèrement transparente, noire ou blanche (Resources/Materials/Translucent ; sinon opaque).
    public static Material Translucent(bool dark)
    {
        string key = dark ? "TranslucentBlack" : "TranslucentWhite";
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/Translucent");
        Color c = dark ? new Color(0.03f, 0.03f, 0.03f, 0.85f) : new Color(0.9f, 0.9f, 0.9f, 0.5f);
        m = template != null ? new Material(template) { name = key, color = c } : Lit(key, c, null, 0.9f);
        return cache[key] = m;
    }

    // Variante colorée de l'aura (Téléporteur, boule d'énergie).
    public static Material GhostAuraTinted(string key, Color color)
    {
        if (cache.TryGetValue("GhostAura" + key, out var m) && m != null) return m;
        m = new Material(GhostAura) { name = "GhostAura" + key };
        m.SetColor("_Color", color);
        m.color = color;
        return cache["GhostAura" + key] = m;
    }
    // Halo des Balises (Resources/Materials/BeaconHalo), sur le carré ci-dessous. Une matière par couleur.
    public static Material BeaconHalo(string key, Color color)
    {
        string name = "BeaconHalo" + key;
        if (cache.TryGetValue(name, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/BeaconHalo");
        if (template == null) return cache[name] = Unlit("HaloFallback" + key, color);
        m = new Material(template) { name = name };
        m.SetColor("_Color", color);
        return cache[name] = m;
    }

    static Mesh haloQuad;
    // Carré du halo : un peu plus grand que sa sphère (son contour ondule). Ses limites restent celles de la sphère de diamètre 1.
    public static Mesh HaloQuad
    {
        get
        {
            if (haloQuad != null) return haloQuad;
            const float half = 0.55f, disc = 1.1f;
            haloQuad = new Mesh
            {
                name = "HaloQuad",
                vertices = new[] { new Vector3(-half, -half, 0f), new Vector3(half, -half, 0f), new Vector3(half, half, 0f), new Vector3(-half, half, 0f) },
                uv = new[] { new Vector2(-disc, -disc), new Vector2(disc, -disc), new Vector2(disc, disc), new Vector2(-disc, disc) },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            haloQuad.bounds = new Bounds(Vector3.zero, Vector3.one);
            return haloQuad;
        }
    }

    // Rayon d'énergie entre Balises chargées (LineRenderer).
    public static Material EnergyBeam => FromTemplate("EnergyBeam", () => Unlit("BeamFallback", new Color(0.2f, 0.5f, 1f)));

    // Explosion (Resources/Materials/Explosion) : boule de feu qui retombe en fumée, ou fumée seule ; repli : étincelles.
    public static Material ExplosionFire => ExplosionMaterial("ExplosionFeu", 1f, 2.2f, new Color(0.1f, 0.09f, 0.085f));
    public static Material ExplosionSmoke => ExplosionMaterial("ExplosionFumee", 0f, 0f, new Color(0.2f, 0.19f, 0.18f));
    public static Material ExplosionDust => ExplosionMaterial("ExplosionPoussiere", 0f, 0f, new Color(0.36f, 0.31f, 0.26f));
    // V0.7.28 : fumée grise des rouages de La Tour quand elle canalise.
    public static Material GearSmoke => ExplosionMaterial("FumeeRouages", 0f, 0f, new Color(0.3f, 0.29f, 0.28f));

    static Material ExplosionMaterial(string key, float fire, float intensity, Color smoke)
    {
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        var template = Resources.Load<Material>("Materials/Explosion");
        if (template == null) return cache[key] = Spark;
        m = new Material(template) { name = key };
        m.SetFloat("_Fire", fire);
        m.SetFloat("_Intensity", intensity);
        m.SetColor("_SmokeColor", smoke);
        return cache[key] = m;
    }

    // V0.7.11 : volute douce (disque flou blanc, teinté par la couleur des particules), pour le Parfum Odorant et les Lunettes PEACE.
    public static Material SoftPuff
    {
        get
        {
            if (cache.TryGetValue("SoftPuff", out var m) && m != null) return m;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Volute", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f).magnitude * 2f;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            m = new Material(Shader.Find("Sprites/Default")) { name = "SoftPuff", mainTexture = tex };
            return cache["SoftPuff"] = m;
        }
    }

    // Particules d'étincelles (Resources/Materials/Spark).
    public static Material Spark
    {
        get
        {
            if (cache.TryGetValue("Spark", out var m) && m != null) return m;
            var template = Resources.Load<Material>("Materials/Spark");
            m = template != null ? new Material(template) { name = "Spark" } : Unlit("Spark", new Color(1f, 0.6f, 0.2f));
            return cache["Spark"] = m;
        }
    }
    public static Material DarkConcrete => Lit("DarkConcrete", new Color(0.3f, 0.3f, 0.3f), Noise("concrete", 128, 0.75f, 0.2f, 11), 0.05f);
    public static Material Metal => Lit("Metal", new Color(0.25f, 0.25f, 0.27f), null, 0.6f);

    // ---------- Textures procédurales ----------

    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

    // Damier de 'cells' x 'cells' cases (une texture = 2 mètres avec le mapping monde à 0,5).
    public static Texture2D Checker(int size, int cells, Color a, Color b)
    {
        string key = "checker" + size + cells + a + b;
        if (textures.TryGetValue(key, out var t) && t != null) return t;
        t = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
        int cell = size / cells;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = ((x / cell + y / cell) & 1) == 0 ? a : b;
        t.SetPixels(px);
        t.Apply(true, true);
        return textures[key] = t;
    }

    // Briques noires et blanches en alternance (une texture = 2 mètres avec le mapping monde à 0,5) : 8 rangées de 4 briques, joints
    // décalés d'une demi-brique une rangée sur deux, joints gris, un léger grain.
    public static Texture2D Bricks(int size)
    {
        string key = "briques" + size;
        if (textures.TryGetValue(key, out var t) && t != null) return t;
        t = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
        const int rows = 8, perRow = 4;
        int rowHeight = size / rows, brickWidth = size / perRow, joint = Mathf.Max(2, size / 96);
        var rnd = new System.Random(23);
        var px = new Color[size * size];
        Color white = new Color(0.93f, 0.93f, 0.91f), black = new Color(0.07f, 0.07f, 0.07f), mortar = new Color(0.42f, 0.42f, 0.41f);
        for (int y = 0; y < size; y++)
        {
            int row = y / rowHeight;
            int shift = (row & 1) * brickWidth / 2;
            for (int x = 0; x < size; x++)
            {
                int sx = (x + shift) % size;
                int brick = sx / brickWidth;
                bool inJoint = y % rowHeight < joint || sx % brickWidth < joint;
                Color c = inJoint ? mortar : ((brick + row) & 1) == 0 ? white : black;
                float grain = (float)(rnd.NextDouble() - 0.5) * 0.05f;
                px[y * size + x] = new Color(c.r + grain, c.g + grain, c.b + grain);
            }
        }
        t.SetPixels(px);
        t.Apply(true, true);
        return textures[key] = t;
    }

    // Bruit de valeur à plusieurs octaves (béton). V0.6.14 : plus de fissures (rainures grises) sur ces textures.
    public static Texture2D Noise(string name, int size, float baseValue, float amplitude, int seed)
    {
        string key = "noise" + name + size + seed;
        if (textures.TryGetValue(key, out var t) && t != null) return t;
        var rnd = new System.Random(seed);
        t = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat };
        var px = new Color[size * size];
        float ox = (float)rnd.NextDouble() * 100f, oy = (float)rnd.NextDouble() * 100f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0f, amp = 0.5f, freq = 4f / size;
                for (int o = 0; o < 4; o++)
                {
                    n += amp * TileableNoise(x * freq + ox, y * freq + oy, size * freq);
                    amp *= 0.5f; freq *= 2f;
                }
                float v = baseValue + (n - 0.47f) * amplitude * 2f;
                px[y * size + x] = new Color(v, v, v);
            }
        t.SetPixels(px);
        t.Apply(true, true);
        return textures[key] = t;
    }

    static float TileableNoise(float x, float y, float period)
    {
        int p = Mathf.Max(1, Mathf.RoundToInt(period));
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Hash(x0 % p, y0 % p), b = Hash((x0 + 1) % p, y0 % p);
        float c = Hash(x0 % p, (y0 + 1) % p), d = Hash((x0 + 1) % p, (y0 + 1) % p);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Hash(int x, int y)
    {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        return (h & 0xFFFF) / 65535f;
    }

    // Toile de chapiteau vernie (gris clair, teintée par la couleur du matériau) : trame fine, plis, taches et
    // petites aspérités, pour que le rouge et le beige ne soient plus unis.
    public static Texture2D Canvas()
    {
        if (textures.TryGetValue("canvas", out var t) && t != null) return t;
        const int size = 256;
        var rnd = new System.Random(29);
        t = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Trame de tissu : fils horizontaux et verticaux alternés.
                float weave = ((x / 2 + y / 2) & 1) == 0 ? 1f : 0.93f;
                float fibres = 0.96f + 0.04f * Mathf.Sin(x * 0.9f + TileableNoise(x * 0.125f, y * 0.125f, 32f) * 6f);
                // Plis et usure : bruit à grande échelle.
                float folds = 0.86f + 0.14f * TileableNoise(x * 0.03125f, y * 0.03125f + 7f, 8f);
                float blotch = 0.92f + 0.08f * TileableNoise(x * 0.0625f + 5f, y * 0.0625f, 16f);
                float v = weave * fibres * folds * blotch * (0.97f + 0.03f * (float)rnd.NextDouble());
                px[y * size + x] = new Color(v, v, v);
            }
        // Aspérités : petits éclats et traces plus sombres.
        for (int k = 0; k < 60; k++)
        {
            int cx = rnd.Next(size), cy = rnd.Next(size), r = 1 + rnd.Next(3);
            float dark = 0.82f + (float)rnd.NextDouble() * 0.12f;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r * r)
                    {
                        int ix = ((cx + dx) % size + size) % size, iy = ((cy + dy) % size + size) % size;
                        px[iy * size + ix] *= dark;
                    }
        }
        t.SetPixels(px);
        // Reste lisible : CanvasStripes en reprend les pixels.
        t.Apply(true, false);
        return textures["canvas"] = t;
    }

    // Rayures de toile (toit du chapiteau) : moitié 'a', moitié 'b', avec la matière de Canvas().
    public static Texture2D CanvasStripes(Color a, Color b)
    {
        string key = "canvasStripes" + a + b;
        if (textures.TryGetValue(key, out var t) && t != null) return t;
        Texture2D canvas = Canvas();
        int size = canvas.width;
        t = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var src = canvas.GetPixels();
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = (x < size / 2 ? a : b) * src[y * size + x].r;
        t.SetPixels(px);
        t.Apply(true, true);
        return textures[key] = t;
    }

    // Rayures verticales (chapiteau du Hub).
    public static Texture2D Stripes(Color a, Color b)
    {
        string key = "stripes" + a + b;
        if (textures.TryGetValue(key, out var t) && t != null) return t;
        t = new Texture2D(2, 1, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        t.SetPixels(new[] { a, b });
        t.Apply();
        return textures[key] = t;
    }

    // Blanc de l'œil (projection équirectangulaire de la sphère low-poly). V0.6.14 : uni, sans veines grises.
    public static Texture2D EyeSclera()
    {
        if (textures.TryGetValue("sclera", out var t) && t != null) return t;
        const int w = 256, h = 128;
        t = new Texture2D(w, h, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.86f, 0.85f, 0.82f);
        t.SetPixels(px);
        t.Apply(true, true);
        return textures["sclera"] = t;
    }

    // ---------- Modèles Meshy (Resources/Art) ----------

    // Instancie le modèle 'name' mis à l'échelle 'height', posé au sol sur le pivot.
    // Retourne null si le modèle n'existe pas (l'appelant construit alors une version en primitives).
    public static GameObject SpawnModel(string name, Transform parent, float height)
    {
        var prefab = Resources.Load<GameObject>("Art/" + name);
        if (prefab == null) return null;

        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        var go = Object.Instantiate(prefab, holder.transform);
        go.transform.localPosition = Vector3.zero;
        // Rotation d'import conservée : certains FBX Meshy (remaillés) sont tournés de -90° en X pour être debout.
        go.transform.localRotation = prefab.transform.localRotation;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);

        Bounds b = LocalBounds(holder.transform);
        float scale = b.size.y > 0.0001f ? height / b.size.y : 1f;
        go.transform.localScale *= scale;
        b = LocalBounds(holder.transform);
        go.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        return holder;
    }

    // V0.7.11 : modèle centré sur son origine, sa plus grande dimension ramenée à 'size' (objets portés par les personnages).
    public static GameObject SpawnModelFit(string name, Transform parent, float size)
    {
        var holder = SpawnModel(name, parent, 1f);
        if (holder == null) return null;
        Transform go = holder.transform.GetChild(0);
        Bounds b = LocalBounds(holder.transform);
        float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (max > 0.0001f) go.localScale *= size / max;
        b = LocalBounds(holder.transform);
        go.localPosition -= b.center;
        return holder;
    }

    // V0.7.11 : modèle posé au sol (sa base à l'origine), sa plus grande dimension ramenée à 'size' (objets couchés ou plats).
    public static GameObject SpawnModelFloor(string name, Transform parent, float size)
    {
        var holder = SpawnModelFit(name, parent, size);
        if (holder == null) return null;
        Transform go = holder.transform.GetChild(0);
        go.localPosition += Vector3.up * -LocalBounds(holder.transform).min.y;
        return holder;
    }

    public static Bounds LocalBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        bool any = false;
        var b = new Bounds();
        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
            if (mesh == null) continue;
            Bounds mb = mesh.bounds;
            Matrix4x4 m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    // ---------- Primitives ----------

    public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider)
        {
            // Désactivé tout de suite (la destruction n'a lieu qu'en fin d'image). En WebGL, le SphereCollider est retiré du
            // build : une sphère n'en a pas.
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                Object.Destroy(col);
            }
        }
        return go;
    }

    public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static Mesh lowSphere;
    public static Mesh LowSphere => lowSphere != null ? lowSphere : (lowSphere = MeshBuilder.UvSphere(12, 7));

    // Globe, orbite et paupière d'un œil : l'arrière, caché dans la paroi, est aplati : il ne ressort pas de l'autre côté d'un mur.
    static Mesh eyeShell;
    public static Mesh EyeShell => eyeShell != null ? eyeShell : (eyeShell = MeshBuilder.UvSphere(16, 10, 0.3f));

    // Petites parties d'un œil (iris, pupille, paupière) : répétées par centaines dans chaque zone.
    static Mesh tinySphere;
    public static Mesh TinySphere => tinySphere != null ? tinySphere : (tinySphere = MeshBuilder.UvSphere(8, 5));

    // ---------- V0.9.2 (GDD 3.7, effets 4 et 5) : pupilles et miasme des yeux, selon la sérénité du joueur (SerenityFx) ----------

    // Pupille : plus de sommets sur le pourtour, pour que son contour puisse se déformer (shader SlimePupil).
    static Mesh pupilMesh;
    public static Mesh PupilMesh => pupilMesh != null ? pupilMesh : (pupilMesh = MeshBuilder.UvSphere(20, 10));

    public static Material SlimePupil => FromTemplate("SlimePupil", () =>
    {
        var shader = Shader.Find("FunGame/SlimePupil");
        return shader != null ? new Material(shader) { name = "SlimePupil", enableInstancing = true } : Lit("EyePupil", new Color(0.01f, 0.01f, 0.01f), null, 0.95f);
    });

    // Miasme : sans le shader, aucun (null).
    public static Material Miasma => FromTemplate("Miasma", () =>
    {
        var shader = Shader.Find("FunGame/Miasma");
        return shader != null ? new Material(shader) { name = "Miasma", enableInstancing = true } : null;
    });

    // Bulles de miasme autour d'un œil, dans son repère (Z : hors de la paroi, Y : haut ; unité : la taille de l'œil). Une flaque
    // autour de l'orbite et quelques coulures vers le bas ; chaque bulle garde son centre et son seuil d'apparition (uv2) : plus loin
    // de l'œil, plus tard. 'MiasmaReach' : distance au centre de la bulle la plus éloignée (bord compris).
    public const int MiasmaVariants = 3;
    public const float MiasmaReach = 2f;
    static readonly Mesh[] miasmaMeshes = new Mesh[MiasmaVariants];

    public static Mesh MiasmaMesh(int variant)
    {
        variant = Mathf.Clamp(variant, 0, MiasmaVariants - 1);
        if (miasmaMeshes[variant] != null) return miasmaMeshes[variant];
        var rnd = new System.Random(9157 + variant * 211);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        Mesh unit = MeshBuilder.UvSphere(7, 4);
        Vector3[] uv = unit.vertices, un = unit.normals;
        int[] ut = unit.triangles;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var centers = new List<Vector4>();
        var tris = new List<int>();
        void Bubble(Vector2 at, float size, float threshold)
        {
            int first = verts.Count;
            var center = new Vector3(at.x, at.y, 0f);
            for (int k = 0; k < uv.Length; k++)
            {
                // Bulle aplatie contre la paroi (à peine un tiers de sa largeur en épaisseur), son dos dans la paroi.
                Vector3 v = uv[k] * size;
                v.z = v.z * 0.6f + size * 0.05f;
                verts.Add(center + v);
                normals.Add(new Vector3(un[k].x, un[k].y, un[k].z * 1.6f).normalized);
                centers.Add(new Vector4(center.x, center.y, center.z, Mathf.Clamp01(threshold)));
            }
            foreach (int t in ut) tris.Add(first + t);
        }
        // Flaque : de l'orbite (0,6) vers l'extérieur ; les plus proches apparaissent les premières.
        for (int k = 0; k < 60; k++)
        {
            float angle = R(0f, Mathf.PI * 2f), u = R(0f, 1f);
            float r = 0.58f + 0.95f * Mathf.Pow(u, 0.8f);
            float size = Mathf.Lerp(0.42f, 0.2f, u) * R(0.75f, 1.25f);
            Bubble(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.85f) * r, size, 0.04f + 0.78f * u + R(0f, 0.12f));
        }
        // Coulures : sous l'œil, des chapelets de bulles de plus en plus petites, qui descendent de plus en plus bas.
        int drips = 3 + rnd.Next(2);
        for (int d = 0; d < drips; d++)
        {
            float x = R(-0.45f, 0.45f), y = -0.55f;
            int beads = 4 + rnd.Next(3);
            for (int k = 0; k < beads; k++)
            {
                float f = (k + 1f) / beads;
                y -= R(0.12f, 0.18f);
                x += R(-0.04f, 0.04f);
                if (-y + 0.12f > MiasmaReach) break;
                Bubble(new Vector2(x, y), Mathf.Lerp(0.26f, 0.12f, f) * R(0.85f, 1.15f), 0.12f + 0.8f * f);
            }
        }
        var mesh = new Mesh { name = "Miasme" + variant };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(1, centers);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return miasmaMeshes[variant] = mesh;
    }
}
