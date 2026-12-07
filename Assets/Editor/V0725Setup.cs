using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// V0.7.25 : préparation des nouveautés dans l'éditeur.
// - Costumes vides (Note 06) : pour chaque skin de la liste du joueur, le personnage posé bras et jambes tombants, tête penchée en
//   avant, cuit en maillage statique puis aplati (sans épaisseur), comme un costume vide pendu à un cintre (Resources/CostumeArt et
//   Resources/Art/Decor/CostumeVide*.asset).
// - Rasputz Prototype (EE4) : textures en noir et blanc de la boîte et du couvercle de Rasputz (Resources/Art/Decor/RasputzBoxGris,
//   RasputzCouvercleGris).
public static class V0725Setup
{
    const string DecorDir = "Assets/Resources/Art/Decor";
    const string ArtPath = "Assets/Resources/CostumeArt.asset";
    // Aplatissement (épaisseur gardée, avant / arrière) : le corps presque plat, la tête un peu moins.
    const float BodyDepth = 0.13f, HeadDepth = 0.4f;
    const int CostumeTriangles = 6000;

    [MenuItem("FunGame/Installer la V0.7.25")]
    public static void Setup()
    {
        // (Les nouveaux modèles Meshy ont été importés une fois par GameSetup.ImportArt ; on ne le relance pas ici : il réinitialise
        // aussi les réglages retouchés à la main des autres modèles, comme le matériau commun des cailloux.)
        BakeCostumes();
        GreyRasputz();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("V0.7.25 installée : costumes vides, Rasputz Prototype.");
    }

    // ---------- Costumes vides ----------

    [MenuItem("FunGame/Générer les costumes vides")]
    public static void BakeCostumes()
    {
        var player = Object.FindObjectOfType<PlayerController>(true);
        var library = player != null ? player.GetComponent<CharacterLibrary>() : null;
        if (library == null) { Debug.LogError("Costumes vides : aucun joueur avec CharacterLibrary dans la scène ouverte."); return; }
        var art = AssetDatabase.LoadAssetAtPath<CostumeArt>(ArtPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<CostumeArt>();
            AssetDatabase.CreateAsset(art, ArtPath);
        }
        var list = new List<CostumeArt.Costume>();
        for (int i = 0; i < library.characters.Length; i++)
        {
            var entry = library.characters[i];
            if (entry.model == null) continue;
            var costume = Bake(entry, i);
            if (costume != null) list.Add(costume);
        }
        art.costumes = list.ToArray();
        EditorUtility.SetDirty(art);
        Debug.Log("Costumes vides : " + list.Count);
    }

    static CostumeArt.Costume Bake(CharacterLibrary.Entry entry, int index)
    {
        var go = (GameObject)Object.Instantiate(entry.model);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one * entry.scale;
        try
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) { Debug.LogWarning("Costume vide : " + entry.name + " n'est pas Humanoid."); return null; }
            Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
            Transform head = B(HumanBodyBones.Head), neck = B(HumanBodyBones.Neck) ?? head;
            Transform chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            Transform lArm = B(HumanBodyBones.LeftUpperArm), rArm = B(HumanBodyBones.RightUpperArm);
            float shoulders = lArm != null && rArm != null ? Vector3.Distance(lArm.position, rArm.position) : 0.4f;

