using System.Collections.Generic;
using UnityEngine;

// V0.8.8 (19, Notes 02 et 04 à 06) : mobilier des salles fermées des Blockhaus. Dans chacune : un lit de survie surélevé contre un
// mur, un vieux pot en fonte rouillé près du lit (0,8 m), 4 à 6 vieux livres (dont un sur le lit), une commode contre un mur avec un
// téléphone dessus, une baignoire (50 %) et un urinoir (50 %) contre un mur ; une Cloche Décorative suspendue au plafond
// (WorldBuilder.Blockhaus). Ni seau, ni Peluche de Chat. Le contenu obligatoire de la salle (cadavre de Tête-de-Cloche, Super
// Monticule, monticules) garde sa place, comme le passage devant la porte. Chaque salle est aussi recensée pour "/close"
// et "/tp close x" (ZoneRefs.closedRooms).
public static partial class WorldBuilder
{
    // Salle fermée d'un Blockhaus : devant sa porte (côté couloir, au sol), regard tourné vers la porte.
    public class ClosedRoom
    {
        public int zone;
        public Vector3 front;
        public float yaw;
    }

    // Tailles demandées aux modèles (leur plus grande dimension) : lit de 1,9 m, pot de 0,8 m (V0.8.8 : deux fois plus gros), livre
    // de 0,28 m.
    const float SurvivalBedSize = 1.9f, IronPotSize = 0.8f, OldBookSize = 0.28f;
    const int ClosedBooksMin = 4, ClosedBooksMax = 6;
    const double ClosedBathChance = 0.5, ClosedUrinalChance = 0.5;
    // Place laissée libre au contenu obligatoire (le cadavre fait environ 2,5 x 1 m) et devant la porte.
    static readonly Vector3 ClosedContentRoom = new Vector3(2.4f, 2f, 2.8f);
    const float ClosedDoorClear = 1.6f;

    // 'edge' : milieu de la porte, au sol ; 'reserved' : contenu obligatoire de la salle, au sol.
    static void FurnishClosedRoom(Maze m, BlockhausPlan plan, LockedRoom l, float y, Transform props, ZoneRefs refs, System.Random rnd,
        Vector3 edge, List<Vector3> reserved, int zone)
    {
        Room room = l.room;
        var f = new StoreyFurnish { m = m, plan = plan, y = y, props = props, refs = refs, placed = new List<Vector3>(), storey = l.storey };
        Vector3 center = RoomFloorCenter(m, room, y);
        Vector3 outward = edge - center;
        outward.y = 0f;
        // Axe de la porte (nord-sud ou est-ouest), orienté vers le couloir.
        bool northDoor = l.edge.Item3;
        outward = northDoor ? new Vector3(0f, 0f, Mathf.Sign(outward.z == 0f ? 1f : outward.z)) : new Vector3(Mathf.Sign(outward.x == 0f ? 1f : outward.x), 0f, 0f);

        foreach (Vector3 r in reserved) f.taken.Add(new Bounds(r + Vector3.up * (ClosedContentRoom.y * 0.5f), ClosedContentRoom));
        f.taken.Add(new Bounds(edge - outward * (ClosedDoorClear * 0.5f) + Vector3.up, new Vector3(ClosedDoorClear, 2f, ClosedDoorClear)));
        int firstTaken = f.taken.Count;

        // Lit de survie contre un mur (obligatoire : chaque cellule et chaque mur sont essayés).
        GameObject bed = PlaceAgainstAnyWall(f, room, "LitSurvie", SurvivalBedSize, PlinthRelief + 0.05f, 0f, rnd);
        Bounds bedBounds = bed != null ? WorldBounds(bed.transform) : new Bounds(center, Vector3.zero);
        // Pot en fonte, au sol près du lit.
        PlaceNearOnFloor(f, room, "PotFonte", IronPotSize, bed != null ? bedBounds : (Bounds?)null, rnd);
        // Commode contre un mur, téléphone dessus.
        GameObject commode = PlaceAgainstAnyWall(f, room, "Commode", BlockPropSize("Commode"), PlinthRelief + 0.1f, 0f, rnd);
        GameObject phone = null;
        if (commode != null && PutPhoneOnTop(f, commode, rnd)) phone = f.plan.phones[f.plan.phones.Count - 1];
        // Baignoire (50 %) et urinoir (50 %) contre un mur.
        if (rnd.NextDouble() < ClosedBathChance)
            PlaceAgainstAnyWall(f, room, "Baignoire", BlockhausModelHeight("Baignoire"), 0.25f, 0f, rnd, bathtub: true);
        if (rnd.NextDouble() < ClosedUrinalChance)
        {
            float size = BlockhausModelHeight("Urinoir");
            var probe = GameArt.SpawnModelFloor("Urinoir", props, size);
            float bottom = 0f;
            if (probe != null)
            {
                bottom = Mathf.Max(PlinthHeight + 0.02f, BlockhausMountHeight("Urinoir") - GameArt.LocalBounds(probe.transform).size.y * 0.5f);
                Object.Destroy(probe);
            }
            PlaceAgainstAnyWall(f, room, "Urinoir", size, 0.02f, bottom, rnd);
        }
        // Vieux livres : un sur le lit, les autres au sol (ou sur la commode).
        int books = ClosedBooksMin + rnd.Next(ClosedBooksMax - ClosedBooksMin + 1);
        if (bed != null && PutBookOn(f, bed, rnd)) books--;
        if (commode != null && books > 0 && rnd.NextDouble() < 0.5 && PutBookOn(f, commode, rnd, phone)) books--;
        for (int k = 0; k < books; k++) PlaceNearOnFloor(f, room, "VieuxLivre", OldBookSize, null, rnd, flat: true);

        // V0.8.9 (19, Note 06) : la phrase de Piotr au mur, à hauteur des yeux.
        PiotrPhraseOnWall(f, room, rnd);

        // Aucun monticule dans un meuble de la salle.
        Physics.SyncTransforms();
        for (int k = refs.itemSpots.Count - 1; k >= 0; k--)
        {
            Vector3 p = refs.itemSpots[k];
            var probeBox = new Bounds(p + Vector3.up * 0.5f, new Vector3(MoundWidth + 0.4f, 1f, MoundWidth + 0.4f));
            for (int t = firstTaken; t < f.taken.Count; t++)
                if (f.taken[t].Intersects(probeBox)) { refs.itemSpots.RemoveAt(k); break; }
        }

        // Fiche de la salle pour les commandes.
        Vector3 front = edge + outward * 1.4f;
        refs.closedRooms.Add(new ClosedRoom
        {
            zone = zone,
            front = front,
            yaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg,
        });
    }

