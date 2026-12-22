using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Emplacements des monticules et des Super Monticules : ceux de l'hôte font foi. Chaque joueur génère ses zones d'après la graine,
// mais les emplacements sont vérifiés par la physique, qui peut donner un autre résultat d'une plateforme à l'autre (navigateur,
// Windows, Mac) : un seul emplacement de différence change tout le tirage de la zone (monticules que l'hôte ne voyait pas).
// Une zone générée, le joueur en envoie seulement l'empreinte ; l'hôte ne répond que si la sienne est différente. Une fois par zone
// et par partie, pendant le chargement : rien pendant le jeu.
// Avant cela, architecture et décor : le joueur demande à l'hôte les choix de sa génération (WorldBuilder.Decisions) et génère la zone
// avec eux. Environ 25 à 50 Ko par zone, zone après zone, pendant le chargement ; l'hôte répond quand sa propre zone est prête.
// Messages : ZD|graine|zone                               joueur -> hôte : choix de cette zone, s'il te plaît
//            ZL|graine|zone|partie|parties|texte          hôte -> joueur : ces choix (en plusieurs parties)
//            ZF|graine|zone|empreinte                     joueur -> hôte : contenu de la zone générée (signalé s'il est différent)
//            ZV|graine|zone|empreinte                     joueur -> hôte : zone générée
//            ZS|graine|zone|partie|parties|texte          hôte -> joueur : emplacements de l'hôte (en plusieurs parties)
public partial class GameSession
{
    // Taille d'une partie : bien en dessous de la limite d'un message WebRTC.
    const int SpotPartSize = 8000;
    // Hôte : empreintes reçues avant que sa propre zone soit générée (joueur, zone).
    readonly Dictionary<(string who, int zone), (int seed, string hash)> waitingSpotChecks = new Dictionary<(string, int), (int, string)>();
    // Joueur : parties reçues (zone).
    readonly Dictionary<int, string[]> spotParts = new Dictionary<int, string[]>();

    // Zone tout juste générée, avant d'y poser les monticules.
    void SyncZoneSpots(WorldBuilder.ZoneRefs zone)
    {
        // Au centimètre près chez tous, l'hôte compris : mêmes valeurs exactes après l'envoi.
        ReadSpots(zone, WriteSpots(zone));
        if (InTutorial) return;
        if (!net.IsHost)
        {
            spotParts.Remove(zone.index);
            net.ToHost("ZV|" + seed + "|" + zone.index + "|" + SpotHash(WriteSpots(zone)));
            return;
        }
        foreach (var key in new List<(string who, int zone)>(waitingSpotChecks.Keys))
        {
            if (key.zone != zone.index) continue;
            var check = waitingSpotChecks[key];
            waitingSpotChecks.Remove(key);
            AnswerSpotCheck(key.who, check.seed, key.zone, check.hash);
        }
    }

    void AnswerSpotCheck(string who, int checkSeed, int zone, string hash)
    {
        // Ancienne partie : le joueur regénère ses zones et redemandera.
        if (checkSeed != seed || zone < 1) return;
        if (builtSeed != seed || zone > zones.Count)
        {
            waitingSpotChecks[(who, zone)] = (checkSeed, hash);
            return;
        }
        string data = WriteSpots(zones[zone - 1]);
        if (SpotHash(data) == hash) return;
        Debug.LogWarning("Zone " + zone + " : emplacements de monticules différents chez un joueur, ceux de l'hôte lui sont envoyés.");
        SendInParts(who, "ZS", zone, data);
    }

    void ReceiveSpots(int fromSeed, int index, int part, int parts, string text)
    {
        if (fromSeed != seed || builtSeed != seed || index < 1 || index > zones.Count || parts < 1 || part < 0 || part >= parts) return;
        if (!spotParts.TryGetValue(index, out var got) || got.Length != parts) spotParts[index] = got = new string[parts];
        got[part] = text;
        if (System.Array.IndexOf(got, null) >= 0) return;
        spotParts.Remove(index);
        var zone = zones[index - 1];
        ReadSpots(zone, string.Concat(got));
        RespawnZoneItems(zone);
    }

