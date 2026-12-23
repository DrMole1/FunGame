using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Monstres V1 : La Reine, La Tour, Le Fou, Le Cavalier et Le Roi en plusieurs parties (Assets/Models/MonstresV1/<Nom>/), d'après les
// images V1 du dossier Monsters. Chaque FBX (un seul maillage, assemblé dans Blender à partir de pièces Meshy) porte le squelette
// Humanoid et des os en plus : "Machoire", "OeilG", "OeilD", "Doigt_*", "PriseMasse", "Engrenage*" (animés par MonsterRig).
// Les anciens modèles ont été supprimés (ils restent dans l'historique git) ; leurs Animator et leurs animations, extraites en
// .anim, sont repris tels quels (reciblage Humanoid) : Assets/Models/Dame, TourHybride, Fou, Cavalier et Roi.
public static class MonstresV1Setup
{
    const string Root = "Assets/Models/MonstresV1/";
    static readonly (string name, string art, float height)[] Monsters =
    {
        ("Reine", "ReineArt", 2.66f), ("Tour", "TourArt", 2.66f), ("Fou", "FouArt", 2.66f), ("Cavalier", "CavalierArt", 3.33f), ("Roi", "RoiArt", 2.66f),
    };

    [MenuItem("FunGame/Monstres V1/Installer")]
    public static void Install()
    {
        BeamMaterial();
        foreach (var (name, art, height) in Monsters) Install(name, art, height);
        Envelopes();
        AssetDatabase.SaveAssets();
    }

