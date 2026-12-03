using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// V0.7.32 : modèles des Cloches Améliorées (aile, Cloche d'Alerte, Cloche de Combat, tête de cloche seule), chien du secret, sons, tableaux.
public static class V0732Setup
{
    [MenuItem("FunGame/Installer la V0.7.32")]
    public static void Setup()
    {
        foreach (string n in new[] { "AileCloche", "ClocheAlerte", "ClocheAlerteBois", "ClocheAlerteJambe" })
            GameSetup.ImportModel("Assets/Resources/Art/" + n + ".fbx");
        WingMaterial();
        EntitySetup.SetupClocheCombat();
        LightenCombat();
        BuildHead();
        BuildDog();
        GameSetup.CreateSounds();
        TableauxArtSetup.Refresh();
        AssetDatabase.SaveAssets();
        foreach (string n in new[] { "ClocheTete", "SecretDog" }) AssetDatabase.ImportAsset("Assets/Resources/" + n + ".prefab", ImportAssetOptions.ForceUpdate);
        Debug.Log("V0.7.32 installée.");
    }

    // Build léger (GitHub refuse un fichier de plus de 100 Mio) : couleur en 1024, relief en 512, maillage compressé.
    static void LightenCombat()
    {
        const string dir = "Assets/Models/ClocheCombat/";
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "Textures" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var tex = (TextureImporter)AssetImporter.GetAtPath(path);
            int size = path.Contains("baseColor") ? 1024 : 512;
            if (tex.maxTextureSize == size) continue;
            tex.maxTextureSize = size;
            tex.SaveAndReimport();
        }
        var model = (ModelImporter)AssetImporter.GetAtPath(dir + "ClocheCombat_Rigged.fbx");
        if (model.meshCompression == ModelImporterMeshCompression.Medium) return;
        model.meshCompression = ModelImporterMeshCompression.Medium;
        model.SaveAndReimport();
    }

    static void WingMaterial()
    {
        const string path = "Assets/Resources/Materials/AileCloche.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Standard")), path);
        // Standard transparent (le matériau Translucent déforme les sommets).
        mat.shader = Shader.Find("Standard");
        mat.SetFloat("_Mode", 2f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.renderQueue = 3000;
        mat.SetFloat("_Glossiness", 0.6f);
        mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/AileCloche_Textures/AileCloche_BaseColor.png");
        mat.color = new Color(0.97f, 0.98f, 1f, 0.55f);
        EditorUtility.SetDirty(mat);
    }

    static T Save<T>(T asset, string path) where T : Object
    {
        // Déjà là : mis à jour sur place (même GUID).
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (old != null)
        {
            EditorUtility.CopySerialized(asset, old);
            return old;
        }
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // Tête de la Cloche, sans corps, bras ni jambes ; sa base à l'origine.
    static void BuildHead()
    {
        const string model = "Assets/Models/Cloche/Cloche_Nouveau.fbx";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(model);
        var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
        Mesh src = smr.sharedMesh;
        Vector3[] v = src.vertices, n = src.normals;
        Vector2[] uv = src.uv;
        BoneWeight[] bw = src.boneWeights;
        var arms = new HashSet<int>(smr.bones.Select((b, i) => (b, i)).Where(x => x.b.name.Contains("Arm") || x.b.name.Contains("Hand")).Select(x => x.i));
        bool Bell(int i) => (v[i].y > 0.47f && Mathf.Abs(v[i].x) < 0.27f || v[i].y > 0.6f) && !arms.Contains(bw[i].boneIndex0);
        var map = new Dictionary<int, int>();
        var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var tris = new List<int>();
        int[] t = src.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            if (!Bell(t[i]) || !Bell(t[i + 1]) || !Bell(t[i + 2])) continue;
            for (int k = 0; k < 3; k++)
            {
                int o = t[i + k];
                if (!map.TryGetValue(o, out int id))
                {
                    map[o] = id = nv.Count;
                    nv.Add(v[o]); nn.Add(n[o]); nu.Add(uv[o]);
                }
                tris.Add(id);
            }
        }
        float minY = nv.Min(p => p.y);
        float cx = (nv.Min(p => p.x) + nv.Max(p => p.x)) / 2f, cz = (nv.Min(p => p.z) + nv.Max(p => p.z)) / 2f;
        for (int i = 0; i < nv.Count; i++) nv[i] -= new Vector3(cx, minY, cz);
        // L'intérieur de la cloche reste visible par-dessous.
        int count = tris.Count;
        for (int i = 0; i < count; i += 3) tris.AddRange(new[] { tris[i], tris[i + 2], tris[i + 1] });
        var mesh = new Mesh { name = "ClocheTete", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(nv); mesh.SetNormals(nn); mesh.SetUVs(0, nu); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
        SavePrefab("ClocheTete", Save(mesh, "Assets/Models/Cloche/ClocheTete.asset"), smr.sharedMaterial);
        Debug.Log("ClocheTete " + mesh.bounds + " tri " + count / 3);
    }

    static void SavePrefab(string name, Mesh mesh, Material mat)
    {
        var o = new GameObject(name);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        o.AddComponent<MeshRenderer>().sharedMaterial = mat;
        PrefabUtility.SaveAsPrefabAsset(o, "Assets/Resources/" + name + ".prefab");
        Object.DestroyImmediate(o);
    }

    // Perso 9 debout, la tête levée vers la caméra (sommets au-dessus du cou tournés, transition douce).
    const float NeckLow = 0.70f, NeckHigh = 0.78f, HeadPitch = 16f;

    static void BuildDog()
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/Perso9/Perso9.fbx");
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Characters/Perso9/Perso9.mat");
        var r = go.GetComponentInChildren<Renderer>();
        Mesh src = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh;
        var mesh = new Mesh { name = "SecretDog", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        Matrix4x4 m = r.transform.localToWorldMatrix;
        Vector3[] v = src.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray(), n = src.normals.Select(p => m.MultiplyVector(p).normalized).ToArray();
        float lo = v.Min(p => p.y), h = v.Max(p => p.y) - lo;
        float y0 = lo + NeckLow * h;
        var neck = v.Where(p => p.y > y0 && p.y < lo + NeckHigh * h && Mathf.Abs(p.x) < 0.1f * h).ToArray();
        Vector3 pivot = new Vector3(0f, y0, neck.Length > 0 ? neck.Average(p => p.z) : 0f);
        for (int i = 0; i < v.Length; i++)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(y0, lo + NeckHigh * h, v[i].y));
            Quaternion q = Quaternion.Euler(-HeadPitch * k, 0f, 0f);
            v[i] = pivot + q * (v[i] - pivot);
            n[i] = q * n[i];
        }
        mesh.vertices = v; mesh.normals = n; mesh.uv = src.uv; mesh.triangles = src.triangles;
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
        SavePrefab("SecretDog", Save(mesh, "Assets/Models/Characters/Perso9/SecretDog.asset"), mat);
        Debug.Log("SecretDog " + mesh.bounds);
    }
}
