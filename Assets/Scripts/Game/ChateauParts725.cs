using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (11.3) : pièces du Château.
// - CandleArt : bougies (10 modèles Meshy, Resources/Art/Bougie01 à Bougie10), en cire blanche. Les modèles ont une flamme sculptée,
//   grise ou noire : repérée une fois par modèle sur le maillage (pointe, puis profil de la flamme jusqu'à la cire), elle est retirée
//   du maillage avec sa mèche (V0.7.27 : avant, une boule blanche la recouvrait mal, une sphère posée sur une flamme grise), et
//   remplacée par une mèche noire et une vraie flamme blanche lumineuse en goutte, ronde en bas et effilée en haut. Une petite lumière vacillante (bougie) éclaire faiblement les environs ; pas plus d'une lumière
//   tous les 3 m (les bougies sont nombreuses : le nombre de lampes calculées au pixel reste limité). La flamme vacille et porte une
//   petite pointe qui danse (CandleFlameDance).
// - RedTowerTrap : dernier étage d'une Tour (ou d'un Donjon) rouge : franchir la ligne (le centre de l'étage, vers le mannequin)
//   fait apparaître une Tour temporaire (GameSession).
// - RiggedTarget (EE3) : cible humaine truquée, qui baisse légèrement un bras la première fois qu'un joueur la regarde depuis sa salle.
public static class CandleArt
{
    public const int Models = 10;
    const float FlatDish = 0.0196f;
    const float LightSpacing = 3f, LightRange = 3.2f, LightIntensity = 0.55f;
    // Modèles dont la texture Meshy est sombre : cire blanche à la place.
    static readonly bool[] DarkWax = { true, false, false, false, false, false, true, false, false, true };

    // Flamme sculptée d'un modèle, en fractions de sa plus grande dimension (hauteurs depuis le bas du modèle) : axe (x, z), pointe,
    // bas de la flamme (col de la mèche, ou bord de la cire), fond (la surface de la cire sous la mèche, au fond d'un creux pour une
    // bougie fondue), rayon du ventre de la flamme.
    struct Flame { public float x, z, tip, wax, floor, belly; }
    static readonly Dictionary<int, List<Flame>> flames = new Dictionary<int, List<Flame>>();
    // Maillages du modèle sans ses flammes sculptées (un par MeshFilter, dans l'ordre de GetComponentsInChildren).
    static readonly Dictionary<int, Mesh[]> stripped = new Dictionary<int, Mesh[]>();
    static readonly List<Vector3> lights = new List<Vector3>();

    // Début du décor d'une zone : les lumières déjà posées ne comptent plus (autre zone).
    public static void BeginZone() => lights.Clear();

    static Material wax;
    // Cire blanche, à peine lumineuse (la lueur de la flamme la traverse).
    static Material Wax
    {
        get
        {
            if (wax != null) return wax;
            wax = GameArt.Emissive("CireBlanche", new Color(0.9f, 0.89f, 0.86f), new Color(0.09f, 0.085f, 0.08f));
            wax.mainTexture = GameArt.Noise("concrete", 64, 0.92f, 0.08f, 5);
            return wax;
        }
    }

    public static Material FlameMaterial(Color tint) =>
        tint == Color.white ? GameArt.Unlit("FlammeBougieBlanche", new Color(1f, 1f, 0.97f)) : GameArt.Unlit("FlammeBougieRouge", new Color(1f, 0.35f, 0.32f));

