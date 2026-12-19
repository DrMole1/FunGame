using System.Collections.Generic;
using UnityEngine;

// Ravins sans fin (GameRules.EndlessRavines : false pour revenir aux ravins arrêtés par le mur du bord de la zone) : le ravin du
// Blockhaus et la douve du Château se prolongent à l'est et à l'ouest, au-delà des bords de la zone, jusque dans le brouillard.
// - Au-delà du bord, la dernière colonne de la zone est répétée : des cellules "fictives" (i < 0 ou i >= N) prolongent les façades
//   (fenêtres, blocs en relief, néons, remparts, tours décoratives). Rien n'y est praticable ; une paroi invisible les ferme au bord.
// - Un ravin qui butait contre le bord nord tourne vers l'est ou l'ouest : il contourne la structure si elle touche ce bord de la zone,
//   sinon il traverse l'Échiquier le long du bord nord. Jamais au-delà du nord : la zone suivante s'y trouve. (Aucune structure ne touche
//   le bord sud.)
// Tout est tiré de la graine chez chaque joueur : rien sur le réseau.
public static partial class WorldBuilder
{
    static int RavineReachCells => GameRules.EndlessRavines ? GameRules.EndlessRavineCells : 0;

    // Colonne de la zone qui donne sa nature à la colonne 'i' (la plus proche, au-delà des bords est et ouest).
    static int EdgeCol(Maze m, int i) => GameRules.EndlessRavines ? Mathf.Clamp(i, 0, m.N - 1) : i;
    static Vector2Int EdgeCell(Maze m, Vector2Int c) => new Vector2Int(EdgeCol(m, c.x), c.y);
    static bool Beyond(Maze m, Vector2Int c) => c.x < 0 || c.x >= m.N;

    // Bout du prolongement, dans le brouillard : aucune paroi.
    static bool PastRavineEnd(Maze m, Vector2Int c) => GameRules.EndlessRavines && (c.x < -RavineReachCells || c.x >= m.N + RavineReachCells);

    // Les cellules d'un ravin et leur prolongement.
    static HashSet<Vector2Int> WithRavineEnds(Maze m, HashSet<Vector2Int> cells)
    {
        if (!GameRules.EndlessRavines) return cells;
        var all = new HashSet<Vector2Int>(cells);
        for (int j = 0; j < m.N; j++)
            for (int k = 1; k <= RavineReachCells; k++)
            {
                if (cells.Contains(new Vector2Int(0, j))) all.Add(new Vector2Int(-k, j));
                if (cells.Contains(new Vector2Int(m.N - 1, j))) all.Add(new Vector2Int(m.N - 1 + k, j));
            }
        return all;
    }

    // Bords est et ouest des cellules d'un ravin : ni mur ni poteau (BuildGeometry, StructureShell).
    static void OpenRavineEnds(Maze m, HashSet<Vector2Int> cells)
    {
        if (!GameRules.EndlessRavines) return;
        foreach (var c in cells) if (c.x == 0 || c.x == m.N - 1) m.openEdge.Add(c);
    }

    // Paroi invisible au bord de la zone, du fond du ravin à 'top'.
    static void CloseRavineEnds(Maze m, Kit kit, float top)
    {
        foreach (var c in m.openEdge)
            kit.Collider(m.Center(c.x, c.y) + new Vector3((c.x == 0 ? -0.5f : 0.5f) * Cell, (top - RavineReach) * 0.5f, 0f), new Vector3(Wall, top + RavineReach, Cell + Wall));
    }

    // Structure qui touche le bord nord sans toucher les bords est et ouest : le ravin ('depth' cellules de large) traverse l'Échiquier
    // le long du bord nord, des deux côtés. Retourne les colonnes d'une structure dans un angle : son ravin la contourne par le nord.
    static List<int> TurnRavines(Maze m, int depth)
    {
        var around = new List<int>();
        if (!GameRules.EndlessRavines) return around;
        int n = m.N, row = n - 1;
        var runs = new List<(int a, int b)>();
        for (int i = 0; i < n; i++)
        {
            if (!m.structure[i, row]) continue;
            int a = i;
            while (i + 1 < n && m.structure[i + 1, row]) i++;
            runs.Add((a, i));
        }
        foreach (var (a, b) in runs)
        {
            if (a == 0 && b == n - 1) continue;
            if (a == 0 || b == n - 1)
            {
                for (int i = a; i <= b; i++) around.Add(i);
                continue;
            }
            foreach (int step in new[] { -1, 1 })
                for (int i = step < 0 ? a - 1 : b + 1; i >= 0 && i < n && !m.structure[i, row]; i += step)
                    for (int j = n - depth; j < n; j++)
                        if (!m.Reserved(i, j)) m.structure[i, j] = true;
        }
        return around;
    }

    // Néons des fausses fenêtres du prolongement, aux étages du Blockhaus (comme ceux des vraies), sans lumière : rien de praticable
    // à éclairer, et aucune lampe de plus à calculer.
    static void AddRavineEndNeons(Maze m, HashSet<Vector2Int> cells, List<Vector2Int> sorted, Transform root)
    {
        var rnd = new System.Random(m.zone * 6007 + 11);
        var parent = new GameObject("NeonsRavin_Z" + m.zone).transform;
        parent.SetParent(root, false);
        foreach (var c in sorted)
        {
            if (!Beyond(m, c)) continue;
            foreach (int d in new[] { 2, 3 })
            {
                var nb = new Vector2Int(c.x, c.y + DJ[d]);
                if (cells.Contains(nb) || !m.InStructure(EdgeCol(m, nb.x), nb.y)) continue;
                Vector3 dir = new Vector3(0f, 0f, DJ[d]);
                foreach (float level in StoreyLevels)
                    AddWallNeon(parent, m.Center(c.x, c.y) + dir * (Cell * 0.5f - Wall * 0.5f - 0.06f) + Vector3.up * (level + WindowHigh + 0.45f), -dir, 8f, 1f, rnd, RavineNeonScale)
                        .MakeLightless();
            }
        }
    }

    // Tours décoratives derrière les remparts prolongés : la rangée continue, une par cellule.
    static List<(KremlinTower tower, float baseY)> RavineEndTowers(Maze m, ChateauPlan plan)
    {
        var list = new List<(KremlinTower, float)>();
        var rnd = new System.Random(m.zone * 4099 + 29);
        foreach (int edge in new[] { 0, m.N - 1 })
            for (int j = 0; j < m.N; j++)
            {
                if (!m.InStructure(edge, j) || plan.site.dist[edge, j] != MoatCells + 2) continue;
                Vector3 toward = Vector3.zero;
                foreach (int s in new[] { -1, 1 })
                    if (plan.rampart.Contains(new Vector2Int(edge, j + s))) toward += Vector3.forward * s;
                if (toward == Vector3.zero) continue;
                for (int k = 1; k <= RavineReachCells; k++)
                {
                    var cell = new Vector2Int(edge == 0 ? -k : edge + k, j);
                    float radius = Rand(rnd, 1.8f, 2.3f) * KremlinScale;
                    list.Add((new KremlinTower { p = m.Center(cell.x, cell.y) + toward * KremlinTowardRampart, cell = cell, radius = radius,
                        body = Rand(rnd, 10f, 14f) * KremlinBodyScale, roofRadius = radius, roofGrow = 1f }, HallHeight + RoofSlab));
                }
            }
        return list;
    }
}