    // V0.8.9 (19, Note 06) : la phrase Piotr_01_xx (Assets/Sprite/PIOTR ; écriture rouge, son fond noir retiré :
    // Resources/Art/Decor/Piotr01_xx), dans la langue du joueur, sur un mur plein de la salle, à hauteur des yeux d'un personnage.
    // Elle tient dans la face d'une seule cellule (entre ses deux angles) : aucun autre mur ne coupe ses lettres. Pas devant une
    // porte, ni derrière un meuble qui monte jusqu'à elle.
    const float PiotrPhraseWidth = 2.4f, PiotrPhraseEyes = 1.6f, PiotrPhraseOffWall = 0.012f;

    static void PiotrPhraseOnWall(StoreyFurnish f, Room room, System.Random rnd)
    {
        string code = Loc.Current == Lang.Fr ? "FR" : Loc.Current == Lang.Es ? "ES" : Loc.Current == Lang.Ru ? "RU" : "EN";
        var image = Resources.Load<Texture2D>("Art/Decor/Piotr01_" + code);
        if (image == null || image.width <= 0) return;
        // La hauteur de l'image change avec la langue : la place est choisie sans elle (le même tirage chez tous les joueurs).
        float width = PiotrPhraseWidth, height = width / ImageAspects.Of(image), band = 0.25f;
        float wallPlane = Cell * 0.5f - Wall * 0.5f;
        // Marge de chaque côté : les lettres restent loin des angles de la cellule (plinthes, murs perpendiculaires).
        float reach = wallPlane - 0.2f - width * 0.5f;
        if (reach < 0f) return;
        var tries = new List<(Vector2Int, int)>();
        foreach (var cell in room.cells) for (int d = 0; d < 4; d++) tries.Add((cell, d));
        Shuffle(tries, rnd);
        // Premier passage : rien devant l'écriture ; sinon (salle très meublée), le premier mur plein.
        for (int pass = 0; pass < 2; pass++)
        foreach (var (cell, d) in tries)
        {
            if (!HasWall(f.m, cell.x, cell.y, d) || f.m.HasWallHole(cell.x, cell.y, d)) continue;
            Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
            Vector3 c = f.m.Center(cell.x, cell.y);
            float at = Rand(rnd, -reach, reach) * 0.5f;
            Vector3 p = c + n * (wallPlane - PiotrPhraseOffWall) + side * at + Vector3.up * (f.y + PiotrPhraseEyes);
            // Rien de posé devant l'écriture (de la taille aux épaules d'un personnage, sur 0,7 m), ni la porte.
            Vector3 size = new Vector3(Mathf.Abs(side.x) * width + Mathf.Abs(n.x) * 0.7f, band + 0.9f, Mathf.Abs(side.z) * width + Mathf.Abs(n.z) * 0.7f);
            var front = new Bounds(p - n * 0.35f, size);
            if (pass == 0 && f.taken.Exists(t => t.Intersects(front))) continue;
            var mat = new Material(Shader.Find("Sprites/Default")) { name = "Piotr01_" + code, mainTexture = image };
            var quad = GameArt.Prim(PrimitiveType.Quad, f.props, Vector3.zero, new Vector3(width, height, 1f), mat);
            quad.name = "PhrasePiotr";
            // Face vers la pièce (le quad montre sa face à -Z local) ; à peine de travers, écrite à la main.
            quad.transform.SetPositionAndRotation(p, Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, Rand(rnd, -1.5f, 1.5f)));
            quad.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return;
        }
    }

    // Objet contre un mur de la pièce : cellules et murs essayés au hasard, jusqu'à ce qu'il tienne (dans la pièce, sans toucher un
    // autre meuble ni le contenu réservé). Retourne l'objet posé, ou null.
    static GameObject PlaceAgainstAnyWall(StoreyFurnish f, Room room, string model, float size, float gap, float bottom, System.Random rnd, bool bathtub = false)
    {
        var go = GameArt.SpawnModelFloor(model, f.props, size);
        if (go == null) return null;
        var tries = new List<(Vector2Int, int)>();
        foreach (var cell in room.cells) for (int d = 0; d < 4; d++) tries.Add((cell, d));
        Shuffle(tries, rnd);
        foreach (var (cell, d) in tries)
        {
            var row = PlaceRowAgainstWall(f.m, go, cell, d, bottom, gap, f.placed, rnd, f.y, 1, null);
            if (row == null) continue;
            Physics.SyncTransforms();
            if (!FitInRoom(f.m, room, go) || !FreeSpace(f, WorldBounds(go.transform)) || NearOpening(f.m, room, cell, go.transform.position))
            {
                f.placed.RemoveAt(f.placed.Count - 1);
                continue;
            }
            if (bathtub) BathCollider(go);
            else AddPropCollider(go);
            Physics.SyncTransforms();
            f.taken.Add(WorldBounds(go.transform));
            return go;
        }
        Object.Destroy(go);
        return null;
    }

    // Petit objet au sol : près de 'near' (à moins d'un mètre de ses bords) s'il est donné, sinon n'importe où dans la pièce. 'flat' :
    // posé à plat, tourné au hasard (livre).
    static GameObject PlaceNearOnFloor(StoreyFurnish f, Room room, string model, float size, Bounds? near, System.Random rnd, bool flat = false)
    {
        var go = GameArt.SpawnModelFloor(model, f.props, size);
        if (go == null) return null;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            Vector3 p;
            if (near.HasValue)
            {
                Bounds b = near.Value;
                float a = Rand(rnd, 0f, Mathf.PI * 2f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float reach = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z + Rand(rnd, 0.3f, 0.9f);
                p = new Vector3(b.center.x, f.y, b.center.z) + dir * reach;
            }
            else
            {
                var cell = room.cells[rnd.Next(room.cells.Count)];
                p = f.m.Center(cell.x, cell.y) + new Vector3(Rand(rnd, -1.9f, 1.9f), f.y, Rand(rnd, -1.9f, 1.9f));
            }
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Rand(rnd, 0f, 360f), 0f));
            Physics.SyncTransforms();
            if (!f.m.CellAt(p, out int i, out int j) || f.m.RoomAt(i, j) != room) continue;
            if (!FitInRoom(f.m, room, go) || !FreeSpace(f, WorldBounds(go.transform))) continue;
            if (!flat) AddPropCollider(go);
            f.taken.Add(WorldBounds(go.transform));
            return go;
        }
        Object.Destroy(go);
        return null;
    }

    // Vieux livre posé sur le dessus d'un meuble (lit, commode), un peu de travers. V0.8.8 : 'avoid' (le téléphone de la commode) :
    // le livre se met à côté, entièrement sur le plateau, sans le toucher ; s'il n'y a pas la place, il n'est pas posé (il ira au sol).
    const float BookPhoneGap = 0.03f;
    const int BookTries = 16;

    static bool PutBookOn(StoreyFurnish f, GameObject under, System.Random rnd, GameObject avoid = null)
    {
        var go = GameArt.SpawnModelFloor("VieuxLivre", f.props, OldBookSize);
        if (go == null) return false;
        Bounds b = WorldBounds(under.transform);
        Bounds? keepOut = null;
        if (avoid != null)
        {
            Bounds a = WorldBounds(avoid.transform);
            a.Expand(BookPhoneGap * 2f);
            keepOut = a;
        }
        int tries = keepOut.HasValue ? BookTries : 1;
        float spread = keepOut.HasValue ? 0.75f : 0.25f;
        for (int t = 0; t < tries; t++)
        {
            Vector3 shift = new Vector3(Rand(rnd, -spread, spread) * b.extents.x, 0f, Rand(rnd, -spread, spread) * b.extents.z);
            Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z) + shift;
            // Sur la surface réelle (le matelas, le plateau), pas sur la boîte englobante.
            if (Say(Physics.Raycast(top + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, b.size.y + 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.transform.IsChildOf(under.transform)))
                top.y = Say(hit.point.y);
            go.transform.SetPositionAndRotation(top, under.transform.rotation * Quaternion.Euler(0f, Rand(rnd, -35f, 35f), 0f));
            if (!keepOut.HasValue) return true;
            Bounds book = WorldBounds(go.transform);
            bool onTop = book.min.x >= b.min.x && book.max.x <= b.max.x && book.min.z >= b.min.z && book.max.z <= b.max.z;
            if (Say(onTop && !book.Intersects(keepOut.Value))) return true;
        }
        Object.Destroy(go);
        return false;
    }
}
