using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Demi-tour des entités Cauchemar (V0.7.28) : animations Meshy générées sur le rig du Roi et partagées par tous les
// Cauchemars (import Humanoid, reciblées sur chaque squelette) : Assets/Models/Cauchemars/Cauchemar_Retourner.fbx.
//  - "Retourner_Alerte" : "Alert Quick Turn Right", réduit à la volte-face (0,70 à 1,60 s du clip ; quart de tour à droite) ;
//  - "Retourner_Pas" : "Idle Step Turn Left", réduit aux pas (0,30 à 1,00 s ; quart de tour à gauche), gardé en réserve.
// La rotation du corps est faite par le code (Entity.Turning) : la rotation de la racine du clip n'est pas appliquée,
// seuls les appuis et le buste suivent l'animation. Chaque Animator reçoit les états "TurnR" et "TurnL" (le même clip en
// miroir), lus par Entity.ShowTurn.
public static class CauchemarSetup
{
    const string ClipPath = "Assets/Models/Cauchemars/Cauchemar_Retourner.fbx";
    const string TurnClip = "Retourner_Alerte";
    static readonly string[] Controllers =
    {
        "Assets/Models/Dame/Dame.controller", "Assets/Models/Roi/Roi.controller", "Assets/Models/Fou/Fou.controller",
        "Assets/Models/Cavalier/Cavalier.controller", "Assets/Models/TourHybride/TourHybride.controller",
    };
    public static readonly string[] Nightmares = { "Dame", "Roi", "Fou", "Cavalier", "Tour" };

    [MenuItem("FunGame/Installer le demi-tour des Cauchemars")]
    public static void Setup()
    {
        foreach (string path in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null) AddTurnStates(controller);
            else Debug.LogWarning("Demi-tour : " + path + " introuvable.");
        }
        AssetDatabase.SaveAssets();
    }

    static AnimationClip Clip()
    {
        var importer = AssetImporter.GetAtPath(ClipPath) as ModelImporter;
        if (importer == null) return null;
        if (importer.clipAnimations.Length != 2 || importer.clipAnimations[0].name != TurnClip)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            var source = importer.defaultClipAnimations;
            ModelImporterClipAnimation Cut(string from, string name, float first, float last)
            {
                var c = source.First(x => x.name.Contains(from));
                c.name = name;
                c.firstFrame = first;
                c.lastFrame = last;
                c.loopTime = false;
                c.lockRootRotation = false;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                return c;
            }
            importer.clipAnimations = new[]
            {
                Cut("Alert_Quick_Turn_Right", TurnClip, 21f, 48f),
                Cut("Idle_Step_Turn_Left", "Retourner_Pas", 9f, 30f),
            };
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAllAssetsAtPath(ClipPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == TurnClip);
    }

    // États "TurnR" (clip tel quel) et "TurnL" (en miroir), remplacés s'ils existent déjà.
    public static void AddTurnStates(AnimatorController controller)
    {
        var clip = Clip();
        if (clip == null) { Debug.LogWarning("Demi-tour : " + ClipPath + " introuvable."); return; }
        var sm = controller.layers[0].stateMachine;
        foreach (string name in new[] { "TurnR", "TurnL" })
        {
            var old = sm.states.FirstOrDefault(s => s.state.name == name).state;
            if (old != null) sm.RemoveState(old);
            var state = sm.AddState(name);
            state.motion = clip;
            state.mirror = name == "TurnL";
            state.writeDefaultValues = true;
        }
        EditorUtility.SetDirty(controller);
        Debug.Log("Demi-tour ajouté à " + controller.name + ".");
    }
}
