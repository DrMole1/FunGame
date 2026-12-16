using System.Collections.Generic;
using UnityEngine;

// V0.8.3 : Lumière Rouge (10.3) et sa Sanction Baba Yaga (8.20), Notice 3 (V0.8.5 : O22, Hub V). V0.8.5 (Note 01) : plus de Statuette
// ni de boussole ; (Note 04) plus de commande /baba, les Lumières Rouges sont là même à un seul joueur.
// État tenu par l'hôte et envoyé dans le message G (champs 23 et 24 : zones rouges, drapeaux V0.8.3 ; le champ 25 reste vide) : il ne
// change qu'au Bouton Rouge du Hub V et en fin de manche (aucun coût réseau notable).
public partial class GameSession
{
    // Zones à Lumière Rouge pendant la manche en cours.
    readonly HashSet<int> redZones = new HashSet<int>();
    // Bit 0 : le modèle de Baba Yaga allongée dans la Control Room a disparu (10.3).
    int v083Flags;
    const int FlagBabaModelGone = 1;
    bool noticeThreePlaced;
    // Hôte : depuis combien de temps chaque joueur est isolé dans une zone rouge.
    readonly Dictionary<string, float> isolatedFor = new Dictionary<string, float>();

    // V0.8.5 (7.20) : Notice 3 au Hub V (V0.8.3 : Hub IV, près de la Statuette, supprimée), à l'écart du Bouton Rouge.
    const int NoticeThreeHub = 5;
    static readonly Vector3 NoticeThreeOffset = new Vector3(-3.4f, 0f, -0.5f);

    // V0.8.5 : le champ 25 (joueur qui tenait la Statuette) reste vide, pour ne pas décaler les champs.
    string V083State => JoinIds(redZones) + "|" + v083Flags + "|";

    void ReadV083State(string[] f)
    {
        if (f.Length >= 24) ReadIds(f[23], redZones);
        if (f.Length >= 25) v083Flags = NetworkGame.I(f[24]);
        ApplyRedZones();
    }

    void ClearV083()
    {
        redZones.Clear();
        v083Flags = 0;
        noticeThreePlaced = false;
        isolatedFor.Clear();
        ApplyRedZones();
    }

    void ApplyRedZones()
    {
        int mask = 0;
        foreach (int z in redZones) if (z > 0 && z < 31) mask |= 1 << z;
        FlickerLight.RedZoneMask = mask;
        LyingBaba.SetVisible((v083Flags & FlagBabaModelGone) == 0);
    }

    // Hôte : Bouton Rouge du Hub V : Lumière Rouge en zone 5 pour la manche en cours.
    void OnHubButtonV083(int hub)
    {
        if (hub != GameRules.RedLightHub) return;
        redZones.Clear();
        redZones.Add(GameRules.RedLightHub);
        ApplyRedZones();
    }

    // Hôte, nouvelle manche : une fois le Bouton Rouge du Hub V activé, 1 zone rouge au hasard (V0.8.5 ; avant : 2) parmi celles du
    // labyrinthe, jamais une zone qui était rouge à la manche précédente (V0.8.5), sauf s'il n'y en a pas d'autre.
    void RollRedZones()
    {
        var previous = new HashSet<int>(redZones);
        redZones.Clear();
        isolatedFor.Clear();
        if (openedHubs.Contains(GameRules.RedLightHub))
        {
            var rnd = new System.Random(seed * 31 + round * 977);
            var pool = new List<int>();
            for (int z = 1; z <= Mathf.Max(1, zones.Count); z++) if (!previous.Contains(z)) pool.Add(z);
            if (pool.Count == 0) for (int z = 1; z <= Mathf.Max(1, zones.Count); z++) pool.Add(z);
            for (int k = 0; k < GameRules.RedLightZonesPerRound && pool.Count > 0; k++)
            {
                int i = rnd.Next(pool.Count);
                redZones.Add(pool[i]);
                pool.RemoveAt(i);
            }
        }
        ApplyRedZones();
    }

    void UpdateV083()
    {
        // V0.8.5 (Note 02) : la valeur des Canards Colorés suit la manche en cours.
        Items.CurrentRound = round;
        if (!net.InGame) return;
        UpdateClosedRoomReturn();
        if (!net.IsHost) return;
        UpdateIsolation(Time.deltaTime);
        UpdateBabaModel();
    }

    // ---------- Isolement en Lumière Rouge (hôte) ----------

