using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Le Pion (V0.7.28, 19 Note 01) : nouveau modèle Meshy d'un seul tenant (Assets/Models/Pion/Pion_Meshy.fbx : grosse tête
// blanche aux yeux ronds, mâchoire ouverte sur des dents, petit corps mécanique de la même couleur, pagne rouge). Le Pion
// est animé par le code (jambes, petits sauts, tête qui dodeline) : le modèle est découpé en pièces, chacune pivotant sur
// son articulation. Résultat : Resources/PionModele.prefab (pièces "Corps", "JambeG", "JambeD", "BrasG", "BrasD", "Tete",
// "Tete/Machoire", repère "Clef" dans le dos) et ses maillages Assets/Models/Pion/Pion_<pièce>.asset.
// Les mesures sont celles du modèle tel que généré (1,9 m de haut, centré) ; il est ramené à la taille du Pion (1,15 m).
public static class PionSetup
{
    const string Dir = "Assets/Models/Pion/";
    const string Source = Dir + "Pion_Meshy.fbx";
    const string PrefabPath = "Assets/Resources/PionModele.prefab";
    const float Height = 1.15f;

    // Repères du modèle source (m) : sommet du torse (épaules) ; bas du menton ; ligne de la bouche (entre les rangées de
    // dents) ; charnière de la mâchoire ; demi-largeur du torse (au-delà : les bras) ; haut du pagne.
    const float NeckY = 0f, ChinY = -0.14f, FaceZ = 0.16f, MouthY = 0.15f, JawBackZ = 0.03f;
    static readonly Vector3 JawHinge = new Vector3(0f, 0.17f, 0.05f);
    const float TorsoHalfWidth = 0.205f, ArmTop = -0.05f, ArmBottom = -0.65f, SkirtTop = -0.36f;

