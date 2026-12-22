using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Contenu de la V0.4 du GDD : La Tour et La Cloche (modèles Meshy riggés, Assets/Models/<Nom>/), objets du Terminal
// (Téléporteur, tête du Pion : Resources/Art) et icônes d'inventaire. V0.7.10 : plus de Balise Améliorée ni de
// Balises de Hub recolorées (seul leur orbe prend la couleur du Hub).
public static class EntitySetup
{
    [MenuItem("FunGame/Installer les entités V0.4")]
    public static void Setup()
    {
        GameSetup.ImportArt();
        // La Tour (V0.7.28) : modèle hybride déjà installé (Assets/Models/TourHybride, Resources/TourArt), plus réimporté ici.
        // La Cloche (V0.7.28, 19 Note 01) : nouveau modèle Meshy (Cloche_Nouveau.fbx : cloche de bronze au visage souriant,
        // bras et jambes mécaniques) ; mêmes animations (extraites en .anim de l'ancien modèle, supprimé).
        SetupCreature("Cloche", 1f, new[] { ("Walk", true), ("Run", true) }, "Cloche_Nouveau.fbx");
        ClocheSetup.PaintBell();
        SetupFou();
        SetupRoi();
        SetupCavalier();
        SetupReveil();
        IconRenderer.Generate();
        AssetDatabase.SaveAssets();
        Debug.Log("Entités et objets de la V0.4 installés.");
    }

    [MenuItem("FunGame/Installer La Cloche")]
    public static void SetupCloche()
    {
        SetupCreature("Cloche", 1f, new[] { ("Walk", true), ("Run", true) }, "Cloche_Nouveau.fbx");
        ClocheSetup.PaintBell(); // cloche-tête de la couleur de la Cloche Décorative
        AssetDatabase.SaveAssets();
    }

    // Le Fou (V0.4.3) : marche cartoon ("Funky Walk"), course, danse et cri d'alerte ; de la taille de La Reine.
    // V0.7.28 (19, Note 01) : nouveau modèle Meshy (Fou_Nouveau.fbx : masque-soleil, long manteau, mains pâles, pieds en métal)
    // avec les mêmes animations, extraites en .anim de l'ancien modèle (Fou_Rigged.fbx, supprimé) avec son avatar : un autre
    // squelette les déformerait. La danse est aussi celle des joueurs (CharacterSetup).
    [MenuItem("FunGame/Installer Le Fou")]
    public static void SetupFou()
    {
        SetupCreature("Fou", 2.66f, new[] { ("Walk", true), ("Run", true), ("Dance", true), ("Scream", true) }, "Fou_Nouveau.fbx");
        AssetDatabase.SaveAssets();
    }

    // Le Roi (V0.4.4) : marche lente (le bras qui lance la chaîne est orienté par le code) ; de la taille de La Reine.
    // V0.7.28 (19, Note 01) : nouveau modèle Meshy (Roi_Nouveau.fbx : squelette de métal, couronne, drap noir en lambeaux),
    // sans épée (Resources/Art/EpeeRoi, générée à part) ; mêmes animations (extraites en .anim de l'ancien modèle Roi_Rigged.fbx, supprimé).
    [MenuItem("FunGame/Installer Le Roi")]
    public static void SetupRoi()
    {
        SetupCreature("Roi", 2.66f, new[] { ("Walk", true), ("Run", true) }, "Roi_Nouveau.fbx");
        // Yeux noirs, repères des yeux et des paumes, os des lambeaux du drap (RoiSetup) : Roi.prefab.
        var art = AssetDatabase.LoadAssetAtPath<CreatureArt>("Assets/Resources/RoiArt.asset");
        GameObject prefab = RoiSetup.Build();
        if (art != null && prefab != null)
        {
            art.model = prefab;
            art.scale = 2.66f / CharacterSetup.MeasureHeight(prefab);
            EditorUtility.SetDirty(art);
        }
        AssetDatabase.SaveAssets();
    }

    // Le Cavalier (V0.4.7) : marche, course et frappe à la masse ; de la taille de La Reine (agrandi de 25 % en jeu).
    [MenuItem("FunGame/Installer Le Cavalier")]
    public static void SetupCavalier()
    {
        GameSetup.ImportArt();
        SetupCreature("Cavalier", 3.33f, new[] { ("Walk", true), ("Run", true), ("Attack", false) });
        IconRenderer.Generate();
        AssetDatabase.SaveAssets();
    }

    // La Tête de Cloche (V0.6) : marche, course et coup de marteau (mise à mort) ; de la taille de La Reine. Son marteau
    // (Resources/Art/MarteauTete) est importé avec les autres modèles.
    [MenuItem("FunGame/Installer La Tête de Cloche")]
    public static void SetupTeteDeCloche()
    {
        GameSetup.ImportArt();
        SetupCreature("TeteDeCloche", 2.15f, new[] { ("Walk", true), ("Run", true), ("Attack", false) });
        AssetDatabase.SaveAssets();
    }

    // V0.8.3 (8.20) : Baba Yaga (Meshy) : marche, course, bond (mise à mort) et respiration (état curieux) ; de la taille de La Reine.
    [MenuItem("FunGame/Installer Baba Yaga")]
    public static void SetupBabaYaga()
    {
        SetupCreature("BabaYaga", 2.66f, new[] { ("Walk", true), ("Run", true), ("Attack", false), ("Breathe", true) }, "BabaYaga_Rigged.fbx");
        AssetDatabase.SaveAssets();
    }

