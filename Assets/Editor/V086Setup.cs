using UnityEditor;
using UnityEngine;

// V0.8.6 : robot (Meshy) couché sur un établi du Bureau SYM (19, Note 03), musique Ambiance_Secret (14), photo d'Anastasia dans le
// porte-photo du Bureau SYM (19, Note 02).
public static class V086Setup
{
    [MenuItem("FunGame/Installer la V0.8.6")]
    public static void Setup()
    {
        const string robot = "Assets/Resources/Art/Robot.fbx";
        if (AssetImporter.GetAtPath(robot) != null) GameSetup.ImportModel(robot);
        GameSetup.CreateSounds();   // V0.8.6 : aussi Chute et Creuser (14)
        TableauxArtSetup.Refresh();
        AssetDatabase.SaveAssets();
        Debug.Log("V0.8.6 installée.");
    }
}
