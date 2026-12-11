using UnityEngine;

// V0.7.31 : Sacoches (O20, Hubs III à VII ; V0.8.3 : III à VI), Notice 2 (O21, Hub III) et Clef à Molette (S5, gueule du chien empaillé du Bureau L.I.V.).
// Une Sacoche prise (BG -> BZ + GV, comme un appareil ramassé) donne une 6e case à l'inventaire jusqu'à la fin de la partie, sans aucun
// message. Ces messages sont rares (une fois par objet) : aucun coût réseau notable.
public partial class GameSession
{
    const int FirstSatchelHub = 3, LastSatchelHub = 6;
    // Sacoches déjà posées (la k-ième demande k joueurs) ; Notice 2 posée.
    readonly bool[] satchelsPlaced = new bool[GameRules.MaxPlayers];
    bool noticeTwoPlaced;
    float satchelPendingUntil;
    bool satchelPending => Time.unscaledTime < satchelPendingUntil;

    void ClearV731()
    {
        System.Array.Clear(satchelsPlaced, 0, satchelsPlaced.Length);
        noticeTwoPlaced = false;
        officeMonkeyId = -1;
    }

    // Hôte : une Sacoche par joueur. V0.8.3 (7.18) : les trois premières aux Hubs III, IV et V (près du Bouton Rouge), les 4e, 5e et
    // 6e au Hub VI (près du Terminal). Un joueur qui arrive en cours de partie ajoute la sienne ; elles ne sont jamais reposées.
    void PlaceV731Items()
    {
        if (worldLoading || hubs.Count < FirstSatchelHub) return;
        int players = Mathf.Min(net.Roster.Count, satchelsPlaced.Length);
        for (int k = 0; k < players; k++)
        {
            if (satchelsPlaced[k]) continue;
            int n = Mathf.Min(FirstSatchelHub + k, LastSatchelHub);
            if (hubs.Count < n || hubs[n - 1] == null) continue;
            var hub = hubs[n - 1];
            Vector3 pos;
            float yaw;
            if (n < LastSatchelHub)
            {
                if (hub.buttonAnchor == null) continue;
                pos = hub.center + new Vector3(1.7f, 0f, -1f);
                yaw = 205f;
            }
            else
            {
                if (hub.terminalAnchor == null) continue;
                // Devant le Terminal (vers le centre du Hub) : à gauche, à droite, puis au milieu.
                Transform t = hub.terminalAnchor;
                Vector3 toCenter = hub.center - t.position;
                toCenter.y = 0f;
                toCenter.Normalize();
                int slot = k - (LastSatchelHub - FirstSatchelHub);
                float side = slot == 0 ? 1.3f : slot == 1 ? -1.3f : 0f;
                pos = t.position + toCenter * (slot == 2 ? 1.2f : 0.5f) + Vector3.Cross(Vector3.up, toCenter) * side;
                pos.y = hub.center.y;
                yaw = Quaternion.LookRotation(toCenter).eulerAngles.y;
            }
            satchelsPlaced[k] = true;
            PlaceDevice(DeviceKind.Sacoche, pos, yaw, "");
        }
        if (!noticeTwoPlaced && hubs[FirstSatchelHub - 1] != null)
        {
            noticeTwoPlaced = true;
            PlaceDevice(DeviceKind.Notice2, hubs[FirstSatchelHub - 1].center + new Vector3(2.2f, 0f, -1.9f), 170f, "");
        }
    }

    void TakeSatchel(Beacon satchel)
    {
        if (status.HasSatchel || satchelPending) return;
        satchelPendingUntil = Time.unscaledTime + 5f;
        pendingPickups++;
        Gesture(PlayerGesture.PickUp);
        net.ToHost("BG|" + satchel.Id);
    }

    void GainSatchel()
    {
        satchelPendingUntil = 0f;
        // V0.7.33 (14) : son Sacoche, entendu par ce joueur seulement.
        if (!status.HasSatchel) GameAudio.Play2D("sacoche", 1f);
        status.SetSatchel(true);
        Controls.NotifyChanged();
    }

    // Nouvelle partie, retour au lobby : 5 cases.
    void ResetSatchel()
    {
        satchelPendingUntil = 0f;
        if (!status.HasSatchel) return;
        status.SetSatchel(false);
        Controls.NotifyChanged();
    }

    // Hôte, début de partie : la Clef à Molette dans la gueule du chien empaillé du Bureau L.I.V. ('hanging' : tenue en l'air).
    void PlaceWrench()
    {
        if (ControlWing.DogMouth == null)
        {
            Debug.LogWarning("Clef à Molette : chien empaillé introuvable.");
            return;
        }
        PlaceDevice(DeviceKind.ClefMolette, ControlWing.DogMouth.position, ControlWing.DogMouth.eulerAngles.y, "", true);
    }

    // V0.7.34 (Note 01) : hôte, début de partie : une Peluche Singe sur la commode du Bureau L.I.V., tournée vers la porte.
    void PlaceOfficeMonkey()
    {
        if (ControlWing.CommodeTop == null)
        {
            Debug.LogWarning("Peluche Singe : commode du Bureau L.I.V. introuvable.");
            return;
        }
        Transform top = ControlWing.CommodeTop;
        officeMonkeyId = PlaceDevice(DeviceKind.Singe, top.position, top.eulerAngles.y, "");
    }

    // Numéro de la Peluche Singe du Bureau (-1 : aucune).
    int officeMonkeyId = -1;

    // Hôte : un appareil vient d'être ramassé. La Peluche Singe du Bureau : tous entendent le verre se briser, la lumière s'éteint.
    void OnOfficeDevicePicked(int id)
    {
        if (id != officeMonkeyId) return;
        officeMonkeyId = -1;
        net.ToAll("XL");
        BroadcastState();
    }
}
