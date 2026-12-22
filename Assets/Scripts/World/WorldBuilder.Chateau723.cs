using System.Collections.Generic;
using UnityEngine;

// V0.7.23 (11.3) : Château.
// - Étages intermédiaires des Tours et du Donjon (à 10 et 20 m pour une Tour) : toujours garnis de caisses, de tonneaux et de gros
//   tonneaux, empilés les uns sur les autres en amas de stockage (l'arrivée de l'escalier reste dégagée).
// - Cimetières : au pied des murs, des cailloux et rochers (de 0,2 à 0,35 fois la taille d'un personnage), de tailles et rotations
//   différentes (modèles Meshy Resources/Art/Caillou1 et Caillou2, même texture de roche grise ; sinon des rochers taillés à facettes).
public static partial class WorldBuilder
{
    // Arrivée de l'escalier sur un étage : rien n'est posé à moins de cet angle (degrés) de part et d'autre.
    const float StorageAccessClear = 55f;

    // Angle (degrés) où le colimaçon de KitSpiral (de y0 à y1, départ 'start') atteint la hauteur 'level'.
    static float SpiralAngleAt(float rIn, float rOut, float y0, float y1, float start, float level)
    {
        float rMid = (rIn + rOut) * 0.5f;
        float stepAngle = SpiralTread / rMid * Mathf.Rad2Deg;
        int steps = Mathf.Max(1, CeilSteps((y1 - y0) / SpiralRise));
        float rise = (y1 - y0) / steps;
        return start + (level - y0) / rise * stepAngle;
    }

    static void FurnishTowerFloors(RoundPlan tower, Transform props, System.Random rnd)
    {
        float disc = tower.stairInner - 0.05f;
        if (disc < 2f) return;
        foreach (var (y, access) in tower.midFloors)
        {
            Vector3 c = new Vector3(tower.center.x, y, tower.center.z);
            var placed = new List<(Vector3 p, float r)>();
            int candlesBefore = candleCount;
            floorCrates.Clear();
            // Les amas font le tour de l'étage (hors arrivée de l'escalier), à intervalles d'environ 1,6 m le long du bord.
            float step = Mathf.Clamp(1.6f / disc * Mathf.Rad2Deg, 18f, 60f);
            int piles = Mathf.Max(3, FloorSteps((360f - 2f * StorageAccessClear) / step * 0.7f));
            float angle = access + StorageAccessClear + step * 0.5f;
            for (int k = 0; k < piles * 3 && piles > 0; k++, angle += step * Rand(rnd, 0.9f, 1.3f))
            {
                if (Mathf.Abs(Mathf.DeltaAngle(angle, access)) < StorageAccessClear) continue;
                if (StoragePile(c, disc, angle, placed, props, rnd)) piles--;
            }
            // V0.7.25 (EE4) : 5 % des étages intermédiaires ont un Rasput Prototype sur une caisse libre.
            if (rnd.NextDouble() < RasputPrototypeChance)
            {
                var free = floorCrates.FindAll(k => k != null && !crateTopsUsed.Contains(k) && !HollowCrate(k));
                if (free.Count > 0)
                {
                    var crate = free[rnd.Next(free.Count)];
                    crateTopsUsed.Add(crate);
                    RasputPrototype(crate, props, rnd);
                }
            }
            // V0.7.25 : bougies par étage (V0.7.26 : 5) (celles posées sur les caisses comprises).
            TowerFloorCandlesAt(c, disc, access, candleCount - candlesBefore, placed, props, rnd);
        }
    }

    // V0.8.9 : un étage intermédiaire sur deux des Tours et du Donjon a une Peluche Lapin (O6) au sol,
    // posée par l'hôte (objet comme les autres : contour blanc, ramassée et reposée). Sa place : sur le plancher, à l'écart du bord
    // (rambardes, vide de l'escalier), de l'arrivée de l'escalier et de tout objet déjà posé.
    // V0.9.2 : le dernier étage aussi, une fois sur deux (à l'écart de l'ouverture de l'escalier, de ses rambardes et du mur).
    const float TowerRabbitChance = 0.5f, TowerRabbitClear = 0.3f, TopRabbitOpeningClear = 20f;

