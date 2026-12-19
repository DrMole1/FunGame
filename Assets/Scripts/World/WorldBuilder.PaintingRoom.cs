using System.Collections.Generic;
using UnityEngine;

// V0.8 (17.3) : la Salle du Tableau. V0.8.3 : refaite d'après le schéma du GDD. Dans la zone 5, dans l'Échiquier (hors de la
// structure), une salle carrée de 20 m de côté (4 x 4 cellules) et 26 m de haut, contre le bord ouest (une graine sur deux) ou est
// de la zone, dans la rangée de parcelles juste au sud du milieu (zone bleue du schéma) ; si la structure de la zone occupe la
// parcelle de ce côté, la salle passe de l'autre.
// Le schéma (repère « schéma » : X vers l'est, Y vers le sud, de 0 à 20 m) est tourné d'un quart de tour à la fois pour que
// l'emplacement choisi du tableau (mur nord ou mur ouest du schéma) soit contre le bord de la zone :
// - rez-de-chaussée (au niveau du sol du Hub) partout ;
// - 1er étage (8 m) : la bande ouest et le bloc sud-est ; 2e étage (16 m) : le bloc nord-est, l'avancée nord et la bande ouest ;
// - deux escaliers suspendus (rez-de-chaussée -> 1er, 1er -> 2e) et trois ponts (un au 1er, deux au 2e) sous lesquels on passe ;
// - V0.8.4 : les deux ponts du 2e étage, de même largeur, font la moitié de celui du 1er ; ni le 2e étage ni ses ponts n'ont de
//   rambarde ;
// - deux entrées possibles au rez-de-chaussée (nord et sud du schéma), au moins une, jamais du côté du bord de la zone ;
// - quatre emplacements de Super Monticules (deux tirés, comptés dans le total de la zone) ;
// - colonnes, sphères fantomatiques et pièces d'échecs décoratives.
// Le tableau (Tableau_Fille, dans un cadre) est accroché au mur du bord de zone, au 2e étage, sans collision : derrière lui, le mur
// est percé, et un tunnel caché de 10 m (comme celui du Hub 1 : on y entre d'un saut) mène au Hub 0, hors de la zone.
// Tout dépend de la graine : identique chez tous les joueurs, sans aucun message réseau.
public static partial class WorldBuilder
{
    const int PaintingCells = 4;                          // 20 m de côté
    const float PaintingFirst = 8f, PaintingSecond = 16f; // étages
    const float PaintingTop = PaintingSecond;             // étage du tableau (et du Hub 0)
    const float PaintingStairWidth = 1.8f, PaintingStepRise = 0.25f, PaintingSlabDepth = 0.6f;
    // V0.8.4 (17.3) : les deux ponts du 2e étage, de même largeur, font la moitié de celui du 1er étage.
    const float PaintingBridgeWidth = 2.4f, PaintingHighBridgeWidth = PaintingBridgeWidth * 0.5f;
    // Ouverture du tunnel dans le mur du bord de zone, au-dessus du 2e étage (celle du tunnel du Hub 1 : sol à 0,95 m, haut à 3,45 m).
    static float PaintingHoleLow => PaintingTop + ControlWing.Elevation;
    static float PaintingHoleHigh => PaintingTop + ControlWing.Elevation + ControlWing.HiddenTunnelTop;

    // Emplacements du tableau dans le schéma : au milieu de la cellule 1 du mur nord, ou de la cellule 2 du mur ouest (pas sur la
    // limite de deux cellules : le trou du mur appartient à une seule arête).
    const float PaintingSlotNorthX = 7.5f, PaintingSlotWestY = 12.5f;

