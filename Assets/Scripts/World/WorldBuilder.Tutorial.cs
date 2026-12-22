using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Carte du Tutoriel (GDD 18) : R1 -> R2 -> Hub I -> R3 -> R4 -> R5 -> R6 -> R7 -> R8 -> Hub II, toujours la même (aucun tirage).
// Le Hub I du Tutoriel est posé à la place du Hub 2 (le Hub 1 du jeu reste en place, 170 m plus au sud, hors de vue). Sur le plan
// du GDD, le joueur descend la page : +Z est ici le bas de la page, +X sa gauche.
// R3, R4 et R5 montent chacune d'un mètre : R6, R7, R8 et le Hub II sont 3 m plus haut que le Hub I.
public static partial class WorldBuilder
{
    // Hub II du Tutoriel (hors de l'alignement des autres Hubs) ; null en dehors du Tutoriel.
    public static Vector3? TutorialEndHub;

    public const int TutorialHubIndex = 2;
    // Rayon (m) des cercles de craie où poser une Balise.
    public const float TutorialCircle = 1f;

    public enum TutorialDoor { R1R2, R2Hub, R3R4, R4R5, R5R6, R6R7, R7R8, R8Hub }

    public class TutorialRefs
    {
        public Transform root;
        public HubRefs hub, end;
        public Vector3 spawn;
        public readonly ZoneDoor[] doors = new ZoneDoor[8];
        public readonly Vector3[] mounds = new Vector3[3], circles = new Vector3[3];
        public readonly Glyph[] glyphs = new Glyph[3];   // R6 (Assis), R7 (Aboie), R8 (Niche, sous verre)
        public Vector3 key;                              // sur la table de R8
        public Vector3 tete, kennel;                     // milieu de R8, d'où part la Tête de Cloche, et niche du joueur
        public readonly FlickerLight[] rowLamps = new FlickerLight[3];           // R6, R7, R8
        public readonly ReflectionProbe[] rowProbes = new ReflectionProbe[3];
    }

    // R3, R4, R5 : demi-largeur, hauteur sous plafond (à l'entrée), et distance du centre du cercle au mur du fond : celle de la
    // porte de sortie, pour que le cercle soit au croisement des axes des deux portes de sa salle.
    const float TutoStairHalf = 3f, TutoStairCeiling = 7f, TutoCircleGap = TutoStairHalf;
    const float TutoStairs = 1f, TutoRun = 5 * StepDepth;
    // La niche est entre le centre du Hub II et son fond, comme sur le plan.
    const float TutorialKennelDistance = 4.8f;
    // Ouverture des murs aux portes blindées entre deux salles : l'encastrement noir entoure toute la porte, qui s'y enfonce sans
    // traverser ses bandes. Côté Hub, le mur garde l'ouverture du passage du chapiteau.
    static readonly Vector2 TutoDoorHole = ZoneDoor.RecessSize(DoorWidth, DoorHeight);
    static float TutoDoorHalf(bool hub) => (hub ? DoorWidth : TutoDoorHole.x) * 0.5f;

