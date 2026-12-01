using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Le Roi (V0.7.28, 19 Note 01) : à partir du modèle Meshy riggé Assets/Models/Roi/Roi_Nouveau.fbx, construit Roi.prefab
// (et son maillage Roi_Mesh.asset) :
//  - yeux : le rouge des orbites est repeint en noir dans la texture ; repères "OeilG" / "OeilD" sous l'os de la tête ;
//  - mains : deux os de doigts par main ("Doigts<G|D>_a/_b", repliés en jeu) et repères "PaumeG" / "PaumeD" où se
//    referme le poing (l'épée se tient dans la droite, son axe suit le +Y du repère) ;
//  - lambeaux du drap noir : chaînes d'os ajoutées (jupe autour des hanches, bandes qui pendent des bras), sur lesquelles
//    les poids du maillage glissent progressivement ; le jeu les anime par la physique (RoiCloth).
public static class RoiSetup
{
    const string Dir = "Assets/Models/Roi/";
    const string Source = Dir + "Roi_Nouveau.fbx";

    // Main (mesurée sur le modèle, depuis le poignet le long de l'avant-bras) : paume de 2 à 9 cm, doigts au-delà ; jointures
    // à 9 cm, phalanges du milieu à 15,5 cm. Centre de la poignée de l'épée : 9,5 cm du poignet, 4,5 cm sous la paume.
    const float PalmStart = 0.02f, KnuckleA = 0.09f, KnuckleB = 0.155f, GripAlong = 0.095f, GripBelow = 0.045f;

