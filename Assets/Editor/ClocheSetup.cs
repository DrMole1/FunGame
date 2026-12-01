using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// La Cloche (V0.7.28) : la cloche qui lui sert de tête prend la couleur de la Cloche Décorative (laiton doré). Dans la
// texture du modèle (Cloche_Nouveau.fbx), les texels des triangles de la cloche sont teintés vers la couleur moyenne de la
// texture de la Cloche Décorative, en gardant leurs nuances (relief, ombres). Le corps (écailles, bras, jambes) ne change
// pas. Relancer ne change plus rien : la cloche a déjà la couleur visée.
public static class ClocheSetup
{
    const string Model = "Assets/Models/Cloche/Cloche_Nouveau.fbx";
    const string DecoTextures = "Assets/Resources/Art/ClocheDecorative_Textures";
    // Cloche (modèle de 1 m, en T-pose) : au-dessus du rebord, sans les bras tendus de part et d'autre.
    const float RimY = 0.47f, RimHalfWidth = 0.27f, AboveArmsY = 0.6f;
    static readonly string[] ArmBones = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };

    public static void PaintBell()
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var smr = go != null ? go.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        string decoPath = AssetDatabase.FindAssets("t:Texture2D", new[] { DecoTextures }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        var mat = smr != null ? smr.sharedMaterial : null;
        if (mat == null || mat.mainTexture == null || decoPath == null) { Debug.LogWarning("La Cloche : texture introuvable, couleur inchangée."); return; }
        string path = AssetDatabase.GetAssetPath(mat.mainTexture);

        Color target = Average(Load(decoPath), null);
        var tex = Load(path);
        int w = tex.width, h = tex.height;
        Color32[] px = tex.GetPixels32();

        Mesh mesh = smr.sharedMesh;
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tris = mesh.triangles;
        BoneWeight[] bw = mesh.boneWeights;
        var arms = new HashSet<int>(smr.bones.Select((b, i) => (b, i)).Where(x => ArmBones.Contains(x.b.name)).Select(x => x.i));
        bool Bell(int i) => (v[i].y > RimY && Mathf.Abs(v[i].x) < RimHalfWidth || v[i].y > AboveArmsY) && !arms.Contains(bw[i].boneIndex0);

        // Texels de la cloche.
        var bell = new HashSet<int>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            if (!Bell(a) || !Bell(b) || !Bell(c)) continue;
            Vector2 pa = Vector2.Scale(uv[a], new Vector2(w, h)), pb = Vector2.Scale(uv[b], new Vector2(w, h)), pc = Vector2.Scale(uv[c], new Vector2(w, h));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, pb.x, pc.x)) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(pa.x, pb.x, pc.x)) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, pb.y, pc.y)) - 1), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(pa.y, pb.y, pc.y)) + 1);
            if ((x1 - x0) * (y1 - y0) > 40000) continue;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector3 k = Barycentric(new Vector2(x + 0.5f, y + 0.5f), pa, pb, pc);
                    if (k.x >= -0.05f && k.y >= -0.05f && k.z >= -0.05f) bell.Add(y * w + x);
                }
        }
        if (bell.Count == 0) { Debug.LogWarning("La Cloche : cloche introuvable dans la texture."); return; }

        Color source = Average(tex, bell);
        var gain = new Color(target.r / Mathf.Max(0.01f, source.r), target.g / Mathf.Max(0.01f, source.g), target.b / Mathf.Max(0.01f, source.b));
        if (Mathf.Abs(gain.r - 1f) < 0.02f && Mathf.Abs(gain.g - 1f) < 0.02f && Mathf.Abs(gain.b - 1f) < 0.02f)
        {
            Debug.Log("La Cloche : la cloche a déjà la couleur de la Cloche Décorative.");
            return;
        }
        foreach (int i in bell)
        {
            Color c = px[i];
            px[i] = new Color(Mathf.Clamp01(c.r * gain.r), Mathf.Clamp01(c.g * gain.g), Mathf.Clamp01(c.b * gain.b), 1f);
        }
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, path.EndsWith(".png") ? tex.EncodeToPNG() : tex.EncodeToJPG(95));
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        Debug.Log("La Cloche : cloche teintée (" + bell.Count + " texels, " + source + " -> " + target + ").");
    }

    static Texture2D Load(string path)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    // Couleur moyenne (des texels donnés, ou de toute la texture hors fond noir).
    static Color Average(Texture2D tex, HashSet<int> only)
    {
        Color32[] px = tex.GetPixels32();
        double r = 0, g = 0, b = 0;
        int n = 0;
        IEnumerable<int> ids = only ?? Enumerable.Range(0, px.Length);
        foreach (int i in ids)
        {
            Color32 c = px[i];
            if (only == null && c.r + c.g + c.b < 15) continue;
            r += c.r; g += c.g; b += c.b; n++;
        }
        return n == 0 ? Color.gray : new Color((float)(r / n / 255), (float)(g / n / 255), (float)(b / n / 255));
    }

    static Vector3 Barycentric(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 v0 = b - a, v1 = c - a, v2 = p - a;
        float d = v0.x * v1.y - v1.x * v0.y;
        if (Mathf.Abs(d) < 1e-8f) return new Vector3(-1f, -1f, -1f);
        float bb = (v2.x * v1.y - v1.x * v2.y) / d;
        float cc = (v0.x * v2.y - v2.x * v0.y) / d;
        return new Vector3(1f - bb - cc, bb, cc);
    }
}
