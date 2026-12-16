using UnityEditor;
using UnityEngine;

// V0.7.34 (Notes 01 et 02) : images du Bureau L.I.V. et du Vestiaire à leurs vraies proportions, texte de Piotr (rouge, sans fond),
// porte-photo (Meshy).
// Les images de taille quelconque (502 x 671...) étaient ramenées par Unity à la puissance de deux la plus proche (512 x 512) :
// les affiches, dont la largeur se lisait sur la texture, sortaient carrées. Elles restent en puissance de deux (sinon, en WebGL,
// elles ne sont pas compressées et le build dépasse la limite de 100 Mo de GitHub) : leurs proportions d'origine sont relevées dans
// Resources/ImageAspects, que le jeu lit (ImageAspects.Of).
public class V0734Setup : AssetPostprocessor
{
    const string AspectsPath = "Assets/Resources/ImageAspects.asset";

    static bool IsWallImage(string path) =>
        path.StartsWith("Assets/Sprite/Bureau_LIV_") || path == "Assets/Sprite/Affiche.png" || path == "Assets/Sprite/LIV.png"
        || path == "Assets/Sprite/Tableau_Fille.png" || path == "Assets/Sprite/Affiche_Attention.png"
        || path == "Assets/Sprite/WorkInProgress.png" || path == "Assets/Sprite/OutOfOrder.png"
        || path.StartsWith("Assets/Resources/Art/Decor/TextePiotr_") || path.StartsWith("Assets/Resources/Art/Decor/Piotr01_")
        || path == "Assets/Sprite/Photo_SYM.png" || path == "Assets/Sprite/StefanZweig.png";

    void OnPreprocessTexture()
    {
        if (!IsWallImage(assetPath)) return;
        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.ToNearest;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        if (assetPath.Contains("TextePiotr_") || assetPath.Contains("Piotr01_") || assetPath.EndsWith("WorkInProgress.png") || assetPath.EndsWith("OutOfOrder.png")) importer.alphaIsTransparency = true;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string p in imported)
            if (IsWallImage(p)) { EditorApplication.delayCall -= RefreshAspects; EditorApplication.delayCall += RefreshAspects; return; }
    }

    // Relève largeur / hauteur d'origine de chaque image murale dans Resources/ImageAspects.
    public static void RefreshAspects()
    {
        var names = new System.Collections.Generic.List<string>();
        var aspects = new System.Collections.Generic.List<float>();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprite", "Assets/Resources/Art/Decor" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!IsWallImage(path) || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (w <= 0 || h <= 0) continue;
            names.Add(System.IO.Path.GetFileNameWithoutExtension(path));
            aspects.Add((float)w / h);
        }
        var asset = AssetDatabase.LoadAssetAtPath<ImageAspects>(AspectsPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ImageAspects>();
            AssetDatabase.CreateAsset(asset, AspectsPath);
        }
        if (System.Linq.Enumerable.SequenceEqual(asset.names, names) && System.Linq.Enumerable.SequenceEqual(asset.aspects, aspects)) return;
        asset.names = names.ToArray();
        asset.aspects = aspects.ToArray();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("FunGame/Installer la V0.7.34")]
    public static void Setup()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Sprite", "Assets/Resources/Art/Decor" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (IsWallImage(path)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        if (AssetImporter.GetAtPath("Assets/Resources/Art/PortePhoto.fbx") != null)
        {
            GameSetup.ImportModel("Assets/Resources/Art/PortePhoto.fbx");
            // Porte-photo noir.
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/PortePhoto.mat");
            if (mat != null)
            {
                mat.color = new Color(0.16f, 0.16f, 0.16f);
                mat.SetFloat("_Glossiness", 0.45f);
                EditorUtility.SetDirty(mat);
            }
        }
        TableauxArtSetup.Refresh();
        RefreshAspects();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.7.34 installée.");
    }
}
