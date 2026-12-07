using System.Collections.Generic;
using UnityEngine;

// V0.8 (17.3) : la Salle du Tableau. Dans la zone 5, dans l'Échiquier (hors de la structure), une salle haute de 40 m contre le bord
// ouest (une graine sur deux) ou est de la zone, dans la rangée de parcelles juste au sud du milieu (zone bleue du schéma du GDD) ; si
// la structure de la zone occupe la parcelle de ce côté, la salle passe de l'autre (aucun gabarit n'occupe les deux). Elle ouvre sur
// le labyrinthe par le bas de son mur intérieur.
// Un escalier suspendu monte le long des murs (bord de zone, mur sud, mur intérieur), par volées et paliers, jusqu'au dernier étage :
// une dalle au fond nord de la salle. Là, accroché au mur du bord de la zone, le grand tableau (Tableau_Fille, dans un cadre), sans
// collision : derrière lui, le mur est percé, et un tunnel caché de 10 m (comme celui du Hub 1 : surélevé, on y entre d'un saut) mène
// au Hub 0, hors de la zone.
// Tout dépend de la graine : identique chez tous les joueurs, sans aucun message réseau.
public static partial class WorldBuilder
{
    const int PaintingCells = 3;                          // largeur de la salle (cellules) ; sa longueur : la rangée de parcelles (8)
    const float PaintingTop = 34.5f;                      // dernier étage (dessus de la dalle)
    const float PaintingDeck = 7f;                        // profondeur de la dalle du dernier étage, depuis le mur nord
    const float PaintingStairWidth = 1.8f, PaintingStepRise = 0.25f, PaintingSlabDepth = 0.6f, PaintingStart = 1.5f;
    const int PaintingFlightSteps = 16;
    // Ouverture du tunnel dans le mur du bord de zone, au-dessus du dernier étage (celle du tunnel du Hub 1 : sol à 0,95 m, haut à 3,45 m).
    static float PaintingHoleLow => PaintingTop + ControlWing.Elevation;
    static float PaintingHoleHigh => PaintingTop + ControlWing.Elevation + ControlWing.HiddenTunnelTop;

    static void PlanPaintingRoom(Maze m, int seed, int zone, TerrainKind kind)
    {
        m.paintingRoom = new RectInt(0, 0, 0, 0);
        if (zone != GameRules.PaintingRoomZone) return;
        int n = m.N;
        bool west = new System.Random(seed * 131 + zone * 977).NextDouble() < 0.5;
        if (kind != TerrainKind.Echiquier)
        {
            int template = Terrains.TemplateOf(seed, zone);
            if (Terrains.InTemplate(template, west ? 0 : 3, 2)) west = !west;
        }
        // Rangée de parcelles n° 2 (depuis le nord) : celle du schéma.
        int jMin = n, jMax = -1;
        for (int j = 0; j < n; j++)
            if (Terrains.ParcelRow(j) == 2) { jMin = Mathf.Min(jMin, j); jMax = Mathf.Max(jMax, j); }
        if (jMax < jMin) return;
        var rect = new RectInt(west ? 0 : n - PaintingCells, jMin, PaintingCells, jMax - jMin + 1);
        m.paintingRoom = rect;
        m.paintingWest = west;
        for (int i = rect.xMin; i < rect.xMax; i++)
            for (int j = rect.yMin; j < rect.yMax; j++)
            {
                m.fixedCell[i, j] = true;
                m.keepClear.Add(new Vector2Int(i, j));
            }
    }

    // Après le labyrinthe : la salle (de plain-pied, 40 m de haut), son ouverture sur le labyrinthe (bas du mur intérieur, cellule
    // sud) et le trou du mur du bord de zone derrière le tableau.
    static void StampPaintingRoom(Maze m)
    {
        RectInt rect = m.paintingRoom;
        if (rect.width <= 0) return;
        AddFixedRoom(m, rect, GameRules.PaintingRoomHeight);
        if (m.paintingWest) SetWall(m, rect.xMax - 1, rect.yMin, 0, false);
        else SetWall(m, rect.xMin, rect.yMin, 1, false);
        m.wallHoles[PaintingHoleEdge(m)] = (PaintingHoleLow, PaintingHoleHigh);
    }

