using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Traits de craie (WorldBuilder.Chalk) là où le décor touche l'Échiquier : cubes de béton gris (sol, murs, plafond), colonnes (sol et
// plafond, en cercle). Cherchés une fois tout le décor posé.
public static partial class WorldBuilder
{
    // Cubes gris : traits plus courts permis, et vérifiés plus finement, que ceux du bâti.
    const float ChalkBlockMinLength = 0.2f, ChalkBlockSample = 0.2f, ChalkBlockMinFace = 0.1f;
    // Colonnes : points vérifiés autour du cercle, points du tracé (m).
    const int ChalkRingSamples = 24;
    const float ChalkRingStep = 0.12f;

    // Colonnes de la zone en cours (rayon et hauteur du fût).
    static readonly List<(Transform column, float radius, float height)> chalkColumns = new List<(Transform, float, float)>();

    // Faces du bâti, gardées de FindChalkLines jusqu'à la fin du décor.
    class ChalkWork
    {
        public readonly List<ChalkSegment> segments = new List<ChalkSegment>();
        public ChalkFace[] faces;
        public Dictionary<Vector3Int, List<int>> blocks;
    }

    static IEnumerator FindDecorChalk(Maze m, ChalkWork work)
    {
        if (work.faces == null) yield break;
        Physics.SyncTransforms();
        var creases = new Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease>();
        int done = 0;
        foreach (Transform block in greyBlocks)
        {
            if (block == null) continue;
            BlockCreases(creases, work, block, m.origin);
            if (++done % 8 == 0) yield return null;
        }
        var lines = EmitCreases(m, creases, work.segments, true);
        while (lines.MoveNext()) yield return null;
        done = 0;
        foreach (var (column, radius, height) in chalkColumns)
        {
            if (column == null) continue;
            // Les anneaux du pied et du haut sont plus larges que le fût (AddColumn).
            AddRing(m, work.segments, column.position, radius * ColumnRing, 1f);
            AddRing(m, work.segments, column.position + Vector3.up * height, radius * ColumnRing, -1f);
            if (++done % 4 == 0) yield return null;
        }
        chalkColumns.Clear();
    }

    // Traits du décor trouvés par l'hôte, dans l'ordre (WorldBuilder.Decisions).
    const int ChalkTag = 200002;

    static ChalkSegment SaySegment(ChalkSegment s)
    {
        s.from = Say(s.from, ChalkTag);
        s.dir = Say(s.dir, ChalkTag);
        s.length = Say(s.length, ChalkTag);
        s.ring = Say(s.ring, ChalkTag);
        s.angle = Say(s.angle, ChalkTag);
        return s;
    }

    static void NoteChalk(List<ChalkSegment> segments, int first)
    {
        Say((float)(segments.Count - first), ChalkTag);
        for (int k = first; k < segments.Count; k++) segments[k] = SaySegment(segments[k]);
    }

    static bool CopyChalk(List<ChalkSegment> segments)
    {
        if (!Replaying) return false;
        var copy = new List<ChalkSegment>();
        int count = Mathf.RoundToInt(Say(0f, ChalkTag));
        for (int k = 0; k < count && Replaying; k++)
            copy.Add(SaySegment(new ChalkSegment { seed = (segments.Count + k) * 7 % 97 + 1 }));
        if (!decisions.Current.Finished) return false;
        segments.AddRange(copy);
        return true;
    }

    // Angles entre les six faces d'un cube (même penché ou en partie enfoncé) et les faces du bâti qu'il touche.
    static void BlockCreases(Dictionary<(Vector3Int, Vector3Int, Vector3Int), ChalkCrease> creases, ChalkWork work, Transform block, Vector3 origin)
    {
        Matrix4x4 matrix = block.localToWorldMatrix;
        Vector3[] corners = UnitCube.vertices;
        int[] triangles = UnitCube.triangles;
        var sides = new List<ChalkFace>();
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int k = 0; k + 2 < triangles.Length; k += 3)
        {
            var f = new ChalkFace
            {
                a = matrix.MultiplyPoint3x4(corners[triangles[k]]) - origin,
                b = matrix.MultiplyPoint3x4(corners[triangles[k + 1]]) - origin,
                c = matrix.MultiplyPoint3x4(corners[triangles[k + 2]]) - origin,
            };
            if (!PrepareFace(ref f)) continue;
            min = Vector3.Min(min, f.min);
            max = Vector3.Max(max, f.max);
            sides.Add(f);
        }
        var near = new HashSet<int>();
        Vector3Int lo = ChalkBlock(min - Vector3.one * ChalkPad), hi = ChalkBlock(max + Vector3.one * ChalkPad);
        for (int x = lo.x; x <= hi.x; x++)
            for (int y = lo.y; y <= hi.y; y++)
                for (int z = lo.z; z <= hi.z; z++)
                    if (work.blocks.TryGetValue(new Vector3Int(x, y, z), out var list)) near.UnionWith(list);
        foreach (int index in near)
        {
            ChalkFace g = work.faces[index];
            foreach (ChalkFace f in sides)
            {
                float dot = Vector3.Dot(f.normal, g.normal);
                if (dot > ChalkFlat || dot < -0.95f || !FacesNear(f, g)) continue;
                AddCrease(creases, f, g, dot, ChalkBlockMinFace);
            }
        }
    }

    // Cercle autour d'une colonne, au sol ('up' 1) ou au plafond (-1) : seulement les arcs où cette surface est vraiment là.
    static void AddRing(Maze m, List<ChalkSegment> result, Vector3 center, float radius, float up)
    {
        bool Seen(int k)
        {
            float angle = (k + 0.5f) * Mathf.PI * 2f / ChalkRingSamples;
            Vector3 p = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + 0.08f) + Vector3.up * (up * 0.1f);
            if (!m.CellAt(p, out int i, out int j) || m.Reserved(i, j) || m.InStructure(i, j)) return false;
            if (Physics.CheckSphere(p, 0.02f, ~0, QueryTriggerInteraction.Ignore)) return false;
            // (Les plafonds n'ont pas toujours de collision.)
            return Physics.Raycast(p, Vector3.down * up, 0.16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || up < 0f && Mathf.Abs(m.Ceil(i, j) - center.y) < 0.05f;
        }
        var seen = new bool[ChalkRingSamples];
        int gap = -1;
        for (int k = 0; k < ChalkRingSamples; k++) if (!(seen[k] = Seen(k))) gap = k;
        // Le plafond dessiné est un peu sous sa hauteur.
        Vector3 middle = center + Vector3.up * (up * ChalkGap - (up < 0f ? CeilingDrop : 0f));
        float ring = radius + ChalkGap, slice = Mathf.PI * 2f / ChalkRingSamples;
        void Arc(int first, int count)
        {
            if (count * slice * ring < ChalkBlockMinLength) return;
            result.Add(new ChalkSegment { from = middle, ring = ring, angle = first * slice, length = count * slice * ring, seed = result.Count * 7 % 97 + 1 });
        }
        if (gap < 0)
        {
            Arc(0, ChalkRingSamples);
            return;
        }
        // À partir d'un trou : aucun arc n'est coupé en deux.
        int run = 0;
        for (int k = 1; k <= ChalkRingSamples; k++)
        {
            int at = gap + k;
            if (seen[at % ChalkRingSamples]) { run++; continue; }
            if (run > 0) Arc(at - run, run);
            run = 0;
        }
    }
}
