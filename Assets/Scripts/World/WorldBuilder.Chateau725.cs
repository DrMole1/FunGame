using System.Collections.Generic;
using UnityEngine;

// V0.7.25 (11.3) : Château.
// - Bougies (Meshy, CandleArt) : 10 par étage intermédiaire des Tours et Donjons (certaines sur les caisses), 15 au dernier étage près
//   des poupées (aucune dans un dernier étage plongé dans le noir) ; beaucoup dans les chapelles et les cimetières (au sol, près des
//   murs) ; sur les autels (une : 50 %, deux : 30 %, trois : 20 %, proches l'une de l'autre) ; 1 à 4 autour des puits ; 40 % des
//   caisses (sans enclume) en portent une.
// - Rambardes (Meshy, en marbre blanc) au bord des étages des Tours et Donjons (sauf à l'arrivée de l'escalier) et, au dernier étage,
//   le long de l'ouverture de l'escalier (sauf là où l'on arrive).
// - Tours et Donjons rouges (5 %, jamais aussi plongés dans le noir) : lumières rouges ; au dernier étage, ni poupées ni lustre blanc,
//   des bougies et quelques caisses, au fond un mannequin à tête de chien aux yeux blancs lumineux ; franchir la ligne qui coupe
//   l'étage en son milieu fait apparaître une Tour (entité) près de l'arrivée de l'escalier, inactive tant qu'on ne la regarde pas,
//   qui disparaît au bout de 2 minutes (GameSession.TriggerRedTower).
// - EE3 : dans 20 % des Châteaux, une cible humaine est truquée (RiggedTarget).
// - EE4 : un étage intermédiaire de Tour ou de Donjon sur 20 porte un Pogo Prototype sur une caisse.
public static partial class WorldBuilder
{
    public static double RedTopChance = 0.05, RiggedTargetChance = 0.2, PogoPrototypeChance = 0.05;
    // V0.7.26 (Note 01) : bougies deux fois plus grandes et moins nombreuses (hormis dans les cimetières) ; plus de paquet de 6
    // (Bougie02) ; la bougie dans sa coupelle (Bougie03) seulement dans les cimetières.
    const int TowerFloorCandles = 5, TopFloorCandles = 8, RedTopCandles = 7;
    const double CandleOnCrateChance = 0.2;
    const float CandleScale = 2f;
    const int PackOfSix = 1, CemeteryOnly = 2;
    const float TowerRailHeight = 1f, RailUnit = 1.8f;
    static readonly Color RedLight = new Color(1f, 0.18f, 0.15f);

    // Teinte des lumières des bougies posées en ce moment (rouge dans une Tour rouge).
    static Color candleTint = Color.white;
    static int candleCount;

    // ---------- Bougies ----------

    static GameObject PlaceCandle(Transform parent, Vector3 floorPos, System.Random rnd, float size = 0f, bool cemetery = false)
    {
        if (size <= 0f) size = Rand(rnd, 0.3f, 0.5f) * CandleScale;
        int model;
        do model = rnd.Next(CandleArt.Models);
        while (model == PackOfSix || model == CemeteryOnly && !cemetery);
        var go = CandleArt.Spawn(parent, model, size, candleTint, true, rnd);
        if (go == null) return null;
        go.transform.SetPositionAndRotation(floorPos, Quaternion.Euler(0f, Rand(rnd, 0f, 360f), 0f));
        CandleArt.Settle(go);
        candleCount++;
        return go;
    }

    // Bougie posée sur le dessus d'un objet (caisse, autel), décalée de 'offset' (fractions du dessus), à sa mesure.
    static GameObject CandleOnTop(GameObject under, Transform parent, System.Random rnd, Vector2 offset, float size)
    {
        if (under == null) return null;
        Physics.SyncTransforms();
        Bounds b = WorldBounds(under.transform);
        size = Mathf.Min(size * CandleScale, Mathf.Min(b.size.x, b.size.z) * 0.8f);
        Vector3 at = new Vector3(b.center.x + offset.x * b.extents.x, b.max.y, b.center.z + offset.y * b.extents.z);
        // Sur la surface réelle du dessus (la collision de l'objet, sinon sa boîte englobante).
        if (Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.transform.IsChildOf(under.transform)) at.y = hit.point.y;
        return PlaceCandle(parent, at, rnd, size);
    }

