using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// Interface du Tutoriel (GDD 18) : bandeau noir entre deux traits gris gribouillés, place d'un gif (600 x 400 px en 1920 x 1080) à
// gauche, texte de l'étape à sa droite, trois cloches gribouillées en dessous.
// Unity n'anime pas les GIF : les 60 images de chaque gif (Assets/Sprite/Gif_TUTO, 5 secondes) sont rangées dans une planche de
// 6 x 10 (Resources/Tutoriel/Etape01 à Etape14), lue de gauche à droite et de haut en bas. Seule la planche de l'étape reste en mémoire.
public class TutorialUI : MonoBehaviour
{
    // Unités d'interface (1280 x 720).
    const float GifWidth = 400f, GifHeight = 266.7f, GifLeft = 48f, GifTop = 14f, BandHeight = 118f, BandDrop = 26f;
    const float TextGap = 34f, TextRight = 30f, FadeIn = 1f, ResumeFade = 0.5f, GifFps = 12f;
    const int GifColumns = 6, GifRows = 10;
    const int BigText = 34, SmallText = 27, MinText = 14;
    const float BellSize = 58f, BellGap = 16f, SwingTime = 0.7f, SwingAngle = 26f;
    // Jaune ocre du GDD.
    public static readonly Color32 Ochre = new Color32(0xBF, 0x90, 0x00, 0xFF);
    static readonly Color Grey = new Color(0.5f, 0.5f, 0.5f);
    // Une tierce de plus d'une cloche à l'autre.
    static readonly float[] BellPitch = { 1f, 1.26f, 1.587f };

    // Texte de chaque étape : *...* en jaune ocre, gras et souligné ; {0} : touche(s) choisie(s) par le joueur.
    static readonly string[] Steps =
    {
        "Tu peux te déplacer avec *{0}*. Tu peux modifier les contrôles dans le menu.",
        "Tu peux sauter avec *{0}*.",
        "Tu peux t'accroupir avec *{0}*. Tu peux marcher en étant accroupi.",
        "Tu peux courir avec *{0}*.",
        "Creuse les *monticules de terre* et ramasse tes *trouvailles*.",
        "Echange tes trouvailles auprès de *Rasput* contre des *croquettes*.",
        "Achète 3x *Balises* sur le *Terminal*.",
        "Tu as *faim*. Mange un peu de croquettes dans la *gamelle*.",
        "Active le *Bouton Rouge* pour ouvrir la porte du Chapiteau.",
        "Pose des *Balises* pour tracer un *chemin*.",
        "Active le *glyphe* et *assis-toi* ! Tu peux t'asseoir en maintenant *{0}*.",
        "Active le *glyphe* et *aboie* avec *{0}* ! Aboyer permet aussi d'alerter tes compagnons.",
        "Certains glyphes sont verrouillés par un *cadenas*. Une *clef* permet de le retirer.",
        "Active le *glyphe* et cours à la *niche* !",
    };
    const string Praise = "Bon Chien !";

    CanvasGroup group;
    TutorialText text;
    RawImage gif;
    ResourceRequest loading;
    float gifAt;
    readonly ChalkScribble[] bells = new ChalkScribble[3];
    readonly float[] swingAt = { -10f, -10f, -10f };
    int step;
    bool praising;
    float shownAt, fittedWidth, pauseAlpha = 1f;

    public static TutorialUI Create(Transform parent)
    {
        var go = new GameObject("Tutoriel_UI");
        go.transform.SetParent(parent, false);
        var ui = go.AddComponent<TutorialUI>();
        ui.Build();
        return ui;
    }

    void Build()
    {
        // Sous le HUD (50), le Terminal et le menu pause.
        var canvas = UiKit.CreateCanvas(transform, "TutorielCanvas", 45);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = false;
        shownAt = Time.unscaledTime;

        // Vers le haut du gif (20, Note 01).
        float bandTop = GifTop + BandDrop;
        var band = UiKit.Panel(canvas.transform, "Bandeau", Vector2.zero, Color.black);
        var rt = (RectTransform)band.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -bandTop - BandHeight);
        rt.offsetMax = new Vector2(0f, -bandTop);
        var lines = ChalkScribble.Create(rt, "TraitsBandeau", Grey, 3, 5f);
        lines.Add(new Vector2(-0.01f, 1f), new Vector2(1.01f, 1f));
        lines.Add(new Vector2(-0.01f, 0f), new Vector2(1.01f, 0f));