    // Bougie (modèle 'model', de 0 à 9) posée au sol à l'origine de son parent, sa plus grande dimension à 'size'. 'tint' : couleur
    // de sa lumière (blanc, ou rouge dans une Tour rouge) ; 'allowLight' : peut-elle éclairer (sinon, flamme lumineuse seule).
    public static GameObject Spawn(Transform parent, int model, float size, Color tint, bool allowLight, System.Random rnd)
    {
        string name = "Bougie" + (model + 1).ToString("00");
        var go = GameArt.SpawnModelFloor(name, parent, size);
        if (go == null) return null;
        go.name = "Bougie";
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (DarkWax[model]) r.sharedMaterial = Wax;
        }
        var list = FlamesOf(model, go);
        StripFlames(model, go, list);
        Material glow = FlameMaterial(tint);
        Material wick = GameArt.Lit("MecheBougie", new Color(0.05f, 0.045f, 0.04f), null, 0.2f);
        Renderer first = null;
        Vector3 highest = Vector3.up * size;
        float best = float.NegativeInfinity;
        foreach (var f in list)
        {
            // Du fond (la cire) à la pointe : la mèche en bas (jusqu'au col, au plus un quart), la flamme au-dessus.
            float floor = f.floor * size, tipY = f.tip * size;
            float foot = floor + Mathf.Min(f.wax * size - floor, (tipY - floor) * 0.25f);
            float span = tipY - foot;
            float height = span * 0.9f, width = Mathf.Min(f.belly * 2f * size, height * 0.42f);
            Vector3 axis = new Vector3(f.x * size, 0f, f.z * size);
            float wickTop = foot + height * 0.12f;
            var stub = GameArt.Prim(PrimitiveType.Cylinder, go.transform, axis + Vector3.up * ((floor + wickTop) * 0.5f - 0.002f),
                new Vector3(width * 0.12f, (wickTop - floor) * 0.5f + 0.002f, width * 0.12f), wick);
            stub.name = "Meche";
            stub.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var c in stub.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var flame = GameArt.MeshObject("Flamme", go.transform, CandleFlameDance.FlameMesh, glow);
            Vector3 center = axis + Vector3.up * (tipY - height * 0.5f);
            flame.transform.localPosition = center;
            flame.transform.localScale = new Vector3(width, height, width);
            flame.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CandleFlameDance.Add(flame, glow);
            if (first == null) first = flame.GetComponent<Renderer>();
            if (center.y > best) { best = center.y; highest = center; }
        }
        if (allowLight && first != null) AddLight(go.transform, highest, tint, first);
        // V0.7.25 (passe glitchs) : la coupelle plate de Bougie07 (2 % de sa taille) scintillait avec le sol ou le dessus d'une caisse :
        // la bougie est enfoncée de son épaisseur (la coupelle passe sous la surface, la bougie reste debout).
        if (model == 6)
            foreach (Transform child in go.transform) child.localPosition += Vector3.down * (size * FlatDish + 0.012f);
        return go;
    }

    // Lumière de la bougie (une seule tous les 'LightSpacing' mètres), vacillante, éteinte pendant le Couvre Feu comme les autres.
    // Appelée une fois la bougie à sa place.
    static void AddLight(Transform candle, Vector3 local, Color tint, Renderer glow)
    {
        var holder = candle.gameObject.AddComponent<CandleLightPending>();
        holder.local = local + Vector3.up * 0.12f;
        holder.tint = tint;
        holder.glow = glow;
    }

    // À appeler après avoir placé la bougie : sa lumière, si aucune autre n'éclaire déjà ce coin.
    public static void Settle(GameObject candle)
    {
        if (candle == null) return;
        var pending = candle.GetComponent<CandleLightPending>();
        if (pending == null) return;
        Vector3 at = candle.transform.TransformPoint(pending.local);
        Object.Destroy(pending);
        foreach (var p in lights) if ((p - at).sqrMagnitude < LightSpacing * LightSpacing) return;
        lights.Add(at);
        var l = new GameObject("LueurBougie").AddComponent<Light>();
        l.transform.SetParent(candle.transform, false);
        l.transform.position = at;
        l.type = LightType.Point;
        l.color = pending.tint == Color.white ? new Color(1f, 0.95f, 0.85f) : new Color(1f, 0.22f, 0.18f);
        l.intensity = LightIntensity;
        l.range = LightRange;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        var flicker = candle.AddComponent<FlickerLight>();
        flicker.Init(l, pending.glow, false);
        flicker.Candle();
    }

    // Flammes d'un modèle (repérées une fois, puis gardées).
    static List<Flame> FlamesOf(int model, GameObject holder)
    {
        if (flames.TryGetValue(model, out var known)) return known;
        var result = new List<Flame>();
        flames[model] = result;
        var pts = new List<Vector3>();
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
            Matrix4x4 m = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
        }
        if (pts.Count == 0) return result;
        var b = new Bounds(pts[0], Vector3.zero);
        foreach (var p in pts) b.Encapsulate(p);
        float D = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), H = b.size.y;
        pts.Sort((a, c) => c.y.CompareTo(a.y));
        var tips = new List<Vector3>();
        float r0 = 0.07f * D, band = 0.03f * H;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 p = pts[i];
            if (tips.Count >= 8 || p.y < b.min.y + 0.3f * H) break;
            if (tips.Exists(t => Flat(t - p) < r0)) continue;
            // Une pointe : juste sous elle, la flamme est étroite (un dessus de cire plat s'étale). Points triés par hauteur : on ne
            // regarde que la tranche de hauteur voisine.
            float spread = 0f;
            for (int j = i + 1; j < pts.Count && pts[j].y >= p.y - band; j++)
            {
                float d = Flat(pts[j] - p);
                if (d < 0.15f * D) spread = Mathf.Max(spread, d);
            }
            tips.Add(p);
            if (spread > 0.035f * D) continue;   // (retenue comme sommet, sans flamme)
            var f = Measure(pts, i, D, H);
            // Rapportée à la plus grande dimension, hauteurs depuis le bas du modèle.
            result.Add(new Flame { x = p.x / D, z = p.z / D, tip = (p.y - b.min.y) / D, wax = (f.wax - b.min.y) / D, floor = (f.floor - b.min.y) / D, belly = f.belly / D });
        }
        return result;
    }

    // Profil sous la pointe, par tranches de 1,5 % de la hauteur (le maillage Meshy n'a pas de sommet dans des tranches plus fines) :
    // la flamme s'élargit (son ventre) puis se resserre sur la mèche (le col), ou s'arrête sur la cire (la largeur bondit). Le bas de
    // la flamme est le haut de la première de ces tranches ; les tranches sans sommet sont ignorées. Plus bas, on suit la seule colonne
    // de la flamme (son ventre, un peu élargi) jusqu'au fond, là où la cire la remplit : la mèche, ou le bas d'une flamme plantée dans
    // le creux d'une bougie fondue (Bougie05, Bougie08 : le bord du creux arrêtait la mesure).
    static (float wax, float floor, float belly) Measure(List<Vector3> pts, int tipIndex, float D, float H)
    {
        Vector3 tip = pts[tipIndex];
        const int Slices = 40;
        float step = 0.015f * H, reach = 0.12f * D;
        var width = new float[Slices];
        for (int k = tipIndex; k < pts.Count; k++)
        {
            int s = (int)((tip.y - pts[k].y) / step);
            if (s >= Slices) break;
            float d = Flat(pts[k] - tip);
            if (d <= reach) width[s] = Mathf.Max(width[s], d);
        }
        float belly = 0f, prev = 0f;
        int bellyAt = 0, stop = -1;
        for (int s = 0; s < Slices && stop < 0; s++)
        {
            float w = width[s];
            if (w <= 0f) continue;
            // Cire : bien plus large que la tranche précédente, et plus large qu'aucune flamme (3,5 % du modèle).
            if (s >= 4 && prev > 0f && w >= prev * 1.4f && w >= 0.035f * D) stop = s;
            // Col de la mèche, sous le ventre.
            else if (s >= 4 && s > bellyAt && w < belly * 0.62f) stop = s;
            else
            {
                if (w > belly) { belly = w; bellyAt = s; }
                prev = w;
            }
        }
        belly = Mathf.Clamp(belly, 0.006f * D, 0.04f * D);
        if (stop < 0) return (tip.y - 0.12f * H, tip.y - 0.12f * H, belly);
        float wax = tip.y - stop * step;
        // Fond : la première tranche où la colonne de la flamme est remplie (la surface de la cire).
        float column = belly * 1.4f, floor = wax;
        var inner = new float[Slices];
        for (int k = tipIndex; k < pts.Count; k++)
        {
            int s = (int)((tip.y - pts[k].y) / step);
            if (s >= Slices) break;
            if (s < stop) continue;
            float d = Flat(pts[k] - tip);
            if (d <= column) inner[s] = Mathf.Max(inner[s], d);
        }
        for (int s = stop; s < Slices; s++)
        {
            if (inner[s] >= belly * 1.25f) { floor = tip.y - s * step; break; }
            if (inner[s] > 0f) floor = tip.y - (s + 1) * step;
        }
        // Jamais plus bas que la moitié de la hauteur de la flamme sous son col.
        floor = Mathf.Max(floor, wax - (tip.y - wax) * 0.5f);
        return (wax, Mathf.Min(floor, wax), belly);
    }

    // Le modèle sans ses flammes sculptées : les triangles au-dessus de la cire, dans la colonne de chaque flamme (son ventre, un peu
    // élargi), sont retirés (la mèche avec eux). Calculé une fois par modèle (la géométrie ne dépend pas de la taille de la bougie).
    // Bougies à cire claire : les triangles sombres de la texture (flamme noire sculptée), dans une colonne plus large et jusque plus
    // bas, sont retirés aussi ; le plus bas d'entre eux devient le fond où la mèche est plantée (flamme noire en feuille, plantée dans
    // le creux d'une bougie fondue : Bougie05, Bougie08).
    static void StripFlames(int model, GameObject holder, List<Flame> list)
    {
        var filters = holder.GetComponentsInChildren<MeshFilter>();
        if (list.Count == 0 || filters.Length == 0) return;
        if (!stripped.TryGetValue(model, out var meshes) || meshes.Length != filters.Length || System.Array.Exists(meshes, m => m == null))
        {
            var pts = new List<Vector3>();
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 mm = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(mm.MultiplyPoint3x4(v));
            }
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var q in pts) b.Encapsulate(q);
            float D = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            meshes = new Mesh[filters.Length];
            var darkFloor = new float[list.Count];
            var darkSum = new Vector3[list.Count];
            var darkCount = new int[list.Count];
            for (int q = 0; q < darkFloor.Length; q++) darkFloor[q] = float.MaxValue;
            for (int k = 0; k < filters.Length; k++)
            {
                Mesh src = filters[k].sharedMesh;
                if (src == null || !src.isReadable) { meshes[k] = src; continue; }
                Matrix4x4 m = holder.transform.worldToLocalMatrix * filters[k].transform.localToWorldMatrix;
                var v = src.vertices;
                var uv = src.uv;
                var mr = filters[k].GetComponent<MeshRenderer>();
                Texture2D colors = !DarkWax[model] && uv != null && uv.Length == v.Length && mr != null && mr.sharedMaterial != null
                    ? ReadableCopy(mr.sharedMaterial.mainTexture) : null;
                var copy = Object.Instantiate(src);
                copy.name = src.name + "_SansFlamme";
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    var t = src.GetTriangles(sm);
                    var keep = new List<int>(t.Length);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 g = m.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                        bool inFlame = false;
                        for (int q = 0; q < list.Count && !inFlame; q++)
                        {
                            var f = list[q];
                            float dx = g.x - f.x * D, dz = g.z - f.z * D, h = g.y - b.min.y;
                            if (h > f.floor * D + 0.0005f * D && dx * dx + dz * dz <= Sq(f.belly * D * 1.3f + 0.004f * D)) inFlame = true;
                            // Flamme sombre sculptée (texture), plus large et plus bas.
                            else if (colors != null && h > (Mathf.Min(f.floor, f.tip - 0.35f)) * D && h <= f.tip * D + 0.002f * D
                                     && dx * dx + dz * dz <= Sq(Mathf.Max(f.belly * 3f, 0.06f) * D))
                            {
                                Vector2 c = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f;
                                Color px = colors.GetPixelBilinear(c.x, c.y);
                                if (px.r * 0.3f + px.g * 0.59f + px.b * 0.11f < 0.3f)
                                {
                                    inFlame = true;
                                    float low = Mathf.Min(m.MultiplyPoint3x4(v[t[i]]).y, Mathf.Min(m.MultiplyPoint3x4(v[t[i + 1]]).y, m.MultiplyPoint3x4(v[t[i + 2]]).y));
                                    darkFloor[q] = Mathf.Min(darkFloor[q], (low - b.min.y) / D);
                                    darkSum[q] += g / D;
                                    darkCount[q]++;
                                }
                            }
                        }
                        if (!inFlame) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    }
                    copy.SetTriangles(keep, sm);
                }
                copy.RecalculateBounds();
                meshes[k] = copy;
                if (colors != null) { if (Application.isPlaying) Object.Destroy(colors); else Object.DestroyImmediate(colors); }
            }
            // La mèche et la flamme partent du bas de la flamme sombre retirée.
            for (int q = 0; q < list.Count; q++)
                if (darkFloor[q] < list[q].floor)
                {
                    var f = list[q];
                    f.floor = darkFloor[q];
                    f.wax = Mathf.Min(f.wax, darkFloor[q]);
                    // Centrée sur la flamme sombre retirée (sa pointe peut pencher de côté).
                    if (darkCount[q] > 0) { f.x = darkSum[q].x / darkCount[q]; f.z = darkSum[q].z / darkCount[q]; }
                    list[q] = f;
                }
            stripped[model] = meshes;
        }
        for (int k = 0; k < filters.Length; k++) if (meshes[k] != null) filters[k].sharedMesh = meshes[k];
    }

    static float Sq(float x) => x * x;

    // Copie lisible d'une texture importée (non lisible) : rendue dans une RenderTexture puis relue.
    static Texture2D ReadableCopy(Texture source)
    {
        if (source == null) return null;
        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        copy.Apply(false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return copy;
    }

    static float Flat(Vector3 d) => Mathf.Sqrt(d.x * d.x + d.z * d.z);

    class CandleLightPending : MonoBehaviour
    {
        public Vector3 local;
        public Color tint;
        public Renderer glow;
    }
}

