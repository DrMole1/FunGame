using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Enseignes "Neutral Room", "Acquisition Room" (V0.6) et "Control Room" (V0.6.14) : mots en 3D générés par Meshy (police soviétique), nettoyés ici.
// Meshy a ajouté un socle sous chaque mot (retiré, le bas des lettres aplani) et écrit "NEEUTRAL" (le E en trop est retiré). Les mots sont mis
// bout à bout, à la hauteur de capitale 1, lisibles depuis -Z (sens de lecture +X), base en y = 0, centrés en x.
// Résultat : Resources/Art/Decor/EnseigneNeutralRoom.asset et EnseigneAcquisitionRoom.asset. Les FBX bruts sont rangés
// dans Assets/Models/Meshy (hors Resources : ils ne partent pas dans le build).
public static class NeonSignsSetup
{
    const string Raw = "Assets/Resources/Art/Decor/", Stored = "Assets/Models/Meshy/";

    // Mot brut : coupe du socle (y), plage retirée (x, lettre en trop) ; coordonnées du modèle importé (x100).
    struct Word
    {
        public string file;
        public float baseCut, removeFrom, removeTo;
        // Épaisseur multipliée (V0.6.14 : "CONTROL", tiré d'une image, est presque plat).
        public float depth;
    }

    static readonly Word Neutral = new Word { file = "TexteNeutral", baseCut = -0.118f, removeFrom = 0.492f, removeTo = 0.706f };
    static readonly Word Room = new Word { file = "TexteRoom", baseCut = -0.275f, removeFrom = 1f, removeTo = 1f };
    static readonly Word Acquisition = new Word { file = "TexteAcquisition", baseCut = -0.004f, removeFrom = 1f, removeTo = 1f };
    // V0.6.14 (chapitre 15.3) : "CONTROL", généré par Meshy depuis une image composée des lettres des autres enseignes (sans socle).
    static readonly Word Control = new Word { file = "TexteControl", baseCut = -10f, removeFrom = 1f, removeTo = 1f, depth = 8f };

