using System.Collections.Generic;
using UnityEngine;

// V0.8.6 (11.2) : salles Haute Unique. Dans l'Échiquier (hors des structures), 40 % des salles de plus de 25 m de haut sont des
// salles Haute Unique : carrées (20 m de côté, 4 x 4 cellules), de 26 m à la hauteur maximale de la zone, chacune d'après l'un des
// 8 schémas du GDD (jamais deux fois le même dans une zone), tourné d'un quart de tour au hasard :
// - rez-de-chaussée au niveau du sol du Hub, 1er étage à 8 m, 2e étage à 16 m ;
// - escaliers suspendus (rallongés pour rester praticables : le schéma les dessine trop courts pour monter 8 m), ponts sous lesquels on
//   passe (2,4 m de large au 1er étage, 1,2 m au 2e) ;
// - aucune rambarde sur les dalles et les ponts des deux étages (seuls les escaliers en ont) ;
// - entrées possibles (bleu) toutes au rez-de-chaussée, au moins deux ouvertes ; elles peuvent porter une arche ;
// - 1 ou 2 Super Monticules sur les 4 emplacements (croix rouges), comptés dans le total de la zone ; des monticules au sol ;
// - colonnes, sphères fantomatiques et pièces d'échecs décoratives.
// Repère des schémas : X vers l'est, Y vers le sud, de 0 à 20 m (comme la Salle du Tableau, dont les outils de dessin sont repris).
// Tout dépend de la graine : identique chez tous les joueurs, sans aucun message réseau.
public static partial class WorldBuilder
{
    const int HighCells = 4;

    internal class HighRoom
    {
        public RectInt rect;
        public int schema, rot;
        public float ceil;
        public readonly List<int> supers = new List<int>();
    }