    // Construit la carte étape par étape. Les salles et leurs collisions sont faites dès le premier MoveNext.
    public static IEnumerator BuildTutorial(Transform parent, TutorialRefs refs)
    {
        const float H = Wall * 0.5f;
        var root = new GameObject("Tutoriel").transform;
        root.SetParent(parent, false);
        refs.root = root;
        Vector3 hub = HubCenter(TutorialHubIndex);
        float south = hub.z - HubRadius - 0.5f, north = hub.z + HubRadius + 0.5f;

        // ---------- R1 (10 x 16 x 5,5 m) et R2 (12 x 12 x 5,5 m) ----------
        const float R1Half = 5f, R2Half = 6f;
        float r2N = south - H, r2S = r2N - 12f, r12 = r2S - H, r1N = r12 - H, r1S = r1N - 16f;
        refs.spawn = new Vector3(0f, 0.95f, (r1N + r1S) * 0.5f);
        TutoFloor(root, -R1Half - H, R1Half + H, r1S - H, r12, 0f);
        TutoFloor(root, -R2Half - H, R2Half + H, r12, south, 0f);
        TutoCeiling(root, -R1Half, R1Half, r1S, r12, 5.5f);
        TutoCeiling(root, -R2Half, R2Half, r12, r2N, 5.5f);
        foreach (int s in new[] { -1, 1 })
        {
            TutoWall(root, new Vector3(s * (R1Half + H), 0f, r1S - Wall), new Vector3(s * (R1Half + H), 0f, r1N), 0f, 5.5f);
            TutoWall(root, new Vector3(s * (R2Half + H), 0f, r1N), new Vector3(s * (R2Half + H), 0f, south + H), 0f, 5.5f);
        }
        TutoWall(root, new Vector3(-R1Half, 0f, r1S - H), new Vector3(R1Half, 0f, r1S - H), 0f, 5.5f);
        // Mur entre R1 et R2 : aussi large que R2, il rejoint les murs de R1, plus étroite.
        TutoWall(root, new Vector3(-R2Half, 0f, r12), new Vector3(R2Half, 0f, r12), 0f, 5.5f, 0f);
        TutoWall(root, new Vector3(-R2Half, 0f, south), new Vector3(R2Half, 0f, south), 0f, 5.5f, 0f, hubDoor: true);
        refs.mounds[0] = new Vector3(3.65f, 0f, r2S + 5.6f);
        refs.mounds[1] = new Vector3(1f, 0f, r2S + 8.2f);
        refs.mounds[2] = new Vector3(-3.25f, 0f, r2S + 6.7f);

        // ---------- R3, R4, R5 (6 x 12 x 7 m), chacune avec un escalier d'un mètre à mi-longueur ----------
        // Portes au milieu du palier du haut ; cercles au croisement des axes des deux portes.
        const float W = TutoStairHalf, C = TutoStairCeiling;
        float r3S = north + H, r3N = r3S + 12f, r3Door = r3N - W;
        float r4W = W + Wall, r4E = r4W + 12f, r5X = r4E - W;
        float r5S = r3N + Wall, r5N = r5S + 12f, rowZ = r5N - W;
        TutoStairRoom(root, new Vector3(0f, 0f, r3S), Vector3.forward, 0f);
        TutoStairRoom(root, new Vector3(r4W, 0f, r3Door), Vector3.right, 1f);
        TutoStairRoom(root, new Vector3(r5X, 0f, r5S), Vector3.forward, 2f);
        TutoWall(root, new Vector3(-W, 0f, north), new Vector3(W, 0f, north), 0f, C, 0f, hubDoor: true);
        TutoWall(root, new Vector3(-W - H, 0f, north - H), new Vector3(-W - H, 0f, r3N + Wall), 0f, C);
        TutoWall(root, new Vector3(W + H, 0f, north - H), new Vector3(W + H, 0f, r3N), 0f, C + 1f, r3Door, 1f);
        TutoWall(root, new Vector3(-W, 0f, r3N + H), new Vector3(W + Wall, 0f, r3N + H), 0f, C + 1f);
        TutoWall(root, new Vector3(r4W, 0f, r3N + H), new Vector3(r4E, 0f, r3N + H), 1f, C + 2f, r5X, 2f);
        TutoWall(root, new Vector3(r4W, 0f, r3N - W * 2f - H), new Vector3(r4E, 0f, r3N - W * 2f - H), 1f, C + 1f);
        TutoWall(root, new Vector3(r4E + H, 0f, r3N - W * 2f - Wall), new Vector3(r4E + H, 0f, r3N + H), 1f, C + 1f);
        TutoWall(root, new Vector3(r4E + H, 0f, r3N + H), new Vector3(r4E + H, 0f, r5N + Wall), 2f, C + 2f);
        TutoWall(root, new Vector3(r5X - W, 0f, r5N + H), new Vector3(r4E, 0f, r5N + H), 2f, C + 2f);
        refs.circles[0] = new Vector3(0f, 1f, r3N - TutoCircleGap);
        refs.circles[1] = new Vector3(r4E - TutoCircleGap, 2f, r3Door);
        refs.circles[2] = new Vector3(r5X, 3f, r5N - TutoCircleGap);

        // ---------- R6, R7, R8 (8 x 8 x 5,5 m), en ligne vers -X ----------
        float rowS = rowZ - 4f, rowN = rowZ + 4f, r6E = r5X - W - Wall;
        // Axes des quatre murs à porte.
        var edges = new[] { r6E + H, r6E - 8f - H, r6E - 16f - Wall - H, r6E - 24f - Wall * 2f - H };
        TutoWall(root, new Vector3(edges[0], 0f, r5S), new Vector3(edges[0], 0f, rowN), 2f, C + 2f, rowZ, 3f);
        for (int k = 1; k < 4; k++)
            TutoWall(root, new Vector3(edges[k], 0f, rowS), new Vector3(edges[k], 0f, rowN), 3f, 8.5f, rowZ, 3f, k == 3);
        for (int k = 0; k < 3; k++)
        {
            float east = edges[k], west = edges[k + 1];
            TutoFloor(root, west, east, rowS - H, rowN + H, 3f);
            TutoCeiling(root, west + H, east - H, rowS, rowN, 8.5f);
            foreach (float z in new[] { rowS - H, rowN + H })
                TutoWall(root, new Vector3(west - (k == 2 ? H : 0f), 0f, z), new Vector3(east + (k == 0 ? H : 0f), 0f, z), 3f, 8.5f);
        }

        // ---------- Portes blindées, tournées vers la salle d'où vient le joueur ----------
        void Door(TutorialDoor door, Vector3 at, Vector3 back) =>
            refs.doors[(int)door] = ZoneDoor.Create(root, at, Quaternion.LookRotation(back), DoorWidth, DoorHeight, door != TutorialDoor.R2Hub && door != TutorialDoor.R8Hub);
        Door(TutorialDoor.R1R2, new Vector3(0f, 0f, r12), Vector3.back);
        Door(TutorialDoor.R2Hub, new Vector3(0f, 0f, south), Vector3.back);
        Door(TutorialDoor.R3R4, new Vector3(W + H, 1f, r3Door), Vector3.left);
        Door(TutorialDoor.R4R5, new Vector3(r5X, 2f, r3N + H), Vector3.back);
        Door(TutorialDoor.R5R6, new Vector3(edges[0], 3f, rowZ), Vector3.right);
        Door(TutorialDoor.R6R7, new Vector3(edges[1], 3f, rowZ), Vector3.right);
        Door(TutorialDoor.R7R8, new Vector3(edges[2], 3f, rowZ), Vector3.right);
        Door(TutorialDoor.R8Hub, new Vector3(edges[3], 3f, rowZ), Vector3.right);
        Physics.SyncTransforms();
        yield return null;

        // ---------- Lampes, yeux ----------
        var rnd = new System.Random(18);
        float Mid(int k) => (edges[k] + edges[k + 1]) * 0.5f;
        // V0.9.2 : néons sans coupures au hasard ; leur lumière monte et descend lentement, comme ceux de l'Échiquier.
        FlickerLight AddLamp(Transform parent, Vector3 at, float range, float intensity, System.Random r)
        {
            var lamp = WorldBuilder.AddLamp(parent, at, range, intensity, r);
            lamp.Steady();
            lamp.Breathe();
            return lamp;
        }
        foreach (float z in new[] { r1S + 4f, r1N - 4f }) AddLamp(root, new Vector3(0f, 5.5f, z), 11f, 2f, rnd);
        AddLamp(root, new Vector3(0f, 5.5f, r2S + 6f), 13f, 2.3f, rnd);
        foreach (Vector3 at in new[] { new Vector3(0f, C, r3S + 3f), new Vector3(0f, C, r3Door), new Vector3(r4W + 3f, C + 1f, r3Door),
            new Vector3(r5X, C + 1f, r3Door), new Vector3(r5X, C + 2f, r5S + 3f), new Vector3(r5X, C + 2f, rowZ) })
            AddLamp(root, at, 12f, 2.2f, rnd);
        for (int k = 0; k < 3; k++) refs.rowLamps[k] = AddLamp(root, new Vector3(Mid(k), 8.5f, rowZ), 11f, 2.1f, rnd);
        AddEye(root, new Vector3(-5f, 2.4f, r1S + 2.2f), Vector3.right, 0.8f);
        AddEye(root, new Vector3(5f, 1.9f, r1N - 3.4f), Vector3.left, 0.6f);
        AddEye(root, new Vector3(R2Half, 2.6f, r2S + 1.9f), Vector3.left, 0.9f);
        AddEye(root, new Vector3(-W, 2.2f, r3S + 4f), Vector3.right, 0.6f);
        AddEye(root, new Vector3(r4W + 4.2f, 3.4f, r3N), Vector3.back, 0.7f);
        AddEye(root, new Vector3(r4E, 4.6f, r5S + 4.5f), Vector3.left, 0.7f);
        AddEye(root, new Vector3(Mid(0) + 2.4f, 5.4f, rowN), Vector3.back, 0.9f);
        AddEye(root, new Vector3(Mid(1) - 2.2f, 5.1f, rowN), Vector3.back, 0.7f);
        AddEye(root, new Vector3(Mid(2) + 2.8f, 5.5f, rowN), Vector3.back, 0.8f);
        yield return null;

        // ---------- Glyphes (mur du haut de la page), table de Blockhaus et sa Clé ----------
        var types = new[] { 0, 2, 1 };
        for (int k = 0; k < 3; k++)
        {
            var at = new Vector3(Mid(k), 3f + GlyphHeight, rowS + 0.04f);
            const int zone = GameRules.TutorialGlyphZone;
            refs.glyphs[k] = Glyph.Create(root, GameRules.NeutralGlyphId(zone, types[k]), types[k], true, k == 2, zone, at, Vector3.forward, Glyph.Size);
            refs.glyphs[k].SetPawCount(1);
        }
        refs.key = new Vector3(Mid(2) + 0.5f, 3f, rowZ + 1.9f);
        var table = GameArt.SpawnModelFloor("TableBlockhaus", root, BlockPropSize("TableBlockhaus"));
        if (table != null)
        {
            table.transform.localPosition = refs.key;
            AddPropCollider(table);
            Physics.SyncTransforms();
            Bounds b = WorldBounds(table.transform);
            refs.key = new Vector3(b.center.x, b.max.y, b.center.z);
        }
        yield return null;

        // ---------- Hubs ----------
        refs.hub = BuildHub(parent, TutorialHubIndex, default, 0f, HubVariant.TutorialStart);
        yield return null;
        var end = new Vector3(edges[3] - HubRadius - 0.5f, 3f, rowZ);
        refs.end = BuildHub(parent, GameRules.DeadEndHub, end, -90f, HubVariant.TutorialEnd);
        TutorialEndHub = end;
        // La niche du joueur : dans le Hub II, face à l'entrée. GameSession crée une niche par Hub de sa liste : le Hub I du Tutoriel,
        // qui n'en a pas, donne l'emplacement de celle-ci.
        refs.hub.kennelPositions = new[] { end + Vector3.left * TutorialKennelDistance };
        refs.kennel = refs.hub.kennelPositions[0];
        refs.tete = new Vector3(Mid(2), 3f, rowZ);
        refs.hub.kennelRotations = new[] { Quaternion.Euler(0f, 90f, 0f) };
        yield return null;

        // ---------- Craie : angles gris de l'Échiquier, cercles et flèches blancs ----------
        var grey = new List<ChalkSegment>();
        TutoBoxChalk(grey, -5f, 5f, r1S, r1N, 0f, 5.5f, north: 0f);
        TutoBoxChalk(grey, -R2Half, R2Half, r2S, r2N, 0f, 5.5f, south: 0f, north: 0f, southHub: true);
        for (int k = 0; k < 3; k++) TutoBoxChalk(grey, edges[k + 1] + H, edges[k] - H, rowS, rowN, 3f, 8.5f, west: rowZ, east: rowZ, westHub: k == 2);
        TutoStairChalk(grey, new Vector3(0f, 0f, r3S), Vector3.forward, 0f, 1);
        TutoStairChalk(grey, new Vector3(r4W, 0f, r3Door), Vector3.right, 1f, 1);
        TutoStairChalk(grey, new Vector3(r5X, 0f, r5S), Vector3.forward, 2f, -1);
        TutoChalkMesh(root, "Craie", grey, GameArt.ChalkLine);

        var white = new List<ChalkSegment>();
        TutoCircleAndArrow(white, refs.circles[0], Vector3.forward);
        TutoCircleAndArrow(white, refs.circles[1], Vector3.right);
        TutoCircleAndArrow(white, refs.circles[2], Vector3.forward);
        TutoChalkMesh(root, "CraieBlanche", white, TutoWhiteChalk());
        ChalkLight.Flush();

        // ---------- Reflets du damier ----------
        TutoProbe(root, new Vector3(0f, 2.75f, refs.spawn.z), new Vector3(10.4f, 5.7f, 16.4f));
        TutoProbe(root, new Vector3(0f, 2.75f, r2S + 6f), new Vector3(12.4f, 5.7f, 12.4f));
        TutoProbe(root, new Vector3(0f, 3.8f, r3S + 6f), new Vector3(6.4f, 7.6f, 12.4f));
        TutoProbe(root, new Vector3(r4W + 6f, 4.8f, r3Door), new Vector3(12.4f, 7.6f, 6.4f));
        TutoProbe(root, new Vector3(r5X, 5.8f, r5S + 6f), new Vector3(6.4f, 7.6f, 12.4f));
        for (int k = 0; k < 3; k++) refs.rowProbes[k] = TutoProbe(root, new Vector3(Mid(k), 5.75f, rowZ), new Vector3(8.4f, 5.7f, 8.4f));
        refs.end.hubProbe.RenderProbe();
    }