    // 'topRnd' : tirage à part pour les derniers étages (les Peluches des étages intermédiaires restent à leur place pour une même graine).
    static void TowerRabbitSpots(ChateauPlan plan, ZoneRefs refs, System.Random rnd, System.Random topRnd)
    {
        Physics.SyncTransforms();
        foreach (var tower in plan.rounds)
        {
            var floors = new List<(float y, float radius, float from, float to, System.Random r)>();
            foreach (var (y, access) in tower.midFloors)
                floors.Add((y, tower.stairInner - 0.05f, access - StorageAccessClear * 0.5f, access + StorageAccessClear * 0.5f, rnd));
            if (tower.topRadius > 0f)
                floors.Add((tower.topY, tower.topRadius, tower.arrivalFrom - TopRabbitOpeningClear, tower.arrivalTo + TopRabbitOpeningClear, topRnd));
            foreach (var (y, radius, from, to, r) in floors)
            {
                if (r.NextDouble() >= TowerRabbitChance) continue;
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    float a = Rand(r, 0f, 360f);
                    if (InSector(a, from, to)) continue;
                    Vector3 p = new Vector3(tower.center.x, y, tower.center.z) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Rand(r, 0.8f, radius - 0.9f);
                    // Le plancher juste dessous, et rien autour (caisses, bougies, mannequin, rambardes, puits...).
                    if (!Say(Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 0.7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(hit.point.y - y) <= 0.1f)) continue;
                    Vector3 at = new Vector3(p.x, Say(hit.point.y), p.z);
                    if (Say(Physics.CheckSphere(at + Vector3.up * (TowerRabbitClear + 0.05f), TowerRabbitClear, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))) continue;
                    // Tournée vers le centre de l'étage, à peu près.
                    refs.rabbitSpots.Add((at, a + 180f + Rand(r, -40f, 40f)));
                    break;
                }
            }
        }
    }

    // V0.7.25 : caisses du dessus des amas de l'étage en cours (Rasput Prototype).
    static readonly List<GameObject> floorCrates = new List<GameObject>();

    // Un amas : 1 à 3 objets au sol, côte à côte contre le bord de l'étage, et sur chacun une pile de 0 à 2 objets.
    static bool StoragePile(Vector3 c, float disc, float angle, List<(Vector3 p, float r)> placed, Transform props, System.Random rnd)
    {
        Vector3 outward = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
        Vector3 along = Vector3.Cross(Vector3.up, outward);
        int bases = 1 + rnd.Next(2);
        bool any = false;
        float offset = -(bases - 1) * 0.45f;
        for (int b = 0; b < bases; b++, offset += 0.9f)
        {
            double pick = rnd.NextDouble();
            string model = pick < 0.45 ? ModelVariant("Caisse", rnd) : pick < 0.75 ? "Tonneau" : "TonneauGros";
            var go = SpawnStorage(model, props, rnd);
            if (go == null) continue;
            Bounds lb = GameArt.LocalBounds(go.transform);
            float r = Mathf.Max(lb.extents.x, lb.extents.z) * go.transform.lossyScale.x;
            // Contre le bord de l'étage (le vide de l'escalier autour). V0.7.25 : en retrait de la rambarde (0,45 m du bord).
            Vector3 p = c + outward * (disc - r - 0.45f) + along * offset;
            if (Say(Flat(p - c) + r > disc - 0.4f || placed.Exists(q => Flat(q.p - p) < q.r + r + 0.05f))) { Object.Destroy(go); continue; }
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, angle + Rand(rnd, -15f, 15f), 0f));
            AddPropCollider(go);
            placed.Add((p, r));
            any = true;
            // Pile : on pose sur le dessus de l'objet du dessous (pas sur un gros tonneau, déjà haut).
            GameObject below = go;
            string belowModel = model;
            int stack = belowModel == "TonneauGros" ? rnd.Next(2) : 1 + rnd.Next(2);
            for (int s = 0; s < stack; s++)
            {
                string up = rnd.NextDouble() < 0.6 ? ModelVariant("Caisse", rnd) : "Tonneau";
                var top = SpawnStorage(up, props, rnd);
                if (top == null) break;
                Bounds wb = WorldBounds(below.transform);
                Bounds tb = GameArt.LocalBounds(top.transform);
                float tr = Mathf.Max(tb.extents.x, tb.extents.z) * top.transform.lossyScale.x;
                // Pas plus large que ce qui le porte (il ne déborde ni dans le vide ni sur l'amas voisin).
                if (tr > Mathf.Max(wb.extents.x, wb.extents.z) + 0.1f) { Object.Destroy(top); break; }
                Vector3 at = new Vector3(wb.center.x, wb.max.y, wb.center.z) + Random2(rnd, 0.08f);
                top.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Rand(rnd, 0f, 360f), 0f));
                AddPropCollider(top);
                below = top;
                belowModel = up;
            }
            if (belowModel.StartsWith("Caisse"))
            {
                floorCrates.Add(below);
                AnvilOnCrate(below, props, rnd);
            }
        }
        return any;
    }

    static GameObject SpawnStorage(string model, Transform props, System.Random rnd)
    {
        var go = GameArt.SpawnModelFloor(model, props, ModelHeight(model));
        if (go == null) return null;
        DressProp(go, model, rnd);
        return go;
    }

    static Vector3 Random2(System.Random rnd, float max) => new Vector3(Rand(rnd, -max, max), 0f, Rand(rnd, -max, max));

    // ---------- Cailloux des cimetières ----------

    // V0.7.24 (Note 03) : deux fois plus gros (avant : 0,2 à 0,35 fois la taille d'un personnage), et tout le pied des murs en est
    // ceinturé : les cailloux se suivent, en se chevauchant un peu.
    // V0.7.24 : plus serrés (un pas de 50 à 75 % de leur largeur), ils peuvent se toucher et s'imbriquer ; chacun est enfoncé de 15 %
    // de son épaisseur dans le mur contre lequel il est posé.
    const float RockMinScale = 0.4f, RockMaxScale = 0.7f, RockStepMin = 0.5f, RockStepMax = 0.75f, RockWallSink = 0.15f;
    // Deux cailloux ne sont jamais presque au même endroit (coins du cimetière, où deux murs se rejoignent).
    const float RockMinGap = 0.35f;

    // Le long de chaque mur d'un cimetière (côté gravier), des cailloux et rochers les uns à la suite des autres (V0.7.24) ; jamais devant
    // une porte, son petit escalier, l'entrée d'une Tour, ni contre une croix, une pierre tombale ou un monticule.
    static void BuildCemeteryRocks(Maze m, ChateauPlan plan, Transform props, List<(Vector3 p, float r)> placed, System.Random rnd)
    {
        if (plan.yards.Count == 0) return;
        var holder = new GameObject("Z" + m.zone + "_CimetieresCailloux").transform;
        holder.SetParent(props, false);
        var cells = new List<Vector2Int>(plan.yards);
        cells.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        float ground = -CemeteryDepth;
        float face = Cell * 0.5f - Wall * 0.5f;
        float doorClear = DoorWidth * 0.5f + 0.4f, stairRun = StairRun(CemeteryDepth) + 0.3f;
        var rocks = new List<(Vector3 p, float r)>();
        // V0.9.2 : chaque gros caillou posé, et le mur qui le porte (pour en retirer une part et semer les petits autour).
        var belt = new List<(GameObject go, Vector3 p, float r, float h, Vector3 cc, Vector3 n, Vector3 side, bool door)>();
        Material bigMaterial = null;
        foreach (var cell in cells)
        {
            Vector3 cc = m.Center(cell.x, cell.y);
            for (int d = 0; d < 4; d++)
            {
                var nb = new Vector2Int(cell.x + DI[d], cell.y + DJ[d]);
                if (plan.yards.Contains(nb)) continue;
                Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
                bool door = m.InGrid(nb.x, nb.y) && !HasWall(m, cell.x, cell.y, d);
                // Les cailloux se suivent d'un bout à l'autre du mur (un pas d'un peu moins que leur largeur).
                float t = -face + Rand(rnd, 0f, 0.15f);
                while (t < face - 0.1f)
                {
                    if (door && Mathf.Abs(t) < doorClear) { t += 0.3f; continue; }
                    float h = CharacterHeight * Rand(rnd, RockMinScale, RockMaxScale);
                    var rock = SpawnRock(holder, h, rnd);
                    if (rock == null) return;
                    rock.transform.rotation = Quaternion.Euler(Rand(rnd, -12f, 12f), Rand(rnd, 0f, 360f), Rand(rnd, -12f, 12f));
                    Bounds wb = WorldBounds(rock.transform);
                    float depth = Mathf.Abs(n.x) * wb.extents.x + Mathf.Abs(n.z) * wb.extents.z;
                    float along = Mathf.Abs(side.x) * wb.extents.x + Mathf.Abs(side.z) * wb.extents.z;
                    float r = Mathf.Max(wb.extents.x, wb.extents.z);
                    // Contre le mur, un peu enfoncé dans le gravier (il n'a pas l'air posé dessus).
                    // Enfoncé dans le mur de 15 % de son épaisseur (2 x 'depth').
                    Vector3 p = new Vector3(cc.x, ground, cc.z) + n * (face - depth + 2f * depth * RockWallSink) + side * (t + along);
                    Vector3 offset = p - new Vector3(wb.center.x, wb.min.y, wb.center.z);
                    rock.transform.position += offset + Vector3.down * (h * 0.08f);
                    if (door && Mathf.Abs(t + along) < doorClear + along
                        || !RockFree(plan, p, r, door ? cc + n * face : (Vector3?)null, n, doorClear, stairRun, placed, rocks))
                    {
                        Object.Destroy(rock);
                        t += 0.3f;
                        continue;
                    }
                    rocks.Add((p, r));
                    AddPropCollider(rock);
                    belt.Add((rock, p, r, h, cc, n, side, door));
                    if (bigMaterial == null) bigMaterial = rock.GetComponentInChildren<Renderer>().sharedMaterial;
                    t += along * 2f * Rand(rnd, RockStepMin, RockStepMax);
                }
            }
        }
        // V0.9.2 : tirage à part (la ceinture de gros cailloux reste la même, à ceux retirés près).
        var thin = new System.Random(rnd.Next());
        ThinCemeteryRocks(belt, rocks, thin);
        ScatterSmallRocks(plan, holder, belt, rocks.Count, bigMaterial, ground, doorClear, stairRun, face, placed, thin);
        placed.AddRange(rocks);
    }

    // ---------- V0.9.2 : moins de gros cailloux, des petits autour ----------

    // Part des gros cailloux retirés ; part des petits dans le total (30 % de gros, 70 % de petits) ; taille d'un petit par rapport
    // à un gros ; distance au mur (face) jusqu'où ils s'éparpillent (les bougies sont posées à 1,1 m au moins).
    const float RockRemoved = 0.25f, SmallRockShare = 0.7f, SmallRockScale = 0.2f, SmallRockReach = 1f;

    // Retire RockRemoved des gros cailloux, au hasard (ils sont désactivés tout de suite : leur collision ne compte plus).
    static void ThinCemeteryRocks(List<(GameObject go, Vector3 p, float r, float h, Vector3 cc, Vector3 n, Vector3 side, bool door)> belt,
        List<(Vector3 p, float r)> rocks, System.Random rnd)
    {
        int remove = RoundSteps(belt.Count * RockRemoved);
        var order = new List<int>();
        for (int i = 0; i < belt.Count; i++) order.Add(i);
        Shuffle(order, rnd);
        var gone = new HashSet<Vector3>();
        for (int k = 0; k < remove; k++)
        {
            GameObject go = belt[order[k]].go;
            gone.Add(belt[order[k]].p);
            go.SetActive(false);
            Object.Destroy(go);
        }
        rocks.RemoveAll(q => gone.Contains(q.p));
    }

    // Petits cailloux (SmallRockScale fois la taille des gros) au pied des murs, autour des gros et dans les trous laissés par ceux
    // retirés, jusqu'à SmallRockShare du total. Performances : un rocher à facettes de 80 triangles (au lieu des ~1 650 des modèles),
    // sans ombre portée ni collision (on marche dessus) ; lisibles, ils sont fusionnés par blocs de 10 m avec le petit décor
    // (WorldBuilder.Merge) : quelques objets dessinés par cimetière.
    static void ScatterSmallRocks(ChateauPlan plan, Transform holder,
        List<(GameObject go, Vector3 p, float r, float h, Vector3 cc, Vector3 n, Vector3 side, bool door)> belt, int bigCount,
        Material material, float ground, float doorClear, float stairRun, float face, List<(Vector3 p, float r)> placed, System.Random rnd)
    {
        if (belt.Count == 0) return;
        int wanted = RoundSteps(bigCount * SmallRockShare / (1f - SmallRockShare));
        if (material == null) material = RockMaterial;
        var smalls = new List<(Vector3 p, float r)>();
        var bigs = new List<(Vector3 p, float r)>();
        foreach (var b in belt) if (b.go != null && b.go.activeSelf) bigs.Add((b.p, b.r));
        for (int tries = 0; smalls.Count < wanted && tries < wanted * 25; tries++)
        {
            var b = belt[rnd.Next(belt.Count)];
            float h = CharacterHeight * Rand(rnd, RockMinScale, RockMaxScale) * SmallRockScale;
            float r = h * 0.6f;
            // Le long du mur autour de ce caillou, entre le mur et SmallRockReach devant lui.
            float off = Rand(rnd, r * 0.6f, SmallRockReach - r);
            Vector3 p = new Vector3(b.cc.x, ground, b.cc.z) + b.n * (face - off) + b.side * (Vector3.Dot(b.p - b.cc, b.side) + Rand(rnd, -b.r * 2f, b.r * 2f));
            float along = Vector3.Dot(p - b.cc, b.side);
            if (Mathf.Abs(along) > face - r) continue;
            if (b.door && Mathf.Abs(along) < doorClear + r) continue;
            // Ils peuvent toucher un gros caillou, pas disparaître dedans ; entre petits, ils se touchent à peine.
            if (Say(bigs.Exists(q => Flat(q.p - p) < q.r * 0.75f + r))) continue;
            if (!RockFree(plan, p, r, b.door ? b.cc + b.n * face : (Vector3?)null, b.n, doorClear, stairRun, placed, smalls)) continue;
            if (Say(smalls.Exists(q => Flat(q.p - p) < (q.r + r) * 0.8f))) continue;
            var rock = GameArt.MeshObject("PetitCaillou", holder, FacetedRock(rnd.Next(RockVariants)), material);
            rock.transform.localScale = new Vector3(Rand(rnd, 0.85f, 1f), Rand(rnd, 0.55f, 0.9f), Rand(rnd, 0.75f, 1f)) * h;
            rock.transform.SetPositionAndRotation(p + Vector3.down * (h * 0.12f), Quaternion.Euler(Rand(rnd, -15f, 15f), Rand(rnd, 0f, 360f), Rand(rnd, -15f, 15f)));
            smalls.Add((p, r));
        }
        placed.AddRange(smalls);
    }

    static bool RockFree(ChateauPlan plan, Vector3 p, float r, Vector3? door, Vector3 n, float doorClear, float stairRun, List<(Vector3 p, float r)> placed, List<(Vector3 p, float r)> rocks)
    {
        if (Known(100009, out bool said))
            return said;
        learning++;
        said = RockFreeHere(plan, p, r, door, n, doorClear, stairRun, placed, rocks);
        learning--;
        return Say(said, 100009);
    }

    static bool RockFreeHere(ChateauPlan plan, Vector3 p, float r, Vector3? door, Vector3 n, float doorClear, float stairRun, List<(Vector3 p, float r)> placed,
        List<(Vector3 p, float r)> rocks)
    {
        foreach (var round in plan.rounds)
        {
            if (Flat(round.center - p) < round.radius + r + 0.4f) return false;
            // Devant l'entrée de la Tour : un passage de 3 m de large sur 7 m.
            Vector3 entry = Quaternion.Euler(0f, round.doorAngle, 0f) * Vector3.forward;
            Vector3 rel = Flat3(p - round.center);
            float along = Vector3.Dot(rel, entry), across = Mathf.Abs(Vector3.Dot(rel, new Vector3(entry.z, 0f, -entry.x)));
            if (along > 0f && along < round.radius + 7f && across < 1.5f + r + 0.3f) return false;
        }
        // Le petit escalier qui descend de la porte.
        if (door.HasValue)
        {
            Vector3 rel = Flat3(p - door.Value);
            float inward = -Vector3.Dot(rel, n), across = Mathf.Abs(Vector3.Dot(rel, new Vector3(n.z, 0f, n.x)));
            if (inward < stairRun + r && across < doorClear + r) return false;
        }
        foreach (var q in placed) if (Flat(q.p - p) < q.r + r + 0.15f) return false;
        // Entre cailloux : ils peuvent se toucher et se chevaucher, pas se confondre (coins du cimetière).
        foreach (var q in rocks) if (Flat(q.p - p) < (q.r + r) * RockMinGap) return false;
        return true;
    }

    // Caillou de hauteur 'height' : un des deux modèles Meshy (Resources/Art/Caillou1, Caillou2), sinon un rocher taillé à facettes.
    static GameObject SpawnRock(Transform parent, float height, System.Random rnd)
    {
        var go = GameArt.SpawnModelFloor("Caillou" + (1 + rnd.Next(2)), parent, height);
        if (go != null)
        {
            // Pas d'instanciation sur Mac (voir GameArt.IsMac) : le matériau des cailloux l'active dans son fichier.
            if (GameArt.IsMac && !Application.isEditor)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    if (r.sharedMaterial != null) r.sharedMaterial.enableInstancing = false;
            // Plus ou moins trapu (sa plus grande dimension reste 'height').
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(Rand(rnd, 0.85f, 1f), Rand(rnd, 0.7f, 1f), Rand(rnd, 0.85f, 1f)));
            return go;
        }
        var rock = GameArt.MeshObject("Caillou", parent, FacetedRock(rnd.Next(RockVariants)), RockMaterial);
        // Sa plus grande dimension vaut 'height' (comme un modèle posé par SpawnModelFloor) ; plus ou moins trapu.
        rock.transform.localScale = new Vector3(Rand(rnd, 0.85f, 1f), Rand(rnd, 0.7f, 1f), Rand(rnd, 0.75f, 1f)) * height;
        return rock;
    }

    const int RockVariants = 4;
    static readonly Mesh[] rockMeshes = new Mesh[RockVariants];
    static Material rockMaterial;
    static Material RockMaterial => rockMaterial != null ? rockMaterial
        : rockMaterial = GameArt.Lit("CaillouRocheGrise", new Color(0.5f, 0.5f, 0.49f), GameArt.Noise("rock", 128, 0.7f, 0.35f, 11), 0.08f);

    // Icosaèdre subdivisé, aux sommets déplacés au hasard, à facettes plates ; base aplatie à y = 0, hauteur 1.
    static Mesh FacetedRock(int variant)
    {
        if (rockMeshes[variant] != null) return rockMeshes[variant];
        var rnd = new System.Random(4721 + variant * 97);
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var v = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        // Une subdivision : chaque arête coupée en deux.
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mid.TryGetValue(key, out int i)) return i;
            v.Add((v[a].normalized + v[b].normalized) * 0.5f);
            return mid[key] = v.Count - 1;
        }
        var tris = new List<int>();
        for (int k = 0; k < f.Length; k += 3)
        {
            int a = f[k], b = f[k + 1], c = f[k + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        // Bosses et méplats : rayon au hasard, puis le dessous écrasé (il repose sur le sol).
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i].normalized * Rand(rnd, 0.72f, 1.08f);
            if (p.y < -0.35f) p.y = -0.35f - (p.y + 0.35f) * 0.15f;
            v[i] = p;
        }
        // Plus grande dimension ramenée à 1 (comme un modèle posé par SpawnModelFloor), base à y = 0.
        var box = new Bounds(v[0], Vector3.zero);
        foreach (var p in v) box.Encapsulate(p);
        float minY = box.min.y, span = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var idx = new List<int>();
        for (int k = 0; k < tris.Count; k += 3)
        {
            // Face tournée vers l'extérieur (sens de Unity : normale = (b - a) x (c - a)).
            Vector3 a0 = v[tris[k]], b0 = v[tris[k + 1]], c0 = v[tris[k + 2]];
            if (Vector3.Dot(Vector3.Cross(b0 - a0, c0 - a0), a0 + b0 + c0) < 0f) (tris[k + 1], tris[k + 2]) = (tris[k + 2], tris[k + 1]);
            for (int s = 0; s < 3; s++)
            {
                Vector3 p = v[tris[k + s]];
                p = new Vector3(p.x / span, (p.y - minY) / span, p.z / span);
                verts.Add(p);
                uvs.Add(new Vector2(p.x + p.z * 0.7f, p.y + p.z * 0.4f));
                idx.Add(verts.Count - 1);
            }
        }
        var mesh = new Mesh { name = "Caillou" + variant };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(idx, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return rockMeshes[variant] = mesh;
    }
}
