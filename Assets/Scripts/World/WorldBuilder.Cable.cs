using System.Collections.Generic;
using UnityEngine;

// Câbles des glyphes : tubes posés au sol, du glyphe à la porte de la Neutral Room. Ils suivent les escaliers, montent et descendent
// à la verticale le long des bords (salles surélevées, fosses), et tous leurs angles sont arrondis.
public static partial class WorldBuilder
{
    const float CableRadius = CableWidth * 0.5f;
    const int CableSides = 8;
    // Rayon des angles ; écart (axe du câble) au bord d'un niveau, pour que l'arrondi ne coupe pas l'arête ; distance sur laquelle le
    // câble se décolle du sol avant ce bord.
    const float CableBend = 0.12f, CableEdgeGap = 0.06f, CableEdgeRun = 0.3f;
    // Relevé du sol : pas le plus grand, pas le plus fin (position d'un bord), plus petite marche verticale.
    const float CableProbeStep = 0.5f, CableProbeFine = 0.012f, CableLedge = 0.06f;
    // Près du passage d'une cellule à l'autre, le dessus d'un linteau n'est pas un sol.
    const float CableLintelReach = 0.3f;

    // Noms des maillages de collision des escaliers dont la pente passe une marche plus bas que le nez des marches (fosses, cellules à
    // escaliers). Celle des fosses part 5 cm au-dessus du sol (AddRamp).
    const string SunkRamp = "RampeBasse", SunkCellRamp = "RampeCellule";
    const float RampToe = 0.05f;

    // Hauteur visible de ce sol : sur un escalier, le câble repose sur le nez des marches.
    static float CableSurface(RaycastHit hit)
    {
        float y = hit.point.y, up = hit.normal.y;
        if (up > 0.99f || up < 0.3f) return y;
        string ramp = hit.collider is MeshCollider mc && mc.sharedMesh != null ? mc.sharedMesh.name : "";
        if (ramp == SunkRamp || ramp == SunkCellRamp)
        {
            Bounds b = hit.collider.bounds;
            if (ramp == SunkRamp) y -= RampToe * Mathf.InverseLerp(b.max.y, b.min.y, y);
            y = Mathf.Min(y + StepDepth * Mathf.Sqrt(1f - up * up) / up, b.max.y);
        }
        // En pente, l'axe est un peu plus haut pour la même distance au sol.
        return y + CableRadius * (1f / up - 1f);
    }

    static Renderer BuildCable(Maze m, Transform parent, Transform structure, Vector2Int cell, Vector3 glyphPos, Vector3 toWall, int[,] towardDoor, Vector3 doorEdge, float lateral)
    {
        Vector3 wallFoot = new Vector3(glyphPos.x, 0f, glyphPos.z) - toWall * 0.03f;
        bool plinth = m.TerrainAt(cell.x, cell.y) == TerrainKind.Blockhaus;
        // Plinthe du Blockhaus : le câble passe devant.
        Vector3 floorStart = plinth ? wallFoot - toWall * (PlinthRelief + 0.01f) : wallFoot;
        var route = new List<Vector3> { floorStart };
        Vector2Int c = cell;
        for (int guard = 0; guard < m.N * m.N && towardDoor[c.x, c.y] >= 0 && towardDoor[c.x, c.y] < 4; guard++)
        {
            route.Add(m.Center(c.x, c.y));
            int d = towardDoor[c.x, c.y];
            c += new Vector2Int(DI[d], DJ[d]);
        }
        route.Add(m.Center(c.x, c.y));
        route.Add(new Vector3(doorEdge.x + lateral * 3f, 0f, doorEdge.z - CableFrontOfDoor));

        Vector3 Side(int i)
        {
            Vector3 d = route[Mathf.Min(i + 1, route.Count - 1)] - route[Mathf.Max(i - 1, 0)];
            return d.sqrMagnitude > 0.001f ? Vector3.Cross(Vector3.up, d).normalized : Vector3.Cross(Vector3.up, toWall);
        }

        // Le tracé, décalé de 'lateral' pour que les trois câbles ne se confondent pas là où ils se rejoignent (sauf au pied du mur :
        // le câble y tombe droit) ; V0.8.9 : il contourne les Tours et le Donjon (cimetières du Château).
        var line = new List<Vector3>();
        for (int i = 0; i < route.Count; i++) line.Add(i == 0 ? route[i] : route[i] + Side(i) * lateral);
        foreach (var (center, radius) in m.cableObstacles) line = CableAround(m, line, center, radius + CableTowerClear + lateral);

        var points = new List<Vector3> { new Vector3(wallFoot.x, glyphPos.y - 0.8f, wallFoot.z) };
        if (plinth)
        {
            float foot = CableHeight(m, floorStart, structure) + PlinthHeight + 0.04f;
            points.Add(new Vector3(wallFoot.x, foot + 0.1f, wallFoot.z));
            points.Add(new Vector3(floorStart.x, foot, floorStart.z));
        }
        for (int i = 0; i < line.Count - 1; i++) CableSpan(m, structure, line[i], line[i + 1], points);

        points = RoundCorners(SimplifyPath(points, 0.008f));
        for (int i = 0; i < points.Count - 1; i++) cableSpans.Add((points[i], points[i + 1]));
        points = SinkEnd(points, out var radii);
        var renderer = CableTube(parent, points, radii, out float[] along);
        renderer.gameObject.AddComponent<CablePulse>().Init(renderer, points, along);
        return renderer;
    }

