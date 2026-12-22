using System.Collections.Generic;
using UnityEngine;

// Pièces d'échecs décoratives géantes (Échiquier, à partir de la Zone 3) : 5 % des pièces, ni Jetons Noirs, ni salles uniques. Leur
// volume est augmenté de 250 à 500 % (comme ailleurs : facteur 3,5 à 6 sur le volume, sa racine cubique sur les dimensions). Elles ne
// touchent aucun autre décor, même sans collision (sphères fantomatiques, yeux, câbles).
public static partial class WorldBuilder
{
    // Plus grand rayon d'un modèle de pièce (le Cavalier), à sa taille normale de 1,8 m ; écart avec le reste du décor.
    const float ChessRadius = 0.43f, GiantGap = 0.1f;
    // Emplacements essayés pour une pièce géante ; aucun ne convient : elle est de taille normale.
    const int GiantAttempts = 60;

    static readonly List<(Vector3 pos, float radius, float low, float high)> giantPieces = new List<(Vector3, float, float, float)>();

    static bool IsGiant(Maze m, System.Random rnd) => rnd.NextDouble() < GameRules.GiantChessChance && m.zone >= GameRules.GiantChessFirstZone;

    static float GiantScale(System.Random rnd) => Mathf.Pow(1f + Rand(rnd, GameRules.GiantChessMinVolume, GameRules.GiantChessMaxVolume), 1f / 3f);

    // Un cylindre touche-t-il une pièce géante déjà posée ?
    static bool NearGiant(Vector3 p, float radius, float low, float high)
    {
        if (Known(100011, out bool said))
            return said;
        learning++;
        said = NearGiantHere(p, radius, low, high);
        learning--;
        return Say(said, 100011);
    }

    static bool NearGiantHere(Vector3 p, float radius, float low, float high)
    {
        foreach (var g in giantPieces)
            if (low < g.high && high > g.low && Flat(p - g.pos) < radius + g.radius) return true;
        return false;
    }

    // Cherche une place dans ces salles et y pose une pièce géante.
    static bool TryGiantPiece(Maze m, Transform props, List<(Room room, float minX, float maxX, float minZ, float maxZ, Vector3 center, float statueReach)> rooms,
        string model, bool white, bool hanging, System.Random rnd, List<Vector3> spots)
    {
        Renderer[] decor = null;
        float scale = GiantScale(rnd), radius = ChessRadius * scale, height = 1.8f * scale;
        for (int attempt = 0; attempt < GiantAttempts; attempt++)
        {
            var cr = rooms[rnd.Next(rooms.Count)];
            if (cr.room.unique >= 0 || m.TerrainAt(cr.room.cells[0].x, cr.room.cells[0].y) != TerrainKind.Echiquier) continue;
            var p = new Vector3(Rand(rnd, cr.minX, cr.maxX), cr.room.floor, Rand(rnd, cr.minZ, cr.maxZ));
            if (cr.statueReach > 0f && Flat(p - cr.center) < cr.statueReach + radius) continue;
            if (!ChessSpot(m, cr.room, p, scale, hanging, out Vector3 at)) continue;
            float low = hanging ? at.y - height : at.y, high = low + height, reach = radius + GiantGap;
            Vector3 middle = new Vector3(at.x, (low + high) * 0.5f, at.z);
            if (Say(Physics.CheckBox(middle, new Vector3(reach, height * 0.5f - 0.05f, reach), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))) continue;
            // Sol (ou plafond) sous toute la base.
            bool seated = true;
            for (int k = 0; k < 8 && seated; k++)
            {
                Vector3 edge = at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * radius;
                Vector3 away = hanging ? Vector3.down : Vector3.up;
                seated = Physics.Raycast(edge + away * 0.3f, -away, out var hit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - at.y) < 0.03f;
            }
            if (!Say(seated) || NearCable(at, reach, low, high)) continue;
            if (Say(heldEyes != null && heldEyes.Exists(e => (e.pos - new Vector3(at.x, Mathf.Clamp(e.pos.y, low, high), at.z)).magnitude < reach + e.size * EyeReach))) continue;
            // Décor sans collision. (Les grands maillages d'une salle entière, rambardes ou poutres, ont des collisions.)
            decor ??= props.GetComponentsInChildren<Renderer>();
            var box = new Bounds(middle, new Vector3(reach * 2f, height - 0.1f, reach * 2f));
            bool clear = true;
            foreach (var r in decor)
            {
                Bounds b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) < 8f && b.Intersects(box)) { clear = false; break; }
            }
            if (!Say(clear)) continue;
            var piece = AddChessPiece(props, model, at, rnd, scale, hanging, white);
            if (piece == null) return false;
            piece.GetComponent<CapsuleCollider>().radius = ChessRadius;
            giantPieces.Add((at, reach, low, high));
            // Aucun monticule dessous ni contre elle.
            spots.RemoveAll(s => s.y > low - 1.5f && s.y < high && Flat(s - at) < radius + MoundWidth * 0.5f);
            Physics.SyncTransforms();
            return true;
        }
        return false;
    }
}