    // Monticules de la zone reposés aux nouveaux emplacements (ceux déjà creusés le restent).
    void RespawnZoneItems(WorldBuilder.ZoneRefs zone)
    {
        if (!filledZones.Remove(zone.index)) return;
        int first = zone.index * MoundIdsPerZone, last = first + CollarIdOffset;
        foreach (int id in new List<int>(mounds.Keys))
        {
            if (id < first || id >= last) continue;
            if (mounds[id] != null)
            {
                mounds[id].Recycle();
                moundPool.Push(mounds[id]);
            }
            mounds.Remove(id);
        }
        foreach (int id in new List<int>(moundLoot.Keys)) if (id >= first && id < last) moundLoot.Remove(id);
        // Objets déterrés pas encore ramassés : SpawnZoneItems les repose.
        foreach (int id in new List<int>(items.Keys))
        {
            if (id < first || id >= last) continue;
            if (items[id] != null) Destroy(items[id].gameObject);
            items.Remove(id);
        }
        int firstSuper = zone.index * SuperIdsPerZone, lastSuper = firstSuper + SuperIdsPerZone;
        foreach (int id in new List<int>(superMounds.Keys))
        {
            if (id < firstSuper || id >= lastSuper) continue;
            if (superMounds[id] != null) Destroy(superMounds[id].gameObject);
            superMounds.Remove(id);
        }
        foreach (int id in new List<int>(superLoot.Keys)) if (id >= firstSuper && id < lastSuper) superLoot.Remove(id);
        SpawnZoneItems(zone);
    }

    // Nouvelle graine ou partie quittée. (Les demandes en attente chez l'hôte restent : elles peuvent déjà être pour la nouvelle graine.)
    void ClearWorldSync()
    {
        spotParts.Clear();
        choiceParts.Clear();
        hostChoices.Clear();
        ownChoices.Clear();
        prints.Clear();
        choicesAsked = 0;
        hostMute = false;
    }

    // ================= Architecture et décor : choix de l'hôte =================

    // Sans réponse (hôte figé), le joueur finit par générer la zone avec ses propres choix plutôt que d'attendre toujours.
    const float ChoicesTimeout = 90f;
    // Joueur : choix reçus et en cours de réception (zone) ; zone demandée, et quand.
    readonly Dictionary<int, string> hostChoices = new Dictionary<int, string>();
    readonly Dictionary<int, string[]> choiceParts = new Dictionary<int, string[]>();
    int choicesAsked;
    float choicesAskedAt;
    // Une zone restée sans réponse : les suivantes n'attendent plus (90 s chacune, sinon).
    bool hostMute;
    // Hôte : ses choix et l'empreinte de ses zones ; joueurs qui attendent une zone pas encore prête (graine).
    readonly Dictionary<int, string> ownChoices = new Dictionary<int, string>(), prints = new Dictionary<int, string>();
    readonly Dictionary<(string who, int zone), int> waitingChoices = new Dictionary<(string, int), int>();

    bool HostChoicesReady(int zone)
    {
        if (net.IsHost || InTutorial || hostMute || hostChoices.ContainsKey(zone)) return true;
        if (choicesAsked != zone)
        {
            choicesAsked = zone;
            choicesAskedAt = Time.unscaledTime;
            net.ToHost("ZD|" + seed + "|" + zone);
        }
        if (Time.unscaledTime - choicesAskedAt < ChoicesTimeout) return false;
        hostMute = true;
        Debug.LogWarning("Zone " + zone + " : aucune réponse de l'hôte, elle et les suivantes générées avec les choix de ce joueur.");
        return true;
    }

    void AnswerChoices(string who, int askedSeed, int zone)
    {
        if (askedSeed != seed || zone < 1) return;
        if (builtSeed != seed || !ownChoices.TryGetValue(zone, out string text))
        {
            waitingChoices[(who, zone)] = askedSeed;
            return;
        }
        SendInParts(who, "ZL", zone, text);
    }

    void SendInParts(string who, string kind, int zone, string text)
    {
        int parts = (text.Length + SpotPartSize - 1) / SpotPartSize;
        for (int k = 0; k < parts; k++)
            net.ToPeer(who, kind + "|" + seed + "|" + zone + "|" + k + "|" + parts + "|"
                + text.Substring(k * SpotPartSize, Mathf.Min(SpotPartSize, text.Length - k * SpotPartSize)));
    }

