using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// V0.7.26 : préparation des nouveautés dans l'éditeur.
// - Nouveaux modèles Meshy (Resources/Art) : boîtier électrique et diode grillagée de l'Ascenseur, vieux bureau et papiers
//   du Bureau L.I.V. Seuls ces modèles sont importés (GameSetup.ImportModel).
// - Portrait de Pavlov (Note 11) : Assets/Sprite/Pavlov.png copié dans Resources/Art/Decor/PortraitPavlov.png.
// - Penderie (Note 09) : le modèle Meshy portait une chemise noire sur son cintre ; on n'en garde que le meuble
//   (Resources/Art/Decor/PenderieVide.asset : la pièce du maillage la plus étendue, qui va du sol au haut du meuble).
public static class V0726Setup
{
    static readonly string[] NewModels = { "BoitierAscenseur", "DiodeAscenseur", "BureauLIV", "PapiersSol" };
    const string EmptyRackPath = "Assets/Resources/Art/Decor/PenderieVide.asset";

    [MenuItem("FunGame/Installer la V0.7.26")]
    public static void Setup()
    {
        foreach (string name in NewModels)
        {
            string path = "Assets/Resources/Art/" + name + ".fbx";
            if (AssetImporter.GetAtPath(path) is ModelImporter) GameSetup.ImportModel(path);
            else Debug.LogError("Modèle introuvable : " + path);
        }
        StripRack();
        CopyPavlov();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("V0.7.26 installée : modèles de l'Ascenseur et du Bureau L.I.V., penderie sans chemise.");
    }

    // Portrait de Pavlov du Bureau L.I.V. (Note 11) : l'image d'Assets/Sprite, copiée dans Resources pour le jeu (512 px).
    const string PavlovSource = "Assets/Sprite/Pavlov.png", PavlovPath = "Assets/Resources/Art/Decor/PortraitPavlov.png";

    static void CopyPavlov()
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(PavlovPath) == null && !AssetDatabase.CopyAsset(PavlovSource, PavlovPath))
        {
            Debug.LogError("Portrait de Pavlov introuvable : " + PavlovSource);
            return;
        }
        var importer = (TextureImporter)AssetImporter.GetAtPath(PavlovPath);
        importer.textureType = TextureImporterType.Default;
        importer.maxTextureSize = 512;
        importer.SaveAndReimport();
    }

    // Garde la pièce connexe la plus étendue du maillage de la penderie : le meuble, sans la chemise (plus de triangles, mais plus petite).
    static void StripRack()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Penderie.fbx");
        var filter = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
        if (filter == null || filter.sharedMesh == null) { Debug.LogError("Penderie introuvable."); return; }
        Mesh src = filter.sharedMesh;
        Vector3[] v = src.vertices;
        int[] t = src.triangles;
        // Sommets confondus (même position) : une même pièce.
        var key = new Dictionary<Vector3Int, int>();
        int[] id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var q = new Vector3Int(Mathf.RoundToInt(v[i].x * 1e6f), Mathf.RoundToInt(v[i].y * 1e6f), Mathf.RoundToInt(v[i].z * 1e6f));
            if (!key.TryGetValue(q, out int k)) key[q] = k = key.Count;
            id[i] = k;
        }
        int[] parent = new int[key.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = Find(id[t[i]]);
            parent[Find(id[t[i + 1]])] = a;
            parent[Find(id[t[i + 2]])] = a;
        }
        var extent = new Dictionary<int, Bounds>();
        for (int i = 0; i < t.Length; i++)
        {
            int r = Find(id[t[i - i % 3]]);
            if (extent.TryGetValue(r, out Bounds b)) { b.Encapsulate(v[t[i]]); extent[r] = b; }
            else extent[r] = new Bounds(v[t[i]], Vector3.zero);
        }
        int best = -1;
        float most = -1f;
        foreach (var kv in extent) if (kv.Value.size.sqrMagnitude > most) { most = kv.Value.size.sqrMagnitude; best = kv.Key; }
        var keep = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
            if (Find(id[t[i]]) == best) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }

        var mesh = Object.Instantiate(src);
        mesh.name = "PenderieVide";
        mesh.subMeshCount = 1;
        mesh.SetTriangles(keep, 0);
        mesh.RecalculateBounds();
        MeshUtility.Optimize(mesh);
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(EmptyRackPath);
        if (old != null) AssetDatabase.DeleteAsset(EmptyRackPath);
        AssetDatabase.CreateAsset(mesh, EmptyRackPath);
        Debug.Log("Penderie : " + keep.Count / 3 + " triangles gardés sur " + t.Length / 3 + ".");
    }
}