    // ================= Bâti =================

    static void TutoCollider(Transform root, Vector3 center, Vector3 size)
    {
        var c = new GameObject("Collision").AddComponent<BoxCollider>();
        c.transform.SetParent(root, false);
        c.center = center;
        c.size = size;
    }

    static void TutoFloor(Transform root, float x0, float x1, float z0, float z1, float y)
    {
        var mb = new MeshBuilder();
        Vector3 center = new Vector3((x0 + x1) * 0.5f, y - 0.25f, (z0 + z1) * 0.5f), size = new Vector3(x1 - x0, 0.5f, z1 - z0);
        mb.Box(center, size, 0.5f, 0b0000_0100);
        GameArt.MeshObject("Sol", root, mb.Build("TutoSol"), GameArt.CheckerFloor);
        TutoCollider(root, center, size);
    }

    static void TutoCeiling(Transform root, float x0, float x1, float z0, float z1, float y)
    {
        var mb = new MeshBuilder();
        Vector3 center = new Vector3((x0 + x1) * 0.5f, y + 0.15f, (z0 + z1) * 0.5f), size = new Vector3(x1 - x0, 0.3f, z1 - z0);
        mb.Box(center, size, 0.25f, 0b0000_1000);
        GameArt.MeshObject("Plafond", root, mb.Build("TutoPlafond"), GameArt.DarkConcrete);
        TutoCollider(root, center, size);
    }

