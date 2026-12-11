using System.IO;
using UnityEditor;
using UnityEngine;

// V0.8.5 : modèles Meshy du Bureau SYM (table centrale tachée de sang, morceaux d'une bouteille brisée, établi, vieille corbeille ;
// 18 Note 05) et pieu en bois du Hub 0 (Note 06) ; nouvelle image de la Notice 3 (Assets/Sprite/Notice_03.png, 7.20).
public static class V085Setup
{
    static readonly string[] Models = { "TableSYM", "BouteilleBrisee", "Etabli", "Corbeille", "Pieu" };
    const string NoticeSource = "Assets/Sprite/Notice_03.png", NoticeTarget = "Assets/Resources/Art/Protocole/Notice3.png";

    [MenuItem("FunGame/Installer la V0.8.5")]
    public static void Setup()
    {
        foreach (string name in Models)
        {
            string path = "Assets/Resources/Art/" + name + ".fbx";
            if (AssetImporter.GetAtPath(path) != null) GameSetup.ImportModel(path);
        }
        ConvertNotice();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.8.5 installée.");
    }

    // La feuille de la Notice est noircie : le fond noir de l'image devient transparent, le blanc et le rouge restent (couleur
    // ramenée à sa pleine intensité, l'opacité suit la luminosité).
    static void ConvertNotice()
    {
        if (!File.Exists(NoticeSource)) return;
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!src.LoadImage(File.ReadAllBytes(NoticeSource))) return;
        Color32[] px = src.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            byte a = (byte)Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (a == 0) { px[i] = new Color32(0, 0, 0, 0); continue; }
            float k = 255f / a;
            px[i] = new Color32((byte)Mathf.Min(255f, c.r * k), (byte)Mathf.Min(255f, c.g * k), (byte)Mathf.Min(255f, c.b * k), a);
        }
        var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        dst.SetPixels32(px);
        dst.Apply();
        File.WriteAllBytes(NoticeTarget, dst.EncodeToPNG());
        Object.DestroyImmediate(src);
        Object.DestroyImmediate(dst);
        AssetDatabase.ImportAsset(NoticeTarget, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(NoticeTarget) is TextureImporter importer)
        {
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }
}