    // Les 8 schémas (page 77 du GDD), une entrée par élément, séparées par ';' :
    // "1|2 x0 y0 x1 y1" : dalle du 1er ou du 2e étage ; "b1|b2 ..." : pont (sans colonne) ;
    // "s xPied yPied xHaut yHaut de à" : escalier suspendu, du niveau 'de' au niveau 'à' (0 : sol, 1 : 1er, 2 : 2e) ;
    // "d N|S|E|W c" : entrée possible, cellule c (0 à 3) du mur (de l'ouest vers l'est, du nord vers le sud) ;
    // "x x y niveau" : emplacement de Super Monticule.
    static readonly string[] HighSchemaData =
    {
        "1 3.8 2.1 11.3 4.3;1 11.3 0 12.8 4.3;b1 12.8 1.2 15.8 3.6;1 15.8 0 20 4.3;b1 3.55 4.3 5.95 10.5;1 0 10.5 6.2 13.3;1 4.7 13.3 6.2 20;b1 6.2 13.3 13 15.7;1 13 10.5 20 18.2;1 17 18.2 20 20;2 0 12.2 4.7 20;2 14.7 7.3 18 17.2;2 18 7.3 20 11.7;b2 4.7 15.65 14.7 16.85;s 3.8 1.05 11.3 1.05 0 1;s 9.5 19.1 17 19.1 0 1;s 19 19 19 11.7 1 2;d W 0;d W 1;d N 0;d N 2;d E 1;d S 1;x 18.4 2.7 1;x 18.5 9 2;x 1.6 11.9 1;x 2 17.5 2",
        "1 7 6.3 10.5 10.2;1 5 10.2 10.5 20;b1 10.5 7 14.5 9.4;1 14.5 6.1 20 10.2;b1 10.5 15.9 14.5 18.3;1 14.5 14.3 16.6 20;1 18.5 14.3 20 20;1 16.6 18.3 18.5 20;2 11.4 0 18 2.5;2 18 0 20 1.5;2 11.4 2.5 18 4.1;2 16.8 4.1 18 6.1;2 0 2 7.8 5.3;b2 7.8 2.25 11.4 3.45;b2 3.3 5.3 4.5 10.5;2 0 10.5 6.1 13.3;b2 1.35 13.3 2.55 16.8;2 0 16.8 7.2 18.1;2 0 18.1 2.3 20;s 6 2.7 6 10.2 0 1;s 19 9 19 1.5 1 2;s 17.55 10.8 17.55 18.3 0 1;s 9.5 19 2.3 19 1 2;d N 0;d N 1;d W 1;d W 3;d E 2;d S 2;x 13 1.3 2;x 1.6 3.6 2;x 16.4 8.4 1;x 4.5 11.95 2",
        "1 0 0 9.5 2.2;1 0 2.2 16.5 4.6;b1 6.2 4.6 8.6 10;b1 13.8 4.6 16.2 9.6;1 0 10 9.6 13.4;1 4.2 13.4 9.6 14.5;1 4.2 14.5 5.6 16.4;1 4.2 16.4 9.6 20;b1 9.6 12.4 14.3 14.8;1 14.3 9.6 20 14.8;2 0 0 5 7.8;b2 5 6.45 16.5 7.65;2 16.5 5.7 20 17.4;2 2.05 17.4 11.6 20;2 0 18.4 2.05 20;2 11.6 17.4 16.3 18.1;2 16.3 17.4 20 20;2 2.3 13.4 4.9 17.4;s 17 1.1 9.5 1.1 0 1;s 1.15 11 1.15 18.4 1 2;s 13.1 15.45 5.6 15.45 0 1;d N 3;d E 0;d W 1;d S 2;x 7 1.2 1;x 1.6 2.4 2;x 5 11.6 1;x 18.4 11.2 2",
        "1 0 7 2.1 13.5;1 3.9 7 6.2 13.5;1 2.1 7 3.9 9.9;b1 6.2 6.4 14.7 8.8;b1 6.2 11.65 14.7 14.05;1 14.7 0 20 3.6;b1 17 3.6 19.4 7;1 14.7 7 20 8.1;1 14.7 8.1 18.1 13.8;b1 14.8 13.8 17.2 17.3;1 11 17.3 17.7 18;1 15 18 17.7 20;2 2.15 0 8.6 2.9;2 0 0 2.15 1.5;2 8.6 2.2 10.8 2.9;2 2.15 2.9 3.7 7;b2 7.05 2.9 8.25 15.8;2 0 15.8 8.3 20;s 1.25 9 1.25 1.5 1 2;s 3 17.4 3 9.9 0 1;s 19 15.6 19 8.1 0 1;s 7.5 19 15 19 0 1;s 16.1 1.1 8.6 1.1 1 2;d E 1;d W 2;d E 3;d S 3;x 4.8 1.9 2;x 18.5 1.8 1;x 16.4 11.2 1;x 1.7 18.3 2",
        "1 13 0 20 4.4;b1 13.15 4.4 15.55 9.9;1 0 6.9 4.4 8.7;1 0 8.7 8.3 10;1 5.3 10 8.3 15.6;1 0 12.3 5.3 15.6;b1 8.3 13.1 13.1 15.5;1 13.1 9.9 20 15.6;1 16.8 15.6 20 20;2 0 0 9 3.2;b2 1.45 3.2 2.65 10;2 0 10 5.3 20;2 15.7 8.8 20 13.2;b2 5.3 11.35 15.7 12.55;s 11.9 7.8 4.4 7.8 0 1;s 16.5 1 9 1 1 2;s 9.3 16.5 16.8 16.5 0 1;d W 0;d E 1;d S 1;d S 2;x 18.3 2.6 1;x 18.3 11 2;x 18.5 14.5 1;x 1.7 16.3 2",
        "1 4 4 10.5 7.8;1 4 9.6 10.5 10.8;b1 10.5 7.35 15.9 9.75;b1 6.5 10.8 8.9 15.8;1 3.9 15.8 10.5 18.05;1 3.9 18.05 6.8 20;1 15.9 8 20 15;2 6.1 0 9.9 7;b2 9.9 1.4 14.2 2.6;2 14.2 0 20 3.5;b2 14.3 3.5 15.5 9.4;2 12.8 9.4 20 13.6;2 0 4.8 3 13.9;b2 3 4.95 6.1 6.15;b2 3 11.9 12.8 13.1;s 3 8.7 10.4 8.7 0 1;s 14.3 18.95 6.8 18.95 0 1;s 19 11 19 3.5 1 2;d N 0;d N 2;d W 0;d W 3;d S 0;d S 3;d E 3;x 5.5 5.9 1;x 1.6 9.2 2;x 18.4 12 2;x 5.3 17.4 1",
        "1 0 0 10.8 4.3;1 10.8 2.1 17 4.3;b1 5.05 4.3 7.45 12.2;b1 14.75 4.3 17.15 8;1 13.8 8 18.1 14.6;1 18.1 8 20 8.6;1 3.2 12.2 7.8 16.9;b1 7.8 12.2 13.8 14.6;2 0 8.3 2.1 14;2 3.9 8.3 4.4 14;2 2.1 9.3 3.9 14;b2 4.4 9.5 9.2 10.7;2 9.2 7.9 12.6 20;s 17.8 1.05 10.8 1.05 0 1;s 3 1.8 3 9.3 1 2;s 19 16.1 19 8.6 0 1;d N 3;d E 0;d E 1;d E 3;d W 1;d W 3;d S 0;d S 1;d S 3;x 9.2 2.8 1;x 10.9 11.8 2;x 15.2 11.6 1;x 6 15.3 1",
        "1 6.3 3.6 9.9 8.8;1 11.7 3.6 14 8.8;1 6.3 8.8 14 11.4;b1 6.4 11 8.8 14.5;1 0 14.5 9 20;2 3.7 0 8.5 4.8;b2 4.35 4.8 5.55 7.3;2 0 7.3 8.5 10.2;b2 8.5 8.4 16.7 9.6;2 16.7 7.3 20 16.2;s 10.8 1.3 10.8 8.8 0 1;s 3.4 17.7 3.4 10.2 1 2;s 16.5 16.5 9 16.5 0 1;d N 0;d N 2;d N 3;d W 0;d W 2;d E 0;d E 3;d S 2;d S 3;x 6.5 2.1 2;x 12.6 9.9 1;x 18.4 12.8 2;x 6.3 17.6 1"
    };