    // Appelé par EntitySetup.SetupRoi, une fois le modèle importé et son matériau créé.
    public static GameObject Build()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (source == null) return null;
        var root = (GameObject)Object.Instantiate(source);
        root.name = "Roi";
        try
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
            Mesh mesh = Object.Instantiate(smr.sharedMesh);
            mesh.name = "Roi_Mesh";
            Vector3[] v = mesh.vertices;
            int[] tris = mesh.triangles;
            var bones = smr.bones.ToList();
            var bindposes = mesh.bindposes.ToList();
            var weights = mesh.boneWeights.Select(ToList).ToArray();
            int Bone(string n) => bones.FindIndex(b => b.name == n);
            Vector3 BindPos(int i) => bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero);
            Transform meshSpace = smr.transform;
            Vector3 ToWorld(Vector3 p) => meshSpace.TransformPoint(p);

            // ---------- Yeux ----------
            int head = Bone("Head");
            var eyes = PaintEyes(smr.sharedMaterial, mesh, v, tris);
            if (eyes.HasValue && head >= 0)
            {
                Marker(bones[head], "OeilG", ToWorld(eyes.Value.left), Quaternion.identity);
                Marker(bones[head], "OeilD", ToWorld(eyes.Value.right), Quaternion.identity);
            }
            else Debug.LogWarning("Le Roi : yeux introuvables dans la texture.");

            // ---------- Paumes ----------
            foreach (string side in new[] { "Left", "Right" })
            {
                int hi = Bone(side + "Hand"), fi = Bone(side + "ForeArm");
                if (hi < 0 || fi < 0) continue;
                Vector3 h = BindPos(hi);
                Vector3 axis = (h - BindPos(fi)).normalized;
                float Along(int i) => Vector3.Dot(v[i] - h, axis);
                var palm = Enumerable.Range(0, v.Length).Where(i => Weight(weights[i], hi) > 0.6f)
                    .Where(i => { float a = Along(i); return a > PalmStart && a < KnuckleA; }).ToArray();
                Vector3 center = palm.Length > 0 ? Centroid(v, palm) : h + axis * 0.06f;
                // Doigts : deux os (phalanges), que le jeu replie vers la paume (poing serré sur l'épée à droite).
                string tag = side == "Left" ? "G" : "D";
                Vector3 ka = h + axis * KnuckleA, kb = h + axis * KnuckleB;
                ka.y = kb.y = center.y;
                ka.z = kb.z = center.z;
                Transform fa = AddBone(meshSpace, bones[hi], bindposes[hi].inverse, "Doigts" + tag + "_a", ka, axis, Vector3.up, bones, bindposes);
                int ia = bones.Count - 1;
                AddBone(meshSpace, fa, bindposes[ia].inverse, "Doigts" + tag + "_b", kb, axis, Vector3.up, bones, bindposes);
                int ib = bones.Count - 1;
                for (int i = 0; i < v.Length; i++)
                {
                    float wh = Weight(weights[i], hi);
                    if (wh <= 0f || (v[i] - h).magnitude > 0.35f) continue;
                    float a = Along(i);
                    float toA = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(KnuckleA - 0.02f, KnuckleA + 0.01f, a));
                    float toB = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(KnuckleB - 0.015f, KnuckleB + 0.015f, a));
                    if (toA <= 0f) continue;
                    Reassign(weights[i], hi, (hi, 1f - toA), (ia, toA * (1f - toB)), (ib, toA * toB));
                }
                // Poignée : sous la paume (paume vers le bas en T-pose), là où les doigts repliés se referment. La lame
                // part vers l'avant (pouce), un peu inclinée dans le sens de l'avant-bras (bras tombant : légèrement vers le bas).
                Vector3 p = h + axis * GripAlong + Vector3.down * GripBelow;
                p.z = center.z;
                Vector3 blade = (Vector3.forward * 0.9f + axis * 0.43f).normalized;
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(axis, blade).normalized, blade);
                Marker(bones[hi], "Paume" + tag, ToWorld(p), meshSpace.rotation * rot);
            }

            // ---------- Lambeaux ----------
            int added = BuildSkirt(root.transform, meshSpace, v, weights, bones, bindposes, Bone);
            added += BuildArmStrips(root.transform, meshSpace, v, tris, weights, bones, bindposes, Bone);

            mesh.bindposes = bindposes.ToArray();
            mesh.boneWeights = weights.Select(ToBoneWeight).ToArray();
            MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
            const string meshPath = Dir + "Roi_Mesh.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = "Roi_Mesh";
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            smr.bones = bones.ToArray();
            smr.sharedMesh = mesh;
            smr.updateWhenOffscreen = false;
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Dir + "Roi.prefab");
            AssetDatabase.ImportAsset(Dir + "Roi.prefab", ImportAssetOptions.ForceUpdate);
            Debug.Log("Le Roi : " + added + " os de lambeaux ajoutés.");
            return AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Roi.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void Marker(Transform parent, string name, Vector3 world, Quaternion rotation)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(world, rotation);
    }

    // ================= Yeux =================

    // Le rouge des orbites (texels nettement rouges des triangles du visage) est repeint en noir : yeux noirs et obscurs.
    // Retourne le centre de chaque œil (espace du maillage), d'après les texels rouges trouvés.
    static (Vector3 left, Vector3 right)? PaintEyes(Material mat, Mesh mesh, Vector3[] v, int[] tris)
    {
        var texture = mat != null ? mat.mainTexture as Texture2D : null;
        if (texture == null) return null;
        string path = AssetDatabase.GetAssetPath(texture);
        var tex = new Texture2D(2, 2);
        tex.LoadImage(File.ReadAllBytes(path));
        int w = tex.width, hgt = tex.height;
        Color32[] px = tex.GetPixels32();
        Vector2[] uv = mesh.uv;
        float top = v.Max(p => p.y);
        Vector3 sumL = Vector3.zero, sumR = Vector3.zero;
        int nL = 0, nR = 0, painted = 0;
        var done = new HashSet<int>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            Vector3 center = (v[a] + v[b] + v[c]) / 3f;
            // Visage : sous la couronne, au-dessus de la mâchoire, face avant, près de l'axe.
            if (center.y < top - 0.55f || center.y > top - 0.2f || Mathf.Abs(center.x) > 0.16f || center.z < 0.15f) continue;
            Vector2 pa = new Vector2(uv[a].x * w, uv[a].y * hgt), pb = new Vector2(uv[b].x * w, uv[b].y * hgt), pc = new Vector2(uv[c].x * w, uv[c].y * hgt);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, pb.x, pc.x)) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(pa.x, pb.x, pc.x)) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, pb.y, pc.y)) - 1), y1 = Mathf.Min(hgt - 1, Mathf.CeilToInt(Mathf.Max(pa.y, pb.y, pc.y)) + 1);
            if ((x1 - x0) * (y1 - y0) > 40000) continue;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector3 bc = Barycentric(new Vector2(x + 0.5f, y + 0.5f), pa, pb, pc);
                    if (bc.x < -0.02f || bc.y < -0.02f || bc.z < -0.02f) continue;
                    int k = y * w + x;
                    Color32 col = px[k];
                    // Rouge : le rouge domine nettement le vert et le bleu.
                    float r = col.r / 255f, g = col.g / 255f, bl = col.b / 255f;
                    float redness = r - Mathf.Max(g, bl);
                    if (redness < 0.08f || r < 0.15f) continue;
                    Vector3 p = v[a] * bc.x + v[b] * bc.y + v[c] * bc.z;
                    if (p.x < 0f) { sumL += p; nL++; } else { sumR += p; nR++; }
                    if (!done.Add(k)) continue;
                    // Fond d'orbite noir, un peu plus clair en bordure (là où le rouge était faible).
                    float k01 = Mathf.InverseLerp(0.08f, 0.35f, redness);
                    float dark = Mathf.Lerp(Mathf.Min(g, bl) * 0.6f, 0.02f, k01);
                    px[k] = new Color(dark, dark * 0.95f, dark * 0.95f, 1f);
                    painted++;
                }
        }
        if (painted > 0)
        {
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, path.EndsWith(".png") ? tex.EncodeToPNG() : tex.EncodeToJPG(95));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            Debug.Log("Le Roi : " + painted + " texels rouges des yeux repeints en noir.");
        }
        Object.DestroyImmediate(tex);
        if (nL == 0 || nR == 0)
        {
            // Texture déjà repeinte : on garde les repères existants du prefab.
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Roi.prefab");
            var ol = old != null ? old.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "OeilG") : null;
            var or = old != null ? old.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "OeilD") : null;
            if (ol == null || or == null) return null;
            var smr = old.GetComponentInChildren<SkinnedMeshRenderer>();
            return (smr.transform.InverseTransformPoint(ol.position), smr.transform.InverseTransformPoint(or.position));
        }
        return (sumL / nL, sumR / nR);
    }

    static Vector3 Barycentric(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 v0 = b - a, v1 = c - a, v2 = p - a;
        float d = v0.x * v1.y - v1.x * v0.y;
        if (Mathf.Abs(d) < 1e-8f) return new Vector3(-1f, -1f, -1f);
        float bb = (v2.x * v1.y - v1.x * v2.y) / d;
        float cc = (v0.x * v2.y - v2.x * v0.y) / d;
        return new Vector3(1f - bb - cc, bb, cc);
    }

    // ================= Jupe en lambeaux =================
    // Secteurs autour des hanches, chacun une chaîne de 3 os (enfants de Hips) qui descend jusqu'au sol. Les sommets du
    // drap (loin des os des jambes) passent progressivement de leurs os d'origine à la chaîne, d'autant plus qu'ils
    // pendent bas ; entre deux secteurs et entre deux os, les poids sont partagés.
    public const int SkirtSectors = 10;
    static readonly float[] SkirtLevels = { 1.30f, 0.92f, 0.52f, 0.0f };

    static int BuildSkirt(Transform root, Transform meshSpace, Vector3[] v, List<Influence>[] weights, List<Transform> bones,
        List<Matrix4x4> bindposes, System.Func<string, int> Bone)
    {
        int hips = Bone("Hips");
        if (hips < 0) return 0;
        Matrix4x4 hipsMesh = bindposes[hips].inverse;
        Vector3 hc = hipsMesh.MultiplyPoint3x4(Vector3.zero);
        float scale = Mathf.Max(0.01f, hc.y / 1.465f); // niveaux donnés pour un Roi de 2,66 m (hanches à 1,465 m)
        float[] levels = SkirtLevels.Select(l => l * scale).ToArray();
        var legs = new List<(Vector3 a, Vector3 b, float r)>();
        foreach (string side in new[] { "Left", "Right" })
        {
            int up = Bone(side + "UpLeg"), knee = Bone(side + "Leg"), foot = Bone(side + "Foot"), toe = Bone(side + "ToeBase");
            if (up < 0 || knee < 0 || foot < 0) continue;
            Vector3 P(int i) => bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero);
            legs.Add((P(up), P(knee), 0.1f * scale));
            legs.Add((P(knee), P(foot), 0.085f * scale));
            if (toe >= 0) legs.Add((P(foot), P(toe), 0.09f * scale));
        }
        float LegDistance(Vector3 p) => legs.Count == 0 ? 1f : legs.Min(s => SegmentDistance(p, s.a, s.b) - s.r);

        // Drap : sous la ceinture, à l'écart des jambes, pas trop loin du corps ; pas les bandes des bras (liées aux bras).
        var arms = new[] { "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand" }
            .Select(Bone).Where(i => i >= 0).ToArray();
        var feet = new[] { "LeftFoot", "LeftToeBase", "RightFoot", "RightToeBase" }.Select(Bone).Where(i => i >= 0).ToArray();
        var cloth = new List<int>();
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].y > levels[0] + 0.05f * scale) continue;
            Vector2 flat = new Vector2(v[i].x - hc.x, v[i].z - hc.z);
            if (flat.magnitude > 0.95f * scale) continue;
            if (weights[i].Where(w => arms.Contains(w.bone)).Sum(w => w.weight) > 0.3f) continue;
            if (weights[i].Where(w => feet.Contains(w.bone)).Sum(w => w.weight) > 0.15f) continue;
            if (LegDistance(v[i]) < 0.015f * scale) continue;
            cloth.Add(i);
        }

        // Rayon du drap par secteur et par niveau (médiane), pour placer les os sur le tissu.
        float SectorAngle(int s) => s * 360f / SkirtSectors;
        float AngleOf(Vector3 p) => Mathf.Repeat(Mathf.Atan2(p.x - hc.x, p.z - hc.z) * Mathf.Rad2Deg, 360f);
        var radius = new float[SkirtSectors, levels.Length];
        for (int s = 0; s < SkirtSectors; s++)
            for (int l = 0; l < levels.Length; l++)
            {
                var near = cloth.Where(i => Mathf.Abs(Mathf.DeltaAngle(AngleOf(v[i]), SectorAngle(s))) < 18f && Mathf.Abs(v[i].y - levels[l]) < 0.12f * scale)
                    .Select(i => new Vector2(v[i].x - hc.x, v[i].z - hc.z).magnitude).OrderBy(r => r).ToArray();
                radius[s, l] = near.Length > 0 ? near[near.Length / 2] : 0.22f * scale;
            }

        int added = 0;
        var chain = new int[SkirtSectors, levels.Length - 1];
        for (int s = 0; s < SkirtSectors; s++)
        {
            Vector3 dir = Quaternion.Euler(0f, SectorAngle(s), 0f) * Vector3.forward;
            Vector3 Joint(int l) => new Vector3(hc.x, levels[l], hc.z) + dir * radius[s, l];
            Transform parent = bones[hips];
            Matrix4x4 parentMesh = hipsMesh;
            for (int l = 0; l < levels.Length - 1; l++)
            {
                Vector3 a = Joint(l), b = Joint(l + 1);
                parent = AddBone(meshSpace, parent, parentMesh, "Drap_" + s + "_" + l, a, b - a, dir, bones, bindposes);
                parentMesh = bindposes[bindposes.Count - 1].inverse;
                chain[s, l] = bones.Count - 1;
                added++;
            }
            // Bout de la chaîne (sans poids) : donne sa longueur au dernier os.
            var tip = new GameObject("Drap_" + s + "_bout").transform;
            tip.SetParent(parent, false);
            tip.position = meshSpace.TransformPoint(Joint(levels.Length - 1));
        }

        foreach (int i in cloth)
        {
            float y = v[i].y;
            // Part de la physique : nulle à la ceinture, complète 30 cm plus bas.
            float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(levels[0], levels[0] - 0.3f * scale, y));
            // Près des jambes, le drap suit davantage la jambe.
            share *= Mathf.SmoothStep(0.35f, 1f, Mathf.InverseLerp(0.015f * scale, 0.09f * scale, LegDistance(v[i])));
            if (share <= 0.001f) continue;
            float angle = AngleOf(v[i]) / (360f / SkirtSectors);
            int s0 = Mathf.FloorToInt(angle) % SkirtSectors, s1 = (s0 + 1) % SkirtSectors;
            float ts = angle - Mathf.Floor(angle);
            // Niveau : os du segment où se trouve le sommet, mélangé avec le précédent près de l'articulation.
            int seg = 0;
            while (seg < levels.Length - 2 && y < levels[seg + 1]) seg++;
            float u = Mathf.InverseLerp(levels[seg], levels[seg + 1], y);
            int prev = Mathf.Max(0, seg - 1);
            float prevShare = seg > 0 ? Mathf.Clamp01(0.5f - u * 2f) : 0f;
            var parts = new List<(int, float)>
            {
                (chain[s0, seg], (1f - ts) * (1f - prevShare)), (chain[s1, seg], ts * (1f - prevShare)),
                (chain[s0, prev], (1f - ts) * prevShare), (chain[s1, prev], ts * prevShare),
            };
            Blend(weights[i], share, parts);
        }
        return added;
    }

    // ================= Bandes qui pendent des bras =================
    // En T-pose, les bandes du drap pendent sous les bras : chaque îlot de sommets bien en dessous de l'os du bras devient
    // une chaîne de 2 os, enfant de l'os du bras auquel la bande est attachée.
    static int BuildArmStrips(Transform root, Transform meshSpace, Vector3[] v, int[] tris, List<Influence>[] weights,
        List<Transform> bones, List<Matrix4x4> bindposes, System.Func<string, int> Bone)
    {
        int added = 0;
        var armBones = new[] { "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand" }
            .Select(Bone).Where(i => i >= 0).ToArray();
        if (armBones.Length == 0) return 0;
        float armY = armBones.Average(i => bindposes[i].inverse.MultiplyPoint3x4(Vector3.zero).y);
        float shoulderX = Mathf.Abs(bindposes[Bone("LeftArm")].inverse.MultiplyPoint3x4(Vector3.zero).x);

        float ArmShare(int i) => weights[i].Where(w => armBones.Contains(w.bone)).Sum(w => w.weight);
        var hanging = new bool[v.Length];
        for (int i = 0; i < v.Length; i++)
            hanging[i] = Mathf.Abs(v[i].x) > shoulderX * 0.8f && v[i].y < armY - 0.07f && v[i].y > armY - 1.2f && ArmShare(i) > 0.5f;

        var weld = new Dictionary<Vector3Int, int>();
        var rep = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 2000f);
            if (!weld.TryGetValue(k, out int r)) weld[k] = r = i;
            rep[i] = r;
        }
        var parent = Enumerable.Range(0, v.Length).ToArray();
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        for (int t = 0; t < tris.Length; t += 3)
            for (int e = 0; e < 3; e++)
            {
                int a = tris[t + e], b = tris[t + (e + 1) % 3];
                if (hanging[a] && hanging[b]) parent[Find(rep[a])] = Find(rep[b]);
            }
        var groups = Enumerable.Range(0, v.Length).Where(i => hanging[i]).GroupBy(i => Find(rep[i]))
            .Where(g => g.Count() >= 150).Select(g => g.ToArray()).OrderBy(g => g.Average(i => v[i].x)).ToList();

        int n = 0;
        foreach (var g in groups)
        {
            float topY = g.Max(i => v[i].y), lowY = g.Min(i => v[i].y);
            if (topY - lowY < 0.2f) continue;
            // Attache : l'os du bras le plus présent en haut de la bande.
            var upper = g.Where(i => v[i].y > topY - 0.06f).ToArray();
            int attach = upper.SelectMany(i => weights[i]).Where(w => armBones.Contains(w.bone))
                .GroupBy(w => w.bone).OrderByDescending(x => x.Sum(w => w.weight)).First().Key;
            Vector3 a = Centroid(v, upper);
            var lowest = g.Where(i => v[i].y < lowY + 0.05f).ToArray();
            Vector3 c = Centroid(v, lowest);
            var mid = g.Where(i => Mathf.Abs(v[i].y - Mathf.Lerp(topY, lowY, 0.45f)) < 0.04f).ToArray();
            Vector3 b = mid.Length > 0 ? Centroid(v, mid) : Vector3.Lerp(a, c, 0.45f);
            Vector3 outward = new Vector3(Mathf.Sign(a.x), 0f, 0f);
            Transform b0 = AddBone(meshSpace, bones[attach], bindposes[attach].inverse, "Bande_" + n + "_0", a, b - a, outward, bones, bindposes);
            int i0 = bones.Count - 1;
            Transform b1 = AddBone(meshSpace, b0, bindposes[i0].inverse, "Bande_" + n + "_1", b, c - b, outward, bones, bindposes);
            int i1 = bones.Count - 1;
            var tip = new GameObject("Bande_" + n + "_bout").transform;
            tip.SetParent(b1, false);
            tip.position = meshSpace.TransformPoint(c);
            float len = (a.y - c.y);
            foreach (int i in g)
            {
                float depth = (a.y - v[i].y) / Mathf.Max(0.01f, len);
                float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, depth));
                float lower = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.6f, depth));
                Blend(weights[i], share, new List<(int, float)> { (i0, 1f - lower), (i1, lower) });
            }
            n++;
            added += 2;
        }
        return added;
    }

    // ================= Outils =================

    static Transform AddBone(Transform meshSpace, Transform parent, Matrix4x4 parentMesh, string name, Vector3 pos, Vector3 dir, Vector3 up,
        List<Transform> bones, List<Matrix4x4> bindposes)
    {
        Matrix4x4 boneMesh = Matrix4x4.TRS(pos, Quaternion.LookRotation(dir, up), Vector3.one);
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

    static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector3.Distance(p, a + ab * t);
    }

    static Vector3 Centroid(Vector3[] v, int[] ids)
    {
        Vector3 sum = Vector3.zero;
        foreach (int i in ids) sum += v[i];
        return sum / ids.Length;
    }

    struct Influence { public int bone; public float weight; }

    static float Weight(List<Influence> list, int bone) => list.Where(w => w.bone == bone).Sum(w => w.weight);

    static List<Influence> ToList(BoneWeight w)
    {
        var list = new List<Influence>();
        if (w.weight0 > 0f) list.Add(new Influence { bone = w.boneIndex0, weight = w.weight0 });
        if (w.weight1 > 0f) list.Add(new Influence { bone = w.boneIndex1, weight = w.weight1 });
        if (w.weight2 > 0f) list.Add(new Influence { bone = w.boneIndex2, weight = w.weight2 });
        if (w.weight3 > 0f) list.Add(new Influence { bone = w.boneIndex3, weight = w.weight3 });
        return list;
    }

    // Le poids de l'os 'from' est partagé entre les os donnés (parts de somme 1) ; les autres influences restent.
    static void Reassign(List<Influence> list, int from, params (int bone, float share)[] parts)
    {
        float wh = Weight(list, from);
        if (wh <= 0f) return;
        list.RemoveAll(w => w.bone == from);
        foreach (var p in parts)
        {
            if (p.share <= 0f) continue;
            int k = list.FindIndex(w => w.bone == p.bone);
            if (k >= 0) list[k] = new Influence { bone = p.bone, weight = list[k].weight + wh * p.share };
            else list.Add(new Influence { bone = p.bone, weight = wh * p.share });
        }
    }

    // Les poids d'origine sont réduits de 'share', et cette part est distribuée entre les os donnés.
    static void Blend(List<Influence> list, float share, List<(int bone, float part)> parts)
    {
        float total = parts.Sum(p => p.part);
        if (total <= 0f) return;
        for (int k = 0; k < list.Count; k++) list[k] = new Influence { bone = list[k].bone, weight = list[k].weight * (1f - share) };
        foreach (var p in parts)
        {
            if (p.part <= 0f) continue;
            float w = share * p.part / total;
            int k = list.FindIndex(x => x.bone == p.bone);
            if (k >= 0) list[k] = new Influence { bone = p.bone, weight = list[k].weight + w };
            else list.Add(new Influence { bone = p.bone, weight = w });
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