    // Mur d'axe 'a'-'b' (le long de X ou de Z), de y0 à y1. 'door' : position du passage le long de l'axe, son seuil à 'doorY'.
    // 'hubDoor' : passage d'un Hub (sinon, ouverture de l'encastrement d'une porte blindée, TutoDoorHole).
    static void TutoWall(Transform root, Vector3 a, Vector3 b, float y0, float y1, float? door = null, float doorY = 0f, bool hubDoor = false)
    {
        bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
        float from = alongX ? a.x : a.z, to = alongX ? b.x : b.z, axis = alongX ? a.z : a.x;
        var mb = new MeshBuilder();
        void Piece(float s, float e, float low, float high)
        {
            if (e - s < 0.01f || high - low < 0.01f) return;
            float at = (s + e) * 0.5f, y = (low + high) * 0.5f;
            Vector3 center = alongX ? new Vector3(at, y, axis) : new Vector3(axis, y, at);
            Vector3 size = alongX ? new Vector3(e - s, high - low, Wall) : new Vector3(Wall, high - low, e - s);
            mb.Box(center, size, 0.5f);
            TutoCollider(root, center, size);
        }
        if (door.HasValue)
        {
            float half = TutoDoorHalf(hubDoor), s = door.Value - half, e = door.Value + half;
            Piece(from, s, y0, y1);
            Piece(e, to, y0, y1);
            Piece(s, e, doorY + (hubDoor ? DoorHeight : TutoDoorHole.y), y1);
            Piece(s, e, y0, doorY - 0.5f);
        }
        else Piece(from, to, y0, y1);
        GameArt.MeshObject("Mur", root, mb.Build("TutoMur"), GameArt.CheckerWall);
    }