// Flamme d'une bougie (CandleArt), d'un lustre ou d'une torche (WorldBuilder.Kit) : la partie lumineuse vacille légèrement (elle
// respire et tremble de quelques millimètres) et une petite pointe, posée sur son sommet, danse comme sur une vraie bougie (elle
// penche, s'étire et se tasse, irrégulièrement). Tout est mesuré sur la flamme telle qu'elle est posée dans le monde (les modèles
// importés peuvent être tournés ou agrandis). Purement visuel et local ; rien n'est calculé hors de la vue ou au-delà de 'DanceRange'.
public class CandleFlameDance : MonoBehaviour
{
    const float DanceRange = 30f;
    // Pointe, en fractions de la taille de la flamme (largeur, hauteur) : sa base est cachée dans la flamme.
    public const float TipBase = 0.22f;
    const float TipRadius = 0.32f, TipHeight = 0.62f;
    const int TipSides = 10, TipRings = 6;

    static Mesh tipMesh;
    Renderer ball, tip, leader;
    Transform tipPivot;
    Vector3 baseScale, basePos, tipScale, tipPos;
    Quaternion tipRot;
    float seed, jitter;

    // 'tipBase' : hauteur de la base de la pointe au-dessus du centre de la flamme, en fraction de sa hauteur ; 'tipWidth',
    // 'tipLength' : pointe plus fine ou plus courte (une flamme déjà effilée, comme celle des torches, la prolonge par son sommet).
    // 'leader' : flamme dont celle-ci suit l'extinction (les bougies d'un lustre s'éteignent ensemble avec sa lumière).
    public static void Add(GameObject flame, Material glow, float tipBase = TipBase, float tipWidth = 1f, float tipLength = 1f, Renderer leader = null)
    {
        var d = flame.AddComponent<CandleFlameDance>();
        // Le rendu peut être porté par un enfant ('flame' est alors un pivot au centre de la flamme : torches).
        d.ball = flame.GetComponentInChildren<Renderer>();
        d.leader = leader;
        d.seed = (flame.GetInstanceID() & 0xffff) * 0.0137f;
        Bounds wb = d.ball.bounds;
        d.jitter = wb.size.x * 0.035f;
        d.tipPivot = new GameObject("Pointe").transform;
        d.tipPivot.SetParent(flame.transform, false);
        d.tipPivot.position = wb.center + Vector3.up * (tipBase * wb.size.y);
        // Toujours droite (axe Y vers le haut), quelle que soit la rotation d'import du modèle.
        d.tipPivot.rotation = Quaternion.Euler(0f, flame.transform.eulerAngles.y, 0f);
        Vector3 ls = flame.transform.lossyScale;
        bool upright = Vector3.Dot(flame.transform.up, Vector3.up) > 0.99f;
        Vector3 inv = upright ? new Vector3(1f / Mathf.Abs(ls.x), 1f / Mathf.Abs(ls.y), 1f / Mathf.Abs(ls.z)) : Vector3.one / Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
        d.tipPivot.localScale = Vector3.Scale(Vector3.Scale(wb.size, new Vector3(tipWidth, tipLength, tipWidth)), inv);
        d.tip = GameArt.MeshObject("PointeFlamme", d.tipPivot, TipMesh, glow).GetComponent<Renderer>();
        d.tip.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // V0.7.27 : corps de la flamme (bougies, lustres) : une goutte centrée sur l'origine, de 1 de large et 1 de haut (comme une sphère
    // de rayon 0,5) : ronde et pleine en bas (son ventre au tiers de la hauteur), effilée vers le haut, où la pointe qui danse la
    // prolonge.
    static Mesh flameMesh;
    public static Mesh FlameMesh
    {
        get
        {
            if (flameMesh != null) return flameMesh;
            const int rings = 14, sides = 14;
            var v = new List<Vector3>();
            var t = new List<int>();
            float norm = Mathf.Pow(1f / 3f, 0.45f) * Mathf.Pow(2f / 3f, 0.9f);
            v.Add(new Vector3(0f, -0.5f, 0f));
            for (int r = 1; r < rings; r++)
            {
                float k = r / (float)rings;
                float radius = 0.5f * Mathf.Pow(k, 0.45f) * Mathf.Pow(1f - k, 0.9f) / norm;
                for (int sd = 0; sd < sides; sd++)
                {
                    float a = sd * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * radius, k - 0.5f, Mathf.Sin(a) * radius));
                }
            }
            v.Add(new Vector3(0f, 0.5f, 0f));
            int top = v.Count - 1;
            for (int sd = 0; sd < sides; sd++) t.AddRange(new[] { 0, 1 + sd, 1 + (sd + 1) % sides });
            for (int r = 0; r < rings - 2; r++)
                for (int sd = 0; sd < sides; sd++)
                {
                    int a = 1 + r * sides + sd, b = 1 + r * sides + (sd + 1) % sides, c = a + sides, d = b + sides;
                    t.AddRange(new[] { a, c, b, b, c, d });
                }
            int last = 1 + (rings - 2) * sides;
            for (int sd = 0; sd < sides; sd++) t.AddRange(new[] { last + sd, top, last + (sd + 1) % sides });
            // Les deux faces (comme la pointe) : visible de partout, quel que soit le sens des triangles.
            for (int i = 0, n = t.Count; i < n; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] });
            flameMesh = new Mesh { name = "FlammeGoutte" };
            flameMesh.SetVertices(v);
            flameMesh.SetTriangles(t, 0);
            flameMesh.RecalculateNormals();
            flameMesh.RecalculateBounds();
            return flameMesh;
        }
    }

    // Goutte effilée : ronde à la base, qui se resserre jusqu'à une pointe fine (axe Y, base en 0).
    static Mesh TipMesh
    {
        get
        {
            if (tipMesh != null) return tipMesh;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int r = 0; r <= TipRings; r++)
            {
                float k = r / (float)TipRings;
                float radius = TipRadius * Mathf.Pow(1f - k, 1.25f);
                for (int s = 0; s < TipSides; s++)
                {
                    float a = s * Mathf.PI * 2f / TipSides;
                    v.Add(new Vector3(Mathf.Cos(a) * radius, k * TipHeight, Mathf.Sin(a) * radius));
                }
            }
            for (int r = 0; r < TipRings; r++)
                for (int s = 0; s < TipSides; s++)
                {
                    int a = r * TipSides + s, b = r * TipSides + (s + 1) % TipSides, c = a + TipSides, d = b + TipSides;
                    // Les deux faces (la pointe, fine, se voit de partout).
                    t.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
                }
            tipMesh = new Mesh { name = "PointeFlamme" };
            tipMesh.SetVertices(v);
            tipMesh.SetTriangles(t, 0);
            tipMesh.RecalculateNormals();
            tipMesh.RecalculateBounds();
            return tipMesh;
        }
    }

    // Pose de repos relevée une fois la bougie en place (Bougie07 est enfoncée après la création de sa flamme).
    void Start()
    {
        baseScale = transform.localScale;
        basePos = transform.localPosition;
        tipScale = tipPivot.localScale;
        tipPos = tipPivot.localPosition;
        tipRot = tipPivot.localRotation;
    }

    void Update()
    {
        // La pointe s'éteint avec la boule (Couvre Feu, coupures près d'un Roi : FlickerLight), la boule avec sa flamme de tête.
        if (leader != null && ball.enabled != leader.enabled) ball.enabled = leader.enabled;
        if (tip.enabled != ball.enabled) tip.enabled = ball.enabled;
        if (!ball.enabled || !ball.isVisible) return;
        Camera cam = Camera.main;
        if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > DanceRange * DanceRange) return;
        float time = Time.time;
        float N(float offset, float speed) => Mathf.PerlinNoise(seed + offset, time * speed) * 2f - 1f;
        // Boule : respiration lente et frémissement rapide (quelques pour cent), petit tremblement latéral.
        float breathe = 1f + N(3.1f, 1.7f) * 0.05f + N(7.7f, 9f) * 0.03f;
        transform.localScale = new Vector3(baseScale.x * (1f + N(11.3f, 6f) * 0.03f), baseScale.y * breathe, baseScale.z * (1f + N(13.9f, 6f) * 0.03f));
        // Tremblement mesuré dans le monde (quelques pour cent de la largeur de la flamme), ramené au repère du parent.
        Vector3 shake = new Vector3(N(17.5f, 4f), 0f, N(19.1f, 4f)) * jitter;
        transform.localPosition = basePos + (transform.parent != null ? transform.parent.InverseTransformVector(shake) : shake);
        // Pointe : elle penche de côté et d'autre, s'étire et se tasse ; de temps en temps un sursaut plus vif.
        float jolt = Mathf.Clamp01((Mathf.PerlinNoise(seed + 23.7f, time * 0.9f) - 0.62f) * 4f);
        float sway = 14f + jolt * 16f;
        tipPivot.localPosition = tipPos;
        tipPivot.localRotation = tipRot * Quaternion.Euler(N(29.3f, 3.2f) * sway + N(31.9f, 11f) * 4f, 0f, N(37.1f, 2.7f) * sway + N(41.3f, 13f) * 4f);
        float stretch = 1f + N(43.7f, 5.5f) * 0.28f + jolt * 0.25f;
        tipPivot.localScale = Vector3.Scale(tipScale, new Vector3(1f / Mathf.Sqrt(stretch), stretch, 1f / Mathf.Sqrt(stretch)));
    }
}

