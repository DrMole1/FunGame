using System.Collections.Generic;
using UnityEngine;

// Néons du labyrinthe : forte lumière à moins de 2 m du tube (shader FunGame/NeonGlow) ; au-delà, l'éclairage est celui de leur
// lampe, inchangé.
public static partial class WorldBuilder
{
    // Rayon (m) de la forte lumière autour du tube (le même que _Radius du matériau NeonGlow).
    const float NeonGlowRadius = 2f;

    static readonly Dictionary<(Vector3Int, Vector4, int), Mesh> neonGlows = new Dictionary<(Vector3Int, Vector4, int), Mesh>();

    // Rectangle de lumière, dans le plan XZ : 'half' demi-dimensions du tube, 'gap' son écart à la surface ; étendue du rectangle de
    // chaque côté du centre. 'miter' (1 ou -1 : côté Z de la pièce) : bouts coupés en biais à 45 degrés, à partir des angles d'un carré de
    // néons : les lueurs de deux tubes qui se touchent se rejoignent sans s'additionner.
    static Mesh NeonGlowMesh(Vector2 half, float gap, float left, float right, float back, float front, int miter = 0)
    {
        var key = (Vector3Int.RoundToInt(new Vector3(half.x, half.y, gap) * 1000f), new Vector4(left, right, back, front), miter);
        if (neonGlows.TryGetValue(key, out var mesh) && mesh != null) return mesh;
        var corners = new[] { new Vector2(-left, -back), new Vector2(right, -back), new Vector2(right, front), new Vector2(-left, front) };
        if (miter != 0)
            for (int k = 0; k < 4; k++) corners[k].x = Mathf.Sign(corners[k].x) * (half.x - half.y - miter * corners[k].y);
        mesh = new Mesh { name = "NeonLueur" };
        mesh.vertices = System.Array.ConvertAll(corners, c => new Vector3(c.x, 0f, c.y));
        mesh.uv = corners;
        mesh.uv2 = new[] { half, half, half, half };
        var g = new Vector2(gap, 0f);
        mesh.uv3 = new[] { g, g, g, g };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return neonGlows[key] = mesh;
    }

