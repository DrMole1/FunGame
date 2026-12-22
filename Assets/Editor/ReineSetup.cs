using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Prépare La Reine à partir des fichiers Meshy de Assets/Models/Dame/ : import Humanoid, textures, os des griffes,
// Animator (Idle, Walk, Run, Attack) et asset Resources/ReineArt lu par le jeu.
public static class ReineSetup
{
    const string Dir = "Assets/Models/Dame/";
    const float TargetHeight = 2.66f; // plus grande que les personnages (1,7 m)

    [MenuItem("FunGame/Installer La Reine")]
    public static void Setup()
    {
        string riggedPath = Dir + "Dame_Rigged.fbx";
        var rigged = AssetImporter.GetAtPath(riggedPath) as ModelImporter;
        if (rigged == null)
        {
            Debug.LogWarning("La Reine : " + riggedPath + " introuvable, le jeu utilisera une silhouette en primitives.");
            return;
        }
        rigged.animationType = ModelImporterAnimationType.Human;
        rigged.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        rigged.importAnimation = false;
        if (!AssetDatabase.IsValidFolder(Dir + "Textures")) AssetDatabase.CreateFolder(Dir.TrimEnd('/'), "Textures");
        rigged.ExtractTextures(Dir + "Textures");
        AssetDatabase.Refresh();
        // Build allégé : textures des créatures en 1024 px.
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir + "Textures" }))
            if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter tex && tex.maxTextureSize != 1024)
            {
                tex.maxTextureSize = 1024;
                tex.SaveAndReimport();
            }
        rigged.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(riggedPath).OfType<Avatar>().First();
        if (!avatar.isValid || !avatar.isHuman) Debug.LogError("La Reine : avatar Humanoid invalide.");

        AnimationClip walk = CharacterSetup.ImportClip(Dir + "Dame_Walk.fbx", "Walk", avatar, true, true);
        AnimationClip run = CharacterSetup.ImportClip(Dir + "Dame_Run.fbx", "Run", avatar, true, true);
        AnimationClip attack = AssetImporter.GetAtPath(Dir + "Dame_Attack.fbx") != null
            ? CharacterSetup.ImportClip(Dir + "Dame_Attack.fbx", "Attack", avatar, false, true)
            : walk;

        string controllerPath = Dir + "Dame.controller";
        AssetDatabase.DeleteAsset(controllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        // Pas de clip d'attente chez Meshy : la première image de la marche, figée.
        AnimatorState idle = CharacterSetup.AddState(sm, "Idle", walk, 0f);
        CharacterSetup.AddState(sm, "Walk", walk, 1f);
        CharacterSetup.AddState(sm, "Run", run, 1f);
        CharacterSetup.AddState(sm, "Attack", attack, 1f);
        sm.defaultState = idle;
        CauchemarSetup.AddTurnStates(controller); // V0.7.28 : demi-tour

        const string artPath = "Assets/Resources/ReineArt.asset";
        var art = AssetDatabase.LoadAssetAtPath<ReineArt>(artPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<ReineArt>();
            AssetDatabase.CreateAsset(art, artPath);
        }
        art.model = BuildFingerRig(riggedPath) ?? AssetDatabase.LoadAssetAtPath<GameObject>(riggedPath);
        art.controller = controller;
        art.scale = TargetHeight / CharacterSetup.MeasureHeight(art.model);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        Debug.Log("La Reine installée (échelle " + art.scale.ToString("0.###") + ").");
    }

    // ================= Doigts articulés (V0.7.28, 19 Note 01) =================
    // Le rig Meshy s'arrête au poignet : les griffes en métal suivent la main d'un bloc. On ajoute deux os par griffe
    // (base et pointe), enfants de la main, et on redistribue sur eux les poids de la main. Les griffes sont repérées
    // comme des îlots de maillage au-delà des jointures ; le jeu les plie ensuite en flexions régulières (Reine.cs).
    // Résultat : Dame.prefab (avatar et squelette du FBX + os "Doigt_<L|R><n>_<a|b>") et son maillage Dame_Mesh.asset.
    const float KnuckleDistance = 0.12f;   // au-delà, le long de l'avant-bras : les griffes
    const float BlendStart = 0.04f;        // entre 0,04 et 0,12 m : transition progressive main -> base de griffe
    const int MinClawVertices = 60;

    static GameObject BuildFingerRig(string riggedPath)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(riggedPath);
        var root = (GameObject)Object.Instantiate(source);
        root.name = "Dame";
        try
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
            Mesh mesh = Object.Instantiate(smr.sharedMesh);
            mesh.name = "Dame_Mesh";
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            var bones = smr.bones.ToList();
            var bindposes = mesh.bindposes.ToList();
            var weights = mesh.boneWeights.Select(ToList).ToArray();

            // Sommets confondus (coutures d'UV) : un seul représentant, pour la connexité.
            var weld = new Dictionary<Vector3Int, int>();
            var rep = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var k = Vector3Int.RoundToInt(v[i] * 2000f);
                if (!weld.TryGetValue(k, out int r)) weld[k] = r = i;
                rep[i] = r;
            }

            int added = 0;
            foreach (string side in new[] { "L", "R" })
            {
                string handName = side == "L" ? "LeftHand" : "RightHand";
                int hi = bones.FindIndex(b => b.name == handName);
                int fi = bones.FindIndex(b => b.name == (side == "L" ? "LeftForeArm" : "RightForeArm"));
                if (hi < 0 || fi < 0) { Debug.LogWarning("La Reine : " + handName + " introuvable, pas de doigts."); continue; }
                Transform hand = bones[hi];
                Matrix4x4 handMesh = bindposes[hi].inverse;
                Vector3 h = handMesh.MultiplyPoint3x4(Vector3.zero);
                Vector3 axis = h - bindposes[fi].inverse.MultiplyPoint3x4(Vector3.zero);
                axis.y = 0f;
                axis.Normalize();

                float HandWeight(int i) => weights[i].Where(w => w.bone == hi).Sum(w => w.weight);
                float Along(int i) => Vector3.Dot(v[i] - h, axis);

                // Îlots au-delà des jointures.
                var claw = new bool[v.Length];
                for (int i = 0; i < v.Length; i++)
                    claw[i] = HandWeight(i) > 0.5f && Along(i) > KnuckleDistance && (v[i] - h).magnitude < 0.7f;
                var parent = Enumerable.Range(0, v.Length).ToArray();
                int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
                for (int t = 0; t < tris.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = tris[t + e], b = tris[t + (e + 1) % 3];
                        if (claw[a] && claw[b]) parent[Find(rep[a])] = Find(rep[b]);
                    }
                var groups = Enumerable.Range(0, v.Length).Where(i => claw[i]).GroupBy(i => Find(rep[i]))
                    .Where(g => g.Count() >= MinClawVertices).Select(g => g.ToArray())
                    // De l'index (devant) vers l'arrière : même ordre des deux côtés.
                    .OrderByDescending(g => g.Average(i => v[i].z)).ToList();

                var clawBases = new List<(Vector3 basePos, int boneA)>();
                for (int c = 0; c < groups.Count; c++)
                {
                    int[] g = groups[c];
                    // Base : centre des sommets à la jointure ; pointe : le sommet le plus éloigné.
                    var near = g.Where(i => Along(i) < KnuckleDistance + 0.03f).ToArray();
                    Vector3 basePos = Centroid(v, near.Length > 0 ? near : g);
                    int tip = g.OrderByDescending(i => (v[i] - basePos).sqrMagnitude).First();
                    float length = (v[tip] - basePos).magnitude;
                    var middle = g.Where(i => Mathf.Abs((v[i] - basePos).magnitude - 0.45f * length) < 0.1f * length).ToArray();
                    Vector3 midPos = middle.Length > 0 ? Centroid(v, middle) : Vector3.Lerp(basePos, v[tip], 0.45f);

                    // Repère de chaque os : Z le long de la griffe, Y vers le haut (dos de la main) ; une rotation
                    // positive autour de X referme donc la griffe vers la paume.
                    Transform a = AddBone(root.transform, smr.transform, hand, handMesh, "Doigt_" + side + c + "_a", basePos, midPos - basePos, bones, bindposes);
                    Transform b = AddBone(root.transform, smr.transform, a, Matrix4x4.TRS(basePos, Quaternion.LookRotation(midPos - basePos, Vector3.up), Vector3.one),
                        "Doigt_" + side + c + "_b", midPos, v[tip] - midPos, bones, bindposes);
                    int ia = bones.Count - 2, ib = bones.Count - 1;
                    clawBases.Add((basePos, ia));

                    foreach (int i in g)
                    {
                        float s = (v[i] - basePos).magnitude / length;
                        float tipShare = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, s));
                        Reassign(weights[i], hi, (ia, 1f - tipShare), (ib, tipShare));
                    }
                    added += 2;
                }

                // Transition : les sommets de la main entre poignet et jointures (hors îlots) glissent vers la base
                // de la griffe la plus proche.
                if (clawBases.Count > 0)
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (claw[i] && groups.Any(g => System.Array.IndexOf(g, i) >= 0)) continue;
                        float d = Along(i);
                        if (d <= BlendStart || HandWeight(i) <= 0f || (v[i] - h).magnitude > 0.7f) continue;
                        float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlendStart, KnuckleDistance + 0.02f, d));
                        var nearest = clawBases.OrderBy(cb => (cb.basePos - v[i]).sqrMagnitude).First();
                        Reassign(weights[i], hi, (hi, 1f - share), (nearest.boneA, share));
                    }
            }

            mesh.bindposes = bindposes.ToArray();
            mesh.boneWeights = weights.Select(ToBoneWeight).ToArray();
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);

            // Le maillage existant est réécrit sur place : le prefab garde sa référence.
            const string meshPath = Dir + "Dame_Mesh.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = "Dame_Mesh";
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            smr.bones = bones.ToArray();
            smr.sharedMesh = mesh;
            smr.updateWhenOffscreen = false;
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Dir + "Dame.prefab");
            // Rechargé depuis le disque : sinon la référence au maillage réécrit peut rester vide en mémoire.
            AssetDatabase.ImportAsset(Dir + "Dame.prefab", ImportAssetOptions.ForceUpdate);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Dame.prefab");
            Debug.Log("La Reine : " + added + " os de doigts ajoutés.");
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Transform AddBone(Transform root, Transform meshSpace, Transform parent, Matrix4x4 parentMesh, string name,
        Vector3 pos, Vector3 dir, List<Transform> bones, List<Matrix4x4> bindposes)
    {
        // Pose dans l'espace du maillage, puis rattachée au parent par leur relation au moment du bind.
        Matrix4x4 boneMesh = Matrix4x4.TRS(pos, Quaternion.LookRotation(dir, Vector3.up), Vector3.one);
        Matrix4x4 local = parentMesh.inverse * boneMesh;
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = local.GetColumn(3);
        t.localRotation = local.rotation;
        t.localScale = local.lossyScale;
        bones.Add(t);
        bindposes.Add(boneMesh.inverse);
        return t;
    }

    static Vector3 Centroid(Vector3[] v, int[] ids)
    {
        Vector3 sum = Vector3.zero;
        foreach (int i in ids) sum += v[i];
        return sum / ids.Length;
    }

    struct Influence { public int bone; public float weight; }

    static List<Influence> ToList(BoneWeight w)
    {
        var list = new List<Influence>();
        if (w.weight0 > 0f) list.Add(new Influence { bone = w.boneIndex0, weight = w.weight0 });
        if (w.weight1 > 0f) list.Add(new Influence { bone = w.boneIndex1, weight = w.weight1 });
        if (w.weight2 > 0f) list.Add(new Influence { bone = w.boneIndex2, weight = w.weight2 });
        if (w.weight3 > 0f) list.Add(new Influence { bone = w.boneIndex3, weight = w.weight3 });
        return list;
    }

    // Le poids de la main est partagé entre les os donnés (parts de somme 1) ; les autres influences restent.
    static void Reassign(List<Influence> list, int hand, params (int bone, float share)[] parts)
    {
        float wh = list.Where(w => w.bone == hand).Sum(w => w.weight);
        if (wh <= 0f) return;
        list.RemoveAll(w => w.bone == hand);
        foreach (var p in parts)
        {
            if (p.share <= 0f) continue;
            int k = list.FindIndex(w => w.bone == p.bone);
            if (k >= 0) list[k] = new Influence { bone = p.bone, weight = list[k].weight + wh * p.share };
            else list.Add(new Influence { bone = p.bone, weight = wh * p.share });
        }
    }

    static BoneWeight ToBoneWeight(List<Influence> list)
    {
        var top = list.OrderByDescending(w => w.weight).Take(4).ToList();
        float sum = top.Sum(w => w.weight);
        var bw = new BoneWeight();
        for (int k = 0; k < top.Count; k++)
        {
            float w = sum > 0f ? top[k].weight / sum : 0f;
            switch (k)
            {
                case 0: bw.boneIndex0 = top[k].bone; bw.weight0 = w; break;
                case 1: bw.boneIndex1 = top[k].bone; bw.weight1 = w; break;
                case 2: bw.boneIndex2 = top[k].bone; bw.weight2 = w; break;
                default: bw.boneIndex3 = top[k].bone; bw.weight3 = w; break;
            }
        }
        return bw;
    }
}
