using UnityEngine;

// Protocole (GDD 7.10, objet O12 en V0.7.2, V0.6.13) : une vieille feuille de papier abîmée, scotchée sur une plaque de métal rouillée.
// Posé au sol du Hub de départ en début de partie ; un joueur peut le prendre (inventaire) et le reposer comme un objet
// unique. Sélectionné dans l'inventaire, le personnage le tient entre ses mains ; à la première personne, le joueur le voit devant
// lui, lisible. Le texte, écrit à la main (police Caveat, licence OFL), est traduit dans la langue du joueur (même posé au sol).
// Textures Meshy (Resources/Art/Protocole : feuille jaunie, tachée et pliée ; plaque de métal rouillée), détourées ; le texte est
// posé par le jeu sur la feuille, pour rester net et traduit. V0.7.2 : la feuille est noircie et le texte écrit en blanc
// (lisible en blanc sur fond noir). V0.7.9 : chaque règle finit, sur la même ligne, par l'image de son glyphe, sans arrière-plan,
// à l'encre blanche comme le texte (rester assis : glyphe 1 ; aboyer : glyphe 3 ; aller à la niche : glyphe 2).
// V0.7.11 : la même planche sert à la Notice du Hub II (7.17 : même modèle, texte l'image Notice, sans texte depuis la V0.7.31), et
// une feuille de journal, sans plaque, sert aux vieux Journaux J1 à J5 (17.5 : texte manuscrit à l'encre noire).
// V0.7.27 (17.4, S4) : la Liste des Sujets, sur la planche du Protocole (encre blanche sur la feuille noircie), en 7 (3 bits réseau).
// V0.7.31 : Notice 2 (O21) en 8 (4e bit : NetworkGame.FlagDocumentHigh) ; les deux Notices ne portent plus que leur image, centrée.
// V0.8.2 (17.4, S6) : Notice LIV en 9 (image Notice_LIV, à l'encre blanche comme les Notices).
// V0.8.3 : Notice 3 (O23) en 10 : une ligne manuscrite au-dessus de l'image et une autre dessous. V0.8.4 (Note 01) : plus de Notice 4 (11).
// V0.8.6 (17.4, S7) : Lettre LIV en 11 (encre blanche sur la feuille noircie, comme la Liste des Sujets).
public enum DocumentKind { Protocole = 0, Notice = 1, Journal1 = 2, Journal2 = 3, Journal3 = 4, Journal4 = 5, Journal5 = 6, ListeSujets = 7, Notice2 = 8, NoticeLiv = 9,
    Notice3 = 10, LettreLiv = 11 }

public static class ProtocolBoard
{
    public static bool IsDocument(ItemType type) => type == ItemType.Protocole || Items.IsReadable(type);

    public static DocumentKind KindOf(ItemType type) =>
        type == ItemType.Notice ? DocumentKind.Notice : type == ItemType.Notice2 ? DocumentKind.Notice2 : type == ItemType.NoticeLiv ? DocumentKind.NoticeLiv
        : type == ItemType.Notice3 ? DocumentKind.Notice3 : Items.IsJournal(type) ? DocumentKind.Journal1 + (type - ItemType.Journal1)
        : type == ItemType.ListeSujets ? DocumentKind.ListeSujets : type == ItemType.LettreLiv ? DocumentKind.LettreLiv : DocumentKind.Protocole;

