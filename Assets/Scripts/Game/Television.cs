using System.Collections.Generic;
using UnityEngine;

// Écran de la Télévision (GDD 7.6, V0.4.7) : neige de pixels gris et noirs qui clignotent et ondulent, avec un
// grésillement spatialisé à moins de 10 m. V0.7.8 : plus de vidéo YouTube ni de liaison aux Balises (contraintes
// légales) : la Télévision est un objet de décor.
// V0.7.19 (7.4) : une Télévision en vision directe d'une Balise est chargée (BeaconNetwork) : plus de neige ni de grésillement,
// l'écran montre une cloche qui balance (Assets/Sprite/Cloche_Balance, via Resources/TvArt). Chaque balancement est compté
// (Swings) : un joueur face à l'écran (GameSession) en est obnubilé et entend la cloche.
// V0.7.24 (17.4, S3) : une Cassette lue (PlayCassette) l'interrompt : écran noir, ni neige, ni grésillement, ni cloche (aucun tintement
// compté) ; l'enregistrement se diffuse à 10 m, en français ou en anglais selon la langue du joueur. 50 s plus tard, elle reprend son
// cours (neige et grésillement, ou la cloche si elle est chargée).
public class TvScreen : MonoBehaviour
{
    const int NoiseW = 48, NoiseH = 36;
    const float NoiseRefresh = 0.05f, NoiseRange = 30f;
    // V0.7.19 : l'animation (20 images : la cloche part d'un côté, revient, part de l'autre, revient) ; elle tinte une
    // fois par tour. V0.7.20 (Note 01) : deux fois plus rapide (1,2 s au lieu de 2,4 s). V0.7.22 (Note 04) : le tintement tombe au
    // moment où le battant percute le côté gauche de la cloche (au plus loin de son élan vers la droite, image 15 ; avant : image 6).
    const float BellFps = 20f / 1.2f;
    const int StrikeFrame = 14;
    // V0.8.9 : la cloche tinte à chaque balancement, à droite comme à gauche (Rings ; le son Cloche, joué par GameSession pour les
    // seuls joueurs obnubilés), un tintement sur deux plus grave ; Television_Cloche n'est plus joué. 'SwingFrames' : images où le
    // battant percute un côté (au plus loin de chaque élan, à une demi-oscillation d'écart). L'obnubilation reste à un tintement par tour.
    static readonly int[] SwingFrames = { 4, StrikeFrame };
    public int Rings { get; private set; }

    public static readonly List<TvScreen> All = new List<TvScreen>();
    public bool Charged { get; private set; }
    // Nombre de tintements depuis que la Télévision est chargée.
    public int Swings { get; private set; }
    public Vector3 ScreenPoint => screen.position;
    Mesh screenMesh;

