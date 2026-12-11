using System.Collections.Generic;
using System.Text;
using UnityEngine;

// V0.8.1 : retour d'un joueur parti en cours de partie (plantage du navigateur, coupure réseau).
// - Les joueurs présents quand l'hôte enclenche le Bouton Rouge du Hub 1 sont "inscrits" (par pseudo).
// - Chaque client envoie à l'hôte son inventaire (cases, Sacoche, case sélectionnée, faim) à chaque modification (IV) : l'hôte en
//   garde la dernière version. À son départ, l'hôte y ajoute sa dernière position, son cap, ses PV et s'il était mort.
// - Un joueur inscrit qui rejoint avec le même pseudo est accepté malgré la partie lancée : même place (Chenil), même skin, même
//   couleur ; il reçoit l'état du monde comme tout arrivant (SendSnapshot), puis RJ : il réapparaît où il était, avec son inventaire.
//   Son ancienne connexion, si l'hôte la croit encore ouverte mais qu'elle ne donne plus signe de vie, est retirée.
// - Un joueur expulsé (/kick) ne peut pas revenir.
// - Seulement en multijoueur (pas en solo), avec le code de la partie (envoyé dans J), et tant que l'hôte y joue : tout est gardé
//   dans sa mémoire, effacé quand il retourne au lobby (ResetSession) ou relance une partie (ClearProgress).
// Messages : IV|cases|sacoche|sélection|faim                            client -> hôte : inventaire sauvegardé
//            RJ|pos?|x|y|z|cap|mort|pv|cases|sacoche|sélection|faim     hôte -> client qui revient
//            ER|message|lieu                                            client -> hôte : erreur survenue chez lui
public partial class GameSession
{
    public class Departed
    {
        public NetworkGame.PlayerInfo info;
        public bool hasPosition, dead;
        public Vector3 position;
        public float yaw;
        public int hp;
        public string inventory;
    }

    // Hôte : pseudos inscrits (en minuscules), joueurs partis qui peuvent revenir, dernier inventaire reçu de chaque client.
    readonly HashSet<string> registeredNames = new HashSet<string>();
    readonly Dictionary<string, Departed> departed = new Dictionary<string, Departed>();
    readonly Dictionary<string, string> savedInventories = new Dictionary<string, string>();

    static string NameKey(string playerName) => (playerName ?? "").ToLowerInvariant();

    // Nouvelle partie, retour au lobby.
    void ClearRejoin()
    {
        registeredNames.Clear();
        departed.Clear();
        rejoinPending = false;
        experienceSubjects = 0;
    }

    // Retour au lobby : plus rien de sauvegardé, l'inventaire sera renvoyé en entier à la prochaine partie.
    void ResetRejoinSession()
    {
        ClearRejoin();
        savedInventories.Clear();
        inventorySent = false;
        reportedErrors.Clear();
        DevDisplay.Clear();
    }

    // Hôte, Bouton Rouge du Hub 1 : les joueurs présents sont inscrits.
    void RegisterPlayers()
    {
        registeredNames.Clear();
        foreach (var info in net.Roster.Values) registeredNames.Add(NameKey(info.name));
    }

    // Hôte : un joueur part. Inscrit, il pourra revenir tel qu'il était.
    public void SaveDeparted(string id, NetworkGame.PlayerInfo info, RemotePlayer rp)
    {
        if (!net.IsHost || !net.Multiplayer || !net.InGame || !RoundStarted || info == null || !registeredNames.Contains(NameKey(info.name))) return;
        var d = new Departed
        {
            info = info,
            inventory = savedInventories.TryGetValue(id, out string inv) ? inv : null,
        };
        if (rp != null)
        {
            d.hasPosition = rp.HasPosition;
            d.position = rp.LastPosition;
            d.yaw = rp.LastYaw;
            d.dead = rp.Dead;
            d.hp = rp.Hp;
        }
        departed[NameKey(info.name)] = d;
    }

    // Hôte : le joueur parti qui portait ce pseudo (retiré de la liste), ou null.
    public Departed TakeDeparted(string playerName)
    {
        string key = NameKey(playerName);
        if (!departed.TryGetValue(key, out var d)) return null;
        departed.Remove(key);
        return d;
    }

    // Retour refusé (partie complète) : il pourra réessayer.
    public void KeepDeparted(Departed d)
    {
        if (d != null) departed[NameKey(d.info.name)] = d;
    }

    // Hôte : après l'état du monde, ce qui revient au joueur lui-même.
    public void SendRejoin(string to, Departed d)
    {
        var sb = new StringBuilder("RJ|");
        sb.Append(d.hasPosition ? 1 : 0).Append('|').Append(NetworkGame.F(d.position.x)).Append('|').Append(NetworkGame.F(d.position.y))
          .Append('|').Append(NetworkGame.F(d.position.z)).Append('|').Append(NetworkGame.F(d.yaw)).Append('|').Append(d.dead ? 1 : 0)
          .Append('|').Append(d.hp).Append('|').Append(d.inventory ?? "");
        net.ToPeer(to, sb.ToString());
        // Son inventaire reste sauvegardé, même s'il repart avant d'en changer.
        if (d.inventory != null) savedInventories[to] = d.inventory;
    }

    // ---------- Client : sauvegarde de l'inventaire ----------