    void UpdateIsolation(float dt)
    {
        if (phase != Phase.Running || redZones.Count == 0)
        {
            if (isolatedFor.Count > 0) isolatedFor.Clear();
            return;
        }
        float range2 = GameRules.RedIsolationRange * GameRules.RedIsolationRange;
        // V0.8.5 : un seul joueur dans la partie : isolé au bout de 60 s (10 s sinon).
        float delay = net.Roster.Count <= 1 ? GameRules.RedIsolationTimeSolo : GameRules.RedIsolationTime;
        foreach (var p in PlayerPresence.All)
        {
            if (p == null || string.IsNullOrEmpty(p.PlayerId)) continue;
            Vector3 pos = p.Position;
            bool exposed = p.Alive && p.isActiveAndEnabled && !p.InCannon && !p.Teleporting && !WorldBuilder.IsInHub(pos)
                && redZones.Contains(WorldBuilder.ZoneAt(pos));
            if (exposed)
                foreach (var o in PlayerPresence.All)
                    if (o != null && o != p && o.Alive && o.isActiveAndEnabled && (o.Position - pos).sqrMagnitude < range2) { exposed = false; break; }
            if (!exposed)
            {
                isolatedFor.Remove(p.PlayerId);
                continue;
            }
            isolatedFor.TryGetValue(p.PlayerId, out float t);
            t += dt;
            if (t > delay && SpawnBaba(p.PlayerId)) t = 0f;
            isolatedFor[p.PlayerId] = t;
        }
    }

    // Hôte : Baba Yaga apparaît à 25 m du joueur. V0.8.4 : une seule Baba Yaga en jeu, tous joueurs confondus (même en fuite, en
    // train de traîner un corps ou de disparaître). V0.8.5 (8.20) : jamais pendant le Couvre-Feu.
    bool SpawnBaba(string playerId)
    {
        if (CurfewActive) return false;
        PlayerPresence prey = null;
        foreach (var p in PlayerPresence.All) if (p != null && p.PlayerId == playerId) prey = p;
        if (prey == null || !prey.Alive || zones.Count == 0 || WorldBuilder.IsInHub(prey.Position)) return false;
        foreach (var e in entities.Values) if (e is BabaYaga) return false;
        int zone = Mathf.Clamp(WorldBuilder.ZoneAt(prey.Position), 1, zones.Count);
        MazeNav nav = zones[zone - 1].nav;
        if (!nav.Ready) nav.BuildAll();
        var rnd = new System.Random(seed + nextEntityId * 433 + Mathf.RoundToInt(Time.time * 10f));
        float d = GameRules.BabaSpawnDistance;
        var refsZ = zones[zone - 1];
        System.Func<Vector3, bool> allowed = q => !refsZ.SpawnForbidden(q) && !WorldBuilder.IsInHub(q);
        // V0.8.4 : tirée dans l'anneau autour du joueur (RandomNode pouvait la faire naître à plus de 100 m).
        int node = nav.RingNode(0, rnd, prey.Position, d - 3f, d + 3f, allowed);
        if (node < 0) node = nav.RingNode(0, rnd, prey.Position, 18f, 40f, allowed);
        if (node < 0) return false;
        var baba = Entity.Create<BabaYaga>(entitiesRoot, nextEntityId++, nav.Position(node), (float)rnd.NextDouble() * 360f, nav);
        baba.Zone = zone;
        baba.Setup(playerId);
        entities[baba.Id] = baba;
        return true;
    }

    // Hôte (V0.8.4, 8.20) : Balise que Baba Yaga peut voler près de sa proie (jamais celles des Hubs, où elle n'entre pas).
    public bool NearestBeacon(Vector3 around, float range, out int id, out Vector3 position)
    {
        id = -1;
        position = default;
        float best = range * range;
        foreach (var b in beacons.Placed)
        {
            if (b == null || b.IsHub || b.Kind != DeviceKind.Beacon || !beaconMessages.ContainsKey(b.Id)) continue;
            Vector3 p = b.transform.position;
            float d = (p - around).sqrMagnitude;
            if (d > best || WorldBuilder.IsInHub(p)) continue;
            best = d;
            id = b.Id;
            position = p;
        }
        return id >= 0;
    }

    // Hôte (10.3) : après le Bouton Rouge du Hub V, Baba Yaga allongée dans la Control Room disparaît : tout de suite si la Control
    // Room est encore fermée, sinon dès que personne n'y est.
    void UpdateBabaModel()
    {
        if ((v083Flags & FlagBabaModelGone) != 0 || !openedHubs.Contains(GameRules.RedLightHub)) return;
        if (ControlRoomOpen)
            foreach (var p in PlayerPresence.All)
                if (p != null && p.isActiveAndEnabled && ControlWing.InControlRoom(p.Position)) return;
        v083Flags |= FlagBabaModelGone;
        ApplyRedZones();
        BroadcastState();
    }

    // ---------- Notice 3 (hôte) ----------

    void PlaceV083Items()
    {
        if (worldLoading || noticeThreePlaced || hubs.Count < NoticeThreeHub || hubs[NoticeThreeHub - 1] == null) return;
        noticeThreePlaced = true;
        PlaceDevice(DeviceKind.Notice3, hubs[NoticeThreeHub - 1].center + NoticeThreeOffset, 75f, "");
    }
}
