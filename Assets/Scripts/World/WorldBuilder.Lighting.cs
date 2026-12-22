using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// V0.7.20 : éclairage lissé dans les structures (Château, Blockhaus).
// Le rendu (Forward) éclaire chaque objet avec ses quelques lampes les plus proches de son centre (les autres en approximation) et
// lui donne la sonde de reflets la plus proche de son centre. Les pièces construites d'un seul tenant pour toute une structure
// (murs et sols du Kit, plafonds gris, plinthes, corniches et voûtes, moquettes, douve...) mesuraient jusqu'à 170 m : elles
// prenaient les lampes et les reflets d'un endroit lointain, d'où des coupures nettes de lumière là où elles touchent les murs du
// labyrinthe (découpés, eux, en blocs de 10 m). Elles sont redécoupées en blocs de 10 m, comme les murs : de part et d'autre d'une
// jonction, les mêmes lampes et le même reflet.
public static partial class WorldBuilder
{
    const float LightChunk = 10f;

    // V0.7.23 (Note 08) : 'storey' > 0 (Blockhaus) : les pans sont aussi découpés par étage (tranches de 'storey' mètres à partir de
    // 'floor0'). Les finitions, moquettes et façades d'un seul tenant couvraient les trois étages : elles comptaient les lampes de tous
    // les étages (jusqu'à 24), bien au-delà des lampes calculées au pixel, d'où des coupures nettes de lumière.
    // Étalée sur plusieurs images (comme ThinLights et ThinLightShare), au plus ce temps par étape : l'écran de chargement ne se fige
    // plus. Même résultat.
    const long LightSliceMs = 12;

    static IEnumerator SplitLargeMeshes(Transform root, float storey = 0f, float floor0 = 0f)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var renderers = new List<MeshRenderer>(root.GetComponentsInChildren<MeshRenderer>(true));
        foreach (var mr in renderers)
        {
            if (watch.ElapsedMilliseconds >= LightSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            if (!Splittable(mr, out var mf)) continue;
            Bounds b = mr.bounds;
            bool tall = storey > 0f && b.size.y > storey * 1.2f;
            if (Mathf.Max(b.size.x, b.size.z) <= LightChunk * 1.5f && !tall) continue;
            var split = SplitMesh(mr, mf, storey, floor0, watch);
            while (split.MoveNext()) yield return null;
        }
    }

    // Maillage de décor qu'on peut redécouper.
    static bool Splittable(MeshRenderer mr, out MeshFilter mf)
    {
        mf = null;
        if (mr == null || mr.transform.childCount > 0) return false;
        // V0.7.24 (Note 05) : jamais les câbles des glyphes (non éclairés) : redécoupé, l'original était détruit, et
        // le glyphe qui le tenait ne pouvait plus le rendre blanc lumineux une fois actionné.
        if (mr.name == "Cable") return false;
        // Ni les lueurs des néons (WorldBuilder.Neon) : non éclairées, et leurs morceaux perdraient les dimensions du tube (la lueur d'un
        // long néon ne restait qu'en son milieu).
        if (mr.name == "Lueur" || mr.name == "LueurMur") return false;
        mf = mr.GetComponent<MeshFilter>();
        // Maillages construits pendant la partie seulement (identifiant négatif), pas les modèles importés.
        if (mf == null || mf.sharedMesh == null || mf.sharedMesh.GetInstanceID() >= 0 || !mf.sharedMesh.isReadable || mf.sharedMesh.subMeshCount != 1) return false;
        // Seulement les maillages de décor (aucun script dessus ; une collision reste sur l'objet d'origine, qui n'est plus affiché).
        foreach (var c in mr.GetComponents<Component>())
            if (!(c is Transform || c is MeshFilter || c is MeshRenderer || c is Collider)) return false;
        return true;
    }

    // L'original découpé : caché tout de suite (s'il garde sa collision), sinon détruit (Destroy n'agit qu'en fin d'image : désactivé
    // d'abord, pour que les passes suivantes de la même image ne le comptent plus, ni ne le redécoupent).
    static void RetireSplit(MeshRenderer mr, Mesh mesh)
    {
        if (mr.GetComponent<Collider>() != null) mr.enabled = false;
        else
        {
            mr.gameObject.SetActive(false);
            Object.Destroy(mr.gameObject);
            Object.Destroy(mesh);
        }
    }