    // V0.8.9 : contour de la vitre du modèle Meshy (sans son liseré sombre), relevé au pixel sur un rendu de face puis lissé :
    // 128 points (fx, fy) à pas constant le long du bord (serrés aussi dans les coins), dans le sens horaire vu de face, en
    // partant du bord droit de la vitre. fx : fraction de la largeur du poste depuis son bord droit (vu de face, vers -X),
    // fy : fraction de sa hauteur depuis le sol. Bords légèrement bombés, coins arrondis, comme un tube cathodique.
    static readonly float[] GlassOutline =
    {
        0.6982f, 0.6317f, 0.6982f, 0.6159f, 0.6979f, 0.6001f, 0.6972f, 0.5844f,
        0.6971f, 0.5686f, 0.6964f, 0.5528f, 0.6953f, 0.5371f, 0.6939f, 0.5214f,
        0.6926f, 0.5057f, 0.6910f, 0.4900f, 0.6894f, 0.4743f, 0.6879f, 0.4587f,
        0.6867f, 0.4429f, 0.6834f, 0.4277f, 0.6736f, 0.4172f, 0.6602f, 0.4137f,
        0.6467f, 0.4111f, 0.6331f, 0.4085f, 0.6195f, 0.4059f, 0.6059f, 0.4039f,
        0.5923f, 0.4014f, 0.5788f, 0.3984f, 0.5652f, 0.3962f, 0.5514f, 0.3949f,
        0.5378f, 0.3929f, 0.5240f, 0.3925f, 0.5103f, 0.3913f, 0.4966f, 0.3905f,
        0.4829f, 0.3909f, 0.4693f, 0.3884f, 0.4556f, 0.3868f, 0.4419f, 0.3869f,
        0.4281f, 0.3879f, 0.4144f, 0.3879f, 0.4006f, 0.3879f, 0.3868f, 0.3878f,
        0.3731f, 0.3883f, 0.3594f, 0.3891f, 0.3456f, 0.3898f, 0.3319f, 0.3904f,
        0.3181f, 0.3905f, 0.3045f, 0.3926f, 0.2909f, 0.3953f, 0.2772f, 0.3967f,
        0.2636f, 0.3985f, 0.2500f, 0.4011f, 0.2364f, 0.4035f, 0.2229f, 0.4065f,
        0.2093f, 0.4092f, 0.1958f, 0.4119f, 0.1828f, 0.4170f, 0.1734f, 0.4282f,
        0.1692f, 0.4432f, 0.1676f, 0.4588f, 0.1659f, 0.4745f, 0.1639f, 0.4901f,
        0.1637f, 0.5058f, 0.1620f, 0.5215f, 0.1610f, 0.5372f, 0.1601f, 0.5530f,
        0.1591f, 0.5687f, 0.1584f, 0.5845f, 0.1583f, 0.6002f, 0.1583f, 0.6160f,
        0.1579f, 0.6318f, 0.1573f, 0.6475f, 0.1573f, 0.6633f, 0.1575f, 0.6791f,
        0.1583f, 0.6949f, 0.1597f, 0.7105f, 0.1606f, 0.7263f, 0.1619f, 0.7420f,
        0.1633f, 0.7577f, 0.1648f, 0.7734f, 0.1661f, 0.7891f, 0.1673f, 0.8048f,
        0.1686f, 0.8205f, 0.1723f, 0.8356f, 0.1821f, 0.8463f, 0.1954f, 0.8502f,
        0.2089f, 0.8530f, 0.2226f, 0.8551f, 0.2362f, 0.8571f, 0.2498f, 0.8596f,
        0.2635f, 0.8615f, 0.2770f, 0.8641f, 0.2907f, 0.8662f, 0.3043f, 0.8682f,
        0.3180f, 0.8697f, 0.3317f, 0.8712f, 0.3454f, 0.8725f, 0.3591f, 0.8738f,
        0.3729f, 0.8747f, 0.3865f, 0.8764f, 0.4001f, 0.8785f, 0.4139f, 0.8782f,
        0.4276f, 0.8769f, 0.4413f, 0.8768f, 0.4551f, 0.8760f, 0.4688f, 0.8770f,
        0.4825f, 0.8771f, 0.4962f, 0.8759f, 0.5100f, 0.8757f, 0.5236f, 0.8751f,
        0.5370f, 0.8723f, 0.5504f, 0.8689f, 0.5640f, 0.8668f, 0.5777f, 0.8650f,
        0.5913f, 0.8626f, 0.6050f, 0.8606f, 0.6185f, 0.8575f, 0.6320f, 0.8547f,
        0.6455f, 0.8516f, 0.6590f, 0.8484f, 0.6723f, 0.8446f, 0.6828f, 0.8350f,
        0.6868f, 0.8200f, 0.6894f, 0.8045f, 0.6904f, 0.7888f, 0.6928f, 0.7733f,
        0.6937f, 0.7575f, 0.6937f, 0.7418f, 0.6952f, 0.7261f, 0.6967f, 0.7104f,
        0.6981f, 0.6947f, 0.6991f, 0.6790f, 0.6984f, 0.6632f, 0.6982f, 0.6474f,
    };
    const float GlassCenterX = 0.4279f, GlassCenterY = 0.6317f;
    const int GlassRings = 6;