    class HighSlab { public Rect r; public int level; public bool bridge; }
    class HighStairDef { public Vector2 foot, head; public int from, to; }
    class HighSchema
    {
        public readonly List<HighSlab> slabs = new List<HighSlab>();
        public readonly List<HighStairDef> stairs = new List<HighStairDef>();
        public readonly List<(int i, int j, int dir)> doors = new List<(int, int, int)>();
        public readonly List<(Vector2 p, int level)> crosses = new List<(Vector2, int)>();
    }

    static HighSchema[] highSchemas;

    static HighSchema[] HighSchemas
    {
        get
        {
            if (highSchemas != null) return highSchemas;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            highSchemas = new HighSchema[HighSchemaData.Length];
            for (int k = 0; k < HighSchemaData.Length; k++)
            {
                var s = highSchemas[k] = new HighSchema();
                foreach (string entry in HighSchemaData[k].Split(';'))
                {
                    string[] t = entry.Trim().Split(' ');
                    float F(int i) => float.Parse(t[i], inv);
                    switch (t[0])
                    {
                        case "1": case "2": case "b1": case "b2":
                            s.slabs.Add(new HighSlab { r = Rect.MinMaxRect(F(1), F(2), F(3), F(4)), level = t[0][t[0].Length - 1] - '0', bridge = t[0][0] == 'b' });
                            break;
                        case "s":
                            s.stairs.Add(new HighStairDef { foot = new Vector2(F(1), F(2)), head = new Vector2(F(3), F(4)), from = int.Parse(t[5]), to = int.Parse(t[6]) });
                            break;
                        case "d":
                            int c = int.Parse(t[2]);
                            // Cellule de la salle (i vers l'est, j vers le nord) et sens (0 : est, 1 : ouest, 2 : nord, 3 : sud).
                            s.doors.Add(t[1] == "N" ? (c, HighCells - 1, 2) : t[1] == "S" ? (c, 0, 3) : t[1] == "W" ? (0, HighCells - 1 - c, 1) : (HighCells - 1, HighCells - 1 - c, 0));
                            break;
                        case "x":
                            s.crosses.Add((new Vector2(F(1), F(2)), int.Parse(t[3])));
                            break;
                    }
                }
            }
            return highSchemas;
        }
    }

    static float HighLevel(int level) => level == 0 ? 0f : level == 1 ? GameRules.HighRoomFirst : GameRules.HighRoomSecond;