    // 20 % des caisses (sans enclume) portent une bougie (AnvilOnCrate) ; V0.7.26 : jamais une caisse creuse (ouverte en haut).
    static void CandleOnCrate(GameObject crate, Transform props, System.Random rnd)
    {
        if (!HollowCrate(crate) && rnd.NextDouble() < CandleOnCrateChance) CandleOnTop(crate, props, rnd, new Vector2(Rand(rnd, -0.4f, 0.4f), Rand(rnd, -0.4f, 0.4f)), Rand(rnd, 0.25f, 0.42f));
    }

    // Une place au sol libre (aucune collision autour), pour une bougie.
    // V0.7.26 (Note 02) : caisses creuses (Caisse1 et Caisse3, ouvertes en haut) : ni enclume, ni bougie, ni Pogo Prototype dessus.
    public static bool HollowCrate(GameObject crate) => crate != null && (crate.name == "Caisse1" || crate.name == "Caisse3");

    static bool CandleRoom(Vector3 p, float radius = 0.3f) =>
        !Physics.CheckSphere(p + Vector3.up * (radius + 0.05f), radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    // Étage intermédiaire : complète jusqu'à 10 bougies (celles des caisses comprises), au sol, contre les amas, loin de l'escalier.
    static void TowerFloorCandlesAt(Vector3 c, float disc, float access, int already, List<(Vector3 p, float r)> placed, Transform props, System.Random rnd)
    {
        Physics.SyncTransforms();
        int wanted = TowerFloorCandles - already;
        for (int attempt = 0; attempt < 80 && wanted > 0; attempt++)
        {
            float a = Rand(rnd, 0f, 360f);
            if (Mathf.Abs(Mathf.DeltaAngle(a, access)) < StorageAccessClear) continue;
            Vector3 p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (disc - Rand(0.6f, 1.6f, rnd));
            if (placed.Exists(q => Flat(q.p - p) < q.r + 0.25f) || !CandleRoom(p)) continue;
            if (PlaceCandle(props, p, rnd) != null) { placed.Add((p, 0.25f)); wanted--; }
        }
    }

    static float Rand(float a, float b, System.Random rnd) => Rand(rnd, a, b);

    // Après le mobilier du Château : autels, puits, chapelles, cimetières.
    static void DressCastleCandles(Maze m, ChateauPlan plan, Transform props, System.Random rnd)
    {
        Physics.SyncTransforms();
        candleTint = Color.white;
        // (Seulement les objets posés, qui ont leur collision : ceux qui n'ont pas trouvé de place attendent, à l'origine, leur
        // destruction en fin d'image.)
        var holders = new List<Transform>();
        foreach (Transform t in props) if (t.GetComponent<Collider>() != null) holders.Add(t);
        foreach (var t in holders)
        {
            if (t.name == "Autel")
            {
                // Une (50 %), deux (30 %) ou trois (20 %) bougies, proches l'une de l'autre.
                double roll = rnd.NextDouble();
                int n = roll < 0.75 ? 1 : 2;   // V0.7.26 : moins de bougies (avant : 1, 2 ou 3)
                Vector2 o = new Vector2(Rand(rnd, -0.35f, 0.35f), Rand(rnd, -0.2f, 0.2f));
                for (int k = 0; k < n; k++)
                    CandleOnTop(t.gameObject, props, rnd, o + new Vector2((k - (n - 1) * 0.5f) * 0.4f, Rand(rnd, -0.08f, 0.08f)), Rand(rnd, 0.22f, 0.36f));
            }
            else if (t.name == "Puit")
            {
                // 1 à 4 bougies autour du puits, au sol.
                Bounds b = WorldBounds(t);
                RoundPlan round = plan.rounds.Find(r => Flat(r.center - b.center) < r.radius);
                candleTint = round != null && round.red ? RedLight : Color.white;
                int n = 1 + rnd.Next(2);   // V0.7.26 : 1 ou 2 (avant : 1 à 4)
                float start = Rand(rnd, 0f, 360f), reach = Mathf.Max(b.extents.x, b.extents.z) + 0.35f;
                for (int k = 0, put = 0; k < 12 && put < n; k++)
                {
                    Vector3 p = new Vector3(b.center.x, b.min.y, b.center.z) + Quaternion.Euler(0f, start + k * 360f / 12f * 5f, 0f) * Vector3.forward * reach;
                    if (!CandleRoom(p)) continue;
                    if (PlaceCandle(props, p, rnd) != null) put++;
                }
                candleTint = Color.white;
            }
        }
        // Chapelles (salles libres et sur schéma) : au sol, près des murs.
        foreach (var kv in plan.natures)
        {
            if (kv.Value != 3 || kv.Key.cells.Count == 0) continue;
            Room room = kv.Key;
            int wanted = 3 + room.cells.Count * 3 / 2;   // V0.7.26 : moitié moins
            for (int attempt = 0; attempt < wanted * 6 && wanted > 0; attempt++)
            {
                var cell = room.cells[rnd.Next(room.cells.Count)];
                int d = rnd.Next(4);
                if (m.keepClear.Contains(cell) || !HasWall(m, cell.x, cell.y, d) || m.HasWallHole(cell.x, cell.y, d)) continue;
                Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
                Vector3 p = m.Center(cell.x, cell.y) + n * (Cell * 0.5f - Wall * 0.5f - Rand(rnd, 0.3f, 0.55f)) + side * Rand(rnd, -2.1f, 2.1f);
                p.y = room.floor;
                if (!CandleRoom(p)) continue;
                if (PlaceCandle(props, p, rnd) != null) wanted--;
            }
        }
        // Cimetières : au sol, devant les cailloux du pied des murs (pas devant une porte).
        var yards = new List<Vector2Int>(plan.yards);
        yards.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        foreach (var cell in yards)
            for (int d = 0; d < 4; d++)
            {
                var nb = new Vector2Int(cell.x + DI[d], cell.y + DJ[d]);
                if (plan.yards.Contains(nb) || m.InGrid(nb.x, nb.y) && !HasWall(m, cell.x, cell.y, d)) continue;
                Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
                int count = 1 + rnd.Next(3);
                for (int k = 0, tries = 0; k < count && tries < 10; tries++)
                {
                    Vector3 p = m.Center(cell.x, cell.y) + n * (Cell * 0.5f - Wall * 0.5f - Rand(rnd, 1.1f, 1.6f)) + side * Rand(rnd, -2f, 2f);
                    p.y = -CemeteryDepth;
                    if (plan.rounds.Exists(r => Flat(r.center - p) < r.radius + 0.6f) || !CandleRoom(p)) continue;
                    if (PlaceCandle(props, p, rnd, 0f, true) != null) k++;
                }
            }
    }

    // ---------- Rambardes des Tours et Donjons ----------

    static void TowerRails(RoundPlan plan, Vector3 c, float rIn, float R, float top, int sides, Transform root)
    {
        var holder = new GameObject(plan.kind == 1 ? "RambardesDonjon" : "RambardesTour").transform;
        holder.SetParent(root, false);
        // Étages intermédiaires : tout le bord, sauf à l'arrivée de l'escalier.
        float rr = rIn - 0.05f - 0.22f;
        foreach (var (y, access) in plan.midFloors)
        {
            float gap = Mathf.Rad2Deg * (1.4f / Mathf.Max(1f, rr));
            float from = access + gap, span = 360f - 2f * gap;
            int n = Mathf.Max(2, Mathf.CeilToInt(span * Mathf.Deg2Rad * rr / RailUnit));
            for (int k = 0; k < n; k++)
            {
                float a0 = from + span * k / n, a1 = from + span * (k + 1) / n;
                Vector3 p0 = new Vector3(c.x, y, c.z) + Quaternion.Euler(0f, a0, 0f) * Vector3.forward * rr;
                Vector3 p1 = new Vector3(c.x, y, c.z) + Quaternion.Euler(0f, a1, 0f) * Vector3.forward * rr;
                RailSegment(holder, p0, p1);
            }
        }
        // Dernier étage : les deux bords de l'ouverture de l'escalier (les pans de dalle retirés en entier).
        float step = 360f / sides;
        float edgeFrom = float.NaN, edgeTo = float.NaN;
        for (int k = 0; k < sides; k++)
        {
            float am = (k + 0.5f) * step;
            bool skip = InSector(am, plan.arrivalFrom, plan.arrivalTo);
            if (!skip) continue;
            if (!InSector(am - step, plan.arrivalFrom, plan.arrivalTo)) edgeFrom = k * step;
            if (!InSector(am + step, plan.arrivalFrom, plan.arrivalTo)) edgeTo = (k + 1) * step;
        }
        if (float.IsNaN(edgeFrom) || float.IsNaN(edgeTo)) return;
        Vector3 floor = new Vector3(c.x, c.y + top, c.z);
        // Côté où l'escalier part vers le bas : tout le bord ; côté de l'arrivée : seulement au-dessus du vide central.
        RailRadial(holder, floor, edgeFrom, +1f, 0.35f, R - 1.2f);
        RailRadial(holder, floor, edgeTo, -1f, 0.35f, rIn - 0.15f);
    }

    // Rambarde le long du rayon 'angle' (de 'r0' à 'r1'), rentrée de 0,22 m sur la dalle (côté 'inward' : +1 vers les angles croissants).
    static void RailRadial(Transform parent, Vector3 floor, float angle, float inward, float r0, float r1)
    {
        if (r1 - r0 < 0.5f) return;
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        Vector3 into = Quaternion.Euler(0f, angle + 90f * inward, 0f) * Vector3.forward * 0.22f;
        Vector3 a = floor + dir * r0 + into, b = floor + dir * r1 + into;
        int n = Mathf.Max(1, Mathf.CeilToInt((r1 - r0) / RailUnit));
        for (int k = 0; k < n; k++) RailSegment(parent, Vector3.Lerp(a, b, k / (float)n), Vector3.Lerp(a, b, (k + 1) / (float)n));
    }

    // Un pan de rambarde (modèle Meshy "Rambarde", en marbre blanc ; sinon une main courante et des balustres) de 'p0' à 'p1' (au sol).
    static void RailSegment(Transform parent, Vector3 p0, Vector3 p1)
    {
        Vector3 d = p1 - p0;
        float len = d.magnitude;
        if (len < 0.2f) return;
        Vector3 dir = d / len;
        var holder = new GameObject("Rambarde").transform;
        holder.SetParent(parent, false);
        holder.SetPositionAndRotation((p0 + p1) * 0.5f, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)));
        var model = GameArt.SpawnModel("Rambarde", holder, TowerRailHeight);
        float depth = 0.3f;
        if (model != null)
        {
            Bounds b = GameArt.LocalBounds(model.transform);
            depth = Mathf.Max(0.2f, b.size.z);
            model.transform.localScale = new Vector3(len / Mathf.Max(0.01f, b.size.x) * 1.02f, 1f, 1f);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            Material marble = GameArt.Lit("RambardeMarbre", new Color(0.88f, 0.88f, 0.86f), GameArt.Noise("concrete", 64, 0.92f, 0.1f, 3), 0.4f);
            GameArt.Prim(PrimitiveType.Cube, holder, new Vector3(0f, TowerRailHeight - 0.05f, 0f), new Vector3(len, 0.1f, 0.25f), marble);
            GameArt.Prim(PrimitiveType.Cube, holder, new Vector3(0f, 0.05f, 0f), new Vector3(len, 0.1f, 0.25f), marble);
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 0.35f));
            for (int k = 0; k < posts; k++)
                GameArt.Prim(PrimitiveType.Cylinder, holder, new Vector3(-len * 0.5f + (k + 0.5f) * len / posts, TowerRailHeight * 0.5f, 0f), new Vector3(0.12f, TowerRailHeight * 0.4f, 0.12f), marble);
        }
        var col = holder.gameObject.AddComponent<BoxCollider>();
        col.center = Vector3.up * 0.6f;
        col.size = new Vector3(len, 1.2f, depth);
    }

    // ---------- Dernier étage d'une Tour (ou d'un Donjon) rouge ----------

    static void DressRedTop(RoundPlan round, Vector3 floor, float wallIn, Transform root, int zone, System.Random rnd)
    {
        var holder = new GameObject("EtageRouge").transform;
        holder.SetParent(root, false);
        candleTint = RedLight;
        float arrival = round.arrivalTo;
        // Le mannequin à tête de chien, au fond (en face de l'arrivée de l'escalier), tourné vers l'étage.
        float back = arrival + 180f;
        Vector3 toward = Quaternion.Euler(0f, back, 0f) * Vector3.forward;
        var mannequin = GameArt.SpawnModelFloor("Mannequin", holder, ModelHeight("Mannequin"));
        if (mannequin != null)
        {
            mannequin.transform.SetPositionAndRotation(floor + toward * (wallIn - 0.7f), Quaternion.LookRotation(-toward));
            AddMannequinDogHead(mannequin, rnd);
            GlowingEyes(mannequin);
            AddPropCollider(mannequin);
        }
        var placed = new List<(Vector3 p, float r)> { (floor + toward * (wallIn - 0.7f), 0.8f) };
        // Quelques caisses contre le mur (ni à l'arrivée, ni contre le mannequin).
        int crates = 3 + rnd.Next(3);
        for (int attempt = 0; attempt < 40 && crates > 0; attempt++)
        {
            float a = Rand(rnd, 0f, 360f);
            if (InSector(a, round.arrivalFrom - 25f, round.arrivalTo + 40f) || Mathf.Abs(Mathf.DeltaAngle(a, back)) < 20f) continue;
            var go = SpawnStorage(ModelVariant("Caisse", rnd), holder, rnd);
            if (go == null) break;
            Bounds lb = GameArt.LocalBounds(go.transform);
            float r = Mathf.Max(lb.extents.x, lb.extents.z) * go.transform.lossyScale.x;
            Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Vector3 p = floor + dir * (wallIn - r - 0.15f);
            if (placed.Exists(q => Flat(q.p - p) < q.r + r + 0.1f)) { Object.Destroy(go); continue; }
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, a + Rand(rnd, -15f, 15f), 0f));
            AddPropCollider(go);
            placed.Add((p, r));
            crates--;
            if (!HollowCrate(go) && rnd.NextDouble() < 0.5) CandleOnTop(go, holder, rnd, new Vector2(Rand(rnd, -0.3f, 0.3f), Rand(rnd, -0.3f, 0.3f)), Rand(rnd, 0.25f, 0.4f));
        }
        // Bougies au sol, surtout le long du mur et autour du mannequin.
        Physics.SyncTransforms();
        for (int attempt = 0, put = 0; attempt < 90 && put < RedTopCandles; attempt++)
        {
            float a = put < 4 ? back + Rand(rnd, -22f, 22f) : Rand(rnd, 0f, 360f);
            if (InSector(a, round.arrivalFrom - 10f, round.arrivalTo + 25f)) continue;
            Vector3 p = floor + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (wallIn - Rand(rnd, 0.6f, put < 4 ? 1.8f : 1.3f));
            if (placed.Exists(q => Flat(q.p - p) < q.r + 0.2f) || !CandleRoom(p)) continue;
            if (PlaceCandle(holder, p, rnd) != null) { placed.Add((p, 0.2f)); put++; }
        }
        candleTint = Color.white;
        // La ligne (le diamètre perpendiculaire au mannequin) et l'emplacement de la Tour (près de l'arrivée de l'escalier, à côté).
        float spawnAngle = arrival + 35f;
        Vector3 spawn = floor + Quaternion.Euler(0f, spawnAngle, 0f) * Vector3.forward * (wallIn * 0.55f);
        var trap = new GameObject("PiegeTourRouge").AddComponent<RedTowerTrap>();
        trap.transform.SetParent(holder, false);
        Vector3 look = floor - spawn;
        trap.Init(zone * 100 + round.index, floor, toward, wallIn + 0.5f, spawn, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
    }

    // Yeux blancs lumineux sur la tête de chien du mannequin (visibles même dans l'obscurité) : sur la face avant de la tête, à
    // hauteur des yeux, de part et d'autre du museau (mesuré sur le maillage de la tête).
    static void GlowingEyes(GameObject mannequin)
    {
        var head = mannequin.transform.Find("TeteDeChien");
        var mf = head != null ? head.GetComponentInChildren<MeshFilter>() : null;
        if (mf == null || mf.sharedMesh == null) return;
        Bounds b = mf.sharedMesh.bounds;
        Material white = GameArt.Unlit("YeuxBlancsLumineux", Color.white);
        float ey = b.min.y + b.size.y * 0.62f;
        var verts = mf.sharedMesh.isReadable ? mf.sharedMesh.vertices : null;
        foreach (float s in new[] { -1f, 1f })
        {
            float ex = b.center.x + s * b.size.x * 0.17f;
            float ez = b.max.z - b.size.z * 0.18f;
            if (verts != null)
            {
                // Le point le plus en avant de la tête autour de l'œil.
                float best = float.NegativeInfinity;
                foreach (var v in verts)
                    if (Mathf.Abs(v.x - ex) < b.size.x * 0.06f && Mathf.Abs(v.y - ey) < b.size.y * 0.06f && v.z > best) best = v.z;
                if (best > float.NegativeInfinity) ez = best;
            }
            var eye = GameArt.MeshObject("OeilLumineux", mf.transform, GameArt.TinySphere, white);
            eye.transform.localPosition = new Vector3(ex, ey, ez);
            eye.transform.localScale = Vector3.one * b.size.x * 0.11f;
        }
        var l = new GameObject("LueurYeux").AddComponent<Light>();
        l.transform.SetParent(mf.transform, false);
        l.transform.localPosition = new Vector3(b.center.x, ey, b.max.z + b.size.z * 0.4f);
        l.type = LightType.Point;
        l.color = Color.white;
        l.range = 2.2f;
        l.intensity = 0.8f;
        l.shadows = LightShadows.None;
    }

    // ---------- EE3 : cible humaine truquée ----------

    static void RigOneTarget(Maze m, Transform props, System.Random rnd)
    {
        if (rnd.NextDouble() >= RiggedTargetChance) return;
        var targets = new List<Transform>();
        foreach (Transform t in props) if (t.name == "CibleHumaine" && t.Find("Collier") == null && t.GetComponent<Collider>() != null) targets.Add(t);
        if (targets.Count == 0) return;
        var target = targets[rnd.Next(targets.Count)];
        Vector3 p = target.position;
        if (!m.CellAt(p, out int i, out int j)) return;
        Room room = m.RoomAt(i, j);
        Bounds area;
        if (room != null)
        {
            Vector3 a = m.Center(room.rect.xMin, room.rect.yMin) - new Vector3(Cell * 0.5f, 0f, Cell * 0.5f);
            Vector3 b = m.Center(room.rect.xMax - 1, room.rect.yMax - 1) + new Vector3(Cell * 0.5f, 0f, Cell * 0.5f);
            area = new Bounds((a + b) * 0.5f + Vector3.up * (room.floor + room.ceil) * 0.5f, new Vector3(b.x - a.x, room.ceil - room.floor + 2f, b.z - a.z));
        }
        else area = new Bounds(p + Vector3.up * 2f, new Vector3(Cell, 6f, Cell));
        var rig = RiggedTarget.Make(target.gameObject, area);
        if (rig != null) rig.name = "EE3_CibleTruquee";
    }

    // ---------- EE4 : Pogo Prototype ----------

    // Petite boîte de Pogo fermée (0,25 fois la taille d'un personnage), en noir et blanc, posée sur une caisse ; à côté, un morceau de
    // papier écrit à la main : "Prototype" en noir (80 %) ou "Coupe la tête" en rouge sang (20 %), dans la langue du joueur.
    static void PogoPrototype(GameObject crate, Transform props, System.Random rnd)
    {
        Physics.SyncTransforms();
        Bounds cb = WorldBounds(crate.transform);
        float size = CharacterHeight * 0.25f;
        var root = new GameObject("EE4_PogoPrototype").transform;
        root.SetParent(props, false);
        float yaw = crate.transform.eulerAngles.y + Rand(rnd, -20f, 20f);
        Vector3 top = new Vector3(cb.center.x, cb.max.y, cb.center.z);
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        float shift = Mathf.Min(cb.extents.x, cb.extents.z) * 0.35f;
        root.SetPositionAndRotation(top - right * shift, Quaternion.Euler(0f, yaw, 0f));
        float boxH = size * 0.82f;
        var box = GameArt.SpawnModel("PogoBox", root, boxH);
        float width = size * 0.75f;
        if (box != null)
        {
            Bounds lb = GameArt.LocalBounds(box.transform);
            width = Mathf.Max(lb.size.x, lb.size.z);
            Grey(box, "PogoBoxGris", "Art/Decor/PogoBoxGris");
        }
        else GameArt.Prim(PrimitiveType.Cube, root, Vector3.up * (boxH * 0.5f), new Vector3(width, boxH, width), GameArt.Lit("PogoProtoGris", new Color(0.4f, 0.4f, 0.4f)));
        var lid = GameArt.SpawnModel("PogoCouvercle", root, width * 1.04f);
        if (lid != null)
        {
            float thick = GameArt.LocalBounds(lid.transform).size.z;
            lid.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            lid.transform.localPosition = new Vector3(0f, boxH + thick * 0.5f, 0f);
            Grey(lid, "PogoCouvercleGris", "Art/Decor/PogoCouvercleGris");
        }
        // Le morceau de papier, à plat à côté de la boîte.
        bool cut = rnd.NextDouble() < 0.2;
        var paper = new GameObject("Papier").transform;
        paper.SetParent(props, false);
        paper.SetPositionAndRotation(top + right * (shift + width * 0.1f) + Vector3.up * 0.004f, Quaternion.Euler(0f, yaw + Rand(rnd, -25f, 25f), 0f));
        var sheet = GameArt.Prim(PrimitiveType.Cube, paper, Vector3.zero, new Vector3(0.2f, 0.004f, 0.14f), GameArt.Lit("PapierBlanc", new Color(0.92f, 0.91f, 0.88f), null, 0.05f));
        sheet.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var text = GameArt.CreateText(paper, "Message", new Vector3(0f, 0.004f, 0f), 0.014f, cut ? BloodMarks.Ink : new Color(0.05f, 0.05f, 0.05f));
        text.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        text.text = Loc.T(cut ? "Coupe la tête" : "Prototype");
        text.fontStyle = FontStyle.Italic;
    }

    static void Grey(GameObject holder, string key, string texture)
    {
        var tex = Resources.Load<Texture2D>(texture);
        if (tex == null) return;
        Material grey = GameArt.Lit(key, Color.white, tex, 0.2f);
        foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.sharedMaterial = grey;
    }
}