    static bool IsNotice(DocumentKind kind) => kind == DocumentKind.Notice || kind == DocumentKind.Notice2 || kind == DocumentKind.NoticeLiv
        || kind == DocumentKind.Notice3;
    static bool IsJournal(DocumentKind kind) => kind >= DocumentKind.Journal1 && kind <= DocumentKind.Journal5;
    // Plaque : largeur x hauteur (m), le papier un peu plus petit.
    public const float Width = 0.4f, Height = 0.58f, Thickness = 0.012f;
    // V0.8.5 : la Notice LIV se tient en paysage (plaque couchée sur le côté) ; largeur et hauteur de la plaque selon le document.
    public static bool IsLandscape(DocumentKind kind) => kind == DocumentKind.NoticeLiv;
    public static float WidthOf(DocumentKind kind) => IsLandscape(kind) ? Height : Width;
    public static float HeightOf(DocumentKind kind) => IsLandscape(kind) ? Width : Height;
    // Feuille (proportions de la texture Meshy, 760 x 1084).
    const float PaperW = 0.33f, PaperH = 0.47f;
    // Surface où le texte peut s'écrire : il commence à 3,5 cm du bord gauche et 4,5 cm du haut ; 3 cm de marge à droite et en bas.
    public const float PageWidth = PaperW - 0.035f - 0.03f, PageHeight = PaperH - 0.045f - 0.03f;
    // Taille des caractères, réduite si la plus longue ligne (selon la langue) dépasse FitChars caractères.
    public const float TextSize = 0.0042f;
    const int FitChars = 30;

    // Police manuscrite (Resources/Fonts/Caveat) et son matériau : l'atlas de la police dynamique est reconstruit quand de
    // nouveaux caractères apparaissent (changement de langue), le matériau suit.
    static Font hand;
    static Material handMaterial;

    public static Font Hand => hand != null ? hand : hand = Resources.Load<Font>("Fonts/Caveat");

    public static Material HandMaterial
    {
        get
        {
            if (handMaterial != null) return handMaterial;
            if (Hand == null) return GameArt.TextMaterial;
            var template = Resources.Load<Material>("Materials/Text3D");
            handMaterial = template != null ? new Material(template) { name = "TexteManuscrit" } : new Material(Hand.material);
            handMaterial.mainTexture = Hand.material.mainTexture;
            Font.textureRebuilt += f => { if (f == hand && handMaterial != null) handMaterial.mainTexture = hand.material.mainTexture; };
            return handMaterial;
        }
    }

    // Lignes 1 à 3 : la règle, puis l'image de son glyphe (type du glyphe : 0 = glyphe 1, 2 = glyphe 3, 1 = glyphe 2).
    public static readonly int[] RuleGlyphs = { 0, 2, 1 };
    // Place laissée à l'image du glyphe, en caractères.
    const int GlyphChars = 3;

    public static float SizeFor(string text, DocumentKind kind = DocumentKind.Protocole)
    {
        int longest = 1;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
            longest = Mathf.Max(longest, lines[i].Length + (kind == DocumentKind.Protocole && i >= 1 && i <= RuleGlyphs.Length ? GlyphChars : 0));
        // Journaux : le texte, plus long, ne doit pas dépasser de la feuille, ni en largeur ni en hauteur (GDD 17.5).
        float size = TextSize * Mathf.Min(1f, FitChars / (float)longest);
        if (IsJournal(kind)) size = Mathf.Min(size, TextSize * 13f / Mathf.Max(13, lines.Length));
        return size;
    }

    public static string Text(DocumentKind kind)
    {
        if (IsNotice(kind)) return "";
        if (kind == DocumentKind.ListeSujets) return SubjectList.Text();
        if (kind == DocumentKind.LettreLiv) return LivLetter.Text();
        if (IsJournal(kind)) return Journals.Text(kind - DocumentKind.Journal1);
        return Text();
    }

    public static string Text() =>
        Loc.T("Protocole :") + "\n" +
        Loc.T("1) Tu peux rester assis :") + "\n" +
        Loc.T("2) Tu peux aboyer :") + "\n" +
        Loc.T("3) Tu peux aller à la niche :") + "\n\n" +
        Loc.T("Maintenant, survis.") + "\n\n" +
        // V0.7.3 (Note 01) : plus de "L.I.V." au-dessus de la signature.
        "WOOF Corp.";