    static void PlanPaintingRoom(Maze m, int seed, int zone, TerrainKind kind)
    {
        m.paintingRoom = new RectInt(0, 0, 0, 0);
        if (zone != GameRules.PaintingRoomZone) return;
        int n = m.N;
        var rnd = new System.Random(seed * 131 + zone * 977);
        bool west = rnd.NextDouble() < 0.5;
        if (kind != TerrainKind.Echiquier)
        {
            int template = Terrains.TemplateOf(seed, zone);
            if (Terrains.InTemplate(template, west ? 0 : 3, 2)) west = !west;
        }
        // Rangée de parcelles n° 2 (depuis le nord) : celle du schéma ; la salle au milieu de la rangée.
        int jMin = n, jMax = -1;
        for (int j = 0; j < n; j++)
            if (Terrains.ParcelRow(j) == 2) { jMin = Mathf.Min(jMin, j); jMax = Mathf.Max(jMax, j); }
        if (jMax - jMin + 1 < PaintingCells) return;
        int y0 = jMin + (jMax - jMin + 1 - PaintingCells) / 2;
        var rect = new RectInt(west ? 0 : n - PaintingCells, y0, PaintingCells, PaintingCells);
        m.paintingRoom = rect;
        m.paintingWest = west;
        // Emplacement du tableau (nord ou ouest du schéma), d'où le quart de tour qui le met contre le bord de la zone.
        m.paintingSlotNorth = rnd.NextDouble() < 0.5;
        m.paintingRot = west ? (m.paintingSlotNorth ? 3 : 0) : (m.paintingSlotNorth ? 1 : 2);
        // Entrées : nord du schéma (colonne 2) et sud (colonnes 1 et 2), sauf du côté du bord de la zone ; au moins une.
        int border = west ? 1 : 0;
        var doors = new List<List<(int, int, int)>>();
        foreach (var (cols, row, dir) in new[] { (new[] { 2 }, 0, 2), (new[] { 1, 2 }, 3, 3) })
        {
            int d = RotateDir(dir, m.paintingRot);
            if (d == border) continue;
            var edges = new List<(int, int, int)>();
            foreach (int c in cols)
            {
                Vector2Int cell = RotateCell(c, 3 - row, m.paintingRot);
                edges.Add((rect.xMin + cell.x, rect.yMin + cell.y, d));
            }
            doors.Add(edges);
        }
        m.paintingDoors.Clear();
        if (doors.Count == 2 && rnd.NextDouble() < 0.5) doors.RemoveAt(rnd.Next(2));
        foreach (var edges in doors) m.paintingDoors.AddRange(edges);
        m.paintingSupers = PickTwo(rnd);
        for (int i = rect.xMin; i < rect.xMax; i++)
            for (int j = rect.yMin; j < rect.yMax; j++)
            {
                m.fixedCell[i, j] = true;
                m.keepClear.Add(new Vector2Int(i, j));
            }
    }

    static (int, int) PickTwo(System.Random rnd)
    {
        int a = rnd.Next(4), b = rnd.Next(3);
        if (b >= a) b++;
        return (a, b);
    }

    // Quart de tour horaire (vu de dessus, nord en haut) d'une cellule de la salle (0..3, j vers le nord) et d'une direction
    // (0 : est, 1 : ouest, 2 : nord, 3 : sud).
    static Vector2Int RotateCell(int i, int j, int rot)
    {
        for (int k = 0; k < rot; k++) (i, j) = (j, PaintingCells - 1 - i);
        return new Vector2Int(i, j);
    }

    static int RotateDir(int dir, int rot)
    {
        int[] cw = { 3, 2, 0, 1 };   // est -> sud, ouest -> nord, nord -> est, sud -> ouest
        for (int k = 0; k < rot; k++) dir = cw[dir];
        return dir;
    }

    // Après le labyrinthe : la salle (de plain-pied, 26 m de haut), ses entrées et le trou du mur du bord de zone derrière le tableau.
    static void StampPaintingRoom(Maze m)
    {
        RectInt rect = m.paintingRoom;
        if (rect.width <= 0) return;
        AddFixedRoom(m, rect, GameRules.PaintingRoomHeight);
        foreach (var (i, j, d) in m.paintingDoors) SetWall(m, i, j, d, false);
        m.wallHoles[PaintingHoleEdge(m)] = (PaintingHoleLow, PaintingHoleHigh);
    }

    // Cellule de la salle (le long du bord de zone) où est accroché le tableau.
    static int PaintingHoleRow(Maze m)
    {
        // Le tableau est contre le bord : sa cellule dans le schéma, tournée, donne la rangée.
        Vector2Int cell = m.paintingSlotNorth ? RotateCell(1, 3, m.paintingRot) : RotateCell(0, 1, m.paintingRot);
        return m.paintingRoom.yMin + cell.y;
    }

    // Arête du bord de zone percée.
    static (int, int, bool) PaintingHoleEdge(Maze m) =>
        m.paintingWest ? (-1, PaintingHoleRow(m), false) : (m.N - 1, PaintingHoleRow(m), false);

    // Repère de la salle en cours de construction.
    static Vector3 paintCenter;
    static float paintScale;
    static int paintRot;