    // Avant le labyrinthe (après la Salle du Tableau et la structure) : nombre de salles de plus de 25 m visé dans la zone, d'où le
    // nombre de salles Haute Unique (40 %, arrondi), puis leurs emplacements : 4 x 4 cellules de l'Échiquier, entourées d'une rangée
    // de cellules libres (le labyrinthe en fait le tour : rien n'est coupé du reste de la zone).
    static void PlanHighRooms(Maze m, int seed, int zone)
    {
        m.highRooms.Clear();
        m.tallTarget = -1;
        var (min, max) = GameRules.HighRoomTallCount(zone);
        float maxHeight = GameRules.MaxRoomHeight(zone);
        if (min < 0 || maxHeight < GameRules.HighRoomMinHeight) return;
        var rnd = new System.Random(seed * 149 + zone * 1031);
        m.tallTarget = rnd.Next(min, max + 1);
        int wanted = FloorSteps(m.tallTarget * GameRules.HighRoomShare + 0.5f);
        var schemas = new List<int>();
        for (int k = 0; k < HighSchemaData.Length; k++) schemas.Add(k);
        for (int k = schemas.Count - 1; k > 0; k--) { int r = rnd.Next(k + 1); (schemas[k], schemas[r]) = (schemas[r], schemas[k]); }
        int n = m.N;
        for (int attempt = 0; attempt < 800 && m.highRooms.Count < Mathf.Min(wanted, schemas.Count); attempt++)
        {
            int i0 = rnd.Next(1, n - HighCells), j0 = rnd.Next(1, n - HighCells);
            if (!HighRoomFits(m, i0, j0)) continue;
            var hr = new HighRoom
            {
                rect = new RectInt(i0, j0, HighCells, HighCells),
                schema = schemas[m.highRooms.Count],
                rot = rnd.Next(4),
                ceil = RoundSteps(Rand(rnd, GameRules.HighRoomMinHeight, maxHeight)),
            };
            // 1 ou 2 des 4 emplacements de Super Monticules.
            int supers = 1 + rnd.Next(2), crosses = HighSchemas[hr.schema].crosses.Count;
            while (hr.supers.Count < Mathf.Min(supers, crosses))
            {
                int c = rnd.Next(crosses);
                if (!hr.supers.Contains(c)) hr.supers.Add(c);
            }
            m.highRooms.Add(hr);
            for (int i = i0; i < i0 + HighCells; i++)
                for (int j = j0; j < j0 + HighCells; j++)
                {
                    m.fixedCell[i, j] = true;
                    m.keepClear.Add(new Vector2Int(i, j));
                }
        }
        if (m.highRooms.Count < wanted) Debug.LogWarning("Zone " + zone + " : " + m.highRooms.Count + " salle(s) Haute Unique placée(s) sur " + wanted + ".");
    }

    static bool HighRoomFits(Maze m, int i0, int j0)
    {
        for (int i = i0 - 1; i <= i0 + HighCells; i++)
            for (int j = j0 - 1; j <= j0 + HighCells; j++)
            {
                var cell = new Vector2Int(i, j);
                if (!m.InGrid(i, j) || m.Fixed(i, j) || m.Reserved(i, j) || m.InStructure(i, j) || m.Void(i, j) || cell == m.start || m.keepClear.Contains(cell)) return false;
            }
        return true;
    }

    // Après le labyrinthe : chaque salle (de plain-pied, sans autre décor que le sien) et ses entrées, au moins deux, tirées parmi les
    // entrées possibles du schéma qui donnent sur le labyrinthe.
    static void StampHighRooms(Maze m)
    {
        foreach (var hr in m.highRooms)
        {
            AddFixedRoom(m, hr.rect, hr.ceil);
            var rnd = new System.Random(hr.rect.xMin * 7919 + hr.rect.yMin * 104729 + hr.schema * 31);
            var valid = new List<(int, int, int)>();
            foreach (var (ci, cj, dir) in HighSchemas[hr.schema].doors)
            {
                Vector2Int cell = RotateCell(ci, cj, hr.rot);
                int d = RotateDir(dir, hr.rot);
                int i = hr.rect.xMin + cell.x, j = hr.rect.yMin + cell.y;
                int ni = i + (d == 0 ? 1 : d == 1 ? -1 : 0), nj = j + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (!m.InGrid(ni, nj) || m.Fixed(ni, nj) || m.Reserved(ni, nj) || m.InStructure(ni, nj) || m.Void(ni, nj)) continue;
                valid.Add((i, j, d));
            }
            for (int k = valid.Count - 1; k > 0; k--) { int r = rnd.Next(k + 1); (valid[k], valid[r]) = (valid[r], valid[k]); }
            int open = 0;
            for (int k = 0; k < valid.Count; k++)
            {
                if (open >= 2 && rnd.NextDouble() >= 0.5) continue;
                var (i, j, d) = valid[k];
                SetWall(m, i, j, d, false);
                m.highDoorEdges.Add(EdgeKey(i, j, d));
                open++;
            }
        }
    }

