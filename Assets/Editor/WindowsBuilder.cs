using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Build Windows (.exe 64 bits) dans le dossier "Build/" à la racine du projet (non versionné). Même scène et mêmes
// réglages que le build WebGL ; le réseau passe par NativePeer (PeerJS en C#), compatible avec la version navigateur.
// La cible active de l'éditeur (WebGL) est rétablie après le build.
public static class WindowsBuilder
{
    const string OutputDir = "Build";
    const string ExeName = "PavlovsTheory.exe";

    [MenuItem("FunGame/Build Windows (.exe)")]
    public static void Build() => Run(null);

    // V0.9.0 : build public, sans les commandes secrètes du Terminal (17.6), retirées à la compilation (TerminalUI.Execute).
    [MenuItem("FunGame/Build Windows sans commandes secrètes")]
    public static void BuildPublic() => Run(new[] { "NO_SECRET_COMMANDS" });

    static void Run(string[] defines)
    {
        ApplyPlayerSettings();
        BuildTarget previous = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup previousGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.resizableWindow = true;

        // Passer d'abord en cible Windows : les scripts sont recompilés pour elle (le package Unity WebRTC, absent de WebGL,
        // doit figurer dans la liste des initialisations automatiques du build).
        if (previous != BuildTarget.StandaloneWindows64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputDir));
        Directory.CreateDirectory(outPath);
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = Path.Combine(outPath, ExeName),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
            extraScriptingDefines = defines,
        });

        if (report.summary.result == BuildResult.Succeeded)
        {
            CopyLicenses(outPath);
            Debug.Log($"Build Windows réussi{(defines != null ? " (sans commandes secrètes)" : "")} : {Path.Combine(outPath, ExeName)} ({report.summary.totalSize / (1024 * 1024)} Mo)");
        }
        else
            Debug.LogError($"Build Windows échoué : {report.summary.result}, {report.summary.totalErrors} erreur(s)");

        if (EditorUserBuildSettings.activeBuildTarget != previous)
            EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previous);
    }

    // GDD 15.1 (V0.7.10) : avant chaque build, nom de la société, nom du produit, version actuelle et icône par défaut
    // (Assets/Sprite/DefaultIcon.png, aussi icône de l'onglet du navigateur en WebGL).
    public const string DefaultIconPath = "Assets/Sprite/DefaultIcon.png";

    [MenuItem("FunGame/Appliquer les paramètres de build")]
    public static void ApplyPlayerSettings()
    {
        PlayerSettings.companyName = "Prob Bastien";
        PlayerSettings.productName = "Pavlov's Theory";
        PlayerSettings.bundleVersion = GameRules.Version.TrimStart('V', 'v');
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultIconPath);
        if (icon != null) PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
        else Debug.LogWarning("Icône par défaut introuvable : " + DefaultIconPath);
        string favicon = Path.Combine(Application.dataPath, "WebGLTemplates/FunGame/favicon.png");
        if (File.Exists(DefaultIconPath)) File.Copy(DefaultIconPath, favicon, true);
        AssetDatabase.SaveAssets();
    }

    // Licences des polices embarquées (SIL OFL 1.1) : la licence et la mention de copyright doivent accompagner toute
    // distribution du jeu. Copiées depuis Assets/Font/ dans le dossier "Licenses/" du build (Windows et WebGL).
    public static void CopyLicenses(string outPath)
    {
        string src = Path.Combine(Application.dataPath, "Font");
        string dst = Path.Combine(outPath, "Licenses");
        Directory.CreateDirectory(dst);
        foreach (string f in Directory.GetFiles(src, "*-OFL.txt"))
            File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
    }
}