        var slot = UiKit.Panel(canvas.transform, "Gif", new Vector2(GifWidth, GifHeight), Color.black);
        UiKit.Place(slot, new Vector2(0f, 1f), new Vector2(GifLeft, -GifTop));
        var image = new GameObject("Image", typeof(RectTransform), typeof(RawImage));
        image.transform.SetParent(slot.transform, false);
        UiKit.Stretch((RectTransform)image.transform, 3f);
        gif = image.GetComponent<RawImage>();
        gif.raycastTarget = false;
        gif.enabled = false;
        var frame = ChalkScribble.Create((RectTransform)slot.transform, "TraitsGif", Grey, 3, 5f);
        frame.Add(new Vector2(0f, 1f), new Vector2(1f, 1f));
        frame.Add(new Vector2(1f, 1f), new Vector2(1f, 0f));
        frame.Add(new Vector2(1f, 0f), new Vector2(0f, 0f));
        frame.Add(new Vector2(0f, 0f), new Vector2(0f, 1f));

        var label = new GameObject("Texte", typeof(RectTransform), typeof(CanvasRenderer));
        label.transform.SetParent(band.transform, false);
        text = label.AddComponent<TutorialText>();
        text.font = UiKit.Font;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var trt = text.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(GifLeft + GifWidth + TextGap, 6f);
        trt.offsetMax = new Vector2(-TextRight, -6f);
        text.CreateUnderlines();