    // Vitre bombée, relevée par rayons sur le modèle (121 x 101 tirs) : profondeur sous l'avant du poste, en fraction de sa
    // profondeur, sur une grille de 16 x 13 nœuds couvrant le rectangle englobant le contour (ligne 0 : le bas ; colonne 0 :
    // la gauche, vue de face). Les nœuds sont ajustés puis avancés jusqu'à ce que l'interpolation passe partout devant la vitre
    // (éclats de verre compris) : l'image ne s'y enfonce jamais, à 1 mm au-dessus en moyenne pour un poste de 1 m.
    const int DepthCols = 16, DepthRows = 13;
    const float GlassMinX = 0.1573f, GlassMaxX = 0.6991f, GlassMinY = 0.3868f, GlassMaxY = 0.8785f;
    // Marge devant la vitre (0,3 %, soit 2,4 mm pour un poste de 1 m) : ni scintillement ni éclat qui perce.
    const float GlassLift = 0.003f;
    static readonly float[] GlassDepths =
    {
        0.1345f, 0.1009f, 0.0944f, 0.0855f, 0.0744f, 0.0669f, 0.0680f, 0.0680f, 0.0670f, 0.0647f, 0.0751f, 0.0776f, 0.0903f, 0.0957f, 0.0942f, 0.1036f,
        0.0934f, 0.0843f, 0.0789f, 0.0703f, 0.0621f, 0.0559f, 0.0509f, 0.0462f, 0.0482f, 0.0515f, 0.0570f, 0.0666f, 0.0741f, 0.0820f, 0.0902f, 0.0929f,
        0.0815f, 0.0761f, 0.0650f, 0.0547f, 0.0444f, 0.0388f, 0.0340f, 0.0302f, 0.0310f, 0.0340f, 0.0412f, 0.0500f, 0.0598f, 0.0699f, 0.0797f, 0.0916f,
        0.0726f, 0.0674f, 0.0556f, 0.0438f, 0.0329f, 0.0281f, 0.0235f, 0.0204f, 0.0220f, 0.0237f, 0.0273f, 0.0360f, 0.0477f, 0.0592f, 0.0722f, 0.0820f,
        0.0742f, 0.0637f, 0.0493f, 0.0377f, 0.0260f, 0.0211f, 0.0175f, 0.0120f, 0.0140f, 0.0135f, 0.0197f, 0.0257f, 0.0393f, 0.0527f, 0.0660f, 0.0764f,
        0.0733f, 0.0623f, 0.0481f, 0.0351f, 0.0225f, 0.0166f, 0.0105f, 0.0081f, 0.0080f, 0.0086f, 0.0141f, 0.0226f, 0.0322f, 0.0470f, 0.0625f, 0.0774f,
        0.0774f, 0.0616f, 0.0476f, 0.0355f, 0.0226f, 0.0155f, 0.0091f, 0.0073f, 0.0064f, 0.0100f, 0.0122f, 0.0202f, 0.0311f, 0.0456f, 0.0605f, 0.0787f,
        0.0752f, 0.0645f, 0.0511f, 0.0375f, 0.0242f, 0.0180f, 0.0118f, 0.0088f, 0.0105f, 0.0113f, 0.0161f, 0.0229f, 0.0318f, 0.0465f, 0.0623f, 0.0765f,
        0.0757f, 0.0674f, 0.0544f, 0.0425f, 0.0304f, 0.0247f, 0.0185f, 0.0164f, 0.0169f, 0.0153f, 0.0217f, 0.0301f, 0.0379f, 0.0493f, 0.0655f, 0.0769f,
        0.0804f, 0.0733f, 0.0625f, 0.0515f, 0.0391f, 0.0340f, 0.0282f, 0.0265f, 0.0271f, 0.0259f, 0.0302f, 0.0341f, 0.0446f, 0.0581f, 0.0712f, 0.0829f,
        0.0907f, 0.0824f, 0.0735f, 0.0635f, 0.0545f, 0.0476f, 0.0416f, 0.0390f, 0.0402f, 0.0437f, 0.0468f, 0.0545f, 0.0599f, 0.0678f, 0.0770f, 0.0876f,
        0.1000f, 0.0927f, 0.0830f, 0.0792f, 0.0728f, 0.0648f, 0.0600f, 0.0565f, 0.0601f, 0.0628f, 0.0671f, 0.0747f, 0.0813f, 0.0894f, 0.0948f, 0.1010f,
        0.1393f, 0.0932f, 0.0988f, 0.0952f, 0.0831f, 0.0859f, 0.0749f, 0.0816f, 0.0818f, 0.0832f, 0.0806f, 0.0883f, 0.1000f, 0.1070f, 0.1100f, 0.1478f,
    };

