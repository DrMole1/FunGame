using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// V0.8.5 (19, Note 01) : modèles Meshy du Bureau SYM régénérés (corbeille vide, établi sans objets) et morceaux de verre de la
// bouteille brisée, un peu transparents. Le modèle MorceauxVerre (un seul maillage) est découpé en morceaux séparés
// (Resources/Art/Verre/Morceau_NN) que le jeu disperse dans le Bureau.
public static class V085SymSetup
{
    static readonly string[] Models = { "Corbeille", "Etabli", "MorceauxVerre" };
    const string ShardsModel = "Assets/Resources/Art/MorceauxVerre.fbx", ShardsDir = "Assets/Resources/Art/Verre";
    const float GlassAlpha = 0.55f;
    // Largeur du tas d'origine (sa plus grande dimension au sol) : fixe la taille des morceaux.
    const float PileSize = 0.5f;
    // Morceaux plus petits ignorés (poussière de verre).
    const float MinPiece = 0.012f;

    [MenuItem("FunGame/Installer la V0.8.5 (Bureau SYM)")]
    public static void Setup()
    {
        foreach (string name in Models)
        {
            string path = "Assets/Resources/Art/" + name + ".fbx";
            if (AssetImporter.GetAtPath(path) == null) continue;
            // La texture extraite d'un ancien modèle est remplacée par celle du nouveau.
            string tex = "Assets/Resources/Art/" + name + "_Textures/" + name + "_BaseColor.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(tex) != null && File.GetLastWriteTimeUtc(tex) < File.GetLastWriteTimeUtc(path))
                AssetDatabase.DeleteAsset(tex);
            GameSetup.ImportModel(path);
        }
        GlassTextures();
        MakeGlass("Assets/Resources/Art/MorceauxVerre.mat");
        SplitShards();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.8.5 installée.");
    }