    // Le point du schéma est-il sur une dalle de ce niveau (ponts compris) ?
    static bool OnHighSlab(HighSchema s, Vector2 p, int level, bool bridgesOnly = false)
    {
        if (Known(100012, out bool said))
            return said;
        learning++;
        said = OnHighSlabHere(s, p, level, bridgesOnly);
        learning--;
        return Say(said, 100012);
    }

    static bool OnHighSlabHere(HighSchema s, Vector2 p, int level, bool bridgesOnly)
    {
        foreach (var slab in s.slabs)
            if (slab.level == level && (!bridgesOnly || slab.bridge) && p.x >= slab.r.xMin - 0.02f && p.x <= slab.r.xMax + 0.02f && p.y >= slab.r.yMin - 0.02f && p.y <= slab.r.yMax + 0.02f) return true;
        return false;
    }

    // Emprise d'un escalier dans le schéma, élargie de 'side' sur les côtés et de 'ends' à ses deux bouts.
    static Rect HighStairArea(HighStairDef st, float side, float ends)
    {
        float half = PaintingStairWidth * 0.5f + side;
        Vector2 a = Vector2.Min(st.foot, st.head), b = Vector2.Max(st.foot, st.head);
        return Mathf.Approximately(st.foot.y, st.head.y)
            ? Rect.MinMaxRect(a.x - ends, a.y - half, b.x + ends, a.y + half)
            : Rect.MinMaxRect(a.x - half, a.y - ends, a.x + half, b.y + ends);
    }

    static bool InHighStairs(HighSchema s, Vector2 p, float side, float ends)
    {
        if (Known(100013, out bool said))
            return said;
        learning++;
        said = InHighStairsHere(s, p, side, ends);
        learning--;
        return Say(said, 100013);
    }

    static bool InHighStairsHere(HighSchema s, Vector2 p, float side, float ends)
    {
        foreach (var st in s.stairs) if (HighStairArea(st, side, ends).Contains(p)) return true;
        return false;
    }

    static void BuildHighRooms(Maze m, Transform root, ZoneRefs refs)
    {
        for (int k = 0; k < m.highRooms.Count; k++) BuildHighRoom(m, m.highRooms[k], root, refs, k);
    }