    static Material plate, paper;
    public static readonly Color Ink = new Color(0.95f, 0.95f, 0.93f);
    static Material[] glyphInk;

    // Image d'un glyphe (motif seul, sans arrière-plan), à l'encre du texte.
    public static Material GlyphInk(int type)
    {
        if (glyphInk == null) glyphInk = new Material[GameRules.GlyphTypes];
        if (glyphInk[type] == null)
            glyphInk[type] = new Material(Shader.Find("Sprites/Default")) { name = "GlypheProtocole" + (type + 1), color = Ink, mainTexture = GlyphArt.Load("Glyphe" + (type + 1)) };
        return glyphInk[type];
    }

    static Material journalPaper;
    static readonly Material[] noticeImages = new Material[4];
    // Proportions (hauteur / largeur) des images des Notices : Notice, Notice 2, Notice LIV (913 x 745), Notice 3 (500 x 303).
    static readonly float[] NoticeAspects = { 392f / 627f, 469f / 618f, 745f / 913f, 672f / 1027f };
    // V0.8.5 : Notice LIV (paysage) : l'image, droite, couvre 90 % de la feuille couchée (dans sa plus petite proportion).
    const float NoticeLivCover = 0.9f;

    // Planche dressée : la face avec le texte regarde vers +Z (local), le bas à y = 0. 'scale' : 1 au sol ou en main.
    public static GameObject Build(Transform parent, float scale = 1f, bool castShadows = true, DocumentKind kind = DocumentKind.Protocole)
    {
        if (plate == null)
        {
            // Matériaux préparés dans Resources (découpe des bords par la transparence) ; à défaut, des couleurs unies.
            plate = Resources.Load<Material>("Art/Protocole/PlaqueMat");
            if (plate == null) plate = GameArt.Lit("ProtocolePlaque", new Color(0.4f, 0.24f, 0.16f), null, 0.4f);
            var sheetMat = Resources.Load<Material>("Art/Protocole/PapierMat");
            // Papier noirci : même feuille abîmée (pliures, taches, bords découpés), presque noire.
            paper = sheetMat != null ? new Material(sheetMat) { name = "PapierNoirci", color = new Color(0.07f, 0.065f, 0.065f) }
                                     : GameArt.Lit("ProtocolePapier", new Color(0.05f, 0.05f, 0.05f), null, 0.05f);
        }
        bool journal = IsJournal(kind);
        if (journal && journalPaper == null)
        {
            // Vieux journal jauni, beige et marron, aux bords noircis (texture de la feuille du Protocole, teintée).
            var sheetMat = Resources.Load<Material>("Art/Protocole/PapierMat");
            journalPaper = sheetMat != null ? new Material(sheetMat) { name = "PapierJournal", color = new Color(0.86f, 0.76f, 0.58f) }
                                            : GameArt.Lit("PapierJournal", new Color(0.8f, 0.7f, 0.52f), null, 0.05f);
        }
        var root = new GameObject(kind == DocumentKind.Protocole ? "Protocole" : IsNotice(kind) ? kind.ToString()
            : kind == DocumentKind.ListeSujets ? "ListeSujets" : kind == DocumentKind.LettreLiv ? "LettreLIV" : "Journal");
        root.transform.SetParent(parent, false);
        root.transform.localScale = Vector3.one * scale;
        var t = root.transform;
        // V0.8.5 : paysage (Notice LIV) : tout le contenu tourne d'un quart de tour sur le côté, le bas de la plaque toujours à y = 0.
        bool landscape = IsLandscape(kind);
        if (landscape)
        {
            var pivot = new GameObject("Paysage").transform;
            pivot.SetParent(t, false);
            pivot.localPosition = new Vector3(0f, Width * 0.5f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var inner = new GameObject("Contenu").transform;
            inner.SetParent(pivot, false);
            inner.localPosition = new Vector3(0f, -Height * 0.5f, 0f);
            t = inner;
        }
        // Plaque rouillée (texture sur ses deux faces) ; le Journal n'en a pas (une simple feuille, un peu épaisse).
        if (!journal) Prim(t, new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Thickness), plate);
        else Prim(t, new Vector3(0f, Height * 0.5f, 0f), new Vector3(PaperW * 1.08f, PaperH * 1.04f, 0.002f), journalPaper);
        // Feuille de papier, légèrement de travers, à plat sur la plaque.
        var sheet = new GameObject("Feuille").transform;
        sheet.SetParent(t, false);
        sheet.localPosition = new Vector3(0.004f, Height * 0.5f, Thickness * 0.5f + 0.0015f);
        sheet.localRotation = Quaternion.Euler(0f, 0f, -1.6f);
        // Le quad se voit depuis son -Z : retourné vers l'avant de la plaque.
        var quad = GameArt.Prim(PrimitiveType.Quad, sheet, Vector3.zero, new Vector3(PaperW, PaperH, 1f), journal ? journalPaper : paper);
        quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var c in quad.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        float hx = PaperW * 0.5f, hy = PaperH * 0.5f;
        // Texte manuscrit, à l'encre blanche.
        // TextMesh se lit depuis -Z : retourné, il se lit depuis l'avant de la plaque (+Z), où le haut gauche du texte est en +X.
        var text = GameArt.CreateText(sheet, "Texte", new Vector3(hx - 0.035f, hy - 0.045f, 0.0015f), TextSize, new Color(0.08f, 0.06f, 0.07f),
            TextAnchor.UpperLeft, TextAlignment.Left);
        text.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        if (Hand != null)
        {
            text.font = Hand;
            text.GetComponent<MeshRenderer>().sharedMaterial = HandMaterial;
        }
        // Encre blanche sur la feuille noircie (Protocole, Notice) ; noir d'encre sur le Journal.
        text.color = journal ? new Color(0.04f, 0.035f, 0.03f) : Ink;
        text.lineSpacing = 0.95f;
        text.gameObject.AddComponent<ProtocolText>().Init(text, sheet, kind);
        // Notices : l'image (Assets/Sprite/Notice.png, Notice_02.png) à l'encre blanche. V0.7.31 (Note 04) : seule, au milieu de la feuille.
        if (IsNotice(kind))
        {
            int n = kind == DocumentKind.Notice2 ? 1 : kind == DocumentKind.NoticeLiv ? 2 : kind == DocumentKind.Notice3 ? 3 : 0;
            if (noticeImages[n] == null)
                noticeImages[n] = new Material(Shader.Find("Sprites/Default")) { name = "Image" + kind, color = Ink, mainTexture = Resources.Load<Texture2D>("Art/Protocole/" + kind) };
            // V0.8.5 : en paysage (Notice LIV), la feuille couchée fait PaperH de large et PaperW de haut ; l'image garde son sens
            // (contre-rotation d'un quart de tour) et couvre 90 % de la feuille, centrée.
            float iw = landscape ? Mathf.Min(PaperH, PaperW / NoticeAspects[n]) * NoticeLivCover : PaperW * 0.8f, ih = iw * NoticeAspects[n];
            // V0.8.5 (7.20) : Notice 3 : sa ligne manuscrite en haut de la feuille, l'image juste dessous.
            bool third = kind == DocumentKind.Notice3;
            float captionY = PaperH * 0.5f - 0.07f;
            float imageY = third ? captionY - 0.04f - ih * 0.5f : 0f;
            var image = GameArt.Prim(PrimitiveType.Quad, sheet, new Vector3(0f, imageY, 0.0015f), new Vector3(iw, ih, 1f), noticeImages[n]);
            image.transform.localRotation = (landscape ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity) * Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in image.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            image.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // V0.8.3 : ligne manuscrite de la Notice 3, centrée, traduite (V0.8.5 : une seule, en haut de la feuille).
            if (third) NoticeCaption.Add(sheet, new Vector3(0f, captionY, 0.0015f), "Cas d'alerte : restez groupés.");
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            if (!castShadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    static GameObject Prim(Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameArt.Prim(PrimitiveType.Cube, parent, pos, size, m);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        return go;
    }
}

// Texte du Protocole : retraduit au changement de langue ; les images des glyphes suivent la fin de leur ligne.
public class ProtocolText : MonoBehaviour
{
    TextMesh text;
    Transform sheet;
    DocumentKind kind;
    readonly Transform[] glyphs = new Transform[ProtocolBoard.RuleGlyphs.Length];

    public void Init(TextMesh mesh, Transform paper, DocumentKind document = DocumentKind.Protocole)
    {
        text = mesh;
        sheet = paper;
        kind = document;
        // Seul le Protocole porte les images des glyphes.
        for (int i = 0; i < glyphs.Length && kind == DocumentKind.Protocole; i++)
        {
            var quad = GameArt.Prim(PrimitiveType.Quad, sheet, Vector3.zero, Vector3.one, ProtocolBoard.GlyphInk(ProtocolBoard.RuleGlyphs[i]));
            quad.name = "Glyphe" + (ProtocolBoard.RuleGlyphs[i] + 1);
            // Comme le texte : le quad se voit depuis son -Z, retourné vers l'avant de la plaque.
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in quad.GetComponentsInChildren<Collider>()) Destroy(c);
            var r = quad.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            quad.layer = mesh.gameObject.layer;
            glyphs[i] = quad.transform;
        }
        Refresh();
        Loc.Changed += Refresh;
    }

    void OnDestroy() => Loc.Changed -= Refresh;

    void Refresh()
    {
        if (text == null) return;
        text.text = ProtocolBoard.Text(kind);
        text.characterSize = ProtocolBoard.SizeFor(text.text, kind);
        if (kind == DocumentKind.ListeSujets || kind == DocumentKind.LettreLiv) FitInPage();
        PlaceGlyphs();
    }

    // V0.7.27 (Note 16) : la Liste des Sujets, longue, est mesurée une fois écrite, et réduite pour tenir entièrement dans la page
    // (marges comprises), quelle que soit la langue.
    void FitInPage()
    {
        var r = text.GetComponent<MeshRenderer>();
        Vector3 size = r.localBounds.size;
        if (size.x < 1e-5f || size.y < 1e-5f) return;
        float k = Mathf.Min(ProtocolBoard.PageWidth / size.x, ProtocolBoard.PageHeight / size.y);
        if (k < 1f) text.characterSize *= k;
    }

    // Une TextMesh mesure, en unités locales, son avance en pixels (à sa taille de police) x characterSize x 0,1. Le texte est
    // retourné : il s'écrit vers le -X de la feuille.
    void PlaceGlyphs()
    {
        Font font = text.font;
        if (font == null) return;
        int size = text.fontSize > 0 ? text.fontSize : font.fontSize;
        float unit = text.characterSize * 0.1f;
        float lineStep = font.lineHeight * (font.fontSize > 0 ? size / (float)font.fontSize : 1f) * unit * text.lineSpacing;
        string[] lines = text.text.Split('\n');
        font.RequestCharactersInTexture(text.text, size, text.fontStyle);
        Vector3 origin = text.transform.localPosition;
        float glyph = lineStep * 1.25f;
        for (int i = 0; i < glyphs.Length; i++)
        {
            if (glyphs[i] == null) continue;
            string line = i + 1 < lines.Length ? lines[i + 1] : "";
            int advance = 0;
            foreach (char c in line)
                if (font.GetCharacterInfo(c, out CharacterInfo info, size, text.fontStyle)) advance += info.advance;
            float x = origin.x - advance * unit - lineStep * 0.3f - glyph * 0.5f;
            float y = origin.y - (i + 1.5f) * lineStep;
            glyphs[i].localPosition = new Vector3(x, y, origin.z);
            glyphs[i].localScale = new Vector3(glyph, glyph, 1f);
        }
    }
}

// Vue du Protocole tenu par le joueur local, devant la caméra, en bas au centre de l'écran : seulement à la première personne
// (à la troisième, on ne voit que le personnage qui le tient).
public class ProtocolView : MonoBehaviour
{
    GameObject board;
    DocumentKind kind;
    float shown;

    public static ProtocolView Create(Camera cam)
    {
        var go = new GameObject("VueProtocole");
        go.transform.SetParent(cam.transform, false);
        var view = go.AddComponent<ProtocolView>();
        view.Rebuild(DocumentKind.Protocole);
        go.SetActive(false);
        return view;
    }

    void Rebuild(DocumentKind document)
    {
        if (board != null) Destroy(board);
        kind = document;
        board = ProtocolBoard.Build(transform, 1f, false, document);
        // Le texte regarde vers +Z : on le tourne vers la caméra.
        board.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        foreach (var r in board.GetComponentsInChildren<Renderer>()) r.gameObject.layer = 2;
    }

    public void Show(bool on, DocumentKind document = DocumentKind.Protocole)
    {
        if (on && document != kind) Rebuild(document);

        if (on && !gameObject.activeSelf)
        {
            shown = 0f;
            gameObject.SetActive(true);
        }
        else if (!on && gameObject.activeSelf) gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        shown = Mathf.Min(1f, shown + Time.deltaTime * 4f);
        float k = Mathf.SmoothStep(0f, 1f, shown);
        // Monte depuis le bas de l'écran ; léger balancement des mains.
        float sway = Mathf.Sin(Time.time * 1.3f) * 0.004f;
        // V0.8.5 : en paysage (Notice LIV), plus basse que large : remontée pour garder son milieu à la même hauteur à l'écran.
        float lift = (ProtocolBoard.Height - ProtocolBoard.HeightOf(kind)) * 0.5f;
        transform.localPosition = new Vector3(0f, -0.36f + lift, 0.62f) + Vector3.down * (1f - k) * 0.35f + new Vector3(sway, sway * 0.5f, 0f);
        transform.localRotation = Quaternion.Euler(8f, 0f, -1.5f);
    }
}

// V0.8.3 : ligne manuscrite centrée d'une Notice (3), à l'encre blanche, traduite au changement de langue. "<r>...</r>" : en rouge.
public class NoticeCaption : MonoBehaviour
{
    TextMesh text;
    string key;
    const float Size = 0.0048f;

    public static void Add(Transform sheet, Vector3 pos, string french)
    {
        var mesh = GameArt.CreateText(sheet, "Legende", pos, Size, ProtocolBoard.Ink, TextAnchor.MiddleCenter, TextAlignment.Center);
        // Comme le texte du Protocole : retourné pour se lire depuis l'avant de la plaque.
        mesh.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        if (ProtocolBoard.Hand != null)
        {
            mesh.font = ProtocolBoard.Hand;
            mesh.GetComponent<MeshRenderer>().sharedMaterial = ProtocolBoard.HandMaterial;
        }
        mesh.richText = true;
        var caption = mesh.gameObject.AddComponent<NoticeCaption>();
        caption.text = mesh;
        caption.key = french;
        caption.Refresh();
        Loc.Changed += caption.Refresh;
    }

    void OnDestroy() => Loc.Changed -= Refresh;

    void Refresh()
    {
        if (text == null) return;
        string s = Loc.T(key).Replace("<r>", "<color=#D01818>").Replace("</r>", "</color>");
        text.text = s;
        // Tient dans la largeur de la feuille quelle que soit la langue.
        string plain = Loc.T(key).Replace("<r>", "").Replace("</r>", "");
        text.characterSize = Size * Mathf.Min(1f, 26f / Mathf.Max(1, plain.Length));
    }
}