    // Arête du bord de zone percée : celle de la cellule nord de la salle (sous la dalle du dernier étage).
    static (int, int, bool) PaintingHoleEdge(Maze m)
    {
        RectInt rect = m.paintingRoom;
        return m.paintingWest ? (-1, rect.yMax - 1, false) : (m.N - 1, rect.yMax - 1, false);
    }

    static void BuildPaintingRoom(Maze m, Transform root, ZoneRefs refs)
    {
        RectInt rect = m.paintingRoom;
        if (rect.width <= 0) return;
        var props = new GameObject("SalleDuTableau").transform;
        props.SetParent(root, false);
        var mb = new MeshBuilder();

        // Faces intérieures des murs. Repère de la salle : 'a' = distance au mur du bord de zone (vers l'intérieur), z vers le nord.
        float xw = m.origin.x + rect.xMin * Cell + Wall * 0.5f, xe = m.origin.x + rect.xMax * Cell - Wall * 0.5f;
        float zs = m.origin.z + rect.yMin * Cell + Wall * 0.5f, zn = m.origin.z + rect.yMax * Cell - Wall * 0.5f;
        bool west = m.paintingWest;
        float border = west ? xw : xe, inward = west ? 1f : -1f, width = xe - xw;
        Vector3 P(float a, float y, float z) => new Vector3(border + inward * a, y, z);
        Vector3 Across = Vector3.right * inward;

        float W = PaintingStairWidth, deckZ = zn - PaintingDeck;
        // Les trois côtés de l'escalier : le long du bord de zone vers le sud, le long du mur sud, le long du mur intérieur vers le nord.
        // Chaque côté : départ, direction, longueur, direction vers la pièce (côté de la rambarde).
        var sides = new[]
        {
            (start: P(W * 0.5f, 0f, zn - PaintingStart), dir: Vector3.back, length: zn - PaintingStart - (zs + W), open: Across),
            (start: P(W, 0f, zs + W * 0.5f), dir: Across, length: width - 2f * W, open: Vector3.forward),
            (start: P(width - W * 0.5f, 0f, zs + W), dir: Vector3.forward, length: deckZ - (zs + W), open: -Across),
        };
        float total = 0f;
        foreach (var s in sides) total += s.length;
        int steps = Mathf.RoundToInt(PaintingTop / PaintingStepRise), given = 0;
        float level = 0f;
        for (int k = 0; k < sides.Length; k++)
        {
            var s = sides[k];
            int count = k == sides.Length - 1 ? steps - given : Mathf.RoundToInt(steps * s.length / total);
            given += count;
            int flights = Mathf.Max(1, Mathf.CeilToInt(count / (float)PaintingFlightSteps));
            float landing = (s.length - count * StepDepth) / flights;
            Vector3 at = s.start;
            int left = count;
            for (int f = 0; f < flights; f++)
            {
                int n = Mathf.CeilToInt(left / (float)(flights - f));
                left -= n;
                // Palier (au sol pour le premier : rien à construire), puis la volée.
                if (level > 0.01f && landing > 0.01f) PaintingLanding(mb, props, at, s.dir, landing, level, s.open);
                at += s.dir * landing;
                PaintingFlight(mb, props, at, s.dir, n, level, s.open);
                // Une lampe au-dessus de chaque volée, côté pièce.
                PaintingLight(props, at + s.dir * (n * StepDepth * 0.5f) + Vector3.up * (level + n * PaintingStepRise * 0.5f + 2.8f) + s.open * 0.5f);
                at += s.dir * (n * StepDepth);
                level += n * PaintingStepRise;
            }
            // Palier d'angle (carré de la largeur de l'escalier), sauf au bout : la volée arrive sur la dalle.
            if (k < sides.Length - 1)
            {
                Vector3 corner = k == 0 ? P(W * 0.5f, 0f, zs + W * 0.5f) : P(width - W * 0.5f, 0f, zs + W * 0.5f);
                AddSolid(mb, props, corner + Vector3.up * (level - PaintingSlabDepth * 0.5f), new Vector3(W, PaintingSlabDepth, W));
            }
        }

        // Dernier étage : la dalle au fond nord, avec sa rambarde (sauf à l'arrivée de l'escalier).
        float deckDepth = 1f;
        AddSolid(mb, props, new Vector3((xw + xe) * 0.5f, PaintingTop - deckDepth * 0.5f, (deckZ + zn) * 0.5f), new Vector3(width, deckDepth, zn - deckZ));
        AddRail(mb, props, P(0f, PaintingTop, deckZ + RailThickness * 0.5f), P(width - W, PaintingTop, deckZ + RailThickness * 0.5f), Vector3.forward);
        PaintingLight(props, P(width * 0.5f, PaintingTop + 3.6f, (deckZ + zn) * 0.5f));
        // Lumière du bas (sous la dalle, autour du pied de l'escalier) et du milieu de la salle.
        PaintingLight(props, P(width * 0.5f, 3.5f, zs + 8f));
        PaintingLight(props, P(width * 0.5f, 3.5f, zn - 4f));
        GameArt.MeshObject("Architecture", props, mb.Build("SalleDuTableau"), GameArt.CheckerFloor);

        // Le tableau, sur le mur du bord de zone, devant le trou (même cellule, même hauteur).
        var edge = PaintingHoleEdge(m);
        float holeZ = m.origin.z + edge.Item2 * Cell + Cell * 0.5f;
        float holeMid = (PaintingHoleLow + PaintingHoleHigh) * 0.5f;
        ControlWing.HangGirlPainting(props, new Vector3(border, holeMid, holeZ), Across, PaintingTop + 0.08f, GameRules.PaintingRoomHeight - 0.6f);

        // Le Hub 0, au bout du tunnel (10 m depuis la face extérieure du mur du bord de zone), le sud tourné vers la salle.
        float outer = border - inward * Wall;
        Vector3 hubCenter = new Vector3(outer - inward * (GameRules.PaintingTunnelLength + HubRadius + Wall), PaintingTop, holeZ);
        refs.hubZero = BuildHub(root, 0, hubCenter, west ? -90f : 90f);
        hubZeroRoot = refs.hubZero.root;
        ControlWing.BuildHiddenTunnel(refs.hubZero.root, GameRules.PaintingTunnelLength, Wall);
    }