    // Salle de 6 x 12 x 7 m (sols, escalier, plafond), à partir du milieu de son entrée. 'dir' : +Z ou +X.
    static void TutoStairRoom(Transform root, Vector3 entry, Vector3 dir, float low)
    {
        const float H = Wall * 0.5f, Half = TutoStairHalf;
        Vector3 side = new Vector3(dir.z, 0f, dir.x);
        float s0 = 6f - TutoRun * 0.5f, s1 = 6f + TutoRun * 0.5f;
        Rect Range(float from, float to, float half)
        {
            Vector3 a = entry + dir * from - side * half, b = entry + dir * to + side * half;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }
        Rect r = Range(-H, s0, Half + H);
        TutoFloor(root, r.xMin, r.xMax, r.yMin, r.yMax, low);
        r = Range(s1, 12f + H, Half + H);
        TutoFloor(root, r.xMin, r.xMax, r.yMin, r.yMax, low + TutoStairs);
        r = Range(0f, 12f, Half);
        TutoCeiling(root, r.xMin, r.xMax, r.yMin, r.yMax, low + TutoStairCeiling);

        var steps = new MeshBuilder();
        int count = Mathf.RoundToInt(TutoStairs / StepHeight);
        for (int k = 0; k < count; k++)
        {
            float top = (k + 1) * StepHeight;
            Vector3 c = entry + dir * (s0 + (k + 0.5f) * StepDepth) + Vector3.up * (low + top * 0.5f);
            Vector3 size = side * (Half * 2f) + dir * StepDepth + Vector3.up * top;
            steps.Box(c, size, 0.5f, 0b0011_0111);
        }
        GameArt.MeshObject("Escalier", root, steps.Build("TutoEscalier"), GameArt.CheckerFloor);
        Vector3 foot = new Vector3(entry.x, low, entry.z) + dir * s0;
        AddRamp(root, foot, foot + dir * TutoRun + Vector3.up * TutoStairs, Half * 2f);
    }

