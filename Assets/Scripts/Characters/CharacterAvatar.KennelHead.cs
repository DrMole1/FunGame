using System.Collections.Generic;
using UnityEngine;

// V0.8.1 : joueur dans sa niche : les autres voient sa tête et son cou dépasser de l'ouverture, tournés là où il regarde.
// La tête et le cou sont tirés du maillage du personnage (triangles portés par l'os du cou, de la tête et de ses enfants), une
// fois par skin, avec la grosse tête du jeu.
// V0.8.2 (Note 01) : dans la pose de repos du modèle, plus dans celle du moment : une animation d'attente qui tournait la tête à cet
// instant la laissait de travers pour toute la partie (à peine tournée d'un côté, trop de l'autre). L'objet obtenu a son origine à la base du cou et regarde
// vers son +Z.
public partial class CharacterAvatar
{
    static readonly Dictionary<int, Mesh> kennelHeads = new Dictionary<int, Mesh>();

    public GameObject CreateKennelHead(Transform parent)
    {
        if (model == null) return null;
        var smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return null;
        if (!kennelHeads.TryGetValue(CharacterIndex, out Mesh mesh) || mesh == null)
        {
            mesh = BakeKennelHead(smr);
            if (mesh == null) return null;
            kennelHeads[CharacterIndex] = mesh;
        }
        var go = new GameObject("TeteNiche");
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = smr.sharedMaterials;
        return go;
    }

    Mesh BakeKennelHead(SkinnedMeshRenderer smr)
    {
        CacheBones();
        if (head == null) return null;
        Transform baseBone = neck != null ? neck : head;
        // La grosse tête du jeu (UpdateExtras), même si le personnage n'a jamais été affiché.
        head.localScale = Vector3.one * Mathf.Pow(HeadVolume, 1f / 3f);

        var keep = new HashSet<Transform>(head.GetComponentsInChildren<Transform>(true));
        if (neck != null) keep.Add(neck);
        Transform[] bones = smr.bones;
        var kept = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++) kept[i] = bones[i] != null && keep.Contains(bones[i]);

        Mesh src = smr.sharedMesh;
        BoneWeight[] w = src.boneWeights;
        if (w.Length != src.vertexCount) return null;
        float Share(int b, float weight) => b >= 0 && b < kept.Length && kept[b] ? weight : 0f;
        var inHead = new bool[w.Length];
        for (int i = 0; i < w.Length; i++)
            inHead[i] = Share(w[i].boneIndex0, w[i].weight0) + Share(w[i].boneIndex1, w[i].weight1)
                      + Share(w[i].boneIndex2, w[i].weight2) + Share(w[i].boneIndex3, w[i].weight3) >= 0.5f;
        // Os de la tête seule (sans le cou) : la grosse tête grandit autour de son os.
        var headBones = new HashSet<Transform>(head.GetComponentsInChildren<Transform>(true));
        var big = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++) big[i] = bones[i] != null && headBones.Contains(bones[i]);
        float BigShare(BoneWeight bw)
        {
            float s = 0f;
            if (bw.boneIndex0 >= 0 && bw.boneIndex0 < big.Length && big[bw.boneIndex0]) s += bw.weight0;
            if (bw.boneIndex1 >= 0 && bw.boneIndex1 < big.Length && big[bw.boneIndex1]) s += bw.weight1;
            if (bw.boneIndex2 >= 0 && bw.boneIndex2 < big.Length && big[bw.boneIndex2]) s += bw.weight2;
            if (bw.boneIndex3 >= 0 && bw.boneIndex3 < big.Length && big[bw.boneIndex3]) s += bw.weight3;
            return s;
        }

        // Position de chaque sommet d'après ses os (matrices de liaison) : exact quelle que soit l'échelle du modèle (Perso3 est
        // importé à 1/100 : le maillage cuit par BakeMesh n'y avait pas la bonne taille).
        Vector3[] v = src.vertices, n = src.normals;
        Vector2[] uv = src.uv;
        Matrix4x4[] bind = src.bindposes;
        Transform m = model.transform;
        int headIndex = System.Array.IndexOf(bones, head), baseIndex = System.Array.IndexOf(bones, baseBone);
        // Pose de repos : celle des matrices de liaison, rapportées au personnage par le repère du maillage (os de la tête et du cou
        // indispensables, sinon : la pose du moment, comme avant).
        bool rest = headIndex >= 0 && baseIndex >= 0 && bind.Length == bones.Length;
        Matrix4x4 restToWorld = smr.transform.localToWorldMatrix;
        float bigScale = Mathf.Pow(HeadVolume, 1f / 3f);
        Vector3 headRest = rest ? restToWorld.MultiplyPoint3x4(bind[headIndex].inverse.MultiplyPoint3x4(Vector3.zero)) : Vector3.zero;
        Vector3 basePos = rest ? restToWorld.MultiplyPoint3x4(bind[baseIndex].inverse.MultiplyPoint3x4(Vector3.zero)) : baseBone.position;
        var skin = new Matrix4x4[bones.Length];
        for (int b = 0; b < bones.Length; b++)
            skin[b] = rest ? restToWorld : bones[b] != null && b < bind.Length ? bones[b].localToWorldMatrix * bind[b] : Matrix4x4.zero;
        // Repère de la base du cou, regard vers +Z.
        Matrix4x4 toNeck = Matrix4x4.TRS(basePos, Quaternion.LookRotation(m.forward, m.up), Vector3.one).inverse;
        Vector3 Skin(int i, Vector3 p, bool point)
        {
            BoneWeight bw = w[i];
            if (rest)
            {
                if (!point) return toNeck.MultiplyVector(restToWorld.MultiplyVector(p)).normalized;
                Vector3 q = restToWorld.MultiplyPoint3x4(p);
                q = Vector3.LerpUnclamped(q, headRest + (q - headRest) * bigScale, BigShare(bw));
                return toNeck.MultiplyPoint3x4(q);
            }
            Vector3 r = Vector3.zero;
            void Mix(int b, float weight)
            {
                if (weight <= 0f || b < 0 || b >= skin.Length) return;
                r += (point ? skin[b].MultiplyPoint3x4(p) : skin[b].MultiplyVector(p)) * weight;
            }
            Mix(bw.boneIndex0, bw.weight0); Mix(bw.boneIndex1, bw.weight1); Mix(bw.boneIndex2, bw.weight2); Mix(bw.boneIndex3, bw.weight3);
            return point ? toNeck.MultiplyPoint3x4(r) : toNeck.MultiplyVector(r).normalized;
        }

        var map = new Dictionary<int, int>();
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        int Add(int i)
        {
            if (map.TryGetValue(i, out int j)) return j;
            j = verts.Count;
            map[i] = j;
            verts.Add(Skin(i, v[i], true));
            norms.Add(i < n.Length ? Skin(i, n[i], false) : Vector3.up);
            uvs.Add(i < uv.Length ? uv[i] : Vector2.zero);
            return j;
        }
        for (int sub = 0; sub < src.subMeshCount; sub++)
        {
            int[] t = src.GetTriangles(sub);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                if (!inHead[t[i]] || !inHead[t[i + 1]] || !inHead[t[i + 2]]) continue;
                tris.Add(Add(t[i]));
                tris.Add(Add(t[i + 1]));
                tris.Add(Add(t[i + 2]));
            }
        }
        if (tris.Count < 30) return null;
        var mesh = new Mesh { name = "TeteNiche_" + CharacterIndex };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