        for (int k = 0; k < bells.Length; k++)
        {
            var holder = new GameObject("Cloche" + (k + 1), typeof(RectTransform));
            holder.transform.SetParent(canvas.transform, false);
            ((RectTransform)holder.transform).sizeDelta = new Vector2(BellSize, BellSize);
            var bell = UiKit.Place(holder, new Vector2(0f, 1f), new Vector2(GifLeft + GifWidth + TextGap + k * (BellSize + BellGap), -bandTop - BandHeight - 14f));
            // Elle balance autour de son anneau.
            Vector2 at = bell.anchoredPosition;
            bell.pivot = new Vector2(0.5f, 0.96f);
            bell.anchoredPosition = at + new Vector2(BellSize * 0.5f, -BellSize * 0.04f);
            bells[k] = ChalkScribble.Create(bell, "Trait", Grey, 2, 1.4f);
            DrawBell(bells[k]);
        }
        Loc.Changed += Refresh;
        Controls.Changed += Refresh;
    }

    void OnDestroy()
    {
        Loc.Changed -= Refresh;
        Controls.Changed -= Refresh;
        ClearGif();
    }

    // Cloche : anneau, robe évasée, bord et battant.
    static void DrawBell(ChalkScribble c)
    {
        var ring = new Vector2[9];
        for (int i = 0; i < ring.Length; i++)
        {
            float a = i * Mathf.PI * 2f / (ring.Length - 1) - Mathf.PI * 0.5f;
            ring[i] = new Vector2(0.5f + Mathf.Cos(a) * 0.07f, 0.92f + Mathf.Sin(a) * 0.07f);
        }
        c.Add(ring);
        c.Add(new Vector2(0.06f, 0.2f), new Vector2(0.17f, 0.3f), new Vector2(0.22f, 0.45f), new Vector2(0.25f, 0.62f), new Vector2(0.33f, 0.77f), new Vector2(0.5f, 0.85f),
            new Vector2(0.67f, 0.77f), new Vector2(0.75f, 0.62f), new Vector2(0.78f, 0.45f), new Vector2(0.83f, 0.3f), new Vector2(0.94f, 0.2f));
        c.Add(new Vector2(0.03f, 0.19f), new Vector2(0.35f, 0.165f), new Vector2(0.65f, 0.165f), new Vector2(0.97f, 0.19f));
        c.Add(new Vector2(0.39f, 0.16f), new Vector2(0.42f, 0.07f), new Vector2(0.5f, 0.03f), new Vector2(0.58f, 0.07f), new Vector2(0.61f, 0.16f));
    }

    // ================= Étapes =================

    public void ShowStep(int number, bool withBells)
    {
        step = number;
        praising = false;
        ClearGif();
        loading = Resources.LoadAsync<Texture2D>("Tutoriel/Etape" + number.ToString("00"));
        for (int k = 0; k < bells.Length; k++)
        {
            bells[k].transform.parent.gameObject.SetActive(withBells);
            bells[k].color = Grey;
            swingAt[k] = -10f;
        }
        Refresh();
    }

    // Cadre noir le temps que la planche de l'étape se charge ; le gif part alors de sa première image.
    void UpdateGif()
    {
        if (loading != null && loading.isDone)
        {
            gif.texture = loading.asset as Texture2D;
            gif.enabled = gif.texture != null;
            gifAt = Time.unscaledTime;
            loading = null;
        }
        if (!gif.enabled) return;
        int frame = Mathf.FloorToInt((Time.unscaledTime - gifAt) * GifFps) % (GifColumns * GifRows);
        // Un demi-pixel de marge : l'image voisine de la planche ne déborde pas.
        float x = 0.5f / gif.texture.width, y = 0.5f / gif.texture.height;
        gif.uvRect = new Rect(frame % GifColumns / (float)GifColumns + x, 1f - (frame / GifColumns + 1f) / GifRows + y, 1f / GifColumns - 2f * x, 1f / GifRows - 2f * y);
    }

    void ClearGif()
    {
        Texture old = gif.texture;
        gif.enabled = false;
        gif.texture = null;
        if (old != null) Resources.UnloadAsset(old);
    }

    public void ShowPraise()
    {
        praising = true;
        Refresh();
    }

    public void RingBell(int k)
    {
        bells[k].color = Color.white;
        swingAt[k] = Time.unscaledTime;
        GameAudio.Play2D("bell_deco", 0.8f, 0f, BellPitch[k]);
    }

    public void QuietBell(int k)
    {
        bells[k].color = Grey;
        swingAt[k] = -10f;
    }

    void Update()
    {
        // 20, Note 03 : cachée par le menu pause et par le Terminal, elle revient peu à peu quand on en sort (ses cloches sonnent quand même).
        pauseAlpha = LobbyUI.PauseOpen || TerminalUI.IsOpen ? 0f : Mathf.MoveTowards(pauseAlpha, 1f, Time.unscaledDeltaTime / ResumeFade);
        group.alpha = Mathf.Min(Mathf.Clamp01((Time.unscaledTime - shownAt) / FadeIn), pauseAlpha);
        for (int k = 0; k < bells.Length; k++)
        {
            // À droite, puis retour à sa place avec un léger rebond.
            float t = Mathf.Clamp01((Time.unscaledTime - swingAt[k]) / SwingTime);
            float angle = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t) * (t < 0.5f ? 1.35f : 0.8f) * SwingAngle;
            bells[k].transform.parent.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
        UpdateGif();
        // Fenêtre redimensionnée.
        if (step > 0 && Mathf.Abs(text.rectTransform.rect.width - fittedWidth) > 1f) Fit();
    }

    // ================= Texte =================

    static string Key(GameAction a) => Controls.Label(a).ToUpper();

    static string MoveKeys()
    {
        string[] keys = { Key(GameAction.Forward), Key(GameAction.Left), Key(GameAction.Back), Key(GameAction.Right) };
        foreach (string k in keys) if (k.Length > 1) return string.Join(" ", keys);
        return string.Concat(keys);
    }

    string StepKeys()
    {
        switch (step)
        {
            case 1: return MoveKeys();
            case 2: return Key(GameAction.Jump);
            case 3: case 11: return Key(GameAction.Sneak);
            case 4: return Key(GameAction.Run);
            case 12: return Key(GameAction.Bark);
            default: return "";
        }
    }

    void Refresh()
    {
        if (step < 1 || step > Steps.Length) return;
        text.text = praising ? Loc.T(Praise) : Markup(Loc.F(Steps[step - 1], StepKeys()));
        Fit();
    }

    static string Markup(string s)
    {
        var sb = new StringBuilder();
        string[] parts = s.Split('*');
        for (int i = 0; i < parts.Length; i++)
            if (i % 2 == 0) sb.Append(parts[i]);
            else sb.Append("<b><color=#BF9000FF>").Append(parts[i]).Append("</color></b>");
        return sb.ToString();
    }

    // Sur une ligne en grand ; trop long : deux lignes, en plus petit, jusqu'à tenir.
    void Fit()
    {
        fittedWidth = text.rectTransform.rect.width;
        text.fontSize = BigText;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (fittedWidth < 1f || text.preferredWidth <= fittedWidth) return;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        for (int size = SmallText; size >= MinText; size--)
        {
            text.fontSize = size;
            var generator = text.cachedTextGeneratorForLayout;
            generator.Populate(text.text, text.GetGenerationSettings(new Vector2(fittedWidth, 0f)));
            if (generator.lineCount <= 2) return;
        }
    }
}