    static ReflectionProbe TutoProbe(Transform root, Vector3 at, Vector3 size)
    {
        var probe = new GameObject("Reflets").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(root, false);
        probe.transform.localPosition = at;
        probe.size = size;
        probe.boxProjection = true;
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.resolution = 64;
        probe.hdr = false;
        probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Color.black;
        probe.cullingMask = ~((1 << 2) | (1 << 5));
        probe.farClipPlane = 20f;
        probe.RenderProbe();
        return probe;
    }

    // ================= Craie =================

    static float tutoChalkSeed;

    static float TutoSeed() => tutoChalkSeed = Mathf.Repeat(tutoChalkSeed + 7.31f, 97f);

    static void TutoLine(List<ChalkSegment> list, Vector3 a, Vector3 b)
    {
        float length = Vector3.Distance(a, b);
        if (length < 0.05f) return;
        list.Add(new ChalkSegment { from = a, dir = (b - a) / length, length = length, seed = TutoSeed() });
    }

    // Trait coupé par un passage ('door' : sa position le long de l'axe).
    static void TutoLineWithDoor(List<ChalkSegment> list, Vector3 a, Vector3 b, float? door, bool hub = false)
    {
        if (!door.HasValue) { TutoLine(list, a, b); return; }
        bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
        float half = TutoDoorHalf(hub) + 0.12f;
        Vector3 At(float v) => alongX ? new Vector3(v, a.y, a.z) : new Vector3(a.x, a.y, v);
        TutoLine(list, a, At(door.Value - half));
        TutoLine(list, At(door.Value + half), b);
    }

