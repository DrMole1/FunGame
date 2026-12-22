using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Traits de craie grise animés (shader FunGame/ChalkLine) dans les angles de l'Échiquier : entre deux murs, entre un mur et le sol,
// entre un mur et le plafond. Jamais dans une structure, un ravin ou un Hub. Ils flottent à quelques centimètres des deux parois.
// Les angles sont trouvés dans les maillages du bâti : deux faces qui se coupent et se font face (angle rentrant). Purement visuel,
// sans tirage au hasard de la zone : rien d'autre ne change. Coupé par GameRules.ChalkLines.
public static partial class WorldBuilder
{
    // Distance du trait à chacune des deux parois.
    const float ChalkGap = 0.06f;
    // Une face qui avance de moins que cela depuis l'angle (contremarche, rebord) n'est ni un mur, ni un sol.
    const float ChalkMinFace = 0.35f;
    // Au-dessus d'une entrée vers un ravin ou une structure, il ne reste parfois que 20 cm de mur sous le plafond : le trait continue.
    const float ChalkEntryMinFace = 0.1f;
    const float ChalkMinLength = 0.5f, ChalkSample = 0.5f, ChalkOvershoot = 0.08f, ChalkChunk = 10f;
    // Tranche d'un mur qui s'arrête dans le vide (ou côté d'une porte) : face étroite (30 cm) et haute, au sol et au plafond. Un angle
    // aussi court n'est dessiné que là : pas au bord de chaque marche d'un escalier.
    const float ChalkEndMinWidth = 0.2f, ChalkEndMinHeight = 1.2f;
    // V0.9.2 : la tranche d'un mur est faite de deux moitiés (WorldBuilder.PostBox : chacune avec le mur qu'elle prolonge) ; chaque
    // moitié (15 cm) compte comme une tranche, et leurs morceaux de trait, réunis, doivent encore faire ChalkEndMinWidth.
    const float ChalkEndMinPiece = 0.12f;
    // Un point d'éclairage tous les mètres le long d'un trait (ChalkLight).
    const float ChalkLightStep = 1f;
    // Deux faces presque dans le prolongement l'une de l'autre (facettes d'une arche) ne forment pas un angle.
    const float ChalkFlat = 0.85f, ChalkPad = 0.05f;

    struct ChalkFace
    {
        public Vector3 a, b, c, normal, min, max;
        public float d;
        public bool entry;   // bande de mur au-dessus d'une entrée vers un ravin ou une structure (IsEntryHeader)
    }

    struct ChalkSegment
    {
        public Vector3 from, dir;   // début du trait (déjà écarté des parois) et direction
        public float length, seed;
        public float ring, angle;   // arc de cercle (colonne) : rayon et angle de départ, 'from' au centre ; 0 : trait droit
        public float reveal;        // V0.9.2 : seuil d'apparition (carreaux du damier, WorldBuilder.ChalkTiles) ; 0 : toujours visible

        public Vector3 At(float t) => ring > 0f ? from + Around(t) * ring : from + dir * t;
        public Vector3 Along(float t) => ring > 0f ? Vector3.Cross(Vector3.down, Around(t)) : dir;

        Vector3 Around(float t)
        {
            float a = angle + t / ring;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
    }

    class ChalkCrease
    {
        public Vector3 point, dir, n1, n2;
        public bool wallEnd;   // passe au pied ou en haut de la tranche d'un mur
        public readonly List<Vector2> spans = new List<Vector2>();
    }

    static bool ChalkSource(string name) =>
        name.Length > 2 && name[0] == 'Z' && (name.Contains("_Bloc_") || name.Contains("_Murs_") || name.Contains("_Briques_"))
        || name == "Architecture" || name.StartsWith("Biseau_");