    [MenuItem("FunGame/Préparer les enseignes néon")]
    public static void Build()
    {
        Save(Combine(Neutral, Room), "EnseigneNeutralRoom");
        Save(Combine(Acquisition, Room), "EnseigneAcquisitionRoom");
        BuildControlRoom();
        if (!AssetDatabase.IsValidFolder("Assets/Models/Meshy")) AssetDatabase.CreateFolder("Assets/Models", "Meshy");
        foreach (var w in new[] { Neutral, Room, Acquisition, Control })
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Raw + w.file + ".fbx") != null)
                AssetDatabase.MoveAsset(Raw + w.file + ".fbx", Stored + w.file + ".fbx");
        AssetDatabase.SaveAssets();
        Debug.Log("Enseignes néon prêtes.");
    }

    // V0.7.27 (Note 14) : enseigne "Control Room" seule. "ROOM" prend l'épaisseur de "CONTROL" (avant : 4 fois plus épais), et la
    // diagonale du N de "CONTROL", que Meshy a laissée creuse (seul son contour existait : on voyait le mur noir à travers), est
    // bouchée devant et derrière.
    [MenuItem("FunGame/Préparer l'enseigne Control Room")]
    public static void BuildControlRoom()
    {
        Save(FillControlN(Combine(Control, Room, true)), "EnseigneControlRoom");
        AssetDatabase.SaveAssets();
    }

    // Creux de la diagonale du N : rangées (y, x gauche, x droite), du haut vers le bas, dans le repère de l'enseigne finie.
    static readonly Vector3[] ControlNHollow =
    {
        new Vector3(0.9035f, -2.5408f, -2.5333f), new Vector3(0.8915f, -2.5438f, -2.4943f), new Vector3(0.8795f, -2.5453f, -2.4867f),
        new Vector3(0.8675f, -2.5468f, -2.4792f), new Vector3(0.8555f, -2.5468f, -2.4733f), new Vector3(0.8435f, -2.5482f, -2.4672f),
        new Vector3(0.8195f, -2.5482f, -2.4537f), new Vector3(0.7955f, -2.5482f, -2.4402f), new Vector3(0.7715f, -2.5482f, -2.4283f),
        new Vector3(0.7475f, -2.5482f, -2.4148f), new Vector3(0.7235f, -2.5482f, -2.4028f), new Vector3(0.6995f, -2.5482f, -2.3893f),
        new Vector3(0.6755f, -2.5482f, -2.3773f), new Vector3(0.6515f, -2.5482f, -2.3638f), new Vector3(0.6275f, -2.5482f, -2.3502f),
        new Vector3(0.6035f, -2.5482f, -2.3367f), new Vector3(0.5795f, -2.5482f, -2.3247f), new Vector3(0.5555f, -2.5453f, -2.3113f),
        new Vector3(0.5435f, -2.5438f, -2.3053f), new Vector3(0.5315f, -2.5333f, -2.2993f), new Vector3(0.5195f, -2.5168f, -2.2933f),
        new Vector3(0.5075f, -2.5017f, -2.2858f), new Vector3(0.4955f, -2.4867f, -2.2797f), new Vector3(0.4835f, -2.4718f, -2.2738f),
        new Vector3(0.4715f, -2.4567f, -2.2662f), new Vector3(0.4595f, -2.4417f, -2.2603f), new Vector3(0.4475f, -2.4283f, -2.2542f),
        new Vector3(0.4355f, -2.4223f, -2.2483f), new Vector3(0.3995f, -2.4028f, -2.2288f), new Vector3(0.3635f, -2.3847f, -2.2077f),
        new Vector3(0.3275f, -2.3668f, -2.1883f), new Vector3(0.2915f, -2.3472f, -2.1703f), new Vector3(0.2555f, -2.3293f, -2.1507f),
        new Vector3(0.2195f, -2.3113f, -2.1313f), new Vector3(0.1835f, -2.2917f, -2.1118f), new Vector3(0.1715f, -2.2858f, -2.1073f),
        new Vector3(0.1595f, -2.2797f, -2.1058f), new Vector3(0.1475f, -2.2738f, -2.1042f), new Vector3(0.1355f, -2.2677f, -2.1147f),
        new Vector3(0.1115f, -2.2557f, -2.1328f), new Vector3(0.0875f, -2.2422f, -2.1522f), new Vector3(0.0635f, -2.2302f, -2.1703f),
        new Vector3(0.0395f, -2.2168f, -2.1883f), new Vector3(0.0320f, -2.2123f, -2.2048f),
    };

    static Mesh FillControlN(Mesh mesh)
    {
        var v = new List<Vector3>(mesh.vertices);
        var n = new List<Vector3>(mesh.normals);
        var t = new List<int>(mesh.triangles);
        // Faces avant et arrière de la lettre, autour du N.
        float front = float.MaxValue, back = float.MinValue;
        foreach (var q in v)
            if (q.x > -2.65f && q.x < -2.0f) { front = Mathf.Min(front, q.z); back = Mathf.Max(back, q.z); }
        if (front > back) return mesh;
        foreach (float z in new[] { front, back })
        {
            Vector3 normal = z == front ? Vector3.back : Vector3.forward;
            for (int r = 0; r + 1 < ControlNHollow.Length; r++)
            {
                Vector3 a = ControlNHollow[r], b = ControlNHollow[r + 1];
                int i = v.Count;
                v.Add(new Vector3(a.y, a.x, z)); v.Add(new Vector3(a.z, a.x, z)); v.Add(new Vector3(b.z, b.x, z)); v.Add(new Vector3(b.y, b.x, z));
                for (int k = 0; k < 4; k++) n.Add(normal);
                // Rangée a (en haut) puis b : gauche, droite ; triangles tournés vers 'normal'.
                bool flip = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), normal) < 0f;
                if (flip) t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }
        var result = new Mesh { name = mesh.name };
        if (v.Count > 65000) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        result.SetVertices(v);
        result.SetNormals(n);
        result.SetTriangles(t, 0);
        result.RecalculateBounds();
        return result;
    }

    // V0.7.27 : un asset existant est mis à jour sur place (il garde son identifiant).
    static void Save(Mesh mesh, string name)
    {
        string path = Raw + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            mesh.name = existing.name;
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            return;
        }
        AssetDatabase.CreateAsset(mesh, path);
    }

    static GameObject Load(Word w) =>
        AssetDatabase.LoadAssetAtPath<GameObject>(Raw + w.file + ".fbx") ?? AssetDatabase.LoadAssetAtPath<GameObject>(Stored + w.file + ".fbx");

    // Triangles gardés d'un mot, retournés pour se lire depuis -Z, à la hauteur de capitale 1.
    static (List<Vector3> v, List<Vector3> n, List<int> t, float width) Extract(Word w)
    {
        var mf = Load(w).GetComponentInChildren<MeshFilter>();
        Mesh src = mf.sharedMesh;
        float scale = mf.transform.lossyScale.x;
        Vector3[] sv = src.vertices, sn = src.normals;
        int[] st = src.triangles;
        var p = new Vector3[sv.Length];
        float shift = w.removeTo - w.removeFrom;
        for (int i = 0; i < sv.Length; i++)
        {
            p[i] = sv[i] * scale;
            if (w.depth > 0f) p[i].z *= w.depth;
            // La lettre en trop disparaît : ce qui la suit (vers +x) recule d'autant.
            if (p[i].x > w.removeTo) p[i].x -= shift;
        }
        bool Removed(int i) => sv[i].x * scale >= w.removeFrom && sv[i].x * scale <= w.removeTo;

        var map = new Dictionary<int, int>();
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        for (int k = 0; k + 2 < st.Length; k += 3)
        {
            int a = st[k], b = st[k + 1], c = st[k + 2];
            // Socle (tout le triangle sous la coupe) retiré ; le bas des lettres est aplani sur la coupe (bord net).
            if (p[a].y < w.baseCut && p[b].y < w.baseCut && p[c].y < w.baseCut) continue;
            if (Removed(a) || Removed(b) || Removed(c)) continue;
            foreach (int i in new[] { a, b, c })
            {
                if (!map.TryGetValue(i, out int j))
                {
                    j = map[i] = v.Count;
                    v.Add(new Vector3(p[i].x, Mathf.Max(p[i].y, w.baseCut), p[i].z));
                    n.Add(sn != null && sn.Length == sv.Length ? sn[i] : Vector3.up);
                }
                t.Add(j);
            }
        }
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var q in v) { minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x); minY = Mathf.Min(minY, q.y); maxY = Mathf.Max(maxY, q.y); }
        float cap = Mathf.Max(0.001f, maxY - minY);
        // Demi-tour autour de y (lecture vers +x, face avant vers -z), base à 0, hauteur 1, début du mot en x = 0.
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 q = v[i];
            v[i] = new Vector3(maxX - q.x, q.y - minY, -q.z) / cap;
            Vector3 m = n[i];
            n[i] = new Vector3(-m.x, m.y, -m.z);
        }
        Simplify(v, n, t, Cell);
        return (v, n, t, (maxX - minX) / cap);
    }

    // Taille des cases de simplification, en hauteur de capitale (les traits des lettres font ~0,15).
    const float Cell = 0.04f;

    // Maillage Meshy trop dense (plusieurs Mo par mot) : sommets regroupés par case de la grille et par orientation de normale
    // (les arêtes vives des lettres restent nettes), triangles devenus plats ou en double retirés.
    static void Simplify(List<Vector3> v, List<Vector3> n, List<int> t, float cell)
    {
        var clusters = new Dictionary<(int, int, int, int), int>();
        var sumV = new List<Vector3>();
        var sumN = new List<Vector3>();
        var count = new List<int>();
        var remap = new int[v.Count];
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 q = v[i], m = n[i].normalized;
            // Face de la lettre selon l'axe dominant de la normale (6 orientations : avant, arrière, dessus, dessous, côtés).
            float ax = Mathf.Abs(m.x), ay = Mathf.Abs(m.y), az = Mathf.Abs(m.z);
            int dir = ax >= ay && ax >= az ? (m.x > 0 ? 0 : 1) : ay >= az ? (m.y > 0 ? 2 : 3) : (m.z > 0 ? 4 : 5);
            var key = (Mathf.FloorToInt(q.x / cell), Mathf.FloorToInt(q.y / cell), Mathf.FloorToInt(q.z / cell), dir);
            if (!clusters.TryGetValue(key, out int c))
            {
                c = clusters[key] = sumV.Count;
                sumV.Add(Vector3.zero);
                sumN.Add(Vector3.zero);
                count.Add(0);
            }
            sumV[c] += q;
            sumN[c] += m;
            count[c]++;
            remap[i] = c;
        }
        var faces = new HashSet<(int, int, int)>();
        var nt = new List<int>();
        for (int k = 0; k + 2 < t.Count; k += 3)
        {
            int a = remap[t[k]], b = remap[t[k + 1]], c = remap[t[k + 2]];
            if (a == b || b == c || a == c) continue;
            // Même triangle quel que soit le sommet de départ (l'ordre, donc la face avant, est conservé).
            var f = a < b && a < c ? (a, b, c) : b < c ? (b, c, a) : (c, a, b);
            if (!faces.Add(f)) continue;
            nt.Add(a); nt.Add(b); nt.Add(c);
        }
        v.Clear(); n.Clear(); t.Clear();
        for (int c = 0; c < sumV.Count; c++)
        {
            v.Add(sumV[c] / count[c]);
            n.Add(sumN[c].normalized);
        }
        t.AddRange(nt);
    }

    // V0.7.4 (chapitre 15.3) : "L.I.V." sur la porte du Bureau, généré par Meshy depuis une image des lettres (police Ruslan
    // Display). Le modèle brut est couché : redressé (lisible depuis -Z, lecture vers +X), Meshy a soudé le haut des lettres
    // par une plaque (coupée en y > LivCut, le haut des lettres aplani), hauteur ramenée à 1, centré.
    // Résultat : Resources/Art/Decor/EnseigneLIV.asset (chargé par LivDoor).
    const string LivSource = Stored + "TexteLIV.fbx";
    const float LivCut = 0.127f;
    static readonly Quaternion LivUpright = Quaternion.Euler(90f, 0f, 180f);

    [MenuItem("FunGame/Préparer l'enseigne L.I.V.")]
    public static void BuildLiv()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(LivSource);
        if (model == null) { Debug.LogError("Modèle introuvable : " + LivSource); return; }
        var mf = model.GetComponentInChildren<MeshFilter>();
        Mesh src = mf.sharedMesh;
        float scale = mf.transform.lossyScale.x;
        Vector3[] sv = src.vertices, sn = src.normals;
        int[] st = src.triangles;
        var p = new Vector3[sv.Length];
        for (int i = 0; i < sv.Length; i++) p[i] = LivUpright * (sv[i] * scale);

        var map = new Dictionary<int, int>();
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        for (int k = 0; k + 2 < st.Length; k += 3)
        {
            int a = st[k], b = st[k + 1], c = st[k + 2];
            if (p[a].y > LivCut && p[b].y > LivCut && p[c].y > LivCut) continue;
            // Restes de la face inférieure de la plaque (horizontaux, à cheval sur la coupe) : ils formeraient un filet entre
            // les lettres une fois aplanis. Les flancs des lettres (verticaux) sont gardés et coupés net.
            if (Mathf.Max(p[a].y, Mathf.Max(p[b].y, p[c].y)) > LivCut - 0.004f
                && Mathf.Abs(Vector3.Cross(p[b] - p[a], p[c] - p[a]).normalized.y) > 0.5f) continue;
            foreach (int i in new[] { a, b, c })
            {
                if (!map.TryGetValue(i, out int j))
                {
                    j = map[i] = v.Count;
                    v.Add(new Vector3(p[i].x, Mathf.Min(p[i].y, LivCut), p[i].z));
                    n.Add(sn != null && sn.Length == sv.Length ? LivUpright * sn[i] : Vector3.back);
                }
                t.Add(j);
            }
        }
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var q in v) { minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x); minY = Mathf.Min(minY, q.y); maxY = Mathf.Max(maxY, q.y); }
        float cap = Mathf.Max(0.001f, maxY - minY), mid = (minX + maxX) * 0.5f;
        for (int i = 0; i < v.Count; i++) v[i] = new Vector3(v[i].x - mid, v[i].y - minY, v[i].z) / cap;
        Simplify(v, n, t, 0.025f);
        var mesh = new Mesh { name = "EnseigneLIV" };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        Save(mesh, "EnseigneLIV");
        AssetDatabase.SaveAssets();
        Debug.Log("Enseigne L.I.V. prête : " + v.Count + " sommets, " + t.Count / 3 + " triangles.");
    }

    static float LetterDepth(List<Vector3> v)
    {
        var bins = new Dictionary<int, Vector2>();
        foreach (var q in v)
        {
            int k = Mathf.FloorToInt(q.x / 0.05f);
            bins[k] = bins.TryGetValue(k, out var r) ? new Vector2(Mathf.Min(r.x, q.z), Mathf.Max(r.y, q.z)) : new Vector2(q.z, q.z);
        }
        var depths = new List<float>();
        foreach (var r in bins.Values) if (r.y - r.x > 0.01f) depths.Add(r.y - r.x);
        if (depths.Count == 0) return 1f;
        depths.Sort();
        return depths[depths.Count / 2];
    }

    // 'matchDepth' (V0.7.27) : le second mot prend l'épaisseur du premier (même face arrière, contre le mur).
    static Mesh Combine(Word first, Word second, bool matchDepth = false)
    {
        var a = Extract(first);
        var b = Extract(second);
        if (matchDepth)
        {
            // Épaisseur propre des lettres (médiane des épaisseurs par tranche de 5 cm en x) : celles de "CONTROL" sont décalées
            // les unes des autres en profondeur, leur étendue totale ne dit pas leur épaisseur.
            float aMax = float.MinValue, bMax = float.MinValue;
            foreach (var q in a.v) aMax = Mathf.Max(aMax, q.z);
            foreach (var q in b.v) bMax = Mathf.Max(bMax, q.z);
            float ratio = LetterDepth(a.v) / Mathf.Max(0.0001f, LetterDepth(b.v));
            for (int i = 0; i < b.v.Count; i++) b.v[i] = new Vector3(b.v[i].x, b.v[i].y, aMax - (bMax - b.v[i].z) * ratio);
            for (int i = 0; i < b.n.Count; i++)
            {
                // Normales d'un volume aplati en z : leur composante z grandit d'autant (1 / ratio).
                Vector3 m = b.n[i];
                b.n[i] = new Vector3(m.x * ratio, m.y * ratio, m.z).normalized;
            }
        }
        const float space = 0.35f;
        float offset = a.width + space, total = offset + b.width;
        var v = new List<Vector3>();
        var n = new List<Vector3>(a.n);
        n.AddRange(b.n);
        foreach (var q in a.v) v.Add(q - Vector3.right * total * 0.5f);
        foreach (var q in b.v) v.Add(q + Vector3.right * (offset - total * 0.5f));
        var t = new List<int>(a.t);
        foreach (int i in b.t) t.Add(i + a.v.Count);
        var mesh = new Mesh { name = first.file + second.file };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