    // Les douze arêtes d'une salle ; le trait du sol s'arrête aux portes.
    static void TutoBoxChalk(List<ChalkSegment> list, float x0, float x1, float z0, float z1, float y0, float y1,
        float? south = null, float? north = null, float? west = null, float? east = null, bool southHub = false, bool westHub = false)
    {
        x0 += ChalkGap; x1 -= ChalkGap; z0 += ChalkGap; z1 -= ChalkGap; y0 += ChalkGap; y1 -= ChalkGap;
        for (int k = 0; k < 2; k++)
        {
            bool floor = k == 0;
            float y = floor ? y0 : y1;
            TutoLineWithDoor(list, new Vector3(x0, y, z0), new Vector3(x1, y, z0), floor ? south : null, southHub);
            TutoLineWithDoor(list, new Vector3(x0, y, z1), new Vector3(x1, y, z1), floor ? north : null);
            TutoLineWithDoor(list, new Vector3(x0, y, z0), new Vector3(x0, y, z1), floor ? west : null, westHub);
            TutoLineWithDoor(list, new Vector3(x1, y, z0), new Vector3(x1, y, z1), floor ? east : null);
        }
        foreach (float x in new[] { x0, x1 })
            foreach (float z in new[] { z0, z1 })
                TutoLine(list, new Vector3(x, y0, z), new Vector3(x, y1, z));
    }

    // Salle à escalier : les deux niveaux du sol, le plafond et les quatre angles. 'doorSide' : côté de la porte du fond.
    static void TutoStairChalk(List<ChalkSegment> list, Vector3 entry, Vector3 dir, float low, int doorSide)
    {
        Vector3 side = new Vector3(dir.z, 0f, dir.x);
        float half = TutoStairHalf - ChalkGap, door = 12f - TutoStairHalf, s0 = 6f - TutoRun * 0.5f, s1 = 6f + TutoRun * 0.5f, end = 12f - ChalkGap;
        Vector3 At(float along, float across, float y) => new Vector3(entry.x, y, entry.z) + dir * along + side * across;
        float y0 = low + ChalkGap, yHigh = low + TutoStairs + ChalkGap, y1 = low + TutoStairCeiling - ChalkGap;
        foreach (int s in new[] { -1, 1 })
        {
            TutoLine(list, At(ChalkGap, half * s, y0), At(s0, half * s, y0));
            if (s == doorSide)
            {
                float gap = TutoDoorHalf(false) + 0.12f;
                TutoLine(list, At(s1, half * s, yHigh), At(door - gap, half * s, yHigh));
                TutoLine(list, At(door + gap, half * s, yHigh), At(end, half * s, yHigh));
            }
            else TutoLine(list, At(s1, half * s, yHigh), At(end, half * s, yHigh));
            TutoLine(list, At(ChalkGap, half * s, y1), At(end, half * s, y1));
            TutoLine(list, At(ChalkGap, half * s, y0), At(ChalkGap, half * s, y1));
            TutoLine(list, At(end, half * s, yHigh), At(end, half * s, y1));
        }
        TutoLine(list, At(end, -half, yHigh), At(end, half, yHigh));
        TutoLine(list, At(end, -half, y1), At(end, half, y1));
        TutoLine(list, At(ChalkGap, -half, y1), At(ChalkGap, half, y1));
    }