    // À appeler une fois le bâti de l'Échiquier posé, avant le décor (ses collisions cacheraient des angles).
    static IEnumerator FindChalkLines(Maze m, Transform root, ZoneRefs previous, ChalkWork work)
    {
        // Positions relatives au coin de la zone : même précision dans toutes les zones.
        Vector3 origin = m.origin;
        var faces = new List<ChalkFace>();
        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        void Collect(MeshFilter mf)
        {
            if (mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                Matrix4x4 matrix = mf.transform.localToWorldMatrix;
                mf.sharedMesh.GetVertices(vertices);
                mf.sharedMesh.GetTriangles(triangles, 0);
                for (int k = 0; k < vertices.Count; k++) vertices[k] = matrix.MultiplyPoint3x4(vertices[k]) - origin;
                for (int k = 0; k + 2 < triangles.Count; k += 3)
                {
                    var f = new ChalkFace { a = vertices[triangles[k]], b = vertices[triangles[k + 1]], c = vertices[triangles[k + 2]] };
                    // (z < -0,5 : mur de la zone précédente, loin de celle-ci)
                    if (!PrepareFace(ref f) || f.max.z < -0.5f) continue;
                    f.entry = IsEntryHeader(m, f);
                    faces.Add(f);
                }
            }
        }
        // Très peu de travail par étape : la génération n'a que quelques millisecondes par image.
        int read = 0;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!ChalkSource(mf.name)) continue;
            Collect(mf);
            if (++read % 4 == 0) yield return null;
        }
        // Le mur sud est celui de la zone précédente (son mur nord).
        if (previous != null && previous.root != null)
        {
            var south = previous.root.transform;
            foreach (Transform child in south)
            {
                if (!ChalkSource(child.name)) continue;
                var r = child.GetComponent<MeshRenderer>();
                if (r == null || r.bounds.max.z <= origin.z - 0.01f) continue;
                Collect(child.GetComponent<MeshFilter>());
                if (++read % 4 == 0) yield return null;
            }
            yield return null;
        }

        // Faces rangées par blocs de 5 m ; chaque paire n'est examinée que dans un seul bloc.
        var blocks = new Dictionary<Vector3Int, List<int>>();
        for (int k = 0; k < faces.Count; k++)
        {
            if (k % 400 == 399) yield return null;
            Vector3Int lo = ChalkBlock(faces[k].min - Vector3.one * ChalkPad), hi = ChalkBlock(faces[k].max + Vector3.one * ChalkPad);
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    for (int z = lo.z; z <= hi.z; z++)
                    {
                        var key = new Vector3Int(x, y, z);
                        if (!blocks.TryGetValue(key, out var list)) blocks[key] = list = new List<int>();
                        list.Add(k);
                    }
        }

