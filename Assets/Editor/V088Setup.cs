using UnityEditor;
using UnityEngine;

// V0.8.8 : sons Chien_Mort_Lointain, Canon_Tir, Canon_Arrive et Canon_Charge du chapitre 14 (et ceux de la V0.8.7 : Manger,
// Toboggan) ; modèles Meshy des salles fermées de Blockhaus (lit de survie, pot en fonte, vieux livre).
public static class V088Setup
{
    static readonly string[] Models = { "LitSurvie", "PotFonte", "VieuxLivre" };

    [MenuItem("FunGame/Installer la V0.8.8")]
    public static void Setup()
    {
        foreach (string name in Models)
        {
            string path = "Assets/Resources/Art/" + name + ".fbx";
            if (AssetImporter.GetAtPath(path) != null) GameSetup.ImportModel(path);
        }
        GameSetup.CreateSounds();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.8.8 installée.");
    }
}