// Texte dont les morceaux en jaune ocre sont soulignés (la balise <u> n'existe pas dans le texte d'Unity) : les lettres de cette couleur
// sont repérées dans le maillage, et un trait est tracé sous chaque groupe.
public class TutorialText : Text
{
    readonly List<Rect> runs = new List<Rect>();
    readonly List<float> bottoms = new List<float>();
    TutorialUnderlines underlines;

    public List<Rect> Runs => runs;

    public void CreateUnderlines()
    {
        var go = new GameObject("Soulignes", typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        UiKit.Stretch(rt);
        rt.pivot = rectTransform.pivot;
        underlines = go.AddComponent<TutorialUnderlines>();
        underlines.source = this;
        underlines.color = TutorialUI.Ochre;
        underlines.raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        base.OnPopulateMesh(vh);
        runs.Clear();
        int quads = vh.currentVertCount / 4, first = 0;
        float lastX = float.MinValue;
        for (int q = 0; q <= quads; q++)
        {
            float x = q < quads ? Quad(vh, q).xMin : float.MinValue;
            // Retour à la ligne : ce qui précède forme une ligne.
            if (q == quads || q > first && x < lastX - fontSize * 2f)
            {
                Underline(vh, first, q);
                first = q;
            }
            lastX = x;
        }
    }

    // Les traits, juste après le texte (et pas dans OnPopulateMesh : toute l'interface partage le même maillage de travail).
    protected override void UpdateGeometry()
    {
        base.UpdateGeometry();
        if (underlines != null) underlines.Redraw();
    }

    static Rect Quad(VertexHelper vh, int q)
    {
        UIVertex a = default, b = default;
        vh.PopulateUIVertex(ref a, q * 4);
        vh.PopulateUIVertex(ref b, q * 4 + 2);
        return Rect.MinMaxRect(Mathf.Min(a.position.x, b.position.x), Mathf.Min(a.position.y, b.position.y), Mathf.Max(a.position.x, b.position.x), Mathf.Max(a.position.y, b.position.y));
    }

    void Underline(VertexHelper vh, int from, int to)
    {
        // Pied des lettres : la hauteur du bas de lettre la plus courante (les jambages descendent plus bas).
        bottoms.Clear();
        for (int q = from; q < to; q++)
        {
            Rect r = Quad(vh, q);
            if (r.width > 0.01f) bottoms.Add(r.yMin);
        }
        if (bottoms.Count == 0) return;
        bottoms.Sort();
        float baseline = bottoms[Mathf.Min(bottoms.Count - 1, bottoms.Count * 6 / 10)], thickness = Mathf.Max(1.5f, fontSize * 0.07f), y = baseline - fontSize * 0.16f;
        Rect run = default;
        bool open = false;
        for (int q = from; q < to; q++)
        {
            Rect r = Quad(vh, q);
            if (r.width <= 0.01f) continue;
            UIVertex v = default;
            vh.PopulateUIVertex(ref v, q * 4);
            bool ochre = v.color.r == TutorialUI.Ochre.r && v.color.g == TutorialUI.Ochre.g && v.color.b == TutorialUI.Ochre.b;
            if (ochre && open) run.xMax = r.xMax;
            else if (ochre) { run = Rect.MinMaxRect(r.xMin, y, r.xMax, y + thickness); open = true; }
            else if (open) { runs.Add(run); open = false; }
        }
        if (open) runs.Add(run);
    }
}

public class TutorialUnderlines : MaskableGraphic
{
    public TutorialText source;