        var all = faces.ToArray();
        work.faces = all;
        work.blocks = blocks;
        var creases = new Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease>();
        int pairs = 0;
        foreach (var block in blocks)
        {
            var list = block.Value;
            if (chalkBoxes.Length < list.Count) chalkBoxes = new ChalkBox[list.Count * 2];
            for (int i = 0; i < list.Count; i++) chalkBoxes[i] = new ChalkBox(all[list[i]]);
            for (int i = 0; i < list.Count; i++)
            {
                PairCreases(creases, all, list, i, block.Key);
                pairs += list.Count - i;
                if (pairs > 24000) { pairs = 0; yield return null; }
            }
        }
        yield return null;
        var lines = EmitCreases(m, creases, work.segments, false);
        while (lines.MoveNext()) yield return null;
    }

    // Calcule la normale, le plan et l'étendue d'une face. Faux : triangle plat.
    static bool PrepareFace(ref ChalkFace f)
    {
        f.min = Vector3.Min(f.a, Vector3.Min(f.b, f.c));
        f.max = Vector3.Max(f.a, Vector3.Max(f.b, f.c));
        Vector3 n = Vector3.Cross(f.b - f.a, f.c - f.a);
        float size = n.magnitude;
        if (size < 1e-4f) return false;
        f.normal = n / size;
        f.d = Vector3.Dot(f.normal, f.a);
        return true;
    }

    // Côté Échiquier, bande de mur basse entre le haut d'une entrée de la structure (départ d'un pont, passage) et le plafond.
    static bool IsEntryHeader(Maze m, in ChalkFace f)
    {
        if (Mathf.Abs(f.normal.y) > 0.01f || f.max.y - f.min.y >= ChalkMinFace) return false;
        Vector3 middle = m.origin + (f.min + f.max) * 0.5f;
        if (!m.CellAt(middle + f.normal * 0.5f, out int i, out int j) || m.InStructure(i, j)) return false;
        for (int d = 0; d < 4; d++)
            if (f.normal.x * DI[d] + f.normal.z * DJ[d] < -0.99f)
                return m.InStructure(i + DI[d], j + DJ[d]) && m.wallHoles.TryGetValue(EdgeKey(i, j, d), out var hole) && Mathf.Abs(f.min.y - hole.high) < 0.05f;
        return false;
    }

    static bool FacesNear(in ChalkFace f, in ChalkFace g) =>
        f.min.x <= g.max.x + ChalkPad && g.min.x <= f.max.x + ChalkPad && f.min.y <= g.max.y + ChalkPad && g.min.y <= f.max.y + ChalkPad
        && f.min.z <= g.max.z + ChalkPad && g.min.z <= f.max.z + ChalkPad;

    // Traits des angles trouvés. 'decor' : au pied d'un cube gris (traits courts permis).
    static IEnumerator EmitCreases(Maze m, Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease> creases, List<ChalkSegment> result, bool decor)
    {
        Vector3 origin = m.origin;
        // Morceaux visibles : dans l'Échiquier, et pas noyés dans un bloc plein (dalle d'une salle surélevée, marches...).
        Physics.SyncTransforms();
        int tests = 0;
        foreach (var crease in creases.Values)
        {
            crease.spans.Sort((p, q) => p.x.CompareTo(q.x));
            Vector3 gap = crease.n1 + crease.n2;
            float minLength = decor ? ChalkBlockMinLength : crease.wallEnd ? ChalkEndMinWidth : ChalkMinLength;
            for (int k = 0; k < crease.spans.Count;)
            {
                float from = crease.spans[k].x, to = crease.spans[k].y;
                for (k++; k < crease.spans.Count && crease.spans[k].x < to + 0.03f; k++) to = Mathf.Max(to, crease.spans[k].y);
                if (to - from < minLength) continue;
                int count = CeilSteps((to - from) / (decor ? ChalkBlockSample : ChalkSample));
                float step = (to - from) / count;
                int start = -1;
                for (int s = 0; s <= count; s++)
                {
                    bool seen = false;
                    if (s < count)
                    {
                        Vector3 p = origin + crease.point + crease.dir * (from + (s + 0.5f) * step) + gap * 0.08f;
                        seen = m.CellAt(p, out int ci, out int cj) && !m.Reserved(ci, cj) && !m.InStructure(ci, cj)
                            && !Physics.CheckSphere(p, 0.02f, ~0, QueryTriggerInteraction.Ignore);
                        tests++;
                    }
                    if (!decor) seen = Say(seen);
                    if (seen && start < 0) start = s;
                    if (seen || start < 0) continue;
                    float a = Mathf.Max(from, from + (start - 0.5f) * step), b = Mathf.Min(to, from + (s + 0.5f) * step);
                    // Un seul point visible d'un angle plus long : bout de contremarche qui dépasse d'un escalier.
                    bool scrap = !decor && s - start < 2 && count > 1;
                    start = -1;
                    if (scrap || b - a < minLength) continue;
                    Vector3 at = origin + crease.point + crease.dir * a + gap * ChalkGap;
                    result.Add(new ChalkSegment { from = at, dir = crease.dir, length = b - a, seed = result.Count * 7 % 97 + 1 });
                }
            }
            if (tests > 250) { tests = 0; yield return null; }
        }
    }

    static Vector3Int ChalkBlock(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));

    // Étendue et normale des faces du bloc examiné, côte à côte en mémoire : jusqu'à 18 millions de paires par zone à comparer.
    struct ChalkBox
    {
        public float x0, y0, z0, x1, y1, z1, nx, ny, nz;

        public ChalkBox(in ChalkFace f)
        {
            x0 = f.min.x; y0 = f.min.y; z0 = f.min.z;
            x1 = f.max.x; y1 = f.max.y; z1 = f.max.z;
            nx = f.normal.x; ny = f.normal.y; nz = f.normal.z;
        }
    }

    static ChalkBox[] chalkBoxes = new ChalkBox[256];

    // Angles entre la face n° i du bloc et celles qui la suivent.
    static void PairCreases(Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease> creases, ChalkFace[] all, List<int> list, int i, Vector3Int block)
    {
        ref ChalkFace f = ref all[list[i]];
        var boxes = chalkBoxes;
        ChalkBox a = boxes[i];
        float ax1 = a.x1 + ChalkPad, ay1 = a.y1 + ChalkPad, az1 = a.z1 + ChalkPad;
        for (int j = i + 1, count = list.Count; j < count; j++)
        {
            ref ChalkBox b = ref boxes[j];
            // Faces proches (FacesNear), puis ni parallèles, ni presque dans le même plan.
            if (b.x0 > ax1 || b.z0 > az1 || b.y0 > ay1 || a.x0 > b.x1 + ChalkPad || a.z0 > b.z1 + ChalkPad || a.y0 > b.y1 + ChalkPad) continue;
            float dot = a.nx * b.nx + a.ny * b.ny + a.nz * b.nz;
            if (dot > ChalkFlat || dot < -0.95f) continue;
            ref ChalkFace g = ref all[list[j]];
            if (ChalkBlock(Vector3.Max(f.min, g.min) - Vector3.one * ChalkPad) != block) continue;
            // La plupart des paires s'arrêtent ici : une face qui ne touche pas le plan de l'autre, ou n'avance pas assez devant elle.
            if (!Reaches(f, g) || !Reaches(g, f)) continue;
            AddCrease(creases, f, g, dot);
        }
    }

    // Même condition que CreaseSpan, sans rien calculer d'autre.
    static bool Reaches(in ChalkFace f, in ChalkFace g)
    {
        float nx = g.normal.x, ny = g.normal.y, nz = g.normal.z;
        float sa = f.a.x * nx + f.a.y * ny + f.a.z * nz - g.d, sb = f.b.x * nx + f.b.y * ny + f.b.z * nz - g.d, sc = f.c.x * nx + f.c.y * ny + f.c.z * nz - g.d;
        if (sa > ChalkEps && sb > ChalkEps && sc > ChalkEps) return false;
        float minFace = f.entry ? ChalkEntryMinFace : ChalkMinFace;
        return sa >= minFace || sb >= minFace || sc >= minFace;
    }

    const float ChalkEps = 0.004f;

    // Partie commune à deux faces qui se coupent en formant un angle rentrant.
    static void AddCrease(Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease> creases, ChalkFace f, ChalkFace g, float dot, float minFace = ChalkMinFace)
    {
        Vector3Int nf = Vector3Int.RoundToInt(f.normal * 50f), ng = Vector3Int.RoundToInt(g.normal * 50f);
        if (nf.x != ng.x ? nf.x < ng.x : nf.y != ng.y ? nf.y < ng.y : nf.z < ng.z) { (f, g) = (g, f); (nf, ng) = (ng, nf); }
        Vector3 dir = Vector3.Cross(f.normal, g.normal).normalized;
        if (!CreaseSpan(f, g, dir, minFace, out float f0, out float f1) || !CreaseSpan(g, f, dir, minFace, out float g0, out float g1)) return;
        float from = Mathf.Max(f0, g0), to = Mathf.Min(f1, g1);
        if (to - from < 0.02f) return;
        // Point de la droite le plus proche du coin de la zone.
        float det = 1f - dot * dot;
        Vector3 point = f.normal * ((f.d - g.d * dot) / det) + g.normal * ((g.d - f.d * dot) / det);
        // Arrondi à 2 cm, décalé pour que les cotes au centimètre ne tombent jamais entre deux valeurs.
        var key = (nf, ng, Vector3Int.FloorToInt(point * 50f + Vector3.one * 0.25f));
        if (!creases.TryGetValue(key, out var crease)) creases[key] = crease = new ChalkCrease { point = point, dir = dir, n1 = f.normal, n2 = g.normal };
        crease.spans.Add(new Vector2(from, to));
        if (WallEnd(f, g, dir) || WallEnd(g, f, dir)) crease.wallEnd = true;
    }

    // 'wall' est la tranche d'un mur et 'ground' un sol ou un plafond.
    static bool WallEnd(ChalkFace wall, ChalkFace ground, Vector3 dir)
    {
        if (Mathf.Abs(wall.normal.y) > 0.01f || Mathf.Abs(ground.normal.y) < 0.99f || wall.max.y - wall.min.y < ChalkEndMinHeight) return false;
        float a = Vector3.Dot(wall.a, dir), b = Vector3.Dot(wall.b, dir), c = Vector3.Dot(wall.c, dir);
        float width = Mathf.Max(a, Mathf.Max(b, c)) - Mathf.Min(a, Mathf.Min(b, c));
        return width >= ChalkEndMinPiece && width < ChalkMinLength;
    }

    // Morceau de la droite couvert par la face 'f', si elle avance assez devant la face 'g'.
    static bool CreaseSpan(ChalkFace f, ChalkFace g, Vector3 dir, float minFace, out float from, out float to)
    {
        const float eps = ChalkEps;
        if (f.entry) minFace = Mathf.Min(minFace, ChalkEntryMinFace);
        from = float.MaxValue;
        to = float.MinValue;
        float sa = Vector3.Dot(f.a, g.normal) - g.d, sb = Vector3.Dot(f.b, g.normal) - g.d, sc = Vector3.Dot(f.c, g.normal) - g.d;
        if (Mathf.Max(sa, Mathf.Max(sb, sc)) < minFace || Mathf.Min(sa, Mathf.Min(sb, sc)) > eps) return false;
        CreaseEdge(f.a, f.b, sa, sb, dir, eps, ref from, ref to);
        CreaseEdge(f.b, f.c, sb, sc, dir, eps, ref from, ref to);
        CreaseEdge(f.c, f.a, sc, sa, dir, eps, ref from, ref to);
        return to > from;
    }

    static void CreaseEdge(Vector3 p, Vector3 q, float sp, float sq, Vector3 dir, float eps, ref float from, ref float to)
    {
        if (Mathf.Abs(sp) <= eps)
        {
            float t = Vector3.Dot(p, dir);
            from = Mathf.Min(from, t);
            to = Mathf.Max(to, t);
        }
        else if (Mathf.Abs(sq) > eps && sp > 0f != sq > 0f)
        {
            float t = Vector3.Dot(Vector3.Lerp(p, q, sp / (sp - sq)), dir);
            from = Mathf.Min(from, t);
            to = Mathf.Max(to, t);
        }
    }

    // Un maillage par bloc de 10 m. À appeler tout à la fin : les passes d'éclairage et de fusion du décor ne doivent pas les voir.
    static IEnumerator BuildChalkLines(Maze m, Transform root, ZoneRefs previous, List<ChalkSegment> segments)
    {
        Material material = GameArt.ChalkLine;
        if (material == null || segments.Count == 0) yield break;
        var parent = new GameObject("Craie").transform;
        parent.SetParent(root, false);
        var chunks = new Dictionary<Vector2Int, (List<Vector3> v, List<Vector3> n, List<Vector4> uv, List<Vector4> ids, List<Vector4> weights, List<Vector4> extra, List<int> t)>();

        // Lampes de la zone et de la précédente (de part et d'autre du mur commun), rangées par blocs de 10 m.
        var lamps = new Dictionary<Vector2Int, List<(FlickerLight lamp, Vector3 pos, float range, float power)>>();
        Vector2Int BlockOf(float x, float z) => new Vector2Int(Mathf.FloorToInt((x - m.origin.x) / ChalkChunk), Mathf.FloorToInt((z - m.origin.z) / ChalkChunk));
        void ListLamps(Transform zoneRoot, float minZ)
        {
            foreach (var lamp in zoneRoot.GetComponentsInChildren<FlickerLight>(true))
            {
                float range = lamp.Range;
                if (range <= 0f) continue;
                Vector3 p = lamp.LightPosition;
                if (p.z + range < minZ) continue;
                Vector2Int lo = BlockOf(p.x - range, p.z - range), hi = BlockOf(p.x + range, p.z + range);
                for (int x = lo.x; x <= hi.x; x++)
                    for (int z = lo.y; z <= hi.y; z++)
                    {
                        var key = new Vector2Int(x, z);
                        if (!lamps.TryGetValue(key, out var list)) lamps[key] = list = new List<(FlickerLight, Vector3, float, float)>();
                        list.Add((lamp, p, range, lamp.BaseBrightness));
                    }
            }
        }
        ListLamps(root, float.NegativeInfinity);
        if (previous != null && previous.root != null) ListLamps(previous.root.transform, m.origin.z - 1f);
        yield return null;

        // Les quatre lampes qui éclairent le plus un point : leurs cases et leur force.
        void LightAt(Vector3 p, out Vector4 ids, out Vector4 weights)
        {
            ids = weights = Vector4.zero;
            if (!lamps.TryGetValue(BlockOf(p.x, p.z), out var list)) return;
            foreach (var l in list)
            {
                float w = l.power * ChalkLight.Attenuation(Vector3.Distance(p, l.pos) / l.range);
                int weakest = 0;
                for (int k = 1; k < 4; k++) if (weights[k] < weights[weakest]) weakest = k;
                if (w < 0.002f || w <= weights[weakest]) continue;
                int slot = l.lamp.ChalkSlot;
                if (slot < 0) continue;
                ids[weakest] = slot;
                weights[weakest] = w;
            }
        }

        int done = 0;
        foreach (var s in segments)
        {
            if (++done % 60 == 0) yield return null;
            // Le trait dépasse un peu à chaque bout : les traits d'un même coin se croisent.
            float start = -ChalkOvershoot, total = s.length + ChalkOvershoot * 2f;
            int pieces = Mathf.CeilToInt(total / ChalkChunk);
            for (int k = 0; k < pieces; k++)
            {
                float a = start + total * k / pieces, b = start + total * (k + 1) / pieces;
                Vector3 middle = s.At((a + b) * 0.5f) - m.origin;
                var key = new Vector2Int(Mathf.FloorToInt(middle.x / ChalkChunk), Mathf.FloorToInt(middle.z / ChalkChunk));
                if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = (new List<Vector3>(), new List<Vector3>(), new List<Vector4>(), new List<Vector4>(), new List<Vector4>(), new List<Vector4>(), new List<int>());
                int first = c.v.Count;
                int steps = Mathf.Max(1, Mathf.CeilToInt((b - a) / (s.ring > 0f ? ChalkRingStep : ChalkLightStep)));
                for (int q = 0; q <= steps; q++)
                {
                    float t = Mathf.Lerp(a, b, q / (float)steps);
                    Vector3 p = s.At(t);
                    LightAt(p, out Vector4 ids, out Vector4 weights);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        c.v.Add(root.InverseTransformPoint(p));
                        c.n.Add(s.Along(t));
                        c.uv.Add(new Vector4(t, side, s.seed, s.length));
                        c.ids.Add(ids);
                        c.weights.Add(weights);
                        c.extra.Add(new Vector4(s.reveal, 0f, 0f, 0f));
                    }
                    if (q == steps) continue;
                    int f = first + q * 2;
                    c.t.Add(f); c.t.Add(f + 1); c.t.Add(f + 2);
                    c.t.Add(f + 2); c.t.Add(f + 1); c.t.Add(f + 3);
                }
            }
        }
        yield return null;
        foreach (var pair in chunks)
        {
            var mesh = new Mesh { name = "Craie" };
            if (pair.Value.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pair.Value.v);
            mesh.SetNormals(pair.Value.n);
            mesh.SetUVs(0, pair.Value.uv);
            mesh.SetUVs(1, pair.Value.ids);
            mesh.SetUVs(2, pair.Value.weights);
            mesh.SetUVs(3, pair.Value.extra);
            mesh.SetTriangles(pair.Value.t, 0);
            mesh.RecalculateBounds();
            // Les rubans sont élargis par le shader.
            Bounds bounds = mesh.bounds;
            bounds.Expand(0.5f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            var go = GameArt.MeshObject("Z" + m.zone + "_Craie_" + pair.Key.x + "_" + pair.Key.y, parent, mesh, material);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        ChalkLight.Flush();
    }
}
