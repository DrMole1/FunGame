using System.Collections.Generic;
using System.Text;
using UnityEngine;

// V0.7.33 : synchronisation des entités (hôte -> clients), allégée.
// - L'hôte envoie à chaque client un message EN qui ne contient que les entités de sa zone ; dans un Hub, celles des deux zones
//   qu'il relie. Un joueur mort (spectateur) reçoit celles des zones des joueurs vivants ; un joueur qui regarde l'écran de la
//   Control Room, aussi celles de la zone montrée par les caméras.
// - Entrée d'une entité : id,type,x,y,z,cap,état,cible,impulsion[,extra]. Positions au centimètre, cap au degré ; la cible est
//   le numéro de place du joueur (et non plus son identifiant réseau) ; le champ extra n'est joint que s'il a changé depuis peu
//   (pendant ExtraRepeat, pour survivre à un paquet perdu), quand l'entité réapparaît pour ce joueur, et une fois par seconde.
// - Client : une entité absente du message est cachée (et non plus détruite), puis réaffichée telle quelle si elle revient.
//   Seule une entité détruite chez l'hôte (EX) est détruite chez lui.
public partial class GameSession
{
    const float ExtraRepeat = 0.5f;
    // Envoi complet (champ extra de toutes les entités) toutes les N synchronisations (20 par seconde).
    const int ExtraRefreshTicks = 20;
    const float LingerSeconds = 0.35f;

    class SentExtra
    {
        public string value;
        public float repeatUntil, lastSent;
    }

    // Hôte : dernier champ extra envoyé à chaque joueur, par entité.
    readonly Dictionary<string, Dictionary<int, SentExtra>> sentExtras = new Dictionary<string, Dictionary<int, SentExtra>>();
    readonly HashSet<int> syncZones = new HashSet<int>();
    readonly StringBuilder entityMsg = new StringBuilder(2048);
    int entitySyncTick;

    // Clients : entités absentes du dernier état reçu (affichées encore un court instant, puis cachées) et entités détruites
    // chez l'hôte (ignorées si un état plus ancien les mentionne encore).
    readonly Dictionary<int, Entity> lingering = new Dictionary<int, Entity>();
    readonly Dictionary<int, float> lingerHideAt = new Dictionary<int, float>();
    readonly HashSet<int> removedEntities = new HashSet<int>();
    readonly HashSet<int> seenEntities = new HashSet<int>();
    readonly List<int> entityIdBuffer = new List<int>();
    double lastEntityTime = double.NegativeInfinity;

    // ---------- Hôte ----------

    void SendEntityStates()
    {
        if (net.Remotes.Count == 0) return;
        entitySyncTick++;
        bool refresh = entitySyncTick % ExtraRefreshTicks == 0;
        float now = Time.unscaledTime;
        string clock = NetworkGame.Clock();
        foreach (var kv in net.Remotes)
        {
            var rp = kv.Value;
            if (rp == null) continue;
            CollectSyncZones(rp);
            if (!sentExtras.TryGetValue(kv.Key, out var sent)) sentExtras[kv.Key] = sent = new Dictionary<int, SentExtra>();
            var sb = entityMsg;
            sb.Clear();
            sb.Append("EN|").Append(clock).Append('|');
            bool first = true;
            foreach (var d in entities.Values)
            {
                // En veille : plus rien n'est envoyé (les autres joueurs la cachent jusqu'à son réveil).
                if (d == null || InStandby(d)) continue;
                Vector3 p = d.transform.position;
                int zone = WorldBuilder.ZoneAt(p);
                if (zone > 0 && !syncZones.Contains(zone)) continue;
                if (!first) sb.Append(';');
                first = false;
                sb.Append(d.Id).Append(',').Append((int)d.Kind).Append(',').Append(NetworkGame.F2(p.x)).Append(',').Append(NetworkGame.F2(p.y))
                  .Append(',').Append(NetworkGame.F2(p.z)).Append(',').Append(Mathf.RoundToInt(d.transform.eulerAngles.y) % 360).Append(',').Append(d.NetState)
                  .Append(',').Append(TargetCode(d.TargetId)).Append(',').Append(d.Pulse);
                string extra = d.Extra;
                if (!sent.TryGetValue(d.Id, out var s)) sent[d.Id] = s = new SentExtra { value = extra, repeatUntil = now + ExtraRepeat };
                // Changé, ou plus envoyée à ce joueur depuis un moment (hors de sa zone, en veille) : répété un instant.
                else if (s.value != extra || now - s.lastSent > 0.3f)
                {
                    s.value = extra;
                    s.repeatUntil = now + ExtraRepeat;
                }
                s.lastSent = now;
                if (refresh || now < s.repeatUntil) sb.Append(',').Append(extra);
            }
            PeerNet.SendFast(kv.Key, sb.ToString());
        }
    }