    // Lueurs d'un néon : 'turn' place son axe X le long du tube et son -Y vers la pièce ; 'surface' : distance (m) du centre au plafond
    // ou au mur qui le porte. 'ceiling' : néon de plafond (lueur arrêtée aux murs de la pièce, qui la reçoivent aussi).
    // 'miter' : côté d'un carré de néons (voir NeonGlowMesh) ; le mur à chaque bout a déjà la lueur du néon qui le longe.
    static Renderer[] NeonGlows(Transform lamp, Quaternion turn, float length, float width, float surface, bool ceiling, Material glow, int miter = 0)
    {
        if (glow == null) return null;
        var body = new GameObject("Lueurs").transform;
        body.SetParent(lamp, false);
        body.localRotation = turn;
        var list = new List<Renderer>();
        Vector2 half = new Vector2(length, width) * 0.5f;
        // Jusqu'au mur le plus proche (arrondi au centimètre, un peu dans son épaisseur) : rien dans la pièce voisine.
        float Extent(Vector3 dir, float full)
        {
            if (!ceiling) return full;
            return Say(ExtentHere(dir, full));
        }
        float ExtentHere(Vector3 dir, float full)
        {
            if (!Physics.Raycast(body.position + Vector3.down * 0.12f, body.rotation * dir, out var hit, full, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return full;
            return Mathf.Min(full, Mathf.Ceil(hit.distance * 100f) * 0.01f + 0.05f);
        }
        float fullX = half.x + NeonGlowRadius, fullZ = half.y + NeonGlowRadius;
        var main = GameArt.MeshObject("Lueur", body, NeonGlowMesh(half, 0f, Extent(Vector3.left, fullX), Extent(Vector3.right, fullX), Extent(Vector3.back, fullZ), Extent(Vector3.forward, fullZ), miter), glow);
        main.transform.localPosition = Vector3.up * (surface - 0.004f);
        list.Add(main.GetComponent<Renderer>());
        if (ceiling)
            foreach (bool end in new[] { false, true })
                foreach (float s in new[] { -1f, 1f })
                    if (miter == 0 || !end) AddWallGlow(body, glow, half, surface, end, s, list);
        return list.ToArray();
    }

    // Mur à moins de 2 m d'un néon de plafond : il reçoit lui aussi la forte lumière. Seulement un mur plein sur toute l'étendue de
    // la lueur (sinon elle flotterait devant une ouverture).
    static void AddWallGlow(Transform body, Material glow, Vector2 half, float surface, bool end, float sign, List<Renderer> list)
    {
        Vector3 dir = body.rotation * (end ? Vector3.right : Vector3.forward) * sign, along = body.rotation * (end ? Vector3.forward : Vector3.right);
        Vector3 from = body.position + Vector3.down * 0.12f;
        float reach = (end ? half.x : half.y) + NeonGlowRadius;
        bool lit = Say(WallGlowHere(from, dir, along, half, end, reach, out float distance));
        if (!lit) return;
        distance = Say(distance);
        float gap = distance - (end ? half.x : half.y), tube = end ? half.y : half.x;
        var go = GameArt.MeshObject("LueurMur", body, NeonGlowMesh(new Vector2(tube, 0f), Mathf.Round(gap * 100f) * 0.01f,
            tube + NeonGlowRadius, tube + NeonGlowRadius, NeonGlowRadius, surface), glow);
        // Plan XZ du maillage : X le long du mur, Z vers le haut.
        go.transform.position = body.position + dir * (distance - 0.004f);
        go.transform.rotation = Quaternion.LookRotation(Vector3.up, dir);
        list.Add(go.GetComponent<Renderer>());
    }

    // Un mur plein en face du néon, sur toute l'étendue de la lueur ; 'distance' : du milieu du néon au mur.
    static bool WallGlowHere(Vector3 from, Vector3 dir, Vector3 along, Vector2 half, bool end, float reach, out float distance)
    {
        distance = 0f;
        if (!Physics.Raycast(from, dir, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal, -dir) < 0.99f) return false;
        distance = hit.distance;
        float gap = hit.distance - (end ? half.x : half.y);
        if (gap < 0.02f || gap > NeonGlowRadius * 0.85f) return false;
        float tube = end ? half.y : half.x;
        // Étendue réelle de la lueur sur ce mur (un peu moins que le rectangle, dont les bords sont éteints).
        float spread = Mathf.Sqrt(NeonGlowRadius * NeonGlowRadius - gap * gap);
        foreach (float a in new[] { -1f, 0f, 1f })
            foreach (float down in new[] { 0f, 0.5f, 1f })
            {
                Vector3 p = from + along * (a * (tube + spread * 0.9f)) + Vector3.down * (down * spread * 0.9f);
                // Au-delà d'un angle de la pièce, la lueur est cachée par l'autre mur.
                Vector3 toP = p - from;
                if (toP.sqrMagnitude > 1e-4f && Physics.Raycast(from, toP.normalized, toP.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p, dir, out var h, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.distance - hit.distance) > 0.01f) return false;
            }
        return true;
    }

    // ================= Choix des néons de l'Échiquier =================

    // Chance d'un néon (ou d'un lustre, au Château) par cellule de couloir ; part des néons de l'Échiquier retirée (salles uniques non
    // comptées) : toujours dans les couloirs, pour qu'aucune salle ne perde sa seule lampe.
    const double CorridorLampChance = 0.18;
    const float NeonCut = 0.15f;
    // Distance (m) d'un néon où aucun décor n'est posé ; essais pour trouver une autre place ; rayon d'un œil (par unité de taille).
    const float NeonClearance = 2f, EyeReach = 0.7f;
    const int NeonAttempts = 8;

    // Néons de l'Échiquier de la zone en cours de décor (point du plafond). Vide en dehors de Decorate.
    static readonly List<Vector3> neonSpots = new List<Vector3>();

    // Enregistre les néons des salles de l'Échiquier (avant la construction des salles qui ont leur propre décor : Salle du Tableau et
    // Salles Hautes Uniques). Renvoie leur nombre, sans les longs néons des salles uniques.
    static int ListRoomNeons(Maze m)
    {
        neonSpots.Clear();
        foreach (Room room in m.rooms)
            if (room.cells.Count > 0 && room.unique < 0 && m.TerrainAt(room.cells[0].x, room.cells[0].y) == TerrainKind.Echiquier)
            {
                Vector3 p = RoomLampCenter(m, room);
                neonSpots.Add(new Vector3(p.x, room.ceil, p.z));
            }
        int count = neonSpots.Count;
        // Les longs néons des salles uniques ne sont pas retirés, mais le décor voisin s'en écarte aussi : un point tous les 0,9 m.
        foreach (Room room in m.rooms)
        {
            if (room.unique < 0) continue;
            float inset = Wall * 0.5f + 0.35f;
            float minX = m.origin.x + room.rect.xMin * Cell + inset, maxX = m.origin.x + room.rect.xMax * Cell - inset;
            float minZ = m.origin.z + room.rect.yMin * Cell + inset, maxZ = m.origin.z + room.rect.yMax * Cell - inset;
            int steps = Mathf.CeilToInt((maxX - minX) / 0.9f);
            for (int k = 0; k <= steps; k++)
            {
                float x = Mathf.Lerp(minX, maxX, k / (float)steps), z = Mathf.Lerp(minZ, maxZ, k / (float)steps);
                foreach (var p in new[] { new Vector2(x, minZ), new Vector2(x, maxZ), new Vector2(minX, z), new Vector2(maxX, z) })
                    neonSpots.Add(new Vector3(p.x, room.ceil, p.y));
            }
        }
        return count;
    }

    // Choisit les néons de la zone ; renvoie les cellules de couloir qui en reçoivent un.
    static HashSet<Vector2Int> PlanNeons(Maze m, System.Random rnd)
    {
        var corridors = new List<Vector2Int>();
        for (int i = 0; i < m.N; i++)
            for (int j = 0; j < m.N; j++)
            {
                var cell = new Vector2Int(i, j);
                if (m.Reserved(i, j) || m.Void(i, j) || m.TerrainAt(i, j) != TerrainKind.Echiquier || m.keepClear.Contains(cell) || m.RoomAt(i, j) != null) continue;
                if (rnd.NextDouble() < CorridorLampChance) corridors.Add(cell);
            }
        int roomNeons = ListRoomNeons(m);
        int cut = Mathf.Min(corridors.Count, Mathf.RoundToInt((corridors.Count + roomNeons) * NeonCut));
        Shuffle(corridors, rnd);
        corridors.RemoveRange(corridors.Count - cut, cut);
        foreach (var cell in corridors)
        {
            m.bevels.TryGetValue(cell, out Vector3 shift);
            neonSpots.Add(m.Center(cell.x, cell.y) + shift + Vector3.up * m.Ceil(cell.x, cell.y));
        }
        return new HashSet<Vector2Int>(corridors);
    }

    // Place de la lampe d'une salle : son centre ; salle en L : le centre de sa cellule la plus proche.
    static Vector3 RoomLampCenter(Maze m, Room room)
    {
        Vector3 center = Vector3.zero;
        foreach (var c in room.cells) center += m.Center(c.x, c.y);
        center /= room.cells.Count;
        if (room.unique >= 0 || room.cells.Count == room.rect.width * room.rect.height) return center;
        Vector3 best = center;
        float bestD = float.MaxValue;
        foreach (var c in room.cells)
        {
            Vector3 p = m.Center(c.x, c.y);
            float d = Flat(p - center);
            if (d < bestD) { bestD = d; best = p; }
        }
        return best;
    }

    // Décor vertical de 'bottom' à 'top' (les mêmes pour une sphère), de rayon 'radius' : à moins de 2 m d'un néon (0,9 x 0,25 m) ?
    static bool NearNeon(Vector3 bottom, Vector3 top, float radius)
    {
        if (Known(100014, out bool said))
            return said;
        learning++;
        said = NearNeonHere(bottom, top, radius);
        learning--;
        return Say(said, 100014);
    }

    static bool NearNeonHere(Vector3 bottom, Vector3 top, float radius)
    {
        float reach = NeonClearance + radius;
        foreach (Vector3 n in neonSpots)
        {
            float x = Mathf.Max(0f, Mathf.Abs(n.x - bottom.x) - 0.45f), z = Mathf.Max(0f, Mathf.Abs(n.z - bottom.z) - 0.125f);
            float y = Mathf.Max(0f, Mathf.Max(n.y - 0.08f - top.y, bottom.y - n.y));
            if (x * x + y * y + z * z < reach * reach) return true;
        }
        return false;
    }

    // Cloche Décorative d'une salle sans galerie : décalée du centre, à plus de 2 m du néon. Faux : la salle est trop petite.
    static bool BellBesideNeon(Maze m, Room room, Rect area, ref Vector3 pos)
    {
        Vector3 lamp = RoomLampCenter(m, room);
        foreach (var (dx, dz) in new[] { (0f, 2.6f), (0f, -2.6f), (2.95f, 0f), (-2.95f, 0f) })
        {
            var p = new Vector3(lamp.x + dx, pos.y, lamp.z + dz);
            if (p.x < area.xMin + 0.6f || p.x > area.xMax - 0.6f || p.z < area.yMin + 0.6f || p.z > area.yMax - 0.6f || InBlocks(m, p, 0.5f)) continue;
            if (m.RoomAt(Mathf.FloorToInt((p.x - m.origin.x) / Cell), Mathf.FloorToInt((p.z - m.origin.z) / Cell)) != room) continue;
            pos = p;
            return true;
        }
        return false;
    }
}