    // Point du schéma (X, Y en mètres, hauteur y) -> monde.
    static Vector3 PaintPoint(float x, float y, float h)
    {
        Vector2 d = PaintRotate(new Vector2((x - 10f) * paintScale, (10f - y) * paintScale));
        return paintCenter + new Vector3(d.x, h, d.y);
    }

    // Direction du schéma (dx vers l'est, dy vers le sud) -> monde.
    static Vector3 PaintDir(float dx, float dy)
    {
        Vector2 d = PaintRotate(new Vector2(dx, -dy));
        return new Vector3(d.x, 0f, d.y);
    }

    static Vector2 PaintRotate(Vector2 v)
    {
        for (int k = 0; k < paintRot; k++) v = new Vector2(v.y, -v.x);
        return v;
    }

    // Dalle du schéma (X0..X1, Y0..Y1) dont le dessus est au niveau 'level'.
    static void PaintSlab(MeshBuilder mb, Transform props, float x0, float y0, float x1, float y1, float level)
    {
        Vector3 a = PaintPoint(x0, y0, level), b = PaintPoint(x1, y1, level);
        Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
        Vector3 size = new Vector3(max.x - min.x, PaintingSlabDepth, max.z - min.z);
        AddSolid(mb, props, new Vector3((min.x + max.x) * 0.5f, level - PaintingSlabDepth * 0.5f, (min.z + max.z) * 0.5f), size);
    }

    // Rambarde le long d'un bord du schéma, de (x0, y0) à (x1, y1), au niveau 'level' ; (ix, iy) : vers l'intérieur de la dalle.
    static void PaintRail(MeshBuilder mb, Transform props, float x0, float y0, float x1, float y1, float level, float ix, float iy)
    {
        float inset = RailThickness * 0.5f / Mathf.Max(0.01f, paintScale);
        Vector3 across = PaintDir(ix, iy);
        AddRail(mb, props, PaintPoint(x0 + ix * inset, y0 + iy * inset, level), PaintPoint(x1 + ix * inset, y1 + iy * inset, level), across);
    }

    // Escalier suspendu de (x, y0) à (x, y1) (le long de Y du schéma), de 'from' à 'to' ; x : milieu de la volée.
    static void PaintStair(MeshBuilder mb, Transform props, float x, float yFoot, float yHead, float from, float to, bool railWest, bool railEast)
    {
        float W = PaintingStairWidth;
        Vector3 foot = PaintPoint(x, yFoot, 0f), head = PaintPoint(x, yHead, 0f);
        Vector3 dir = (head - foot).normalized;
        int steps = Mathf.RoundToInt((to - from) / PaintingStepRise);
        float run = Vector3.Distance(foot, head), depth = run / steps, rise = (to - from) / steps;
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        Vector3 Oriented(float along, float height, float acrossW) => alongX ? new Vector3(along, height, acrossW) : new Vector3(acrossW, height, along);
        for (int s = 1; s <= steps; s++)
            mb.Box(foot + dir * ((s - 0.5f) * depth) + Vector3.up * (from + s * rise - GalleryTreadDepth * 0.5f), Oriented(depth, GalleryTreadDepth, W), 0.5f);
        AddFlyingRamp(props, foot + Vector3.up * from, head + Vector3.up * to, W);
        foreach (var (rail, side) in new[] { (railWest, -1f), (railEast, 1f) })
        {
            if (!rail) continue;
            Vector3 open = PaintDir(side, 0f);
            Vector3 edge = open * (W * 0.5f - RailThickness * 0.5f - RailOnStepInset);
            AddRail(mb, props, foot + edge + Vector3.up * from, head + edge + Vector3.up * to, open);
        }
    }