    readonly int[] sentSlots = new int[GameRules.MaxInventorySize];
    int sentSelected = -1, sentHunger = -1;
    bool sentSatchel, inventorySent;

    // À chaque modification de l'état du joueur : l'inventaire n'est envoyé que s'il a changé (cases, Sacoche, sélection, faim).
    void SaveInventoryIfChanged()
    {
        if (net == null || !net.InGame || net.IsHost) return;
        bool same = inventorySent && sentSatchel == status.HasSatchel && sentSelected == status.Selected && sentHunger == status.Hunger;
        for (int i = 0; same && i < sentSlots.Length; i++) same = sentSlots[i] == (int)status[i];
        if (same) return;
        inventorySent = true;
        sentSatchel = status.HasSatchel;
        sentSelected = status.Selected;
        sentHunger = status.Hunger;
        var sb = new StringBuilder("IV|");
        for (int i = 0; i < sentSlots.Length; i++)
        {
            sentSlots[i] = (int)status[i];
            if (i > 0) sb.Append('.');
            sb.Append(sentSlots[i]);
        }
        sb.Append('|').Append(sentSatchel ? 1 : 0).Append('|').Append(sentSelected).Append('|').Append(sentHunger);
        net.ToHost(sb.ToString());
    }

    // ---------- Client : retour dans la partie ----------

    bool rejoinPending, rejoinDead;
    Vector3 rejoinPosition;
    float rejoinYaw;
    int rejoinHp;

    // Inventaire rendu tout de suite ; la position attend la fin du chargement du monde (sinon il tomberait dans le vide).
    void RestoreRejoin(string[] f)
    {
        if (f.Length >= 12)
        {
            status.ClearInventory();
            status.SetSatchel(f[9] == "1");
            Controls.NotifyChanged();
            string[] items = f[8].Split('.');
            for (int i = 0; i < items.Length && i < status.Capacity; i++)
                status.Replace(i, (ItemType)NetworkGame.I(items[i]));
            status.Select(Mathf.Clamp(NetworkGame.I(f[10]), 0, status.Capacity - 1));
            status.SetHunger(NetworkGame.I(f[11]));
        }
        if (f[1] != "1") return;
        rejoinPending = true;
        rejoinPosition = new Vector3(NetworkGame.P(f[2]), NetworkGame.P(f[3]), NetworkGame.P(f[4]));
        rejoinYaw = NetworkGame.P(f[5]);
        rejoinDead = f[6] == "1";
        rejoinHp = NetworkGame.I(f[7]);
    }

    void UpdateRejoin()
    {
        if (!rejoinPending || worldLoading || zones.Count == 0) return;
        rejoinPending = false;
        // Position perdue dans le vide (en vol, dans un Canon...) : retour au Hub 1, comme une chute hors du monde.
        bool ground = Physics.Raycast(rejoinPosition + Vector3.up, Vector3.down, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Vector3 pos = ground ? rejoinPosition : SpawnPoint();
        ReviveLocal(pos, rejoinHp > 0 ? rejoinHp : GameRules.MaxHp);
        player.Teleport(pos, rejoinYaw);
        if (rejoinDead) KillLocal(null);
    }

    // ---------- Rapport d'erreurs (V0.8.1) ----------

    // Client : une erreur ou une exception survenue chez lui est envoyée à l'hôte (10 au plus, chacune une seule fois). L'hôte la
    // garde et l'affiche sous les indications de /fps quand il a tapé la commande /dev (GDD 5, V0.8.1).
    // Avec la gestion complète des exceptions en WebGL, le jeu continue après une exception au lieu de planter.
    readonly HashSet<string> reportedErrors = new HashSet<string>();
    bool reporting;
    const int MaxReportedErrors = 10;

    void ReportError(string condition, string stackTrace, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
        if (reporting || net == null || !net.InGame || net.IsHost) return;
        if (reportedErrors.Count >= MaxReportedErrors || !reportedErrors.Add(condition ?? "")) return;
        reporting = true;
        try
        {
            string where = "";
            if (!string.IsNullOrEmpty(stackTrace))
            {
                int nl = stackTrace.IndexOf('\n');
                where = nl >= 0 ? stackTrace.Substring(0, nl) : stackTrace;
            }
            net.ToHost("ER|" + CleanReport(condition, 220) + "|" + CleanReport(where, 160));
        }
        finally { reporting = false; }
    }

    static string CleanReport(string s, int max)
    {
        s = (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length > max ? s.Substring(0, max) : s;
    }

    bool HandleRejoinMessage(string from, string[] f, bool host)
    {
        switch (f[0])
        {
            case "IV" when host && from != net.MyId && f.Length >= 5:
                savedInventories[from] = f[1] + "|" + f[2] + "|" + f[3] + "|" + f[4];
                return true;
            case "RJ" when !host && f.Length >= 8:
                RestoreRejoin(f);
                return true;
            case "ER" when host && f.Length >= 3:
            {
                string who = net.Roster.TryGetValue(from, out var info) ? info.name : from;
                Debug.LogWarning("[Erreur chez " + who + "] " + f[1] + (f[2].Length > 0 ? " | " + f[2] : ""));
                DevDisplay.Add(who, f[1], f[2]);
                return true;
            }
        }
        return false;
    }
}