public class RedTowerTrap : MonoBehaviour
{
    public static readonly Dictionary<int, RedTowerTrap> All = new Dictionary<int, RedTowerTrap>();
    public int Id { get; private set; }
    public Vector3 SpawnPoint { get; private set; }
    public float SpawnYaw { get; private set; }
    Vector3 center, toward;
    float radius, floorY;
    bool sent;

    public void Init(int id, Vector3 floorCenter, Vector3 towardMannequin, float floorRadius, Vector3 spawn, float yaw)
    {
        Id = id;
        center = floorCenter;
        toward = new Vector3(towardMannequin.x, 0f, towardMannequin.z).normalized;
        radius = floorRadius;
        floorY = floorCenter.y;
        SpawnPoint = spawn;
        SpawnYaw = yaw;
        All[id] = this;
    }

    void OnDestroy()
    {
        if (All.TryGetValue(Id, out var t) && t == this) All.Remove(Id);
    }

    public void ResetTrap() => sent = false;

    void Update()
    {
        if (sent) return;
        foreach (var p in PlayerPresence.All)
        {
            if (!p.IsLocal || !p.Alive) continue;
            Vector3 pos = p.Position;
            if (pos.y < floorY - 0.6f || pos.y > floorY + 3.5f) continue;
            Vector3 d = pos - center;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            // La ligne : le diamètre de l'étage perpendiculaire à la direction du mannequin.
            if (Vector3.Dot(d, toward) < 0.3f) continue;
            // Refusé (manche pas lancée, joueur mort...) : le piège reste armé, il se déclenchera au prochain passage.
            sent = GameSession.Instance != null && GameSession.Instance.TriggerRedTower(this);
            return;
        }
    }
}