    static void BuildHighRoom(Maze m, HighRoom hr, Transform root, ZoneRefs refs, int index)
    {
        RectInt rect = hr.rect;
        HighSchema s = HighSchemas[hr.schema];
        var props = new GameObject("SalleHauteUnique" + (hr.schema + 1)).transform;
        props.SetParent(root, false);
        var mb = new MeshBuilder();
        var rnd = new System.Random(rect.xMin * 7919 + rect.yMin * 104729 + hr.rot * 31 + hr.schema * 17);

        float xw = m.origin.x + rect.xMin * Cell + Wall * 0.5f, xe = m.origin.x + rect.xMax * Cell - Wall * 0.5f;
        float zs = m.origin.z + rect.yMin * Cell + Wall * 0.5f, zn = m.origin.z + rect.yMax * Cell - Wall * 0.5f;
        paintCenter = new Vector3((xw + xe) * 0.5f, 0f, (zs + zn) * 0.5f);
        paintScale = (xe - xw) / 20f;
        paintRot = hr.rot;
        refs.highAreas.Add(new Rect(xw, zs, xe - xw, zn - zs));

        // Dalles et ponts.
        foreach (var slab in s.slabs) PaintSlab(mb, props, slab.r.xMin, slab.r.yMin, slab.r.xMax, slab.r.yMax, HighLevel(slab.level));
        // Escaliers suspendus, avec une rambarde de chaque côté qui n'est pas contre un mur.
        foreach (var st in s.stairs) HighStair(mb, props, st);

        GameArt.MeshObject("Architecture", props, mb.Build("SalleHauteUnique"), GameArt.CheckerFloor);

        // Colonnes noir et blanc sous les angles saillants des dalles (pas les ponts), du sol ou de la dalle du 1er étage.
        var columns = new List<Vector2>();
        foreach (var slab in s.slabs)
        {
            if (slab.bridge) continue;
            Rect r = slab.r;
            foreach (var (cx, cy, dx, dy) in new[] { (r.xMin + 0.5f, r.yMin + 0.5f, -1f, -1f), (r.xMax - 0.5f, r.yMin + 0.5f, 1f, -1f),
                (r.xMin + 0.5f, r.yMax - 0.5f, -1f, 1f), (r.xMax - 0.5f, r.yMax - 0.5f, 1f, 1f) })
            {
                var c = new Vector2(cx, cy);
                if (cx < 1.2f || cx > 18.8f || cy < 1.2f || cy > 18.8f) continue;
                if (OnHighSlab(s, c + new Vector2(dx, dy) * 0.8f, slab.level)) continue;
                if (InHighStairs(s, c, 0.5f, 1.5f) || columns.Exists(q => Vector2.Distance(q, c) < 1f)) continue;
                int below = slab.level == 2 && OnHighSlab(s, c, 1) ? 1 : 0;
                if (below == 1 && OnHighSlab(s, c, 1, true)) continue;
                float from = HighLevel(below), to = HighLevel(slab.level);
                columns.Add(c);
                AddColumn(props, PaintPoint(cx, cy, from), 0.3f, to - PaintingSlabDepth - from, rnd);
            }
        }

        // Points libres du sol (sans escalier ni colonne, loin des murs), et ceux qui sont à ciel ouvert (sans dalle au-dessus).
        var ground = new List<Vector2>();
        var open = new List<Vector2>();
        for (float x = 1.5f; x <= 18.5f; x += 1f)
            for (float y = 1.5f; y <= 18.5f; y += 1f)
            {
                var p = new Vector2(x, y);
                if (InHighStairs(s, p, 1f, 1.5f) || columns.Exists(q => Vector2.Distance(q, p) < 1.3f)) continue;
                ground.Add(p);
                if (x >= 2.5f && x <= 17.5f && y >= 2.5f && y <= 17.5f && !OnHighSlab(s, p, 1) && !OnHighSlab(s, p, 2)) open.Add(p);
            }
        Vector2 Pick(List<Vector2> list) => list[rnd.Next(list.Count)];

        // Sphère fantomatique (sans collision) et pièces d'échecs décoratives.
        var taken = new List<Vector2>();
        if (open.Count > 0)
        {
            Vector2 p = Pick(open);
            taken.Add(p);
            for (int attempt = 0; attempt < NeonAttempts && !AddBigSphere(props, PaintPoint(p.x, p.y, 0f), Rand(rnd, 0.9f, 1.4f), 0f, hr.ceil, rnd); attempt++) { }
        }
        var floorPieces = open.FindAll(p => taken.TrueForAll(q => Vector2.Distance(p, q) > 3f));
        if (floorPieces.Count > 0)
        {
            Vector2 p = Pick(floorPieces);
            taken.Add(p);
            AddChessPiece(props, ChessPieces[rnd.Next(ChessPieces.Length)], PaintPoint(p.x, p.y, 0f), rnd, Rand(rnd, 1.3f, 1.7f));
        }
        // Une pièce sur une dalle d'étage (ni pont, ni escalier, ni emplacement de Super Monticule, ni bord).
        var upper = new List<(Vector2, int)>();
        foreach (var slab in s.slabs)
        {
            if (slab.bridge || slab.r.width < 3f || slab.r.height < 3f) continue;
            for (float x = slab.r.xMin + 1.2f; x <= slab.r.xMax - 1.2f; x += 1f)
                for (float y = slab.r.yMin + 1.2f; y <= slab.r.yMax - 1.2f; y += 1f)
                {
                    var p = new Vector2(x, y);
                    if (InHighStairs(s, p, 1f, 1f) || s.crosses.Exists(c => Vector2.Distance(c.p, p) < 2.5f)) continue;
                    if (slab.level == 1 && OnHighSlab(s, p, 2)) continue;
                    upper.Add((p, slab.level));
                }
        }
        if (upper.Count > 0)
        {
            var (p, level) = upper[rnd.Next(upper.Count)];
            AddChessPiece(props, ChessPieces[rnd.Next(ChessPieces.Length)], PaintPoint(p.x, p.y, HighLevel(level)), rnd, Rand(rnd, 1.1f, 1.4f));
        }

        // Lumières : deux au rez-de-chaussée, puis au-dessus des deux plus grandes dalles de chaque étage.
        foreach (var (x, y) in new[] { (6f, 10f), (14f, 10f) }) PaintingLight(props, PaintPoint(x, y, 3.6f));
        foreach (int level in new[] { 1, 2 })
        {
            var slabs = s.slabs.FindAll(b => b.level == level && !b.bridge);
            slabs.Sort((a, b) => (b.r.width * b.r.height).CompareTo(a.r.width * a.r.height));
            for (int k = 0; k < Mathf.Min(2, slabs.Count); k++)
                PaintingLight(props, PaintPoint(slabs[k].r.center.x, slabs[k].r.center.y, HighLevel(level) + 3.6f));
        }

        // Monticules possibles au sol (comptés avec ceux de la zone) et Super Monticules tirés parmi les croix (toujours présents).
        var mounds = ground.FindAll(p => taken.TrueForAll(q => Vector2.Distance(p, q) > 2.5f));
        for (int k = 0; k < 4 && mounds.Count > 0; k++)
        {
            Vector2 p = mounds[rnd.Next(mounds.Count)];
            mounds.RemoveAll(q => Vector2.Distance(p, q) < 4f);
            refs.itemSpots.Add(PaintPoint(p.x, p.y, 0f));
        }
        foreach (int c in hr.supers)
        {
            var (p, level) = s.crosses[c];
            refs.forcedSupers.Add(PaintPoint(p.x, p.y, HighLevel(level)));
        }
    }