    // La Cloche de Combat (V0.7.32) : marche boiteuse 3, course et uppercut.
    public static void SetupClocheCombat() =>
        SetupCreature("ClocheCombat", 1.95f, new[] { ("Walk", true), ("Run", true), ("Attack", false) });

    // Le Réveil (V0.4.7) : marche et course sur ses petites pattes ; de la taille du Pion.
    [MenuItem("FunGame/Installer Le Réveil")]
    public static void SetupReveil()
    {
        SetupCreature("Reveil", 1.15f, new[] { ("Walk", true), ("Run", true) });
        AssetDatabase.SaveAssets();
    }

    // Import Humanoid, Animator (Idle = première image de la marche, puis un état par clip) et asset Resources/<Nom>Art.
    // 'modelFile' : modèle affiché, s'il diffère du modèle riggé dont viennent les clips (même dossier, import Humanoid).
    static void SetupCreature(string name, float height, (string clip, bool loop)[] clips, string modelFile = null)
    {
        string dir = "Assets/Models/" + name + "/";
        string riggedPath = dir + name + "_Rigged.fbx";
        var rigged = AssetImporter.GetAtPath(riggedPath) as ModelImporter;
        // V0.7.28 : l'ancien modèle riggé peut avoir été supprimé (Roi, Fou, Cloche) : ses animations sont alors déjà
        // extraites en .anim (<Nom>_<Clip>.anim) et le modèle affiché est 'modelFile'.
        if (rigged == null && (modelFile == null || clips.Any(c => AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + name + "_" + c.clip + ".anim") == null)))
        {
            Debug.LogWarning(name + " : " + riggedPath + " introuvable.");
            return;
        }
        Avatar avatar = null;
        if (rigged != null)
        {
            rigged.animationType = ModelImporterAnimationType.Human;
            rigged.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            rigged.importAnimation = false;
            if (!AssetDatabase.IsValidFolder(dir + "Textures")) AssetDatabase.CreateFolder(dir.TrimEnd('/'), "Textures");
            rigged.ExtractTextures(dir + "Textures");
            AssetDatabase.Refresh();
            rigged.SaveAndReimport();
            avatar = AssetDatabase.LoadAllAssetsAtPath(riggedPath).OfType<Avatar>().First();
            if (!avatar.isValid || !avatar.isHuman) Debug.LogError(name + " : avatar Humanoid invalide.");
        }

        string controllerPath = dir + name + ".controller";
        AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idle = null;
        foreach (var (clipName, loop) in clips)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + name + "_" + clipName + ".anim")
                ?? CharacterSetup.ImportClip(dir + name + "_" + clipName + ".fbx", clipName, avatar, loop, true);
            if (idle == null) idle = CharacterSetup.AddState(sm, "Idle", clip, 0f);
            CharacterSetup.AddState(sm, clipName, clip, 1f);
        }
        sm.defaultState = idle;
        // V0.7.28 : demi-tour des Cauchemars.
        if (System.Array.IndexOf(CauchemarSetup.Nightmares, name) >= 0) CauchemarSetup.AddTurnStates(controller);

        string artPath = "Assets/Resources/" + name + "Art.asset";
        var art = AssetDatabase.LoadAssetAtPath<CreatureArt>(artPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<CreatureArt>();
            AssetDatabase.CreateAsset(art, artPath);
        }
        string modelPath = rigged != null ? riggedPath : dir + modelFile;
        if (modelFile != null && AssetImporter.GetAtPath(dir + modelFile) is ModelImporter shown)
        {
            modelPath = dir + modelFile;
            shown.animationType = ModelImporterAnimationType.Human;
            shown.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            shown.importAnimation = false;
            shown.meshCompression = ModelImporterMeshCompression.Medium;
            string texDir = dir + "Textures_" + Path.GetFileNameWithoutExtension(modelFile);
            if (!AssetDatabase.IsValidFolder(texDir)) AssetDatabase.CreateFolder(dir.TrimEnd('/'), Path.GetFileName(texDir));
            shown.ExtractTextures(texDir);
            AssetDatabase.Refresh();
            shown.SaveAndReimport();
            // Build allégé : textures des créatures en 1024 px.
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter tex && tex.maxTextureSize != 1024)
                {
                    tex.maxTextureSize = 1024;
                    tex.SaveAndReimport();
                }
            // Les textures Meshy portent toutes le même nom (Material_0_baseColor) : la recherche par nom prendrait celle de
            // l'ancien modèle. Le modèle reçoit donc son propre matériau, avec sa propre texture.
            string texPath = AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            var texture = texPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) : null;
            if (texture != null)
            {
                string matPath = dir + Path.GetFileNameWithoutExtension(modelFile) + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    var embedded = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().FirstOrDefault();
                    mat = embedded != null ? new Material(embedded) : new Material(Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.mainTexture = texture;
                EditorUtility.SetDirty(mat);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                foreach (var source in model.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null && m != mat).Select(m => m.name).Distinct().ToList())
                    shown.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), mat);
                shown.SaveAndReimport();
            }
            Avatar shownAvatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().First();
            if (!shownAvatar.isValid || !shownAvatar.isHuman) Debug.LogError(name + " : avatar Humanoid invalide (" + modelFile + ").");
        }
        art.model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        art.controller = controller;
        art.scale = height / CharacterSetup.MeasureHeight(art.model);
        EditorUtility.SetDirty(art);
        Debug.Log(name + " installée (échelle " + art.scale.ToString("0.###") + ").");
    }
}