    public static void Install(string name, string art, float height)
    {
        string dir = Root + name + "/", path = dir + name + "_V1.fbx";
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) { Debug.LogError("Monstres V1 : " + path + " introuvable."); return; }
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.importCameras = importer.importLights = importer.importBlendShapes = false;
        importer.meshCompression = ModelImporterMeshCompression.Medium;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();
        // Seuls les os du squelette comptent pour l'avatar : ni la mâchoire, ni les yeux, ni les griffes (animés par le code).
        var description = importer.humanDescription;
        var kept = description.human.Where(h => !IsExtra(h.boneName)).ToArray();
        if (kept.Length != description.human.Length)
        {
            description.human = kept;
            importer.humanDescription = description;
        }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        foreach (string slot in model.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().ToList())
        {
            string s = slot.StartsWith(name + "_") ? slot.Substring(name.Length + 1) : slot;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), s), SlotMaterial(dir, name, s));
        }
        importer.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman) Debug.LogError(name + " : avatar Humanoid invalide.");

        string shown = path;
        if (name == "Roi" && RoiSetup.Build(dir, "Roi_V1.fbx", 0.17f, 0.235f, 0.165f) != null) shown = dir + "Roi.prefab";
        Point(art, shown, height);
        MeasureGround(art);
        Debug.Log(name + " (Monstres V1) installé.");
    }

    // Pour chaque état de l'Animator, le point le plus bas des pieds (sans la robe, ni le drap) sur tout le cycle.
    static void MeasureGround(string art)
    {
        var asset = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Resources/" + art + ".asset"));
        var controller = asset.FindProperty("controller").objectReferenceValue as UnityEditor.Animations.AnimatorController;
        var go = (GameObject)Object.Instantiate(asset.FindProperty("model").objectReferenceValue);
        go.transform.localScale = Vector3.one * asset.FindProperty("scale").floatValue;
        var baked = new Mesh();
        try
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var feet = Enumerable.Range(0, smr.bones.Length).Where(b => smr.bones[b].name.EndsWith("Foot") || smr.bones[b].name.EndsWith("ToeBase")).ToArray();
            var sole = new List<int>();
            var weights = smr.sharedMesh.boneWeights;
            for (int v = 0; v < weights.Length; v++)
                if (feet.Contains(weights[v].boneIndex0) && weights[v].weight0 > 0.7f) sole.Add(v);
            var states = controller.layers[0].stateMachine.states.Select(s => s.state).Where(s => s.motion is AnimationClip).ToList();
            var lifts = new List<float>();
            foreach (var state in states)
            {
                var clip = (AnimationClip)state.motion;
                int n = state.speed == 0f ? 1 : 16;
                float low = float.MaxValue;
                for (int k = 0; k < n; k++)
                {
                    clip.SampleAnimation(go, clip.length * k / n);
                    smr.BakeMesh(baked, true);
                    var vertices = baked.vertices;
                    Matrix4x4 m = smr.transform.localToWorldMatrix;
                    foreach (int i in sole) low = Mathf.Min(low, m.MultiplyPoint3x4(vertices[i]).y);
                }
                lifts.Add(-low);
            }
            var names = asset.FindProperty("groundStates");
            var values = asset.FindProperty("groundLifts");
            names.arraySize = values.arraySize = states.Count;
            for (int i = 0; i < states.Count; i++)
            {
                names.GetArrayElementAtIndex(i).stringValue = states[i].name;
                values.GetArrayElementAtIndex(i).floatValue = lifts[i];
            }
            asset.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log(art + " : pieds au sol, " + string.Join(", ", states.Select((s, i) => s.name + " " + lifts[i].ToString("0.000"))));
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(baked);
        }
    }

    static bool IsExtra(string bone) => bone == "Machoire" || bone == "headfront" || bone == "head_end" || bone.StartsWith("Oeil") || bone.StartsWith("Doigt_") || bone.StartsWith("Engrenage") || bone.StartsWith("Prise");

    static void Point(string art, string modelPath, float height)
    {
        string path = "Assets/Resources/" + art + ".asset";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (model == null || asset == null) { Debug.LogError("Monstres V1 : " + modelPath + " ou " + path + " introuvable."); return; }
        float scale = height > 0f ? height / CharacterSetup.MeasureHeight(model) : 1f;
        var none = new string[0];
        if (asset is ReineArt reine) { reine.model = model; reine.scale = scale; reine.groundStates = none; reine.groundLifts = new float[0]; }
        else if (asset is CreatureArt creature) { creature.model = model; creature.scale = scale; creature.groundStates = none; creature.groundLifts = new float[0]; }
        EditorUtility.SetDirty(asset);
    }

    static Material SlotMaterial(string dir, string name, string slot)
    {
        string path = dir + name + "_" + slot + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, path);
        }
        // Crâne du Fou : planche entière de l'ancien modèle (la tête n'en occupe qu'une partie), gardée à 2048.
        var color = Texture(dir + name + "_" + slot + "_base.png", name == "Fou" && slot == "haut" ? 2048 : 1024, false, true);
        var normal = Texture(dir + name + "_" + slot + "_normal.png", 1024, true, false);
        var metal = Texture(dir + name + "_" + slot + "_metal.png", 512, false, false);
        mat.mainTexture = color;
        mat.SetTexture("_BumpMap", normal);
        Keyword(mat, "_NORMALMAP", normal != null);
        mat.SetTexture("_MetallicGlossMap", metal);
        Keyword(mat, "_METALLICGLOSSMAP", metal != null);
        mat.SetFloat("_GlossMapScale", 0.8f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", 0.3f);
        if (slot == "oeil") mat.SetFloat("_Glossiness", 0.88f);
        if (slot == "machine") { mat.SetFloat("_Metallic", 0.6f); mat.SetFloat("_Glossiness", 0.4f); }
        if (slot == "cercle") mat.color = Color.black;
        if (slot == "fond" || name == "Fou" && slot == "haut") mat.SetFloat("_Glossiness", 0f);
        // Intérieur du crâne : noir, sans aucun reflet.
        if (slot == "fond")
        {
            mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_GlossyReflections", 0f); mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
        }
        // Pièces que le code fait briller (MonsterRig.Glow).
        bool glows = slot == "vitre" || slot == "cercle" || slot == "oeil" && name == "Cavalier";
        Keyword(mat, "_EMISSION", glows);
        if (glows)
        {
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTexture("_EmissionMap", slot == "oeil" ? color : null);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Keyword(Material mat, string keyword, bool on)
    {
        if (on) mat.EnableKeyword(keyword);
        else mat.DisableKeyword(keyword);
    }

    static Texture2D Texture(string path, int size, bool normal, bool srgb)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) return null;
        t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normal) t.sRGBTexture = srgb;
        t.maxTextureSize = size;
        t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BeamMaterial()
    {
        const string path = "Assets/Resources/Materials/PharesRoi.mat";
        var old = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (old != null) { old.SetFloat("_Intensity", 0.22f); EditorUtility.SetDirty(old); return; }
        AssetDatabase.CreateAsset(new Material(Shader.Find("FunGame/HeadlightBeam")), path);
    }

    // Volume des cris et du rire, suivi par les mâchoires (sans refaire tout l'asset des sons).
    static void Envelopes()
    {
        var sounds = AssetDatabase.LoadAssetAtPath<GameSounds>("Assets/Resources/GameSounds.asset");
        if (sounds == null) return;
        foreach (var e in sounds.sounds)
            if (new[] { "roi_laugh", "dame_scream", "dame_wail", "fou_alert" }.Contains(e.key) && e.clip != null)
                e.envelope = GameSetup.WavEnvelope(AssetDatabase.GetAssetPath(e.clip));
        EditorUtility.SetDirty(sounds);
    }
}