    // Cercle au sol, et flèche vers le bas sur le mur du fond ('toWall').
    static void TutoCircleAndArrow(List<ChalkSegment> list, Vector3 center, Vector3 toWall)
    {
        // Trois passages de la main, presque confondus.
        foreach (float extra in new[] { 0f, 0.05f, -0.04f })
        {
            float r = TutorialCircle + extra;
            list.Add(new ChalkSegment { from = center + Vector3.up * 0.03f, ring = r, angle = extra * 40f, length = Mathf.PI * 2f * r, seed = TutoSeed() });
        }
        Vector3 side = new Vector3(toWall.z, 0f, toWall.x), wall = center + toWall * (TutoCircleGap - 0.05f);
        Vector3 tip = wall + Vector3.up * 1.35f;
        foreach (float shift in new[] { 0f, 0.035f })
        {
            TutoLine(list, wall + Vector3.up * 2.75f + side * shift, tip + side * (shift * 0.4f));
            TutoLine(list, tip + Vector3.up * 0.5f + side * (0.42f + shift), tip);
            TutoLine(list, tip + Vector3.up * 0.5f - side * (0.42f + shift), tip);
        }
    }

    static Material tutoWhite;

    static Material TutoWhiteChalk()
    {
        if (tutoWhite != null || GameArt.ChalkLine == null) return tutoWhite;
        tutoWhite = new Material(GameArt.ChalkLine) { name = "CraieTutoriel" };
        tutoWhite.SetColor("_Color", new Color(1.5f, 1.5f, 1.5f, 1f));
        tutoWhite.SetFloat("_HalfWidth", 0.09f);
        tutoWhite.SetFloat("_Stroke", 0.02f);
        tutoWhite.SetFloat("_Dark", 0.85f);
        tutoWhite.SetFloat("_Pull", 0.07f);
        return tutoWhite;
    }

    // Tous les traits en un maillage (même format que BuildChalkLines : les quatre lampes les plus fortes de chaque point).
    static void TutoChalkMesh(Transform root, string name, List<ChalkSegment> segments, Material material)
    {
        if (material == null || segments.Count == 0) return;
        var lamps = root.GetComponentsInChildren<FlickerLight>(true);
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector4>();
        var ids = new List<Vector4>();
        var weights = new List<Vector4>();
        var t = new List<int>();
        foreach (var s in segments)
        {
            float start = -ChalkOvershoot, total = s.length + ChalkOvershoot * 2f;
            int steps = Mathf.Max(1, Mathf.CeilToInt(total / (s.ring > 0f ? ChalkRingStep : ChalkLightStep)));
            int first = v.Count;
            for (int q = 0; q <= steps; q++)
            {
                float d = start + total * q / steps;
                Vector3 p = s.At(d);
                Vector4 id = Vector4.zero, w = Vector4.zero;
                foreach (var lamp in lamps)
                {
                    float range = lamp.Range;
                    if (range <= 0f) continue;
                    float force = lamp.BaseBrightness * ChalkLight.Attenuation(Vector3.Distance(p, lamp.LightPosition) / range);
                    int weakest = 0;
                    for (int k = 1; k < 4; k++) if (w[k] < w[weakest]) weakest = k;
                    if (force < 0.002f || force <= w[weakest] || lamp.ChalkSlot < 0) continue;
                    id[weakest] = lamp.ChalkSlot;
                    w[weakest] = force;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    v.Add(p);
                    n.Add(s.Along(d));
                    uv.Add(new Vector4(d, side, s.seed, s.length));
                    ids.Add(id);
                    weights.Add(w);
                }
                if (q == steps) continue;
                int f = first + q * 2;
                t.Add(f); t.Add(f + 1); t.Add(f + 2);
                t.Add(f + 2); t.Add(f + 1); t.Add(f + 3);
            }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, ids);
        mesh.SetUVs(2, weights);
        // V0.9.2 : seuil d'apparition (shader ChalkLine) : 0, toujours visible. Sans ce canal, le shader lit une valeur quelconque
        // et cachait les traits du Tutoriel (cercles, flèches, angles).
        mesh.SetUVs(3, new List<Vector4>(new Vector4[v.Count]));
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        Bounds bounds = mesh.bounds;
        bounds.Expand(0.5f);
        mesh.bounds = bounds;
        var r = GameArt.MeshObject(name, root, mesh, material).GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }
}
