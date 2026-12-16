using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// V0.7.22 (Note 09) : tient à jour Resources/TableauxArt.asset avec toutes les images de Assets/Sprite/Tableaux (tableaux des Châteaux).
// Refait automatiquement dès qu'une image du dossier est ajoutée, modifiée, déplacée ou supprimée ; aussi par le menu.
public class TableauxArtSetup : AssetPostprocessor
{
    const string Folder = "Assets/Sprite/Tableaux";
    const string AssetPath = "Assets/Resources/TableauxArt.asset";

    [MenuItem("FunGame/Mettre à jour les tableaux des Châteaux")]
    public static void Refresh()
    {
        var images = new List<Texture2D>();
        if (AssetDatabase.IsValidFolder(Folder))
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            // Ordre stable (le tirage au hasard des tableaux doit être le même chez tous les joueurs).
            paths.Sort(System.StringComparer.Ordinal);
            foreach (string path in paths)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null) images.Add(tex);
            }
        }
        var art = AssetDatabase.LoadAssetAtPath<TableauxArt>(AssetPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<TableauxArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }
        art.images = images.ToArray();
        art.bureau01 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Bureau_LIV_01.png");
        art.bureau02 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Bureau_LIV_02.png");
        art.bureau03 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Bureau_LIV_03.png");
        art.bureau04 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Bureau_LIV_04.png");
        art.bureau05 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Bureau_LIV_05.png");
        art.affiche = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Affiche.png");
        art.photoLiv = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/LIV.png");
        art.tableauFille = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Tableau_Fille.png");
        art.afficheAttention = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Affiche_Attention.png");
        art.photoAnastasia = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Anastasia.png");
        art.bloodyPaw = ReadablePaw("Assets/Sprite/BloodyPaw.png");
        art.workInProgress = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/WorkInProgress.png");
        art.outOfOrder = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/OutOfOrder.png");
        art.photoSym = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/Photo_SYM.png");
        art.stefanZweig = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprite/StefanZweig.png");
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
    }

    // V0.8.6 : BloodMarks recopie l'empreinte dans son atlas (cases de 256 px) : lisible, non compressée, 512 px au plus.
    static Texture2D ReadablePaw(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter imp
            && (!imp.isReadable || imp.maxTextureSize != 512 || imp.textureCompression != TextureImporterCompression.Uncompressed || !imp.alphaIsTransparency))
        {
            imp.isReadable = true;
            imp.maxTextureSize = 512;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool Touches(string[] list)
        {
            foreach (string p in list) if (p.StartsWith(Folder + "/")) return true;
            return false;
        }
        if (Touches(imported) || Touches(deleted) || Touches(moved) || Touches(movedFrom)) EditorApplication.delayCall += Refresh;
    }
}