    void ReceiveChoices(int fromSeed, int zone, int part, int parts, string text)
    {
        if (fromSeed != seed || builtSeed != seed || parts < 1 || part < 0 || part >= parts) return;
        if (!choiceParts.TryGetValue(zone, out var got) || got.Length != parts) choiceParts[zone] = got = new string[parts];
        got[part] = text;
        if (System.Array.IndexOf(got, null) >= 0) return;
        choiceParts.Remove(zone);
        hostChoices[zone] = string.Concat(got);
    }

    // Zone générée : l'hôte garde ses choix (et répond à ceux qui les attendent), le joueur vérifie qu'il les a tous suivis.
    void ShareChoices(WorldBuilder.ZoneRefs zone, WorldBuilder.Decisions choices)
    {
        if (InTutorial) return;
        if (net.IsHost)
        {
            ownChoices[zone.index] = choices.Write();
            foreach (var key in new List<(string who, int zone)>(waitingChoices.Keys))
            {
                if (key.zone != zone.index) continue;
                int askedSeed = waitingChoices[key];
                waitingChoices.Remove(key);
                AnswerChoices(key.who, askedSeed, key.zone);
            }
        }
        else
        {
            hostChoices.Remove(zone.index);
            if (!choices.Complete) Debug.LogWarning("Zone " + zone.index + " : choix de l'hôte pas tous suivis : " + choices.State);
        }
        StartCoroutine(PrintZone(zone, seed));
    }

    // Deux images plus tard : les objets détruits pendant la génération ont vraiment disparu.
    System.Collections.IEnumerator PrintZone(WorldBuilder.ZoneRefs zone, int ofSeed)
    {
        yield return null;
        yield return null;
        if (ofSeed != seed || zone.root == null) yield break;
        string print = WorldBuilder.Fingerprint(zone);
        prints[zone.index] = print;
        if (!net.IsHost) net.ToHost("ZF|" + seed + "|" + zone.index + "|" + print);
    }

    void CheckPrint(string who, int ofSeed, int zone, string print)
    {
        if (ofSeed != seed || !prints.TryGetValue(zone, out string mine) || mine == print) return;
        Debug.LogWarning("Zone " + zone + " : décor différent chez " + NameOf(who) + " (" + print + ", hôte : " + mine + ").");
    }

    // ---------- Texte : étoiles prioritaires / monticules / Super Monticules / monticules imposés / Super Monticules imposés ;
    // points séparés par ';', coordonnées en centimètres séparées par ',' (4e valeur : monticule de cimetière). ----------

    static string WriteSpots(WorldBuilder.ZoneRefs zone)
    {
        var sb = new StringBuilder();
        sb.Append(zone.superPriority);
        foreach (var list in new[] { zone.itemSpots, zone.superSpots, zone.forcedMounds, zone.forcedSupers })
        {
            sb.Append('/');
            for (int k = 0; k < list.Count; k++)
            {
                if (k > 0) sb.Append(';');
                sb.Append(Mathf.RoundToInt(list[k].x * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Mathf.RoundToInt(list[k].y * 100f).ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Mathf.RoundToInt(list[k].z * 100f).ToString(CultureInfo.InvariantCulture));
                if (zone.boneSpots.Contains(list[k])) sb.Append(",1");
            }
        }
        return sb.ToString();
    }

    static void ReadSpots(WorldBuilder.ZoneRefs zone, string text)
    {
        string[] lists = text.Split('/');
        if (lists.Length != 5) return;
        zone.boneSpots.Clear();
        var targets = new[] { zone.itemSpots, zone.superSpots, zone.forcedMounds, zone.forcedSupers };
        for (int l = 0; l < targets.Length; l++)
        {
            targets[l].Clear();
            foreach (string point in lists[l + 1].Split(';'))
            {
                string[] c = point.Split(',');
                if (c.Length < 3) continue;
                var p = new Vector3(NetworkGame.I(c[0]) / 100f, NetworkGame.I(c[1]) / 100f, NetworkGame.I(c[2]) / 100f);
                targets[l].Add(p);
                if (c.Length > 3) zone.boneSpots.Add(p);
            }
        }
        zone.superPriority = Mathf.Clamp(NetworkGame.I(lists[0]), 0, zone.superSpots.Count);
    }

    // Empreinte FNV-1a (string.GetHashCode change d'une plateforme à l'autre).
    static string SpotHash(string text)
    {
        uint h = 2166136261;
        unchecked { foreach (char c in text) h = (h ^ c) * 16777619; }
        return h.ToString("x8");
    }
}