    static float GlassDepth(float fx, float fy)
    {
        float u = Mathf.Clamp((fx - GlassMinX) / (GlassMaxX - GlassMinX) * (DepthCols - 1), 0f, DepthCols - 1.0001f);
        float v = Mathf.Clamp((fy - GlassMinY) / (GlassMaxY - GlassMinY) * (DepthRows - 1), 0f, DepthRows - 1.0001f);
        int i = (int)u, j = (int)v;
        float a = u - i, c = v - j;
        float d0 = Mathf.Lerp(GlassDepths[j * DepthCols + i], GlassDepths[j * DepthCols + i + 1], a);
        float d1 = Mathf.Lerp(GlassDepths[(j + 1) * DepthCols + i], GlassDepths[(j + 1) * DepthCols + i + 1], a);
        return Mathf.Lerp(d0, d1, c) - GlassLift;
    }

    // L'image couvre le rectangle englobant la vitre ; ses coins sont rognés par le contour, et la surface épouse le bombé.
    static Mesh BuildGlassMesh(Bounds b, Vector3 origin)
    {
        int n = GlassOutline.Length / 2;
        var verts = new Vector3[1 + GlassRings * n];
        var uvs = new Vector2[verts.Length];
        void Put(int k, float fx, float fy)
        {
            verts[k] = new Vector3(b.max.x - fx * b.size.x, b.min.y + fy * b.size.y, b.max.z - GlassDepth(fx, fy) * b.size.z) - origin;
            // Vu de face, l'image va de gauche à droite quand fx grandit.
            uvs[k] = new Vector2((fx - GlassMinX) / (GlassMaxX - GlassMinX), (fy - GlassMinY) / (GlassMaxY - GlassMinY));
        }
        Put(0, GlassCenterX, GlassCenterY);
        for (int r = 1; r <= GlassRings; r++)
        {
            float t = (float)r / GlassRings;
            for (int i = 0; i < n; i++)
                Put(1 + (r - 1) * n + i, Mathf.Lerp(GlassCenterX, GlassOutline[2 * i], t), Mathf.Lerp(GlassCenterY, GlassOutline[2 * i + 1], t));
        }
        // Contour dans le sens horaire vu de face : triangles tournés vers l'avant (+Z).
        var tris = new List<int>(3 * n * (2 * GlassRings - 1));
        for (int i = 0; i < n; i++) { tris.Add(0); tris.Add(1 + i); tris.Add(1 + (i + 1) % n); }
        for (int r = 1; r < GlassRings; r++)
        {
            int a = 1 + (r - 1) * n, c = 1 + r * n;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                tris.Add(a + i); tris.Add(c + i); tris.Add(c + j);
                tris.Add(a + i); tris.Add(c + j); tris.Add(a + j);
            }
        }
        var mesh = new Mesh { name = "VitreTele", vertices = verts, uv = uvs };
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
    // L'écran regarde vers l'avant du poste.
    public Vector3 ScreenNormal => transform.forward;
    float chargedAt;
    int lastFrame = -1;
    float cassetteUntil = -1f;
    AudioSource cassetteVoice;
    // Langue de l'enregistrement diffusé chez ce joueur (celle de ses sous-titres).
    bool cassetteFr;
    Texture2D blank;
    public bool PlayingCassette => cassetteUntil > 0f;

