using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// La Tour (modèle hybride : corps de la nouvelle Tour, tête de l'ancienne) : la tête est une coque ouverte en bas, et seules
// ses faces extérieures se dessinaient ; par les jours entre la tête et le col de l'armure (sous le menton, le long de la
// mâchoire), on voyait le fond à travers. Ce correctif donne à la tête des faces intérieures (copie retournée de ses
// triangles, normales inversées) et bouche ses petits trous. Les sommets ajoutés reprennent la texture et les poids d'os
// d'origine : ils suivent la tête dans toutes les animations. Le grand bord ouvert du bas de la tête n'est pas fermé
// (le prolonger faisait dépasser des plaques le long de la mâchoire).
public static class TourNeckFix
{
    const string MeshPath = "Assets/Models/TourHybride/TourHybride_Mesh.asset";
    const int HeadSubMesh = 1;
    const string Done = "_CouFerme";

    [MenuItem("FunGame/Tour : refermer le cou")]
    public static void Run()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (mesh == null) { Debug.LogError("Tour : maillage introuvable (" + MeshPath + ")."); return; }
        if (mesh.name.EndsWith(Done)) { Debug.Log("Tour : le cou est déjà refermé."); return; }
        int added = Apply(mesh);
        mesh.name += Done;
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
        Debug.Log("Tour : cou refermé (" + added + " triangles ajoutés).");
    }

    // Modifie 'mesh' sur place ; retourne le nombre de triangles ajoutés.
    public static int Apply(Mesh mesh)
    {
        var v = new List<Vector3>(mesh.vertices);
        var n = new List<Vector3>(mesh.normals);
        var tg = new List<Vector4>(mesh.tangents);
        var uv = new List<Vector2>(mesh.uv);
        var bw = new List<BoneWeight>(mesh.boneWeights);
        var col = new List<Color>(mesh.colors);
        int vertexCount = v.Count;
        int[] head = mesh.GetTriangles(HeadSubMesh);
        var tris = new List<int>(head);

        int Duplicate(int from, Vector3 pos)
        {
            v.Add(pos);
            if (n.Count > 0) n.Add(n[from]);
            if (tg.Count > 0) tg.Add(tg[from]);
            if (uv.Count > 0) uv.Add(uv[from]);
            if (bw.Count > 0) bw.Add(bw[from]);
            if (col.Count > 0) col.Add(col[from]);
            return v.Count - 1;
        }

        // Sommets soudés par position (les coutures d'UV dédoublent les sommets).
        var weld = new Dictionary<Vector3Int, int>();
        var id = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 10000f);
            if (!weld.TryGetValue(k, out int r)) { r = i; weld[k] = r; }
            id[i] = r;
        }

        // Arêtes de bord (une seule face), orientées comme dans leur triangle, puis leurs boucles.
        var count = new Dictionary<long, int>();
        var dir = new Dictionary<long, (int a, int b, int ua, int ub)>();
        for (int i = 0; i < head.Length; i += 3)
            for (int e = 0; e < 3; e++)
            {
                int ta = head[i + e], tb = head[i + (e + 1) % 3];
                int a = id[ta], b = id[tb];
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                count.TryGetValue(key, out int c);
                count[key] = c + 1;
                dir[key] = (a, b, ta, tb);
            }
        var next = new Dictionary<int, (int b, int ua, int ub)>();
        foreach (var kv in count)
            if (kv.Value == 1) { var d = dir[kv.Key]; next[d.a] = (d.b, d.ua, d.ub); }
        var loops = new List<List<(int a, int b, int ua, int ub)>>();
        var seen = new HashSet<int>();
        foreach (int start in next.Keys)
        {
            if (seen.Contains(start)) continue;
            var loop = new List<(int, int, int, int)>();
            int cur = start;
            while (seen.Add(cur) && next.TryGetValue(cur, out var nx))
            {
                loop.Add((cur, nx.b, nx.ua, nx.ub));
                cur = nx.b;
            }
            if (loop.Count >= 3) loops.Add(loop);
        }
        loops.Sort((x, y) => y.Count.CompareTo(x.Count));

        // Petits trous (toutes les boucles sauf le grand bord du bas) : bouchés en éventail depuis leur centre.
        for (int li = 1; li < loops.Count; li++)
        {
            var loop = loops[li];
            Vector3 c = Vector3.zero;
            foreach (var e in loop) c += v[e.ua];
            c /= loop.Count;
            int center = Duplicate(loop[0].ua, c);
            foreach (var e in loop) tris.AddRange(new[] { e.ub, e.ua, center });
        }

        // Faces intérieures : copie retournée de la tête (bouchages compris), normales inversées.
        var flipped = new Dictionary<int, int>();
        int Flip(int i)
        {
            if (flipped.TryGetValue(i, out int k)) return k;
            k = Duplicate(i, v[i]);
            if (n.Count > 0) n[k] = -n[i];
            if (tg.Count > 0) { var t = tg[i]; tg[k] = new Vector4(-t.x, -t.y, -t.z, t.w); }
            flipped[i] = k;
            return k;
        }
        int outer = tris.Count;
        for (int i = 0; i < outer; i += 3) tris.AddRange(new[] { Flip(tris[i]), Flip(tris[i + 2]), Flip(tris[i + 1]) });

        var subs = new List<int[]>();
        for (int s = 0; s < mesh.subMeshCount; s++) subs.Add(s == HeadSubMesh ? tris.ToArray() : mesh.GetTriangles(s));
        var bindposes = mesh.bindposes;
        if (v.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        if (n.Count > 0) mesh.SetNormals(n);
        if (tg.Count > 0) mesh.SetTangents(tg);
        if (uv.Count > 0) mesh.SetUVs(0, uv);
        if (col.Count > 0) mesh.SetColors(col);
        if (bw.Count > 0) mesh.boneWeights = bw.ToArray();
        mesh.bindposes = bindposes;
        for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
        mesh.RecalculateBounds();
        return (tris.Count - head.Length) / 3;
    }
}