    // Escalier suspendu du schéma (le long de X ou de Y), comme ceux de la Salle du Tableau.
    static void HighStair(MeshBuilder mb, Transform props, HighStairDef st)
    {
        float W = PaintingStairWidth, from = HighLevel(st.from), to = HighLevel(st.to);
        Vector3 foot = PaintPoint(st.foot.x, st.foot.y, 0f), head = PaintPoint(st.head.x, st.head.y, 0f);
        Vector3 dir = (head - foot).normalized;
        int steps = RoundSteps((to - from) / PaintingStepRise);
        float run = Vector3.Distance(foot, head), depth = run / steps, rise = (to - from) / steps;
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        Vector3 Oriented(float along, float height, float acrossW) => alongX ? new Vector3(along, height, acrossW) : new Vector3(acrossW, height, along);
        for (int k = 1; k <= steps; k++)
            mb.Box(foot + dir * ((k - 0.5f) * depth) + Vector3.up * (from + k * rise - GalleryTreadDepth * 0.5f), Oriented(depth, GalleryTreadDepth, W), 0.5f);
        AddFlyingRamp(props, foot + Vector3.up * from, head + Vector3.up * to, W);
        // Côtés (dans le schéma) : pas de rambarde contre un mur.
        Vector2 sd = (st.head - st.foot).normalized;
        foreach (float side in new[] { -1f, 1f })
        {
            var n2 = new Vector2(-sd.y, sd.x) * side;
            Vector2 edge = st.foot + n2 * (W * 0.5f);
            if (edge.x < 0.3f || edge.x > 19.7f || edge.y < 0.3f || edge.y > 19.7f) continue;
            Vector3 open = PaintDir(n2.x, n2.y);
            Vector3 offset = open * (W * 0.5f - RailThickness * 0.5f - RailOnStepInset);
            AddRail(mb, props, foot + offset + Vector3.up * from, head + offset + Vector3.up * to, open);
        }
    }
}