    // Sous-titre de l'enregistrement que le joueur entend (la Télévision la plus proche qui lit la Cassette, à portée de voix),
    // calé sur la position de lecture du son ; null si aucune.
    public static string CassetteSubtitle(Vector3 ear)
    {
        TvScreen best = null;
        float bestDist = GameRules.CassetteRange * GameRules.CassetteRange;
        foreach (var tv in All)
        {
            if (tv == null || tv.cassetteVoice == null || !tv.cassetteVoice.isPlaying) continue;
            float d = (tv.cassetteVoice.transform.position - ear).sqrMagnitude;
            if (d <= bestDist) { bestDist = d; best = tv; }
        }
        return best != null ? CassetteSubtitles.At(best.cassetteFr, best.cassetteVoice.time) : null;
    }

    Transform screen;
    Material screenMat;
    Texture2D noise;
    Color32[] pixels;
    AudioSource staticLoop;
    float noiseTimer, wave;
    System.Random rnd;

    // L'écran occupe la face avant (+Z) du poste, au format 4:3, d'après l'encombrement du modèle. Sur le modèle Meshy,
    // la vitre est sur la gauche (vue de face : vers +X), le panneau de boutons à droite.
    public static TvScreen Create(Transform root, Transform visual, float height, bool meshy)
    {
        Bounds b = GameArt.LocalBounds(root);
        var tv = root.gameObject.AddComponent<TvScreen>();
        tv.rnd = new System.Random(root.GetInstanceID());
        float w = b.size.x * 0.66f, h = Mathf.Min(w * 0.75f, b.size.y * 0.42f);
        w = h / 0.75f;
        Vector3 center = new Vector3(b.center.x, b.min.y + b.size.y * 0.45f, b.max.z + 0.004f);
        if (meshy)
        {
            // V0.8.9 : l'image épouse la vitre (contour aux coins arrondis et bombé) au lieu d'un rectangle plat qui
            // débordait sur le liseré aux quatre coins et flottait devant les bords de la vitre.
            center = new Vector3(b.max.x - GlassCenterX * b.size.x, b.min.y + GlassCenterY * b.size.y,
                b.max.z - GlassDepth(GlassCenterX, GlassCenterY) * b.size.z);
            var go = new GameObject("Ecran");
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            tv.screenMesh = BuildGlassMesh(b, center);
            go.AddComponent<MeshFilter>().sharedMesh = tv.screenMesh;
            go.AddComponent<MeshRenderer>();
            tv.screen = go.transform;
        }
        else
        {
            tv.screen = GameArt.Prim(PrimitiveType.Quad, root, center, new Vector3(w, h, 1f), null).transform;
            tv.screen.name = "Ecran";
            // Le Quad est visible depuis -Z : on le retourne vers l'avant.
            tv.screen.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
        tv.noise = new Texture2D(NoiseW, NoiseH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tv.pixels = new Color32[NoiseW * NoiseH];
        tv.screenMat = new Material(GameArt.Emissive("TvScreenBase", new Color(0.05f, 0.05f, 0.05f), Color.white)) { name = "EcranTele" };
        tv.screenMat.mainTexture = tv.noise;
        tv.screenMat.SetTexture("_EmissionMap", tv.noise);
        var r = tv.screen.GetComponent<Renderer>();
        r.sharedMaterial = tv.screenMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // V0.7.23 (Note 02) : grésillement un peu moins fort (0,45 -> 0,36).
        tv.staticLoop = GameAudio.Loop3D("tv_static", root, tv.screen.localPosition, 0.36f, GameRules.TvSoundRange);
        if (tv.staticLoop != null) tv.staticLoop.Play();
        tv.DrawNoise();
        All.Add(tv);
        return tv;
    }

    // V0.7.19 : reliée (ou non) à une Balise.
    public void SetCharged(bool on)
    {
        if (on == Charged) return;
        Charged = on;
        Swings = 0;
        Rings = 0;
        lastFrame = -1;
        chargedAt = Time.time;
        if (PlayingCassette) return;
        if (staticLoop != null) { if (on) staticLoop.Stop(); else staticLoop.Play(); }
        if (on) ShowBellFrame(0);
        else
        {
            screenMat.mainTexture = noise;
            screenMat.SetTexture("_EmissionMap", noise);
            DrawNoise();
        }
    }

    public void PlayCassette()
    {
        cassetteUntil = Time.time + GameRules.CassetteDuration;
        if (staticLoop != null) staticLoop.Stop();
        if (blank == null)
        {
            blank = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            blank.SetPixel(0, 0, Color.black);
            blank.Apply(false);
        }
        screenMat.mainTexture = blank;
        screenMat.SetTexture("_EmissionMap", blank);
        if (cassetteVoice != null) Destroy(cassetteVoice.gameObject);
        cassetteFr = Loc.Current == Lang.Fr;
        cassetteVoice = GameAudio.Loop3D(cassetteFr ? "cassette_fr" : "cassette_en", transform, screen.localPosition, 1f, GameRules.CassetteRange);
        if (cassetteVoice != null)
        {
            cassetteVoice.loop = false;
            cassetteVoice.Play();
        }
    }

    void EndCassette()
    {
        cassetteUntil = -1f;
        if (cassetteVoice != null) Destroy(cassetteVoice.gameObject);
        cassetteVoice = null;
        // Reprise : la cloche depuis le début si elle est chargée, sinon la neige et son grésillement.
        Swings = 0;
        Rings = 0;
        lastFrame = -1;
        chargedAt = Time.time;
        if (Charged) ShowBellFrame(0);
        else
        {
            if (staticLoop != null) staticLoop.Play();
            screenMat.mainTexture = noise;
            screenMat.SetTexture("_EmissionMap", noise);
            DrawNoise();
        }
    }

    void ShowBellFrame(int frame)
    {
        var art = TvArt.Get();
        if (art == null || art.bellFrames == null || art.bellFrames.Length == 0) return;
        Texture2D tex = art.bellFrames[frame % art.bellFrames.Length];
        screenMat.mainTexture = tex;
        screenMat.SetTexture("_EmissionMap", tex);
    }

    void Update()
    {
        if (PlayingCassette)
        {
            if (Time.time >= cassetteUntil) EndCassette();
            else return;
        }
        if (Charged)
        {
            var art = TvArt.Get();
            int count = art != null && art.bellFrames != null && art.bellFrames.Length > 0 ? art.bellFrames.Length : 20;
            int step = Mathf.FloorToInt((Time.time - chargedAt) * BellFps);
            int frame = step % count;
            if (step != lastFrame)
            {
                if (frame == StrikeFrame) Swings++;
                if (System.Array.IndexOf(SwingFrames, frame) >= 0) Rings++;
                lastFrame = step;
                ShowBellFrame(frame);
            }
            return;
        }
        // Neige : seulement quand quelqu'un peut la voir.
        Camera cam = Camera.main;
        if (cam == null || (cam.transform.position - screen.position).sqrMagnitude > NoiseRange * NoiseRange) return;
        noiseTimer -= Time.deltaTime;
        if (noiseTimer > 0f) return;
        noiseTimer = NoiseRefresh;
        DrawNoise();
    }

    // Pixels gris et noirs au hasard, une bande plus claire qui défile et des lignes qui ondulent.
    void DrawNoise()
    {
        wave += 0.35f;
        for (int y = 0; y < NoiseH; y++)
        {
            float band = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(y * 0.08f - wave * 0.2f, 1.6f) - 0.8f) * 3f);
            int shift = Mathf.RoundToInt(Mathf.Sin(y * 0.45f + wave) * 2f);
            for (int x = 0; x < NoiseW; x++)
            {
                double n = rnd.NextDouble();
                byte v = (byte)(n < 0.45 ? 10 + rnd.Next(30) : 90 + rnd.Next(140));
                v = (byte)Mathf.Min(255, v + band * 60f);
                pixels[y * NoiseW + Mathf.Abs((x + shift) % NoiseW)] = new Color32(v, v, v, 255);
            }
        }
        noise.SetPixels32(pixels);
        noise.Apply(false);
    }

    void OnDestroy()
    {
        All.Remove(this);
        if (noise != null) Destroy(noise);
        if (blank != null) Destroy(blank);
        if (screenMat != null) Destroy(screenMat);
        if (screenMesh != null) Destroy(screenMesh);
    }
}