    // Câble rond le long de 'corners' (repère de 'parent'), angles arrondis (écran de la Control Room).
    public static Renderer RoundCable(Transform parent, List<Vector3> corners)
    {
        var points = RoundCorners(corners);
        return CableTube(parent, points, points.ConvertAll(p => CableRadius), out _);
    }

    // Câbles de la zone en cours : ni cube gris, ni colonne dessus.
    static readonly List<(Vector3 a, Vector3 b)> cableSpans = new List<(Vector3, Vector3)>();
    const float CableDecorGap = 0.1f;

    // Décor de rayon 'radius' (à plat), de la hauteur 'low' à 'high', trop près d'un câble ?
    static bool NearCable(Vector3 p, float radius, float low, float high)
    {
        if (Known(100003, out bool said))
            return said;
        learning++;
        said = NearCableHere(p, radius, low, high);
        learning--;
        return Say(said, 100003);
    }

    static bool NearCableHere(Vector3 p, float radius, float low, float high)
    {
        float reach = radius + CableRadius + CableDecorGap;
        foreach (var (a, b) in cableSpans)
        {
            if (Mathf.Max(a.y, b.y) < low - CableDecorGap || Mathf.Min(a.y, b.y) > high + CableDecorGap) continue;
            if (Mathf.Min(a.x, b.x) > p.x + reach || Mathf.Max(a.x, b.x) < p.x - reach || Mathf.Min(a.z, b.z) > p.z + reach || Mathf.Max(a.z, b.z) < p.z - reach) continue;
            float dx = b.x - a.x, dz = b.z - a.z, length = dx * dx + dz * dz;
            float t = length > 1e-6f ? Mathf.Clamp01(((p.x - a.x) * dx + (p.z - a.z) * dz) / length) : 0f;
            float ox = a.x + dx * t - p.x, oz = a.z + dz * t - p.z;
            if (ox * ox + oz * oz < reach * reach) return true;
        }
        return false;
    }

    // Sol sous un point du tracé, sans les linteaux des passages.
    static float CableHeight(Maze m, Vector3 p, Transform structure)
    {
        float y = CableGround(m, p, structure);
        Vector3 local = p - m.origin;
        for (int axis = 0; axis < 2; axis++)
        {
            float v = (axis == 0 ? local.x : local.z) / Cell, off = (v - Mathf.Round(v)) * Cell;
            if (Mathf.Abs(off) > CableLintelReach) continue;
            Vector3 n = axis == 0 ? Vector3.right : Vector3.forward, middle = p - n * off;
            float reach = CableLintelReach + 0.05f;
            y = Mathf.Min(y, Mathf.Max(CableGround(m, middle - n * reach, structure), CableGround(m, middle + n * reach, structure)) + 0.02f);
        }
        return y;
    }