    // Zones dont un joueur reçoit les entités.
    void CollectSyncZones(RemotePlayer rp)
    {
        syncZones.Clear();
        if (rp.Dead)
        {
            // Spectateur : il peut regarder n'importe quel joueur vivant (l'hôte compris).
            if (!status.Dead && player != null) AddZonesAround(player.transform.position);
            foreach (var other in net.Remotes.Values)
                if (other != null && other != rp && !other.Dead) AddZonesAround(other.transform.position);
        }
        Vector3 pos = rp.transform.position;
        AddZonesAround(pos);
        // Écran de la Control Room regardé de près : la zone montrée par les caméras.
        var cs = ControlScreen.Current;
        if (cs != null && cs.Powered && cs.Unlocked && InControlRoom(pos) && Vector3.Distance(pos, cs.ScreenPosition) < FeedViewRange + 2f)
            syncZones.Add(controlZone);
    }

    // Zone du point ; dans un Hub, les deux zones qu'il relie (le Hub N est au sud de la zone N).
    void AddZonesAround(Vector3 p)
    {
        int hub = WorldBuilder.HubAt(p);
        if (hub > 0)
        {
            if (hub > 1) syncZones.Add(hub - 1);
            syncZones.Add(hub);
            return;
        }
        int zone = WorldBuilder.ZoneAt(p);
        if (zone > 0) syncZones.Add(zone);
    }

    // Cible d'une entité : numéro de place du joueur (court), ou l'identifiant tel quel s'il n'est pas dans la liste.
    string TargetCode(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        return net.Roster.TryGetValue(id, out var info) ? info.slot.ToString() : id;
    }

    void ForgetEntitySync(string playerId) => sentExtras.Remove(playerId);

    // ---------- Clients ----------

    string TargetFromCode(string code)
    {
        if (code.Length == 0 || code.Length > 2) return code;
        int slot = NetworkGame.I(code);
        foreach (var kv in net.Roster) if (kv.Value.slot == slot) return kv.Key;
        return "";
    }

    // Création, mise à jour, masquage et réaffichage des entités d'après l'état de l'hôte.
    void ReceiveEntities(double time, string data)
    {
        if (zones.Count == 0) return;
        // Canal non ordonné : un état plus ancien que le dernier reçu ne doit pas recréer ni reculer une entité.
        if (time <= lastEntityTime) return;
        lastEntityTime = time;
        seenEntities.Clear();
        if (data.Length > 0)
            foreach (string entry in data.Split(';'))
            {
                string[] p = entry.Split(',');
                if (p.Length < 9) continue;
                int id = NetworkGame.I(p[0]);
                if (removedEntities.Contains(id)) continue;
                // V0.8.3 : jusqu'à Baba Yaga (20) ; un numéro inconnu (11 à 15) n'est pas une entité.
                int rawKind = NetworkGame.I(p[1]);
                if (rawKind < (int)EntityKind.Reine || rawKind > (int)EntityKind.BabaYaga || rawKind > (int)EntityKind.TeteDeCloche && rawKind < (int)EntityKind.ClocheAilee) continue;
                var kind = (EntityKind)rawKind;
                var pos = new Vector3(NetworkGame.P(p[2]), NetworkGame.P(p[3]), NetworkGame.P(p[4]));
                float yaw = NetworkGame.P(p[5]);
                seenEntities.Add(id);
                if (!entities.TryGetValue(id, out var e) || e == null || e.Kind != kind)
                {
                    if (e != null) Destroy(e.gameObject);
                    e = null;
                    // Cachée (ou en train de l'être) : réaffichée telle quelle, sans être recréée.
                    if (lingering.TryGetValue(id, out var kept))
                    {
                        lingering.Remove(id);
                        lingerHideAt.Remove(id);
                        if (kept != null && kept.Kind == kind)
                        {
                            if (!kept.gameObject.activeSelf)
                            {
                                kept.ResetNet();
                                kept.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                                kept.gameObject.SetActive(true);
                            }
                            e = kept;
                        }
                        else if (kept != null) Destroy(kept.gameObject);
                    }
                    if (e == null) e = CreateEntity(kind, id, pos, yaw);
                    entities[id] = e;
                }
                e.SetNetState(time, pos, yaw, (byte)Mathf.Clamp(NetworkGame.I(p[6]), 0, 255), TargetFromCode(p[7]), NetworkGame.I(p[8]),
                    p.Length >= 10 ? p[9] : null);
            }
        entityIdBuffer.Clear();
        foreach (int id in entities.Keys) if (!seenEntities.Contains(id)) entityIdBuffer.Add(id);
        foreach (int id in entityIdBuffer)
        {
            // Gardée un instant, le temps qu'un éventuel message d'éclatement (EX) arrive sur l'autre canal, puis cachée.
            if (entities[id] != null)
            {
                lingering[id] = entities[id];
                lingerHideAt[id] = Time.time + LingerSeconds;
            }
            entities.Remove(id);
            watching.Remove(id);
        }
        UpdateLingering();
    }

    void UpdateLingering()
    {
        if (lingering.Count == 0) return;
        entityIdBuffer.Clear();
        foreach (var kv in lingering)
        {
            if (kv.Value == null) { entityIdBuffer.Add(kv.Key); continue; }
            if (lingerHideAt.TryGetValue(kv.Key, out float at) && Time.time >= at)
            {
                kv.Value.gameObject.SetActive(false);
                lingerHideAt.Remove(kv.Key);
            }
        }
        foreach (int id in entityIdBuffer)
        {
            lingering.Remove(id);
            lingerHideAt.Remove(id);
        }
    }
}