    // Le FBX remaillé (Meshy, 8 000 triangles) livre deux images : Image_0 (couleur) et Image_1 (normales, qui gardent le relief des
    // éclats). Renommées et branchées sur le matériau du verre.
    static void GlassTextures()
    {
        const string dir = "Assets/Resources/Art/MorceauxVerre_Textures";
        string baseColor = dir + "/MorceauxVerre_BaseColor.png", normal = dir + "/MorceauxVerre_Normal.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Image_0.png") != null)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(baseColor) != null) AssetDatabase.DeleteAsset(baseColor);
            AssetDatabase.MoveAsset(dir + "/Image_0.png", baseColor);
        }
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/Image_1.png") != null)
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(normal) != null) AssetDatabase.DeleteAsset(normal);
            AssetDatabase.MoveAsset(dir + "/Image_1.png", normal);
        }
        foreach (string path in new[] { baseColor, normal })
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.maxTextureSize = 512;
                if (path == normal) ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/MorceauxVerre.mat");
        if (mat == null) return;
        mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(baseColor);
        var bump = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
        if (bump != null)
        {
            mat.SetTexture("_BumpMap", bump);
            mat.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(mat);
    }

    // Matériau Standard en mode transparent : le verre laisse voir ce qu'il y a derrière.
    static void MakeGlass(string matPath)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) return;
        mat.SetFloat("_Mode", 3f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHABLEND_ON");
        mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.color = new Color(1f, 1f, 1f, GlassAlpha);
        mat.SetFloat("_Glossiness", 0.85f);
        EditorUtility.SetDirty(mat);
    }

    // Un maillage par morceau de verre (parties connexes du modèle, sommets soudés par position), à l'échelle du jeu (le tas
    // d'origine fait PileSize de large), centré sur son milieu, posé à plat (son bas à y = 0), du plus gros au plus petit.
    static void SplitShards()
    {
        var importer = AssetImporter.GetAtPath(ShardsModel) as ModelImporter;
        if (importer == null) return;
        if (!importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ShardsModel);
        var mf = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null) return;
        Mesh src = mf.sharedMesh;
        Matrix4x4 toModel = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        // Rotation d'import conservée (comme GameArt.SpawnModel), sans l'échelle de l'import.
        toModel = Matrix4x4.Rotate(model.transform.localRotation) * toModel;
        Vector3[] v = src.vertices;
        Vector3[] n = src.normals;
        Vector2[] uv = src.uv;
        int[] tris = src.triangles;
        for (int i = 0; i < v.Length; i++) v[i] = toModel.MultiplyPoint3x4(v[i]);
        if (n != null && n.Length == v.Length) for (int i = 0; i < n.Length; i++) n[i] = toModel.MultiplyVector(n[i]).normalized;
        Bounds all = new Bounds(v[0], Vector3.zero);
        foreach (var p in v) all.Encapsulate(p);
        float k = PileSize / Mathf.Max(all.size.x, all.size.z, 1e-6f);

        // Union-find : triangles, puis sommets de même position (coutures d'UV).
        int[] parent = new int[v.Length];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }
        for (int t = 0; t < tris.Length; t += 3) { Union(tris[t], tris[t + 1]); Union(tris[t], tris[t + 2]); }
        float weld = all.size.magnitude * 1e-5f;
        var byPos = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(v[i].x / weld), Mathf.RoundToInt(v[i].y / weld), Mathf.RoundToInt(v[i].z / weld));
            if (byPos.TryGetValue(key, out int other)) Union(i, other); else byPos[key] = i;
        }
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int root = Find(tris[t]);
            if (!groups.TryGetValue(root, out var list)) groups[root] = list = new List<int>();
            list.Add(t);
        }

        var pieces = new List<(float size, Mesh mesh)>();
        foreach (var g in groups.Values)
        {
            var map = new Dictionary<int, int>();
            var pv = new List<Vector3>();
            var pn = new List<Vector3>();
            var puv = new List<Vector2>();
            var pt = new List<int>();
            foreach (int t in g)
                for (int c = 0; c < 3; c++)
                {
                    int i = tris[t + c];
                    if (!map.TryGetValue(i, out int j))
                    {
                        j = pv.Count;
                        map[i] = j;
                        pv.Add(v[i] * k);
                        if (n != null && n.Length == v.Length) pn.Add(n[i]);
                        if (uv != null && uv.Length == v.Length) puv.Add(uv[i]);
                    }
                    pt.Add(j);
                }
            Bounds b = new Bounds(pv[0], Vector3.zero);
            foreach (var p in pv) b.Encapsulate(p);
            float size = Mathf.Max(b.size.x, b.size.z);
            if (size < MinPiece) continue;
            Vector3 shift = new Vector3(b.center.x, b.min.y, b.center.z);
            for (int i = 0; i < pv.Count; i++) pv[i] -= shift;
            var mesh = new Mesh { indexFormat = pv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(pv);
            if (pn.Count == pv.Count) mesh.SetNormals(pn); else mesh.RecalculateNormals();
            if (puv.Count == pv.Count) mesh.SetUVs(0, puv);
            mesh.SetTriangles(pt, 0);
            mesh.RecalculateBounds();
            pieces.Add((size, mesh));
        }
        pieces.Sort((a, b) => b.size.CompareTo(a.size));

        if (AssetDatabase.IsValidFolder(ShardsDir)) AssetDatabase.DeleteAsset(ShardsDir);
        AssetDatabase.CreateFolder("Assets/Resources/Art", "Verre");
        for (int i = 0; i < pieces.Count; i++)
        {
            pieces[i].mesh.name = "Morceau_" + (i + 1).ToString("00");
            AssetDatabase.CreateAsset(pieces[i].mesh, ShardsDir + "/" + pieces[i].mesh.name + ".asset");
        }
        // Le modèle d'origine n'a plus besoin d'être lisible (moins de mémoire).
        importer.isReadable = false;
        importer.SaveAndReimport();
        Debug.Log("Morceaux de verre : " + pieces.Count + " (sur " + groups.Count + " parties).");
    }
}