    // Morceau droit (à plat) du tracé : relevé du sol, plus fin là où il change, puis passages verticaux.
    static void CableSpan(Maze m, Transform structure, Vector3 a, Vector3 b, List<Vector3> points)
    {
        float length = Flat(b - a);
        if (length < 0.01f) return;
        Vector3 dir = new Vector3(b.x - a.x, 0f, b.z - a.z) / length;
        float Height(float s) => CableHeight(m, a + dir * s, structure);
        var ground = new List<Vector2>();   // distance, hauteur du sol
        void Refine(Vector2 p, Vector2 q)
        {
            if (q.x - p.x > CableProbeFine)
            {
                float s = (p.x + q.x) * 0.5f;
                var middle = new Vector2(s, Height(s));
                if (Mathf.Abs(middle.y - (p.y + q.y) * 0.5f) > 0.01f)
                {
                    Refine(p, middle);
                    Refine(middle, q);
                    return;
                }
            }
            ground.Add(q);
        }
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / CableProbeStep));
        var last = new Vector2(0f, Height(0f));
        ground.Add(last);
        for (int k = 1; k <= steps; k++)
        {
            float s = length * k / steps;
            var next = new Vector2(s, Height(s));
            Refine(last, next);
            last = next;
        }

        // Bords verticaux.
        var ledges = new List<(float at, float before, float after)>();
        for (int k = 1; k < ground.Count; k++)
            if (ground[k].x - ground[k - 1].x <= CableProbeFine * 1.01f && Mathf.Abs(ground[k].y - ground[k - 1].y) > CableLedge)
                ledges.Add(((ground[k].x + ground[k - 1].x) * 0.5f, ground[k - 1].y, ground[k].y));
        // Place avant ou après un bord, jusqu'au bord voisin.
        float Run(int k, float most)
        {
            if (k > 0) most = Mathf.Min(most, (ledges[k].at - ledges[k - 1].at) * 0.45f);
            if (k < ledges.Count - 1) most = Mathf.Min(most, (ledges[k + 1].at - ledges[k].at) * 0.45f);
            return most;
        }
        var path = new List<Vector2>();
        int ledge = 0;
        foreach (var g in ground)
        {
            while (ledge < ledges.Count && ledges[ledge].at < g.x) AddLedge(ledge++);
            // Trop près d'un bord : remplacé par le passage vertical.
            bool near = false;
            for (int k = 0; k < ledges.Count && !near; k++)
                near = Mathf.Abs(g.x - ledges[k].at) <= Run(k, g.x < ledges[k].at == ledges[k].before > ledges[k].after ? CableEdgeRun : CableEdgeGap);
            if (!near) path.Add(new Vector2(g.x, g.y + CableRadius));
        }
        void AddLedge(int k)
        {
            var l = ledges[k];
            bool up = l.after > l.before;
            float high = Mathf.Max(l.before, l.after), low = Mathf.Min(l.before, l.after), sign = up ? -1f : 1f;
            var top = new Vector2(l.at + sign * Run(k, CableEdgeGap), high + CableEdgeGap);
            var foot = new Vector2(top.x, low + CableRadius);
            float clear = Mathf.Clamp(l.at - sign * Run(k, CableEdgeRun), 0f, length);
            var lift = new Vector2(clear, Height(clear) + CableRadius);
            if (up) { path.Add(foot); path.Add(top); path.Add(lift); }
            else { path.Add(lift); path.Add(top); path.Add(foot); }
        }
        foreach (var p in path) points.Add(new Vector3(a.x + dir.x * p.x, p.y, a.z + dir.z * p.x));
    }

    // Retire les points presque alignés avec leurs voisins gardés (à 'tolerance' mètres près).
    static List<Vector3> SimplifyPath(List<Vector3> points, float tolerance)
    {
        var result = new List<Vector3> { points[0] };
        int from = 0;
        while (from < points.Count - 1)
        {
            int to = from + 1;
            for (int end = from + 2; end < points.Count; end++)
            {
                Vector3 d = points[end] - points[from];
                float length = d.sqrMagnitude;
                bool straight = length > 1e-6f;
                for (int k = from + 1; k < end && straight; k++)
                {
                    float t = Vector3.Dot(points[k] - points[from], d) / length;
                    straight = t >= 0f && t <= 1f && (points[from] + d * t - points[k]).sqrMagnitude < tolerance * tolerance;
                }
                if (!straight) break;
                to = end;
            }
            if ((points[to] - result[result.Count - 1]).sqrMagnitude > 1e-5f) result.Add(points[to]);
            from = to;
        }
        return result;
    }

    static List<Vector3> RoundCorners(List<Vector3> points)
    {
        var result = new List<Vector3> { points[0] };
        for (int i = 1; i < points.Count - 1; i++)
        {
            Vector3 p = points[i], back = points[i - 1] - p, ahead = points[i + 1] - p;
            float angle = 180f - Vector3.Angle(back, ahead);
            if (angle < 4f) { result.Add(p); continue; }
            float cut = Mathf.Min(CableBend * Mathf.Tan(Mathf.Min(angle, 150f) * 0.5f * Mathf.Deg2Rad), Mathf.Min(back.magnitude, ahead.magnitude) * 0.48f);
            Vector3 a = p + back.normalized * cut, b = p + ahead.normalized * cut;
            int steps = Mathf.Clamp(Mathf.CeilToInt(angle / 12f), 2, 10);
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                result.Add(Vector3.Lerp(Vector3.Lerp(a, p, t), Vector3.Lerp(p, b, t), t));
            }
        }
        result.Add(points[points.Count - 1]);
        return result;
    }

    // Devant la porte, le câble s'affine et s'enfonce dans le sol.
    static List<Vector3> SinkEnd(List<Vector3> points, out List<float> radii)
    {
        var result = new List<Vector3>();
        radii = new List<float>();
        float run = 0f;
        for (int i = points.Count - 1; i >= 0; i--)
        {
            int steps = 1;
            float length = i > 0 ? Vector3.Distance(points[i], points[i - 1]) : 0f;
            if (run < CableSinkLength) steps = Mathf.Max(1, Mathf.CeilToInt(length / CableSinkStep));
            for (int s = 0; s < steps; s++)
            {
                float sink = Mathf.Clamp01(1f - (run + length * s / steps) / CableSinkLength);
                Vector3 p = i > 0 ? Vector3.Lerp(points[i], points[i - 1], s / (float)steps) : points[i];
                result.Add(p + Vector3.down * ((CableWidth + CableSinkDepth) * sink * sink));
                radii.Add(CableRadius * Mathf.Lerp(1f, CableEndWidth, sink));
            }
            run += length;
        }
        result.Reverse();
        radii.Reverse();
        return result;
    }

    static Renderer CableTube(Transform parent, List<Vector3> points, List<float> radii, out float[] along)
    {
        int n = points.Count;
        var vertices = new Vector3[n * CableSides + 1];
        var normals = new Vector3[vertices.Length];
        // Distance depuis le glyphe (allumage progressif).
        var uv = new Vector2[vertices.Length];
        along = new float[n];
        var triangles = new int[(n - 1) * CableSides * 6 + CableSides * 3];
        Vector3 Dir(int i) => (points[Mathf.Min(i + 1, n - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
        Vector3 forward = Dir(0), up = Vector3.Cross(forward, Mathf.Abs(forward.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        for (int i = 0; i < n; i++)
        {
            // Le repère tourne avec le câble, sans torsion.
            if (i > 0) along[i] = along[i - 1] + Vector3.Distance(points[i], points[i - 1]);
            Vector3 d = Dir(i);
            up = Quaternion.FromToRotation(forward, d) * up;
            up = (up - d * Vector3.Dot(up, d)).normalized;
            forward = d;
            Vector3 side = Vector3.Cross(d, up);
            for (int k = 0; k < CableSides; k++)
            {
                float angle = k * Mathf.PI * 2f / CableSides;
                Vector3 normal = up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                vertices[i * CableSides + k] = points[i] + normal * radii[i];
                normals[i * CableSides + k] = normal;
                uv[i * CableSides + k] = new Vector2(along[i], 0f);
            }
        }
        int t = 0;
        for (int i = 0; i < n - 1; i++)
            for (int k = 0; k < CableSides; k++)
            {
                int a = i * CableSides + k, b = i * CableSides + (k + 1) % CableSides;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + CableSides;
                triangles[t++] = b; triangles[t++] = b + CableSides; triangles[t++] = a + CableSides;
            }
        // Bout fermé, sous le glyphe (l'autre est sous le sol).
        int cap = n * CableSides;
        vertices[cap] = points[0];
        normals[cap] = -Dir(0);
        for (int k = 0; k < CableSides; k++) { triangles[t++] = cap; triangles[t++] = (k + 1) % CableSides; triangles[t++] = k; }
        var mesh = new Mesh { name = "Cable" };
        if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        var go = GameArt.MeshObject("Cable", parent, mesh, Glyph.RoundCableMaterial(false));
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }
}