    // Pendant que le texte se redessine : tout de suite, pour que les traits le suivent à l'image près.
    public void Redraw()
    {
        if (IsActive()) UpdateGeometry();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (source == null) return;
        foreach (Rect r in source.Runs)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(r.xMin, r.yMin), color, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax), color, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMax), color, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}

// Traits de craie gribouillés le long de lignes données en part du cadre (0 à 1), sans cesse redessinés (shader FunGame/ChalkUI).
public class ChalkScribble : MaskableGraphic
{
    const float HalfWidth = 7f, AlongScale = 0.014f, Step = 8f, SwayLength = 45f;
    static int created;
    readonly List<Vector2[]> lines = new List<Vector2[]>();
    int strands = 1;
    float sway, seed;

    // 'strands' : passages de la main ; 'sway' : de combien ils s'écartent.
    public static ChalkScribble Create(RectTransform target, string name, Color color, int strands, float sway)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(target, false);
        UiKit.Stretch((RectTransform)go.transform);
        var c = go.AddComponent<ChalkScribble>();
        c.material = GameArt.ChalkUI;
        c.raycastTarget = false;
        c.color = color;
        c.strands = strands;
        c.sway = sway;
        c.seed = created++ * 11 % 83 + 1;
        return c;
    }

    public void Add(params Vector2[] points)
    {
        lines.Add(points);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        for (int l = 0; l < lines.Count; l++)
            for (int k = 0; k < strands; k++)
                Line(vh, r, lines[l], k == 0 ? 0f : sway * k, seed + l * 13f + k * 31f);
    }

    readonly List<Vector2> path = new List<Vector2>();

    void Line(VertexHelper vh, Rect r, Vector2[] points, float amount, float lineSeed)
    {
        path.Clear();
        for (int i = 0; i + 1 < points.Length; i++)
        {
            Vector2 a = r.min + Vector2.Scale(points[i], r.size), b = r.min + Vector2.Scale(points[i + 1], r.size);
            int cuts = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Step));
            for (int c = i == 0 ? 0 : 1; c <= cuts; c++) path.Add(Vector2.Lerp(a, b, c / (float)cuts));
        }
        float along = 0f;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 dir = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized, side = new Vector2(-dir.y, dir.x);
            if (i > 0) along += Vector2.Distance(path[i], path[i - 1]);
            Vector2 p = path[i] + side * (amount * (Mathf.PerlinNoise(along / SwayLength, lineSeed * 1.37f) * 2f - 1f));
            int v = vh.currentVertCount;
            Add(vh, p - side * HalfWidth, along, -HalfWidth, lineSeed);
            Add(vh, p + side * HalfWidth, along, HalfWidth, lineSeed);
            if (i == 0) continue;
            vh.AddTriangle(v - 2, v - 1, v + 1);
            vh.AddTriangle(v - 2, v + 1, v);
        }
    }

    void Add(VertexHelper vh, Vector2 p, float along, float across, float lineSeed)
    {
        var v = UIVertex.simpleVert;
        v.position = p;
        v.color = color;
        v.uv0 = new Vector4(along * AlongScale, across, lineSeed, 0f);
        vh.AddVert(v);
    }
}
