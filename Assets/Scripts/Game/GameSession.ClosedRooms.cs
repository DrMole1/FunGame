using System.Collections.Generic;
using UnityEngine;

// V0.8.8 : salles fermées des Blockhaus (plus de Peluche de Chat au sol : retirée à la demande). (17.6) "/close" : nombre de salles fermées et leurs zones ; "/tp close x" : devant la porte de la salle x,
// puis, 30 s plus tard, retour devant le Terminal où la commande a été tapée. Numérotation : zone par zone, dans l'ordre des zones
// générées (seules les zones déjà générées sont connues).
public partial class GameSession
{
    public const float ClosedRoomReturnDelay = 30f;

    // Retour devant le Terminal après "/tp close x" (-1 : aucun).
    float closedReturnAt = -1f;
    Vector3 closedReturnPos;
    float closedReturnYaw;

    void ClearClosedRooms()
    {
        closedReturnAt = -1f;
    }

    List<WorldBuilder.ClosedRoom> AllClosedRooms()
    {
        var all = new List<WorldBuilder.ClosedRoom>();
        foreach (var z in zones) if (z != null) all.AddRange(z.closedRooms);
        return all;
    }

    // "/close" (hôte).
    public string ClosedRoomsReport()
    {
        if (!net.IsHost) return null;
        var all = AllClosedRooms();
        if (all.Count == 0) return Loc.T("Aucune salle fermée de Blockhaus dans les zones générées.");
        var sb = new System.Text.StringBuilder(Loc.F("Salles fermées de Blockhaus : {0}.", all.Count.ToString()));
        for (int i = 0; i < all.Count; i++) sb.Append('\n').Append(Loc.F("  ID {0} : zone {1}", (i + 1).ToString(), all[i].zone.ToString()));
        return sb.ToString();
    }

    // "/tp close x" : devant la salle fermée 'id' (à partir de 1).
    string TeleportToClosedRoom(int id)
    {
        var all = AllClosedRooms();
        if (id < 1 || id > all.Count) return null;
        closedReturnPos = player.transform.position;
        closedReturnYaw = OrbitCamera.Yaw;
        closedReturnAt = Time.time + ClosedRoomReturnDelay;
        var room = all[id - 1];
        player.Teleport(room.front + Vector3.up * 0.95f, room.yaw);
        return Loc.F("Téléporté devant la salle fermée {0}. Retour au Terminal dans 30 secondes.", id.ToString());
    }

    void UpdateClosedRoomReturn()
    {
        if (closedReturnAt < 0f || Time.time < closedReturnAt) return;
        closedReturnAt = -1f;
        if (status.Dead || player == null || phase == Phase.GameOver) return;
        if (Teleporting) EndTeleport(false);
        player.Teleport(closedReturnPos, closedReturnYaw);
        invincibleUntil = Time.time + GameRules.TeleportInvincibility;
        player.ReleaseImmobilize();
        hud.Toast(Loc.T("Retour devant le Terminal."));
    }
}