    // Volée de 'steps' marches suspendues, de 'foot' (au niveau 'level') le long de 'dir' ; rambarde côté pièce.
    static void PaintingFlight(MeshBuilder mb, Transform props, Vector3 foot, Vector3 dir, int steps, float level, Vector3 open)
    {
        float W = PaintingStairWidth, length = steps * StepDepth, arrival = level + steps * PaintingStepRise;
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        Vector3 Oriented(float along, float height, float across) => alongX ? new Vector3(along, height, across) : new Vector3(across, height, along);
        for (int s = 1; s <= steps; s++)
            mb.Box(foot + dir * ((s - 0.5f) * StepDepth) + Vector3.up * (level + s * PaintingStepRise - GalleryTreadDepth * 0.5f), Oriented(StepDepth, GalleryTreadDepth, W), 0.5f);
        AddFlyingRamp(props, foot + Vector3.up * level, foot + dir * length + Vector3.up * arrival, W);
        Vector3 edge = open * (W * 0.5f - RailThickness * 0.5f);
        AddRail(mb, props, foot + edge + Vector3.up * level, foot + dir * length + edge + Vector3.up * arrival, open);
    }

    static void PaintingLanding(MeshBuilder mb, Transform props, Vector3 from, Vector3 dir, float length, float level, Vector3 open)
    {
        float W = PaintingStairWidth;
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        Vector3 size = alongX ? new Vector3(length, PaintingSlabDepth, W) : new Vector3(W, PaintingSlabDepth, length);
        AddSolid(mb, props, from + dir * (length * 0.5f) + Vector3.up * (level - PaintingSlabDepth * 0.5f), size);
        Vector3 edge = open * (W * 0.5f - RailThickness * 0.5f);
        AddRail(mb, props, from + edge + Vector3.up * level, from + dir * length + edge + Vector3.up * level, open);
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