            // Pose : bras et avant-bras le long du corps (un peu écartés), jambes et pieds tombants, tête penchée en avant et sur le côté.
            Vector3 down = Vector3.down;
            Aim(B(HumanBodyBones.LeftUpperArm), B(HumanBodyBones.LeftLowerArm), (down + Vector3.left * 0.12f).normalized);
            Aim(B(HumanBodyBones.LeftLowerArm), B(HumanBodyBones.LeftHand), (down + Vector3.left * 0.05f).normalized);
            Aim(B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.RightLowerArm), (down + Vector3.right * 0.12f).normalized);
            Aim(B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.RightHand), (down + Vector3.right * 0.05f).normalized);
            Aim(B(HumanBodyBones.LeftHand), B(HumanBodyBones.LeftMiddleProximal), down);
            Aim(B(HumanBodyBones.RightHand), B(HumanBodyBones.RightMiddleProximal), down);
            foreach (var (upper, lower, foot) in new[]
            {
                (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            })
            {
                Aim(B(upper), B(lower), down);
                Aim(B(lower), B(foot), down);
                var f = B(foot);
                if (f != null) f.rotation = Quaternion.AngleAxis(35f, Vector3.right) * f.rotation;
            }
            if (neck != null && neck != head) neck.rotation = Quaternion.AngleAxis(50f, Vector3.right) * neck.rotation;
            if (head != null) head.rotation = Quaternion.AngleAxis(10f, Vector3.forward) * Quaternion.AngleAxis(65f, Vector3.right) * head.rotation;

            // Cuisson de tous les maillages (en coordonnées monde, l'instance à l'origine).
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var headW = new List<float>();
            var subs = new List<List<int>>();
            var mats = new List<Material>();
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var bones = smr.bones;
                var headBone = new bool[bones.Length];
                for (int b = 0; b < bones.Length; b++) headBone[b] = head != null && bones[b] != null && bones[b].IsChildOf(head);
                var weights = smr.sharedMesh.boneWeights;
                var v = baked.vertices;
                var uv = smr.sharedMesh.uv;
                int start = verts.Count;
                // Certains modèles cuisent dans une autre unité (centimètres) : ramené à la hauteur du squelette (puissance de 10).
                float bakedSpan = baked.bounds.size.y * 1f;
                float boneSpan = head != null && B(HumanBodyBones.LeftFoot) != null ? Mathf.Abs(head.position.y - B(HumanBodyBones.LeftFoot).position.y) : 1.4f;
                float unit = bakedSpan > 1e-4f ? Mathf.Pow(10f, Mathf.Round(Mathf.Log10(boneSpan / bakedSpan))) : 1f;
                for (int k = 0; k < v.Length; k++)
                {
                    verts.Add(smr.transform.position + smr.transform.rotation * (v[k] * unit));
                    uvs.Add(uv != null && uv.Length == v.Length ? uv[k] : Vector2.zero);
                    float hw = 0f;
                    if (weights != null && weights.Length == v.Length)
                    {
                        var w = weights[k];
                        if (w.boneIndex0 < headBone.Length && headBone[w.boneIndex0]) hw += w.weight0;
                        if (w.boneIndex1 < headBone.Length && headBone[w.boneIndex1]) hw += w.weight1;
                        if (w.boneIndex2 < headBone.Length && headBone[w.boneIndex2]) hw += w.weight2;
                        if (w.boneIndex3 < headBone.Length && headBone[w.boneIndex3]) hw += w.weight3;
                    }
                    headW.Add(hw);
                }
                var materials = smr.sharedMaterials;
                for (int s = 0; s < baked.subMeshCount; s++)
                {
                    var tris = baked.GetTriangles(s);
                    var list = new List<int>(tris.Length);
                    foreach (int t in tris) list.Add(start + t);
                    subs.Add(list);
                    mats.Add(materials.Length > 0 ? materials[Mathf.Min(s, materials.Length - 1)] : null);
                }
                Object.DestroyImmediate(baked);
            }
            if (verts.Count == 0) return null;

            // Aplatissement autour du plan du torse ; l'origine à la base du cou.
            Vector3 neckPos = neck != null ? neck.position : new Vector3(0f, 1.5f, 0f);
            float cz = chest != null ? chest.position.z : neckPos.z;
            for (int k = 0; k < verts.Count; k++)
            {
                Vector3 p = verts[k];
                float depth = Mathf.Lerp(BodyDepth, HeadDepth, Mathf.Clamp01(headW[k]));
                p.z = cz + (p.z - cz) * depth;
                verts[k] = p - new Vector3(neckPos.x, neckPos.y, cz);
            }
            var mesh = new Mesh { name = "CostumeVide" + index };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            // Allégé pour le build WebGL (jusqu'à 44 000 sommets par skin : 8 Mo de plus dans les données, au-delà de la limite de
            // 100 Mo par fichier de GitHub) : simplifié, puis compressé.
            int triCount = mesh.triangles.Length / 3;
            if (triCount > CostumeTriangles && mesh.subMeshCount == 1) MeshDecimator.Simplify(mesh, CostumeTriangles, true);
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.High);
            MeshUtility.Optimize(mesh);
            string path = DecorDir + "/CostumeVide" + index + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return new CostumeArt.Costume { name = entry.name, mesh = mesh, materials = mats.ToArray(), shoulderWidth = shoulders };
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    // Tourne 'bone' pour que la direction vers 'child' soit 'dir'.
    static void Aim(Transform bone, Transform child, Vector3 dir)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-8f) return;
        bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
    }

    // ---------- Rasputz Prototype (EE4) : textures en noir et blanc ----------

    static void GreyRasputz()
    {
        foreach (var (model, output) in new[] { ("RasputzBox", "RasputzBoxGris"), ("RasputzCouvercle", "RasputzCouvercleGris") })
        {
            var go = Resources.Load<GameObject>("Art/" + model);
            var r = go != null ? go.GetComponentInChildren<Renderer>() : null;
            var tex = r != null && r.sharedMaterial != null ? r.sharedMaterial.mainTexture as Texture2D : null;
            if (tex == null) { Debug.LogWarning("Rasputz Prototype : texture introuvable pour " + model); continue; }
            string src = AssetDatabase.GetAssetPath(tex);
            var copy = new Texture2D(2, 2);
            if (!copy.LoadImage(File.ReadAllBytes(src))) continue;
            var px = copy.GetPixels32();
            for (int k = 0; k < px.Length; k++)
            {
                // Luminance, contraste un peu relevé (noir et blanc franc).
                float l = (0.3f * px[k].r + 0.59f * px[k].g + 0.11f * px[k].b) / 255f;
                l = Mathf.Clamp01((l - 0.5f) * 1.35f + 0.5f);
                byte b = (byte)(l * 255f);
                px[k] = new Color32(b, b, b, 255);
            }
            copy.SetPixels32(px);
            string dst = DecorDir + "/" + output + ".png";
            File.WriteAllBytes(dst, copy.EncodeToPNG());
            Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(dst);
            if (AssetImporter.GetAtPath(dst) is TextureImporter ti && ti.maxTextureSize != 512)
            {
                ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }
        }
    }
}