    // Nouveau morceau d'un maillage découpé, à la place de l'original (même calque, matériaux et réglages).
    static MeshRenderer MakePiece(MeshRenderer mr, Mesh source, Part part, string suffix, bool hasN, bool hasU)
    {
        Transform tr = mr.transform;
        var m = new Mesh { name = source.name + "_" + suffix };
        if (part.verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(part.verts);
        if (hasN) m.SetNormals(part.normals);
        if (hasU) m.SetUVs(0, part.uvs);
        m.SetTriangles(part.tris, 0);
        m.RecalculateBounds();
        var go = new GameObject(mr.name + "_" + suffix);
        go.layer = mr.gameObject.layer;
        go.transform.SetParent(tr.parent, false);
        go.transform.localPosition = tr.localPosition;
        go.transform.localRotation = tr.localRotation;
        go.transform.localScale = tr.localScale;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mr.sharedMaterials;
        r.shadowCastingMode = mr.shadowCastingMode;
        r.receiveShadows = mr.receiveShadows;
        r.lightProbeUsage = mr.lightProbeUsage;
        r.reflectionProbeUsage = mr.reflectionProbeUsage;
        r.enabled = mr.enabled;
        go.SetActive(mr.gameObject.activeSelf);
        return r;
    }

    static IEnumerator SplitMesh(MeshRenderer mr, MeshFilter mf, float storey, float floor0, System.Diagnostics.Stopwatch watch)
    {
        Mesh mesh = mf.sharedMesh;
        ReadSource(mesh, mr.transform.localToWorldMatrix, out bool hasN, out bool hasU);
        var world = srcW;
        var parts = new Dictionary<(int, int, int), Part>();

        // V0.7.26 (Note 12) : chaque triangle est découpé le long des plans des blocs (x et z tous les 10 m, et les étages), puis
        // chaque morceau va dans son bloc. Avant, un triangle allait entier dans le bloc de son centre : les deux triangles d'un même
        // pan de mur pouvaient tomber dans deux blocs (autres lampes, autre sonde de reflets) et l'éclairage changeait net en
        // diagonale, le long de la diagonale du pan. Les coupes sont maintenant droites, sur les jonctions des blocs (comme celles des
        // murs du labyrinthe) ; un point de coupe est calculé de la même façon pour les deux triangles qui partagent une arête.
        var pieces = new List<List<W>>();
        var next = new List<List<W>>();
        V Vert(int i) => SourceVertex(i, hasN, hasU);
        Part PartAt(Vector3 g)
        {
            // Étage : un sol (à la hauteur de son étage) compte avec lui, pas avec l'étage du dessous (5 cm de marge).
            int level = storey > 0f ? Mathf.FloorToInt((g.y - floor0 + 0.05f) / storey) : 0;
            // Ravins sans fin : loin au-delà du bord de la zone, aucune lampe : un seul morceau sur toute la hauteur.
            if (g.x < OriginX - LightChunk * 2f || g.x > OriginX + ZoneCells * Cell + LightChunk * 2f) level = int.MinValue;
            var key = (Mathf.FloorToInt(g.x / LightChunk), Mathf.FloorToInt(g.z / LightChunk), level);
            if (!parts.TryGetValue(key, out var part)) parts[key] = part = RentPart();
            return part;
        }
        // Même bloc pour les trois sommets (cas le plus courant) : rien à découper.
        bool SameBlock(Vector3 a, Vector3 b)
        {
            if (Mathf.FloorToInt(a.x / LightChunk) != Mathf.FloorToInt(b.x / LightChunk) || Mathf.FloorToInt(a.z / LightChunk) != Mathf.FloorToInt(b.z / LightChunk)) return false;
            return storey <= 0f || Mathf.FloorToInt((a.y - floor0 + 0.05f) / storey) == Mathf.FloorToInt((b.y - floor0 + 0.05f) / storey);
        }
        for (int k = 0; k + 2 < srcT.Count; k += 3)
        {
            if (watch.ElapsedMilliseconds >= LightSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            int i0 = srcT[k], i1 = srcT[k + 1], i2 = srcT[k + 2];
            Vector3 g0 = (world[i0] + world[i1] + world[i2]) / 3f;
            // (Un sommet pile sur un plan de bloc : le centre décide, comme avant.)
            if (SameBlock(world[i0], g0) && SameBlock(world[i1], g0) && SameBlock(world[i2], g0))
            {
                var whole = PartAt(g0);
                whole.Add(Vert(i0)); whole.Add(Vert(i1)); whole.Add(Vert(i2));
                continue;
            }
            pieces.Clear();
            var triangle = RentPoly();
            triangle.Add(new W { w = world[i0], v = Vert(i0) });
            triangle.Add(new W { w = world[i1], v = Vert(i1) });
            triangle.Add(new W { w = world[i2], v = Vert(i2) });
            pieces.Add(triangle);
            CutAlong(pieces, next, 0, LightChunk, 0f);
            CutAlong(pieces, next, 2, LightChunk, 0f);
            if (storey > 0f) CutAlong(pieces, next, 1, storey, floor0 - 0.05f);
            foreach (var piece in pieces)
            {
                Vector3 g = Vector3.zero;
                foreach (var q in piece) g += q.w;
                PartAt(g / piece.Count).AddFan(piece);
                ReturnPoly(piece);
            }
        }
        if (parts.Count <= 1) yield break;
        foreach (var kv in parts)
        {
            if (watch.ElapsedMilliseconds >= LightSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            MakePiece(mr, mesh, kv.Value, kv.Key.Item1 + "_" + kv.Key.Item2 + "_" + kv.Key.Item3, hasN, hasU);
            ReturnPart(kv.Value);
        }
        RetireSplit(mr, mesh);
    }

    // V0.7.27 (passe éclairage) : un pan de 10 m reste touché par trop de lampes dans les salles bien éclairées (lustres, torches,
    // néons, ampoules : jusqu'à 19). Le rendu n'en calcule que 8 au pixel, en comptant la lampe du joueur et une Balise posée ; les
    // autres sont approchées par sommet, presque éteintes sur un grand pan : la lumière se coupait net à sa jonction avec le pan voisin,
    // qui avait retenu d'autres lampes. Un pan touché par plus de MaxLightsPerSurface lampes est recoupé en deux dans sa plus grande
    // dimension, puis chaque moitié à son tour, jusqu'à repasser sous la limite (ou jusqu'à des morceaux de 1,25 m) : chaque morceau est
    // alors éclairé au pixel par toutes ses lampes, et deux morceaux voisins se raccordent sans coupure.
    // Seulement les pans des Châteaux et des Blockhaus (murs, sols, plafonds, finitions, moquettes, tuyaux, fenêtres, rambardes : objets
    // "Z<zone>_...", "Tuyaux", "Fenetres_", "Rambardes"), jamais un néon, une ampoule ou un objet tenu par un script.
    // Les lampes comptées sont toutes celles du monde autour de la zone, pas seulement les siennes : au bord d'une zone, un pan recevait
    // aussi les bougies et les lustres de la zone voisine (construite avant ou après lui), et la lumière s'y coupait net. La passe est
    // donc lancée pour chaque zone construite (même un Échiquier, dont les lampes peuvent atteindre un Château voisin), et recoupe aussi
    // les pans des structures voisines déjà construites que ses lampes atteignent.
    const float CrowdedMinPiece = 1.25f, CrowdedReach = 30f;

    static bool StructureSurface(string name) =>
        name.StartsWith("Tuyaux") || name.StartsWith("Fenetres_") || name.StartsWith("Rambardes")
        || name.Length > 2 && name[0] == 'Z' && char.IsDigit(name[1]) && name.IndexOf('_') > 1;

    // Optimisation du chargement (V0.8.4) : avant, chaque morceau comptait une à une toutes les lampes autour de la zone (jusqu'à
    // 1 400, sur plus de 15 000 morceaux : 13 s de chargement, dont près de 9 s d'un bloc pour une seule zone). Les lampes sont
    // maintenant rangées dans une grille (cases de LightGridCell mètres, chaque lampe dans toutes les cases que sa portée touche) :
    // un morceau ne teste que les lampes de ses cases, et le compte s'arrête dès que la limite est dépassée. Même résultat, au
    // morceau près. Le travail est aussi étalé sur plusieurs images (CrowdedSliceMs par étape) : l'écran de chargement ne se fige plus.
    const float LightGridCell = 8f;
    const long CrowdedSliceMs = 12;

    sealed class LightGrid
    {
        readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
        readonly List<Light> lights;
        readonly int[] stamp;
        int query;

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        static int Cell(float v) => Mathf.FloorToInt(v / LightGridCell);

        public LightGrid(List<Light> lights)
        {
            this.lights = lights;
            stamp = new int[lights.Count];
            for (int k = 0; k < lights.Count; k++)
            {
                Vector3 p = lights[k].transform.position;
                float r = lights[k].range;
                for (int x = Cell(p.x - r); x <= Cell(p.x + r); x++)
                    for (int z = Cell(p.z - r); z <= Cell(p.z + r); z++)
                    {
                        if (!cells.TryGetValue(Key(x, z), out var list)) cells[Key(x, z)] = list = new List<int>();
                        list.Add(k);
                    }
            }
        }

        // Plus de 'limit' lampes (qui éclairent ce calque) atteignent-elles la boîte ?
        public bool Exceeds(Bounds b, int layer, int limit)
        {
            query++;
            int n = 0, mask = 1 << layer;
            for (int x = Cell(b.min.x); x <= Cell(b.max.x); x++)
                for (int z = Cell(b.min.z); z <= Cell(b.max.z); z++)
                {
                    if (!cells.TryGetValue(Key(x, z), out var list)) continue;
                    foreach (int k in list)
                    {
                        if (stamp[k] == query) continue;
                        stamp[k] = query;
                        Light l = lights[k];
                        if ((l.cullingMask & mask) != 0 && b.SqrDistance(l.transform.position) < l.range * l.range && ++n > limit) return true;
                    }
                }
            return false;
        }
    }

    static IEnumerator SplitCrowdedMeshes(Transform root, int seed)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Transform world = root.parent != null ? root.parent : root;
        // Étendue de la zone, élargie de la portée des plus grandes lampes.
        bool any = false;
        var area = new Bounds();
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!any) { area = r.bounds; any = true; }
            else area.Encapsulate(r.bounds);
        }
        if (!any) yield break;
        area.Expand(CrowdedReach * 2f);
        var lights = new List<Light>();
        foreach (var l in Object.FindObjectsOfType<Light>())
            if (l.type == LightType.Point && l.renderMode != LightRenderMode.ForcePixel && SteadyIntensity(l) > 0.01f && l.range > 0.01f && area.Contains(l.transform.position))
                lights.Add(l);
        if (lights.Count <= MaxLightsPerSurface) yield break;
        var grid = new LightGrid(lights);
        // Pans de la zone et des zones voisines déjà construites, seulement dans un Château ou un Blockhaus.
        var queue = new Queue<MeshRenderer>();
        foreach (var r in world.GetComponentsInChildren<MeshRenderer>(false))
            if (r.enabled && StructureSurface(r.name) && area.Intersects(r.bounds)
                && Terrains.StructureOf(seed, ZoneAt(r.bounds.center)) != TerrainKind.Echiquier)
                queue.Enqueue(r);
        while (queue.Count > 0)
        {
            if (watch.ElapsedMilliseconds >= CrowdedSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            var mr = queue.Dequeue();
            if (mr == null || !mr.enabled || !StructureSurface(mr.name) || mr.GetComponentInParent<FlickerLight>() != null) continue;
            if (!Splittable(mr, out var mf)) continue;
            Bounds b = mr.bounds;
            if (b.size[LongestAxis(b)] < CrowdedMinPiece * 2f || !grid.Exceeds(b, mr.gameObject.layer, MaxLightsPerSurface)) continue;
            var split = SplitUntilLit(mr, mf, grid, watch);
            while (split.MoveNext()) yield return null;
        }
    }

    // Coupe le maillage en deux dans sa plus grande dimension, puis chaque moitié à son tour tant qu'elle est touchée par trop de lampes.
    // Tout se fait en mémoire : seuls les morceaux définitifs deviennent des objets (avant : un objet et un maillage créés puis détruits à
    // chaque coupe, l'un des plus gros coûts du chargement).
    static IEnumerator SplitUntilLit(MeshRenderer mr, MeshFilter mf, LightGrid grid, System.Diagnostics.Stopwatch watch)
    {
        Mesh mesh = mf.sharedMesh;
        Matrix4x4 matrix = mr.transform.localToWorldMatrix;
        int layer = mr.gameObject.layer;
        ReadSource(mesh, matrix, out bool hasN, out bool hasU);
        var first = RentPart();
        foreach (int k in srcT) first.Add(SourceVertex(k, hasN, hasU));
        var pending = new Stack<(Part part, string suffix)>();
        pending.Push((first, ""));
        while (pending.Count > 0)
        {
            if (watch.ElapsedMilliseconds >= CrowdedSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            var (part, suffix) = pending.Pop();
            Bounds b = WorldBounds(part.verts, matrix);
            int axis = LongestAxis(b);
            if (b.size[axis] >= CrowdedMinPiece * 2f && grid.Exceeds(b, layer, MaxLightsPerSurface))
            {
                Part low = RentPart(), high = RentPart();
                Halve(part, matrix, axis, b.center[axis], low, high);
                if (low.tris.Count > 0 && high.tris.Count > 0)
                {
                    pending.Push((high, suffix + "_b"));
                    pending.Push((low, suffix + "_a"));
                    ReturnPart(part);
                    continue;
                }
                ReturnPart(low);
                ReturnPart(high);
            }
            // (Rien à couper : l'original reste tel quel.)
            if (suffix.Length > 0) MakePiece(mr, mesh, part, suffix.Substring(1), hasN, hasU);
            ReturnPart(part);
            if (suffix.Length == 0) yield break;
        }
        RetireSplit(mr, mesh);
    }

    static int LongestAxis(Bounds b) => b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.z >= b.size.y ? 2 : 1;

    // Comme Renderer.bounds : la boîte du maillage, placée dans le monde.
    static Bounds WorldBounds(List<Vector3> verts, Matrix4x4 matrix)
    {
        Vector3 min = verts[0], max = verts[0];
        for (int k = 1; k < verts.Count; k++)
        {
            Vector3 v = verts[k];
            if (v.x < min.x) min.x = v.x; else if (v.x > max.x) max.x = v.x;
            if (v.y < min.y) min.y = v.y; else if (v.y > max.y) max.y = v.y;
            if (v.z < min.z) min.z = v.z; else if (v.z > max.z) max.z = v.z;
        }
        Vector3 e = (max - min) * 0.5f;
        var size = new Vector3(
            Mathf.Abs(matrix.m00) * e.x + Mathf.Abs(matrix.m01) * e.y + Mathf.Abs(matrix.m02) * e.z,
            Mathf.Abs(matrix.m10) * e.x + Mathf.Abs(matrix.m11) * e.y + Mathf.Abs(matrix.m12) * e.z,
            Mathf.Abs(matrix.m20) * e.x + Mathf.Abs(matrix.m21) * e.y + Mathf.Abs(matrix.m22) * e.z) * 2f;
        return new Bounds(matrix.MultiplyPoint3x4((min + max) * 0.5f), size);
    }

    // Les triangles de 'part' de part et d'autre du plan axe = 'plane' (repère du monde) ; ceux qui le traversent sont coupés.
    static void Halve(Part part, Matrix4x4 matrix, int axis, float plane, Part low, Part high)
    {
        for (int k = 0; k + 2 < part.verts.Count; k += 3)
        {
            W w0 = part.World(k, matrix), w1 = part.World(k + 1, matrix), w2 = part.World(k + 2, matrix);
            float a = w0.w[axis], b = w1.w[axis], c = w2.w[axis];
            if (Mathf.Max(a, Mathf.Max(b, c)) <= plane + 1e-4f || Mathf.Min(a, Mathf.Min(b, c)) >= plane - 1e-4f)
            {
                var whole = (a + b + c) / 3f < plane ? low : high;
                whole.Add(w0.v); whole.Add(w1.v); whole.Add(w2.v);
                continue;
            }
            List<W> poly = RentPoly(), below = RentPoly(), above = RentPoly();
            poly.Add(w0); poly.Add(w1); poly.Add(w2);
            Split(poly, axis, plane, below, above);
            low.AddFan(below);
            high.AddFan(above);
            ReturnPoly(poly); ReturnPoly(below); ReturnPoly(above);
        }
    }

    // Listes réutilisées d'un maillage à l'autre (une seule zone est construite à la fois) : moins de mémoire à libérer.
    static readonly List<Vector3> srcV = new List<Vector3>(), srcN = new List<Vector3>(), srcW = new List<Vector3>();
    static readonly List<Vector2> srcU = new List<Vector2>();
    static readonly List<int> srcT = new List<int>();
    static readonly Stack<Part> freeParts = new Stack<Part>();
    static readonly Stack<List<W>> freePolys = new Stack<List<W>>();

    static void ReadSource(Mesh mesh, Matrix4x4 matrix, out bool hasN, out bool hasU)
    {
        mesh.GetVertices(srcV);
        mesh.GetNormals(srcN);
        mesh.GetUVs(0, srcU);
        mesh.GetTriangles(srcT, 0);
        hasN = srcN.Count == srcV.Count;
        hasU = srcU.Count == srcV.Count;
        srcW.Clear();
        foreach (Vector3 v in srcV) srcW.Add(matrix.MultiplyPoint3x4(v));
    }

    static V SourceVertex(int i, bool hasN, bool hasU) => new V { p = srcV[i], n = hasN ? srcN[i] : Vector3.up, u = hasU ? srcU[i] : Vector2.zero };

    static Part RentPart() => freeParts.Count > 0 ? freeParts.Pop() : new Part();

    static void ReturnPart(Part part)
    {
        part.Clear();
        if (freeParts.Count < 64) freeParts.Push(part);
    }

    static List<W> RentPoly() => freePolys.Count > 0 ? freePolys.Pop() : new List<W>(8);

    static void ReturnPoly(List<W> poly)
    {
        poly.Clear();
        freePolys.Push(poly);
    }

    // V0.7.22 : nombre de lampes calculées au pixel par objet au réglage "Haut" (LightQuality). Au-delà, le rendu éclaire les lampes en
    // trop de manière approchée (par sommet) : sur les grands pans de 10 m, l'éclairage change d'un coup à la jonction de deux blocs qui
    // n'ont pas retenu les mêmes lampes (salles du Château riches en lustres et en torches, salles uniques). Les lampes en trop sont
    // retirées une à une jusqu'à ce qu'aucun mur, sol ou plafond n'en reçoive plus : à chaque fois celle qui touche le plus de pans
    // surchargés, la plus faible à égalité. Son ampoule (néon, flamme, lustre) reste allumée ; seule sa lumière disparaît.
    const int MaxLightsPerSurface = 6;
    // Pans pris en compte : les surfaces assez grandes pour que l'écart se voie.
    const float ThinSurfaceSize = 2.5f;
    // Distance (en part de sa portée) sous laquelle une autre lampe gardée doit se trouver pour qu'une lampe soit retirée.
    const float ThinCoverage = 0.6f;

    // Lampes gardées par l'hôte (WorldBuilder.Decisions), dans l'ordre de la zone.
    const int LampTag = 200001;

    static void NoteLamps(Transform root)
    {
        foreach (var lamp in root.GetComponentsInChildren<FlickerLight>(true)) Say(lamp.Lightless, LampTag);
    }

    static bool CopyLamps(Transform root)
    {
        if (!Replaying) return false;
        var off = new List<FlickerLight>();
        foreach (var lamp in root.GetComponentsInChildren<FlickerLight>(true)) if (Say(false, LampTag)) off.Add(lamp);
        // Pas la même liste de lampes que l'hôte : tri habituel.
        if (!decisions.Current.Finished) return false;
        foreach (var lamp in off) lamp.MakeLightless();
        return true;
    }

    // Intensité hors clignotement : la même chez tous les joueurs, quel que soit le moment où elle est lue.
    static float SteadyIntensity(Light l)
    {
        var owner = l.GetComponentInParent<FlickerLight>();
        return owner != null && owner.Lights(l) ? owner.BaseIntensity : l.intensity;
    }

    static IEnumerator ThinLights(Transform root)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Physics.SyncTransforms();
        var lights = new List<Light>();
        foreach (var l in root.GetComponentsInChildren<Light>(true))
            if (l.type == LightType.Point && l.renderMode != LightRenderMode.ForcePixel && SteadyIntensity(l) > 0.01f && l.range > 0.01f) lights.Add(l);
        if (lights.Count <= MaxLightsPerSurface) yield break;
        // Ordre fixe (le même chez tous les joueurs) : par position.
        lights.Sort((a, b) =>
        {
            Vector3 pa = a.transform.position, pb = b.transform.position;
            return pa.x != pb.x ? pa.x.CompareTo(pb.x) : pa.z != pb.z ? pa.z.CompareTo(pb.z) : pa.y.CompareTo(pb.y);
        });
        // Lues une seule fois : des millions d'accès ensuite, et la même valeur d'une étape à l'autre (les lampes clignotent).
        var at = new Vector3[lights.Count];
        var ranges = new float[lights.Count];
        var strengths = new float[lights.Count];
        var masks = new int[lights.Count];
        for (int k = 0; k < lights.Count; k++)
        {
            at[k] = lights[k].transform.position;
            ranges[k] = lights[k].range;
            strengths[k] = SteadyIntensity(lights[k]) * ranges[k];
            masks[k] = lights[k].cullingMask;
        }
        var touching = new List<List<int>>();   // par surface : lampes qui l'atteignent
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (watch.ElapsedMilliseconds >= LightSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            if (mr == null || !mr.enabled || mr.GetComponentInParent<FlickerLight>() != null) continue;
            Bounds b = mr.bounds;
            if (Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) < ThinSurfaceSize) continue;
            List<int> list = null;
            int layer = 1 << mr.gameObject.layer;
            for (int k = 0; k < lights.Count; k++)
            {
                if (b.SqrDistance(at[k]) >= ranges[k] * ranges[k]) continue;
                // V0.7.23 : une lampe qui ignore le calque de la surface (autre étage du Blockhaus) ne compte pas.
                if ((masks[k] & layer) == 0) continue;
                (list ??= new List<int>()).Add(k);
            }
            if (list != null && list.Count > MaxLightsPerSurface) touching.Add(list);
        }
        // Seules les lampes du décor (néons, lustres, torches) sont retirées ; les autres (glyphes...) comptent mais restent.
        var owners = new FlickerLight[lights.Count];
        for (int k = 0; k < lights.Count; k++)
        {
            var owner = lights[k].GetComponentInParent<FlickerLight>();
            owners[k] = owner != null && !owner.IgnoreCurfew ? owner : null;
        }
        var removed = new bool[lights.Count];
        var counts = new int[touching.Count];
        for (int s = 0; s < touching.Count; s++) counts[s] = touching[s].Count;
        var score = new int[lights.Count];
        // Une lampe n'est retirée que si une autre, gardée, proche et en vue directe (aucun mur entre elles), éclaire déjà son coin :
        // aucune pièce ne se retrouve dans le noir.
        // La lampe qui prend le relais d'une lampe retirée est gardée pour de bon (sinon, de relais en relais, une pièce s'éteindrait).
        var keep = new bool[lights.Count];
        int Cover(int k)
        {
            Vector3 p = at[k];
            float reach = ranges[k] * ThinCoverage;
            for (int j = 0; j < lights.Count; j++)
            {
                if (j == k || removed[j]) continue;
                Vector3 q = at[j];
                if ((q - p).sqrMagnitude >= reach * reach) continue;
                if (!Physics.Linecast(p, q, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return j;
            }
            return -1;
        }
        while (true)
        {
            System.Array.Clear(score, 0, score.Length);
            bool any = false;
            for (int s = 0; s < touching.Count; s++)
            {
                if (counts[s] <= MaxLightsPerSurface) continue;
                any = true;
                foreach (int k in touching[s]) if (!removed[k]) score[k]++;
            }
            if (!any) break;
            int best = -1;
            for (int k = 0; k < lights.Count; k++)
            {
                if (removed[k] || keep[k] || score[k] == 0 || owners[k] == null) continue;
                if (best >= 0 && !(score[k] > score[best] || score[k] == score[best] && strengths[k] < strengths[best])) continue;
                if (watch.ElapsedMilliseconds >= LightSliceMs)
                {
                    yield return null;
                    watch.Restart();
                }
                if (Cover(k) < 0) continue;
                best = k;
            }
            if (best < 0) break;
            keep[Cover(best)] = true;
            removed[best] = true;
            for (int s = 0; s < touching.Count; s++) if (touching[s].Contains(best)) counts[s]--;
            owners[best].MakeLightless();
        }
    }

    // V0.8.10 (performances) : après ThinLights, 15 % des lampes du décor qui éclairent encore perdent leur lumière (leur ampoule,
    // néon ou flamme reste allumée : MakeLightless). Chaque objet est redessiné une fois par lampe qui le touche : les lampes faisaient
    // les trois quarts des appels de dessin (ravins, cours du Château). D'abord les lampes les mieux relayées : une autre lampe gardée,
    // en vue directe, la plus proche possible (en part de la portée) ; cette voisine est ensuite gardée pour de bon, comme dans
    // ThinLights, pour qu'aucun coin ne se retrouve dans le noir. Coupé par GameRules.PerfThinLightShare.
    const float ThinShareCoverage = 1f;

    static IEnumerator ThinLightShare(Transform root)
    {
        if (GameRules.PerfThinLightShare <= 0f) yield break;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Physics.SyncTransforms();
        var lights = new List<Light>();
        var owners = new List<FlickerLight>();
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            if (l.type != LightType.Point || SteadyIntensity(l) <= 0.01f || l.range <= 0.01f) continue;
            var owner = l.GetComponentInParent<FlickerLight>();
            if (owner == null || owner.IgnoreCurfew || owner.Range <= 0f) continue;
            lights.Add(l);
            owners.Add(owner);
        }
        int target = Mathf.RoundToInt(lights.Count * GameRules.PerfThinLightShare);
        if (target <= 0) yield break;
        var at = lights.ConvertAll(l => l.transform.position);
        var ranges = lights.ConvertAll(l => l.range);
        // Ordre fixe (le même chez tous les joueurs) : par position.
        var order = new List<int>();
        for (int k = 0; k < lights.Count; k++) order.Add(k);
        order.Sort((a, b) =>
        {
            Vector3 pa = at[a], pb = at[b];
            return pa.x != pb.x ? pa.x.CompareTo(pb.x) : pa.z != pb.z ? pa.z.CompareTo(pb.z) : pa.y.CompareTo(pb.y);
        });
        // Voisines de chaque lampe à portée de relais, en vue directe, de la plus proche à la plus lointaine.
        var near = new List<int>[lights.Count];
        var gap = new float[lights.Count];
        foreach (int k in order)
        {
            if (watch.ElapsedMilliseconds >= LightSliceMs)
            {
                yield return null;
                watch.Restart();
            }
            Vector3 p = at[k];
            float reach = ranges[k] * ThinShareCoverage;
            var list = new List<(float, int)>();
            foreach (int j in order)
            {
                if (j == k) continue;
                float d = (at[j] - p).sqrMagnitude;
                if (d >= reach * reach) continue;
                if (Physics.Linecast(p, at[j], Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                list.Add((d, j));
            }
            list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            near[k] = list.ConvertAll(e => e.Item2);
            gap[k] = list.Count > 0 ? Mathf.Sqrt(list[0].Item1) / ranges[k] : float.MaxValue;
        }
        var candidates = new List<int>(order);
        candidates.RemoveAll(k => near[k].Count == 0);
        // Stable : à écart égal, l'ordre par position.
        candidates = candidates.Select((k, rank) => (k, rank)).OrderBy(e => gap[e.k]).ThenBy(e => e.rank).Select(e => e.k).ToList();
        var removed = new bool[lights.Count];
        var keep = new bool[lights.Count];
        int done = 0;
        foreach (int k in candidates)
        {
            if (done >= target) break;
            if (keep[k]) continue;
            int cover = near[k].FindIndex(j => !removed[j]);
            if (cover < 0) continue;
            keep[near[k][cover]] = true;
            removed[k] = true;
            owners[k].MakeLightless();
            done++;
        }
    }

    // V0.7.23 (Note 08) : étages du Blockhaus séparés pour l'éclairage. Une lampe accrochée sous le plafond d'un étage touchait aussi le sol
    // (la moquette) de l'étage du dessus, à quelques centimètres au-dessus d'elle : sans l'éclairer (elle est dessous), elle prenait l'une
    // des places des lampes calculées au pixel, et la lumière s'arrêtait net entre deux pans (jusqu'à 18 lampes sur un pan de moquette).
    // Les surfaces de chaque étage passent sur un calque à lui (26, 27, 28), et ses lampes ignorent ceux des deux autres étages. Les cages
    // d'escalier et les appartements de double hauteur (ouverts d'un étage à l'autre) gardent le calque par défaut, éclairé par tous.
    public const int StoreyLayerBase = 26;
    // Façades du Blockhaus côté ravin (et leurs fenêtres) : les lampes des pièces derrière elles les touchaient sans pouvoir les éclairer
    // (elles sont de l'autre côté) ; sur leur propre calque, seules les lampes du dehors les comptent.
    public const int FacadeLayer = 25;

    static void SeparateStoreyLights(Transform root, Maze main, BlockhausPlan plan)
    {
        int storeys = StoreyLevels.Length;
        int allStoreys = 0;
        for (int s = 0; s < storeys; s++) allStoreys |= 1 << (StoreyLayerBase + s);
        // Par étage : cellules ouvertes sur un autre étage (cages d'escalier ; appartement de double hauteur, à son étage et à celui du
        // dessus).
        var open = new HashSet<Vector2Int>[storeys];
        for (int s = 0; s < storeys; s++) open[s] = new HashSet<Vector2Int>(plan.wellCells);
        for (int s = 0; s < storeys && s < plan.storeys.Length; s++)
            foreach (Room room in plan.storeys[s].rooms)
                if (room.ceil > StoreyHeight + 0.01f)
                    for (int t = s; t <= s + 1 && t < storeys; t++) open[t].UnionWith(room.cells);
        // Étage d'un point de la structure (-1 : hors de la structure, ou dans une partie ouverte d'un étage à l'autre).
        int StoreyAt(Vector3 p)
        {
            if (!main.CellAt(p, out int i, out int j) || !main.InStructure(i, j)) return -1;
            int s = Mathf.FloorToInt((p.y - StoreyLevels[0] + 0.05f) / StoreyHeight);
            return s >= 0 && s < storeys && !open[s].Contains(new Vector2Int(i, j)) ? s : -1;
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r.gameObject.layer != 0 || r is ParticleSystemRenderer) continue;
            if (r.name.Contains("_FacadesBlockhaus") || r.name.Contains("_FenetresRavin"))
            {
                r.gameObject.layer = FacadeLayer;
                continue;
            }
            Bounds b = r.bounds;
            int s = StoreyAt(b.center);
            if (s < 0) continue;
            // Tout entier dans son étage (un pan qui déborde sur un autre étage reste éclairé par tous).
            float floor = StoreyLevels[s];
            if (b.min.y < floor - 0.1f || b.max.y > floor + StoreyHeight + 0.1f) continue;
            r.gameObject.layer = StoreyLayerBase + s;
        }
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            int s = StoreyAt(l.transform.position);
            if (s < 0) continue;
            l.cullingMask &= ~(allStoreys & ~(1 << (StoreyLayerBase + s))) & ~(1 << FacadeLayer);
        }
    }

    // Sommet avec sa position dans le monde (découpe le long des plans des blocs).
    struct W
    {
        public Vector3 w;
        public V v;
    }

    // Découpe chaque polygone de 'pieces' par les plans axe = offset + n * step qui le traversent.
    static void CutAlong(List<List<W>> pieces, List<List<W>> scratch, int axis, float step, float offset)
    {
        scratch.Clear();
        foreach (var poly in pieces)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var q in poly) { lo = Mathf.Min(lo, q.w[axis]); hi = Mathf.Max(hi, q.w[axis]); }
            var rest = poly;
            for (int n = Mathf.FloorToInt((lo - offset) / step) + 1; offset + n * step < hi; n++)
            {
                float plane = offset + n * step;
                if (plane <= lo + 1e-4f || plane >= hi - 1e-4f) continue;
                List<W> below = RentPoly(), above = RentPoly();
                Split(rest, axis, plane, below, above);
                ReturnPoly(rest);
                if (below.Count >= 3) scratch.Add(below);
                else ReturnPoly(below);
                rest = above;
                if (rest.Count < 3) break;
            }
            if (rest.Count >= 3) scratch.Add(rest);
            else ReturnPoly(rest);
        }
        pieces.Clear();
        pieces.AddRange(scratch);
    }

    static void Split(List<W> poly, int axis, float plane, List<W> below, List<W> above)
    {
        for (int i = 0; i < poly.Count; i++)
        {
            W a = poly[i], b = poly[(i + 1) % poly.Count];
            bool aBelow = a.w[axis] < plane, bBelow = b.w[axis] < plane;
            (aBelow ? below : above).Add(a);
            if (aBelow != bBelow) { W x = Cross(a, b, axis, plane); below.Add(x); above.Add(x); }
        }
    }

    // Point de l'arête a-b sur le plan, calculé toujours dans le même sens (le même pour les deux triangles qui partagent l'arête).
    static W Cross(W a, W b, int axis, float plane)
    {
        bool swap = a.w.x != b.w.x ? a.w.x > b.w.x : a.w.y != b.w.y ? a.w.y > b.w.y : a.w.z > b.w.z;
        if (swap) { W t = a; a = b; b = t; }
        float t01 = Mathf.Clamp01((plane - a.w[axis]) / (b.w[axis] - a.w[axis]));
        var w = Vector3.Lerp(a.w, b.w, t01);
        w[axis] = plane;
        return new W
        {
            w = w,
            v = new V { p = Vector3.Lerp(a.v.p, b.v.p, t01), n = Vector3.Lerp(a.v.n, b.v.n, t01).normalized, u = Vector2.Lerp(a.v.u, b.v.u, t01) },
        };
    }

    struct V
    {
        public Vector3 p, n;
        public Vector2 u;

        public static V Mid(V a, V b) => new V { p = (a.p + b.p) * 0.5f, n = (a.n + b.n).normalized, u = (a.u + b.u) * 0.5f };
    }

    class Part
    {
        public readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> tris = new List<int>();

        public void Add(V v)
        {
            tris.Add(verts.Count);
            verts.Add(v.p);
            normals.Add(v.n);
            uvs.Add(v.u);
        }

        // Polygone convexe, en éventail.
        public void AddFan(List<W> poly)
        {
            for (int f = 1; f + 1 < poly.Count; f++) { Add(poly[0].v); Add(poly[f].v); Add(poly[f + 1].v); }
        }

        public W World(int k, Matrix4x4 matrix) => new W { w = matrix.MultiplyPoint3x4(verts[k]), v = new V { p = verts[k], n = normals[k], u = uvs[k] } };

        public void Clear()
        {
            verts.Clear();
            normals.Clear();
            uvs.Clear();
            tris.Clear();
        }
    }
}