    static void BuildPaintingRoom(Maze m, Transform root, ZoneRefs refs)
    {
        RectInt rect = m.paintingRoom;
        if (rect.width <= 0) return;
        var props = new GameObject("SalleDuTableau").transform;
        props.SetParent(root, false);
        var mb = new MeshBuilder();
        var rnd = new System.Random(rect.xMin * 7919 + rect.yMin * 104729 + m.paintingRot * 31);

        // Faces intérieures des murs.
        float xw = m.origin.x + rect.xMin * Cell + Wall * 0.5f, xe = m.origin.x + rect.xMax * Cell - Wall * 0.5f;
        float zs = m.origin.z + rect.yMin * Cell + Wall * 0.5f, zn = m.origin.z + rect.yMax * Cell - Wall * 0.5f;
        paintCenter = new Vector3((xw + xe) * 0.5f, 0f, (zs + zn) * 0.5f);
        paintScale = (xe - xw) / 20f;
        paintRot = m.paintingRot;
        refs.paintingArea = new Rect(xw, zs, xe - xw, zn - zs);
        float F = PaintingFirst, S = PaintingSecond, B = PaintingBridgeWidth, B2 = PaintingHighBridgeWidth;

        // Dalles du 1er étage : la bande ouest (A), le palier d'arrivée de l'escalier 1 (L), le bloc sud-est (Bk).
        PaintSlab(mb, props, 0f, 0f, 5.5f, 20f, F);
        PaintSlab(mb, props, 5.5f, 0f, 7.3f, 1.4f, F);
        PaintSlab(mb, props, 14.5f, 11.5f, 20f, 20f, F);
        // Dalles du 2e étage : le bloc nord-est (C, percé pour l'escalier 2), l'avancée nord (D), la bande ouest (E).
        PaintSlab(mb, props, 14.5f, 0f, 18.2f, 11.5f, S);
        PaintSlab(mb, props, 18.2f, 0f, 20f, 1.9f, S);
        PaintSlab(mb, props, 6f, 0f, 9.5f, 4.5f, S);
        PaintSlab(mb, props, 0f, 5.5f, 3.5f, 14f, S);
        // Ponts : 1er étage (A -> Bk), 2e étage (D -> C et E -> C). On passe dessous.
        PaintSlab(mb, props, 5.5f, 15.6f, 14.5f, 15.6f + B, F);
        PaintSlab(mb, props, 9.5f, 2.6f, 14.5f, 2.6f + B2, S);
        PaintSlab(mb, props, 3.5f, 8.2f, 14.5f, 8.2f + B2, S);
        // Escaliers : 1 (rez-de-chaussée -> 1er, vers le nord, le long de la bande ouest), 2 (1er -> 2e, vers le nord, contre le mur est).
        PaintStair(mb, props, 6.4f, 11f, 1.4f, 0f, F, true, true);
        PaintStair(mb, props, 19.1f, 11.5f, 1.9f, F, S, true, false);

        // Rambardes du 1er étage (bords ouverts des dalles, sauf aux arrivées des escaliers et des ponts).
        PaintRail(mb, props, 5.5f, 1.4f, 5.5f, 11f, F, -1f, 0f);       // A, est (le long de l'escalier 1, sous son arrivée : rien)
        PaintRail(mb, props, 5.5f, 11f, 5.5f, 15.6f, F, -1f, 0f);
        PaintRail(mb, props, 5.5f, 15.6f + B, 5.5f, 20f, F, -1f, 0f);
        PaintRail(mb, props, 7.3f, 0f, 7.3f, 1.4f, F, -1f, 0f);        // palier L, est
        PaintRail(mb, props, 14.5f, 11.5f, 14.5f, 15.6f, F, 1f, 0f);   // Bk, ouest
        PaintRail(mb, props, 14.5f, 15.6f + B, 14.5f, 20f, F, 1f, 0f);
        PaintRail(mb, props, 14.5f, 11.5f, 18.2f, 11.5f, F, 0f, 1f);   // Bk, nord (sauf le pied de l'escalier 2)
        // V0.8.4 (17.3) : aucune rambarde au 2e étage, ni sur ses deux ponts.
        PaintRail(mb, props, 5.5f, 15.6f, 14.5f, 15.6f, F, 0f, 1f);    // pont du 1er étage
        PaintRail(mb, props, 5.5f, 15.6f + B, 14.5f, 15.6f + B, F, 0f, -1f);
        GameArt.MeshObject("Architecture", props, mb.Build("SalleDuTableau"), GameArt.CheckerFloor);

        // Colonnes noir et blanc sous les dalles (du sol, ou de la dalle du dessous, au-dessous de la dalle).
        foreach (var (x, y, from, to) in new[]
        {
            (1f, 1f, 0f, F), (4.8f, 4f, 0f, F), (4.8f, 19f, 0f, F), (1f, 19f, 0f, F), (4.8f, 12f, 0f, F),
            (15.2f, 19f, 0f, F), (19.2f, 19f, 0f, F), (15.2f, 12.2f, 0f, F),
            (15.2f, 0.8f, 0f, S), (15.2f, 10.8f, 0f, S), (17.5f, 10.8f, 0f, S), (6.7f, 0.8f, F, S), (8.8f, 3.8f, 0f, S),
            (0.8f, 6.2f, F, S), (0.8f, 13.3f, F, S), (2.8f, 13.3f, F, S),
        })
        {
            Vector3 p = PaintPoint(x, y, from);
            AddColumn(props, p, 0.3f, to - PaintingSlabDepth - from, rnd);
        }
        // Sphères fantomatiques (sans collision) et pièces d'échecs décoratives.
        foreach (var (x, y, r) in new[] { (10f, 11.5f, 1.4f), (8.5f, 6.5f, 0.9f), (11.5f, 13.5f, 1f) })
            for (int attempt = 0; attempt < NeonAttempts && !AddBigSphere(props, PaintPoint(x, y, 0f), r, 0f, GameRules.PaintingRoomHeight, rnd); attempt++) { }
        foreach (var (x, y, level, scale) in new[] { (12.8f, 11.5f, 0f, 1.6f), (8.2f, 18.5f, 0f, 1.3f), (2.2f, 3f, F, 1.2f), (16.5f, 6f, S, 1.2f) })
            AddChessPiece(props, ChessPieces[rnd.Next(ChessPieces.Length)], PaintPoint(x, y, level), rnd, scale);

        // Lumières : rez-de-chaussée, 1er et 2e étages.
        foreach (var (x, y, level) in new[] { (10f, 10f, 0f), (10f, 18f, 0f), (2.7f, 10f, F), (17f, 16f, F), (16f, 6f, S), (7.7f, 2f, S), (1.7f, 10f, S) })
            PaintingLight(props, PaintPoint(x, y, level + 3.6f));

        // Super Monticules : deux des quatre emplacements (étages), toujours présents, comptés dans le total de la zone.
        var spots = new[] { PaintPoint(16.3f, 2.2f, S), PaintPoint(1.75f, 6.9f, S), PaintPoint(2.5f, 18.5f, F), PaintPoint(18f, 18f, F) };
        refs.forcedSupers.Add(spots[m.paintingSupers.Item1]);
        refs.forcedSupers.Add(spots[m.paintingSupers.Item2]);

        // Le tableau, sur le mur du bord de zone, devant le trou (même cellule, au 2e étage).
        bool west = m.paintingWest;
        float border = west ? xw : xe, inward = west ? 1f : -1f;
        Vector3 Across = Vector3.right * inward;
        float holeZ = m.origin.z + PaintingHoleRow(m) * Cell + Cell * 0.5f;
        float holeMid = (PaintingHoleLow + PaintingHoleHigh) * 0.5f;
        ControlWing.HangGirlPainting(props, new Vector3(border, holeMid, holeZ), Across, PaintingTop + 0.08f, GameRules.PaintingRoomHeight - 0.6f);

        // Le Hub 0, au bout du tunnel (10 m depuis la face extérieure du mur du bord de zone), le sud tourné vers la salle.
        float outer = border - inward * Wall;
        Vector3 hubCenter = new Vector3(outer - inward * (GameRules.PaintingTunnelLength + HubRadius + Wall), PaintingTop, holeZ);
        refs.hubZero = BuildHub(root, 0, hubCenter, west ? -90f : 90f);
        hubZeroRoot = refs.hubZero.root;
        ControlWing.BuildHiddenTunnel(refs.hubZero.root, GameRules.PaintingTunnelLength, Wall);
    }

    // Le point est-il dans le Hub 0 ? (Ambiance d'un Hub, un peu plus sombre : GameSession.UpdateAtmosphere.)
    static Transform hubZeroRoot;

    public static bool InHubZero(Vector3 p)
    {
        if (hubZeroRoot == null) return false;
        Vector3 d = p - hubZeroRoot.position;
        return new Vector2(d.x, d.z).sqrMagnitude < HubRadius * HubRadius && d.y > -1f && d.y < HubWallHeight + 6f;
    }

    // Le point est-il dans le Hub 0 ou son tunnel (hors des limites de la zone 5, mais dessinés avec elle) ?
    public static bool NearHubZero(Vector3 p)
    {
        if (hubZeroRoot == null) return false;
        Vector3 d = p - hubZeroRoot.position;
        float reach = HubRadius + Wall + GameRules.PaintingTunnelLength + 2f;
        return new Vector2(d.x, d.z).sqrMagnitude < reach * reach && d.y > -5f && d.y < HubWallHeight + 12f;
    }

    static void PaintingLight(Transform props, Vector3 at) => AddLight(props, at, new Color(0.9f, 0.88f, 0.8f), 1.9f * LampDim, 15f * LampReach);
}
