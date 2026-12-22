using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// GDD 3.7 (V0.9.2, effet 2) : sous 50 de sérénité, des traits gris gribouillés apparaissent peu à peu sur les carreaux des damiers de
// l'Échiquier (sols et murs) : le contour d'un carreau de 1 m, tracé comme les traits des angles (shader ChalkLine). Chaque carreau a
// son seuil (ChalkSegment.reveal) : plus la sérénité baisse, plus il y en a. Invisibles au-dessus de 50, ils ne coûtent alors que
// leurs sommets (rassemblés hors de l'écran par le shader). Jamais dans une structure, un ravin ou un Hub. Purement visuel : tirage
// à part, rien d'autre ne change dans la zone.
public static partial class WorldBuilder
{
    // Carreaux tracés par cellule de 5 m : au sol, et sur chaque mur (une chance sur deux).
    const int TileScribblesFloor = 3;
    const double TileScribbleWallChance = 0.5;
    // Le contour est tracé un peu en retrait des joints, et les deux bouts de chaque côté dépassent (ChalkOvershoot).
    const float TileScribbleInset = 0.07f;
    // Le premier carreau apparaît un peu sous 50 de sérénité (seuil minimal), le dernier à 0.
    const float TileRevealMin = 0.06f;

    static IEnumerator AddTileScribbles(Maze m, ZoneRefs refs, List<ChalkSegment> result)
    {
        if (!GameRules.ChalkLines) yield break;
        var rnd = new System.Random(m.zone * 7717 + 431);
        Physics.SyncTransforms();
        int done = 0;
        for (int i = 0; i < m.N; i++)
            for (int j = 0; j < m.N; j++)
            {
                if (m.Reserved(i, j) || m.InStructure(i, j) || m.Void(i, j) || m.TerrainAt(i, j) != TerrainKind.Echiquier) continue;
                Vector3 c = m.Center(i, j);
                if (refs.ravineAt != null && refs.ravineAt(c)) continue;
                if (++done % 12 == 0) yield return null;
                float top = m.Ceil(i, j) - 0.3f;
                if (!Say(Physics.Raycast(new Vector3(c.x, top, c.z), Vector3.down, out RaycastHit ground, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && ground.normal.y >= 0.95f)) continue;
                float floor = Say(ground.point.y);
                for (int k = 0; k < TileScribblesFloor; k++)
                {
                    // Un carreau entier de la cellule (les carreaux sont bordés par les mètres entiers du monde).
                    float x = Mathf.Floor(c.x - 2f + rnd.Next(4)), z = Mathf.Floor(c.z - 2f + rnd.Next(4));
                    float reveal = Mathf.Lerp(TileRevealMin, 1f, (float)rnd.NextDouble());
                    if (FloorTileFree(x, z, floor)) AddTileSquare(result, new Vector3(x, floor + ChalkGap, z), Vector3.right, Vector3.forward, reveal);
                }
                for (int d = 0; d < 4; d++)
                {
                    bool pick = rnd.NextDouble() < TileScribbleWallChance;
                    int along = rnd.Next(4), row = rnd.Next(2);
                    float reveal = Mathf.Lerp(TileRevealMin, 1f, (float)rnd.NextDouble());
                    if (!pick || !HasWall(m, i, j, d)) continue;
                    Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(Mathf.Abs(DJ[d]), 0f, Mathf.Abs(DI[d]));
                    Vector3 axis = new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z));
                    // Un carreau de la ligne à 1 ou 2 m du sol, le long du mur ('u' : son bord, en mètres entiers).
                    float y = Mathf.Floor(floor) + 1f + row;
                    float u = Mathf.Floor(Vector3.Dot(c, side) - 2f + along);
                    Vector3 probe = c - side * Vector3.Dot(c, side) + side * (u + 0.5f);
                    probe.y = y + 0.5f;
                    if (!WallTileAt(probe, n, out float wallAt)) continue;
                    // Coin du carreau, dans le plan juste devant la face du mur.
                    Vector3 onWall = probe - side * 0.5f + Vector3.down * 0.5f + axis * (wallAt - Vector3.Dot(probe, axis)) - n * ChalkGap;
                    if (!WallTileFree(onWall, n, side)) continue;
                    AddTileSquare(result, onWall, side, Vector3.up, reveal);
                }
            }
    }

    // Le sol est là sous tout le carreau, plat, au même niveau, et rien n'est posé dessus.
    static bool FloorTileFree(float x, float z, float floor)
    {
        if (Known(100004, out bool said))
            return said;
        learning++;
        said = FloorTileFreeHere(x, z, floor);
        learning--;
        return Say(said, 100004);
    }

    static bool FloorTileFreeHere(float x, float z, float floor)
    {
        for (int k = 0; k < 5; k++)
        {
            float px = x + (k == 4 ? 0.5f : (k & 1) == 0 ? 0.1f : 0.9f), pz = z + (k == 4 ? 0.5f : (k & 2) == 0 ? 0.1f : 0.9f);
            if (!Physics.Raycast(new Vector3(px, floor + 0.5f, pz), Vector3.down, out RaycastHit hit, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.normal.y < 0.95f || Mathf.Abs(hit.point.y - floor) > 0.02f) return false;
        }
        return !Physics.CheckBox(new Vector3(x + 0.5f, floor + 0.35f, z + 0.5f), new Vector3(0.45f, 0.3f, 0.45f), Quaternion.identity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Le mur de la cellule, droit et plein, en face de 'probe' (milieu du carreau, à la hauteur du mur) ; 'wallAt' : sa face (x ou z).
    static bool WallTileAt(Vector3 probe, Vector3 n, out float wallAt)
    {
        wallAt = default;
        if (Known(100005, out bool said))
        {
            if (said) wallAt = Say(wallAt, 100005);
            return said;
        }
        learning++;
        said = WallTileAtHere(probe, n, out wallAt);
        learning--;
        said = Say(said, 100005);
        if (said) wallAt = Say(wallAt, 100005);
        return said;
    }

    static bool WallTileAtHere(Vector3 probe, Vector3 n, out float wallAt)
    {
        wallAt = 0f;
        if (!Physics.Raycast(probe, n, out RaycastHit hit, Cell * 0.5f + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || Vector3.Dot(hit.normal, -n) < 0.98f) return false;
        wallAt = n.x != 0f ? hit.point.x : hit.point.z;
        return true;
    }

    // Tout le carreau sur la même face de mur, et rien devant.
    static bool WallTileFree(Vector3 corner, Vector3 n, Vector3 side)
    {
        if (Known(100006, out bool said))
            return said;
        learning++;
        said = WallTileFreeHere(corner, n, side);
        learning--;
        return Say(said, 100006);
    }

    static bool WallTileFreeHere(Vector3 corner, Vector3 n, Vector3 side)
    {
        for (int k = 0; k < 5; k++)
        {
            float a = k == 4 ? 0.5f : (k & 1) == 0 ? 0.1f : 0.9f, b = k == 4 ? 0.5f : (k & 2) == 0 ? 0.1f : 0.9f;
            Vector3 p = corner + side * a + Vector3.up * b;
            if (!Physics.Raycast(p - n * 0.4f, n, out RaycastHit hit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || Vector3.Dot(hit.normal, -n) < 0.98f || Mathf.Abs(hit.distance - 0.4f - ChalkGap) > 0.03f) return false;
        }
        Vector3 middle = corner + side * 0.5f + Vector3.up * 0.5f - n * 0.3f;
        Vector3 half = side * 0.45f + Vector3.up * 0.45f + new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z)) * 0.22f;
        return !Physics.CheckBox(middle, half, Quaternion.identity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    // Contour d'un carreau de 1 m ('origin' : son coin, 'u' et 'v' : ses deux côtés).
    static void AddTileSquare(List<ChalkSegment> result, Vector3 origin, Vector3 u, Vector3 v, float reveal)
    {
        float a = TileScribbleInset, b = 1f - TileScribbleInset, length = b - a;
        void Side(Vector3 from, Vector3 dir) =>
            result.Add(new ChalkSegment { from = from, dir = dir, length = length, seed = result.Count * 7 % 97 + 1, reveal = reveal });
        Side(origin + u * a + v * a, u);
        Side(origin + u * b + v * a, v);
        Side(origin + u * b + v * b, -u);
        Side(origin + u * a + v * b, -v);
    }
}