// EE3 : cible humaine truquée. Purement local : chez chaque joueur, la première fois qu'il la regarde depuis sa salle, elle baisse
// légèrement un bras, puis ne bouge plus.
public class RiggedTarget : MonoBehaviour
{
    const float LookAngle = 22f, LookRange = 25f, Drop = 14f, DropTime = 0.8f;
    Transform arm;
    Bounds room;
    float t = -1f;

    // 'holder' : la cible (modèle CibleHumaine posé par SpawnModelFloor) ; 'roomBounds' : sa salle (monde).
    public static RiggedTarget Make(GameObject holder, Bounds roomBounds)
    {
        var mf = holder.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
        Mesh src = mf.sharedMesh;
        Matrix4x4 toHolder = holder.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        var v = src.vertices;
        var local = new Vector3[v.Length];
        var b = new Bounds();
        for (int k = 0; k < v.Length; k++)
        {
            local[k] = toHolder.MultiplyPoint3x4(v[k]);
            if (k == 0) b = new Bounds(local[k], Vector3.zero);
            else b.Encapsulate(local[k]);
        }
        float H = b.size.y, cx = b.center.x;
        // Demi-largeur du torse, à hauteur de poitrine (au-dessus des bras tombants) : le 60e centile des écarts au centre.
        var chest = new List<float>();
        foreach (var p in local) if (p.y > b.min.y + 0.66f * H && p.y < b.min.y + 0.74f * H) chest.Add(Mathf.Abs(p.x - cx));
        if (chest.Count < 10) return null;
        chest.Sort();
        float half = chest[(int)(chest.Count * 0.6f)];
        bool Arm(Vector3 p) => p.x - cx > half * 1.08f && p.y > b.min.y + 0.3f * H && p.y < b.min.y + 0.8f * H;
        var tris = src.triangles;
        var bodyTris = new List<int>();
        var armTris = new List<int>();
        for (int k = 0; k < tris.Length; k += 3)
        {
            bool a = Arm(local[tris[k]]) && Arm(local[tris[k + 1]]) && Arm(local[tris[k + 2]]);
            var list = a ? armTris : bodyTris;
            list.Add(tris[k]); list.Add(tris[k + 1]); list.Add(tris[k + 2]);
        }
        if (armTris.Count < 60) return null;
        Mesh Part(List<int> t, string name)
        {
            var m = new Mesh { name = name, indexFormat = src.indexFormat };
            m.vertices = v;
            m.normals = src.normals;
            m.uv = src.uv;
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
        mf.sharedMesh = Part(bodyTris, "CibleCorps");
        // Le bras, sur un pivot à l'épaule (repère de la cible).
        var pivot = new GameObject("BrasTruque").transform;
        pivot.SetParent(holder.transform, false);
        pivot.localPosition = new Vector3(cx + half, b.min.y + 0.74f * H, b.center.z);
        var armGo = new GameObject("Bras");
        armGo.transform.SetParent(pivot, false);
        // Même repère que le maillage d'origine.
        Matrix4x4 m2 = pivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        armGo.transform.localPosition = m2.GetColumn(3);
        armGo.transform.localRotation = m2.rotation;
        armGo.transform.localScale = m2.lossyScale;
        armGo.AddComponent<MeshFilter>().sharedMesh = Part(armTris, "CibleBras");
        var r = armGo.AddComponent<MeshRenderer>();
        r.sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rig = holder.AddComponent<RiggedTarget>();
        rig.arm = pivot;
        rig.room = roomBounds;
        return rig;
    }

    void Update()
    {
        if (arm == null) { enabled = false; return; }
        if (t >= 0f)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / DropTime));
            arm.localRotation = Quaternion.AngleAxis(-Drop * k, Vector3.forward);
            if (t >= DropTime) enabled = false;
            return;
        }
        Camera cam = Camera.main;
        if (cam == null) return;
        PlayerPresence me = null;
        foreach (var p in PlayerPresence.All) if (p.IsLocal) me = p;
        if (me == null || !me.Alive || !room.Contains(me.Position + Vector3.up * 0.5f)) return;
        Vector3 target = arm.position;
        Vector3 to = target - cam.transform.position;
        if (to.magnitude > LookRange || Vector3.Angle(cam.transform.forward, to) > LookAngle) return;
        // En vision directe : rien entre la caméra et la cible (hors elle-même).
        if (Physics.Linecast(cam.transform.position, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform)) return;
        t = 0f;
    }
}
