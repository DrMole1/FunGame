using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Pion Roi des Canards : il n'a pas de pagne rouge, contrairement aux autres Pions. Le pagne fait partie du maillage du torse
// (Resources/PionModele, Corps/Forme) : ce menu en tire une copie sans les triangles rouges (couleur lue dans la texture, au
// centre de chaque triangle) ni les quelques fils sombres qui pendaient sous le bassin, enregistrée dans
// Resources/PionCorpsSansPagne. Pion.cs l'utilise pour le Roi des Canards.
public static class PionSansPagneSetup
{
    const string OutPath = "Assets/Resources/PionCorpsSansPagne.asset";
    // Sous cette hauteur (repère du modèle), il ne reste du torse que des restes du pagne.
    const float PelvisBottom = 0.2f;

    [MenuItem("FunGame/Pion Roi des Canards : torse sans pagne")]
    public static void Run()
    {
        var prefab = Resources.Load<GameObject>("PionModele");
        var forme = prefab != null ? prefab.transform.Find("Corps/Forme") : null;
        var mf = forme != null ? forme.GetComponent<MeshFilter>() : null;
        var mr = forme != null ? forme.GetComponent<MeshRenderer>() : null;
        if (mf == null || mr == null || mf.sharedMesh == null || !(mr.sharedMaterial.mainTexture is Texture2D source))
        {
            Debug.LogError("Pion : torse ou texture introuvable dans Resources/PionModele.");
            return;
        }
        Texture2D tex = Readable(source);
        Mesh mesh = mf.sharedMesh;
        Vector2[] uv = mesh.uv;
        Vector3[] v = mesh.vertices;
        int[] tris = mesh.triangles;
        var keep = new List<int>(tris.Length);
        int removed = 0;
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector2 u = (uv[tris[i]] + uv[tris[i + 1]] + uv[tris[i + 2]]) / 3f;
            Color c = tex.GetPixelBilinear(u.x, u.y);
            bool red = c.r > 0.18f && c.r > c.g * 1.8f && c.r > c.b * 1.8f;
            float y = (v[tris[i]].y + v[tris[i + 1]].y + v[tris[i + 2]].y) / 3f;
            if (red || y < PelvisBottom) { removed++; continue; }
            keep.Add(tris[i]);
            keep.Add(tris[i + 1]);
            keep.Add(tris[i + 2]);
        }
        Object.DestroyImmediate(tex);

        var result = Object.Instantiate(mesh);
        result.name = "PionCorpsSansPagne";
        result.triangles = keep.ToArray();
        result.RecalculateBounds();
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(OutPath);
        if (old != null)
        {
            EditorUtility.CopySerialized(result, old);
            Object.DestroyImmediate(result);
            EditorUtility.SetDirty(old);
        }
        else AssetDatabase.CreateAsset(result, OutPath);
        AssetDatabase.SaveAssets();
        Debug.Log("Pion : torse sans pagne enregistré (" + removed + " triangles retirés sur " + tris.Length / 3 + ").");
    }

    // Copie lisible d'une texture (l'originale ne l'est pas).
    static Texture2D Readable(Texture2D source)
    {
        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }
}