    [MenuItem("FunGame/Installer Le Pion")]
    public static void Setup()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (source == null) { Debug.LogWarning("Le Pion : " + Source + " introuvable."); return; }
        var importer = (ModelImporter)AssetImporter.GetAtPath(Source);
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        if (!AssetDatabase.IsValidFolder(Dir + "Textures")) AssetDatabase.CreateFolder(Dir.TrimEnd('/'), "Textures");
        importer.ExtractTextures(Dir + "Textures");
        AssetDatabase.Refresh();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir + "Textures" }))
            if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter tex && tex.maxTextureSize != 1024)
            {
                tex.maxTextureSize = 1024;
                tex.SaveAndReimport();
            }
        importer.SaveAndReimport();

        var mf = source.GetComponentInChildren<MeshFilter>();
        Mesh mesh = mf.sharedMesh;
        Matrix4x4 toModel = mf.transform.localToWorldMatrix;
        Vector3[] v = mesh.vertices.Select(p => toModel.MultiplyPoint3x4(p)).ToArray();
        Vector3[] n = mesh.normals.Select(d => toModel.MultiplyVector(d).normalized).ToArray();
        Vector2[] uv = mesh.uv;
        int[] tris = mesh.triangles;
        float minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
        float scale = Height / (maxY - minY);
        Vector3 Final(Vector3 p) => new Vector3(p.x * scale, (p.y - minY) * scale, p.z * scale);

        // Texture : le pagne est rouge.
        string texPath = AssetDatabase.FindAssets("t:Texture2D", new[] { Dir + "Textures" }).Select(AssetDatabase.GUIDToAssetPath).First();
        var tex2 = new Texture2D(2, 2);
        tex2.LoadImage(File.ReadAllBytes(texPath));
        bool Red(int t)
        {
            Vector2 c = (uv[tris[t]] + uv[tris[t + 1]] + uv[tris[t + 2]]) / 3f;
            Color col = tex2.GetPixelBilinear(c.x, c.y);
            return col.r > 0.25f && col.r > col.g * 1.8f && col.r > col.b * 1.6f;
        }

        // Pièce de chaque triangle, d'après son centre.
        var part = new string[tris.Length / 3];
        for (int t = 0; t < tris.Length; t += 3)
        {
            Vector3 c = (v[tris[t]] + v[tris[t + 1]] + v[tris[t + 2]]) / 3f;
            string p;
            if (c.y > NeckY || (c.y > ChinY && c.z > FaceZ))
                p = c.y < MouthY && c.z > JawBackZ ? "Machoire" : "Tete";
            else if (Red(t)) p = "Corps";
            else if (Mathf.Abs(c.x) > TorsoHalfWidth && c.y < ArmTop && c.y > ArmBottom) p = c.x > 0f ? "BrasD" : "BrasG"; // (+X : sa droite)
            else if (c.y < SkirtTop) p = c.x > 0f ? "JambeD" : "JambeG";
            else p = "Corps";
            part[t / 3] = p;
        }
        Object.DestroyImmediate(tex2);

        // Articulations (dans le repère final) : hanches et épaules d'après le haut de chaque membre.
        Vector3 TopOf(string name, float band)
        {
            var ids = Enumerable.Range(0, part.Length).Where(k => part[k] == name).SelectMany(k => new[] { tris[k * 3], tris[k * 3 + 1], tris[k * 3 + 2] }).Distinct().ToArray();
            if (ids.Length == 0) return Vector3.zero;
            float top = ids.Max(i => v[i].y);
            var near = ids.Where(i => v[i].y > top - band).ToArray();
            Vector3 sum = Vector3.zero;
            foreach (int i in near) sum += v[i];
            return Final(sum / near.Length);
        }
        var pivots = new Dictionary<string, Vector3>
        {
            ["Corps"] = Vector3.zero,
            ["JambeG"] = TopOf("JambeG", 0.04f),
            ["JambeD"] = TopOf("JambeD", 0.04f),
            ["BrasG"] = TopOf("BrasG", 0.05f),
            ["BrasD"] = TopOf("BrasD", 0.05f),
            ["Tete"] = Final(new Vector3(0f, NeckY, 0f)),
            ["Machoire"] = Final(JawHinge),
        };

        var material = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Pion.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, Dir + "Pion.mat");
        }
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        material.color = Color.white;
        material.SetFloat("_Glossiness", 0.3f);
        EditorUtility.SetDirty(material);

        var root = new GameObject("PionModele");
        Rig rig = LoadRig();
        try
        {
            var nodes = new Dictionary<string, Transform>();
            foreach (string name in new[] { "Corps", "JambeG", "JambeD", "BrasG", "BrasD", "Tete", "Machoire" })
            {
                var node = new GameObject(name).transform;
                node.SetParent(name == "Machoire" ? nodes["Tete"] : root.transform, false);
                Vector3 parentPivot = name == "Machoire" ? pivots["Tete"] : Vector3.zero;
                node.localPosition = pivots[name] - parentPivot;
                nodes[name] = node;

                // Maillage de la pièce, autour de son articulation.
                var map = new Dictionary<int, int>();
                var pv = new List<Vector3>();
                var pn = new List<Vector3>();
                var puv = new List<Vector2>();
                var pt = new List<int>();
                for (int k = 0; k < part.Length; k++)
                {
                    if (part[k] != name) continue;
                    for (int e = 0; e < 3; e++)
                    {
                        int i = tris[k * 3 + e];
                        if (!map.TryGetValue(i, out int j))
                        {
                            j = pv.Count;
                            map[i] = j;
                            pv.Add(Final(v[i]) - pivots[name]);
                            pn.Add(n[i]);
                            puv.Add(uv[i]);
                        }
                        pt.Add(j);
                    }
                }
                if (pt.Count == 0) { Debug.LogWarning("Le Pion : pièce " + name + " vide."); continue; }
                var m = new Mesh { name = "Pion_" + name };
                if (pv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(pv);
                m.SetNormals(pn);
                m.SetUVs(0, puv);
                m.SetTriangles(pt, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                // V0.7.28 : jambes déformables (cuisse, tibia, pied), pour le saut animé par Meshy.
                Transform[] legBones = null;
                if (rig != null && name.StartsWith("Jambe"))
                    legBones = SkinLeg(node, m, pv, pivots[name], name.Substring(5), rig);
                // (Pas de compression pour les jambes déformables : le rendu déformé refuse ces données.)
                if (legBones == null) MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium);
                string meshPath = Dir + "Pion_" + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                // Un maillage déformable réécrit sur place ne s'affiche plus déformé par la carte graphique : il est recréé.
                if (existing != null && (existing.bindposes.Length != m.bindposes.Length || m.bindposes.Length > 0))
                {
                    AssetDatabase.DeleteAsset(meshPath);
                    existing = null;
                }
                if (existing != null)
                {
                    EditorUtility.CopySerialized(m, existing);
                    existing.name = m.name;
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(m);
                    m = existing;
                }
                else AssetDatabase.CreateAsset(m, meshPath);
                var shape = new GameObject("Forme");
                shape.transform.SetParent(node, false);
                if (legBones != null)
                {
                    var skin = shape.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = m;
                    skin.bones = legBones;
                    skin.rootBone = node;
                    skin.localBounds = new Bounds(m.bounds.center, m.bounds.size + Vector3.one * 0.3f);
                    skin.updateWhenOffscreen = false;
                    skin.sharedMaterial = material;
                    skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    shape.AddComponent<MeshFilter>().sharedMesh = m;
                    var r = shape.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Debug.Log("Le Pion : " + name + " (" + pt.Count / 3 + " triangles), pivot " + pivots[name].ToString("F3"));
            }

            // Clef de jouet : plantée au milieu du dos, à mi-hauteur du torse.
            float keyY = -0.2f;
            var back = Enumerable.Range(0, v.Length).Where(i => Mathf.Abs(v[i].y - keyY) < 0.03f && Mathf.Abs(v[i].x) < 0.06f).ToArray();
            float backZ = back.Length > 0 ? back.Min(i => v[i].z) : -0.2f;
            var key = new GameObject("Clef").transform;
            key.SetParent(root.transform, false);
            key.localPosition = Final(new Vector3(0f, keyY, backZ + 0.02f));

            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
            Debug.Log("Le Pion installé (échelle " + scale.ToString("0.###") + ").");
            if (rig != null) BakeJump(rig);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ================= Saut (V0.7.28) =================
    // Le modèle a été riggé par Meshy (Pion_Rigged.fbx, même géométrie, même repère que les pièces : 1,15 m, pieds en 0,
    // centré) et animé avec "Regular Jump" (Pion_Saut.fbx). Seules les jambes et le mouvement des hanches sont repris.
    const string RiggedPath = Dir + "Pion_Rigged.fbx", JumpPath = Dir + "Pion_Saut.fbx", JumpAsset = "Assets/Resources/PionSaut.asset";
    static readonly string[] RigLeg = { "UpLeg", "Leg", "Foot" };
    static readonly string[] OurLeg = { "Hanche", "Genou", "Pied" };

    // Rig Meshy au repos : position et orientation de ses os (repère du modèle).
    class Rig
    {
        public Dictionary<string, Vector3> position = new Dictionary<string, Vector3>();
        public Dictionary<string, Quaternion> rotation = new Dictionary<string, Quaternion>();
    }

    static Rig LoadRig()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(RiggedPath);
        if (source == null) return null;
        var inst = (GameObject)Object.Instantiate(source);
        try
        {
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var rig = new Rig();
            foreach (var b in smr.bones)
            {
                rig.position[b.name] = b.position;
                rig.rotation[b.name] = b.rotation;
            }
            return rig;
        }
        finally
        {
            Object.DestroyImmediate(inst);
        }
    }

    // Os de la jambe (cuisse, tibia, pied) sous son pivot, qui reste l'os 0. Le rig Meshy de ce Pion place mal ses os de
    // pied et peint le tibia sur la cuisse : les articulations sont donc placées d'après la jambe elle-même (genou et
    // cheville aux hauteurs du rig), et les poids suivent la hauteur, fondus de part et d'autre de chaque articulation.
    // (Le rig nomme "Left" la jambe du côté -X, notre "JambeG".)
    const float KneeBlend = 0.025f, AnkleBlend = 0.015f;

    static Transform[] SkinLeg(Transform node, Mesh m, List<Vector3> pv, Vector3 pivot, string tag, Rig rig)
    {
        string side = tag == "G" ? "Left" : "Right";
        var pts = pv.Select(p => p + pivot).ToList();
        float kneeY = rig.position[side + "Leg"].y, ankleY = rig.position[side + "Foot"].y;
        Vector3 Joint(float y, float band)
        {
            var near = pts.Where(p => Mathf.Abs(p.y - y) < band).ToList();
            if (near.Count == 0) return new Vector3(pivot.x, y, pivot.z);
            return new Vector3(near.Average(p => p.x), y, near.Average(p => p.z));
        }
        Vector3 knee = Joint(kneeY, 0.015f), ankle = Joint(ankleY, 0.012f);
        var toes = pts.Where(p => p.y < ankleY).ToList();
        Vector3 toe = toes.Count > 0 ? toes.OrderByDescending(p => p.z).First() : ankle + Vector3.forward * 0.06f;
        Vector3[] at = { pivot, knee, ankle };
        Vector3[] to = { knee, ankle, toe };
        var bones = new Transform[OurLeg.Length + 1];
        bones[0] = node;
        Transform parent = node;
        for (int k = 0; k < OurLeg.Length; k++)
        {
            var b = new GameObject(OurLeg[k] + tag).transform;
            b.SetParent(parent, false);
            Vector3 dir = to[k] - at[k];
            b.SetPositionAndRotation(at[k], Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir : Vector3.down, Vector3.forward));
            bones[k + 1] = b;
            parent = b;
        }
        var result = new BoneWeight[pts.Count];
        for (int j = 0; j < pts.Count; j++)
        {
            float y = pts[j].y;
            float shin = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kneeY + KneeBlend, kneeY - KneeBlend, y));
            float foot = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ankleY + AnkleBlend, ankleY - AnkleBlend, y));
            var w = new[] { (1, 1f - shin), (2, shin * (1f - foot)), (3, shin * foot) }.Where(x => x.Item2 > 0.001f).OrderByDescending(x => x.Item2).ToArray();
            float sum = w.Sum(x => x.Item2);
            var r = new BoneWeight();
            for (int k = 0; k < w.Length; k++)
                switch (k)
                {
                    case 0: r.boneIndex0 = w[k].Item1; r.weight0 = w[k].Item2 / sum; break;
                    case 1: r.boneIndex1 = w[k].Item1; r.weight1 = w[k].Item2 / sum; break;
                    default: r.boneIndex2 = w[k].Item1; r.weight2 = w[k].Item2 / sum; break;
                }
            result[j] = r;
        }
        m.boneWeights = result;
        // Pose de liaison : la pièce ("Forme") est sur le pivot, sans rotation.
        Matrix4x4 shape = Matrix4x4.Translate(pivot);
        m.bindposes = bones.Select(b => b.worldToLocalMatrix * shape).ToArray();
        return bones;
    }

    // Échantillonne le saut (30 images/s) : position et rotation des hanches, et pour chaque os des jambes, sa rotation
    // depuis le repos (dans le repère du modèle), reportée telle quelle sur nos os.
    static void BakeJump(Rig rig)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(JumpPath);
        var clip = AssetDatabase.LoadAllAssetsAtPath(JumpPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        if (source == null || clip == null) { Debug.LogWarning("Le Pion : animation de saut introuvable."); return; }
        var inst = (GameObject)Object.Instantiate(source);
        try
        {
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var all = inst.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var names = new List<string>();
            var rigNames = new List<string>();
            foreach (string tag in new[] { "G", "D" })
                for (int k = 0; k < RigLeg.Length; k++)
                {
                    names.Add(OurLeg[k] + tag);
                    rigNames.Add((tag == "G" ? "Left" : "Right") + RigLeg[k]);
                }
            int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * 30f) + 1);
            var data = ScriptableObject.CreateInstance<PionSaut>();
            data.duration = clip.length;
            data.frames = frames;
            data.bones = names.ToArray();
            data.hipsPos = new Vector3[frames];
            data.bodyTurn = new Quaternion[frames];
            data.boneTurns = new Quaternion[frames * names.Count];
            // Référence : la première image (debout, jambes droites, comme nos jambes au repos). La pose de liaison du rig a
            // le tibia replié vers l'arrière : s'y référer tordrait nos jambes.
            clip.SampleAnimation(inst, 0f);
            Quaternion hipsStart = all["Hips"].rotation;
            data.hipsBind = all["Hips"].position;
            var start = rigNames.Select(r => all[r].rotation).ToArray();
            for (int f = 0; f < frames; f++)
            {
                clip.SampleAnimation(inst, Mathf.Min(clip.length, f / 30f));
                Transform hips = all["Hips"];
                data.bodyTurn[f] = hips.rotation * Quaternion.Inverse(hipsStart);
                data.hipsPos[f] = hips.position;
                for (int b = 0; b < names.Count; b++)
                    data.boneTurns[f * names.Count + b] = all[rigNames[b]].rotation * Quaternion.Inverse(start[b]);
            }
            var existing = AssetDatabase.LoadAssetAtPath<PionSaut>(JumpAsset);
            if (existing != null)
            {
                EditorUtility.CopySerialized(data, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(data);
            }
            else AssetDatabase.CreateAsset(data, JumpAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("Le Pion : saut échantillonné (" + frames + " images, " + clip.length.ToString("0.00") + " s).");
        }
        finally
        {
            Object.DestroyImmediate(inst);
        }
    }
}
