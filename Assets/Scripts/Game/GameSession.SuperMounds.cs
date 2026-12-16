using System.Collections.Generic;
using System.Text;
using UnityEngine;

// V0.7.2 (chapitre 10.2) : Super Monticules. Comme les monticules, ils sont tirés d'après la graine à chaque manche, chez tous
// les joueurs (4 + nZone x 2 par zone, 16 au plus, les étoiles des plateformes d'abord) ; ils ne comptent pas dans le tableau
// de génération d'objets de valeur. Aucun message n'est envoyé en continu : seulement quand un joueur commence ou cesse de
// maintenir le clic, puis à l'ouverture.
// Messages : UH|monticule|1/0                     joueur -> hôte : clic maintenu (1) ou relâché (0)
//            UL|monticule|n                       hôte -> tous : traces allumées
//            UD|manche|monticule|joueur,joueur...|course   hôte -> tous : toutes allumées ; les joueurs courent jusqu'au tas,
//                                                                  puis creusent ensemble au bout de 'course' secondes (V0.8.9)
//            UO|manche|monticule                  hôte -> tous : déterré (l'objet est posé par l'hôte, message BW)
//            UX|manche|monticule,monticule...     hôte -> joueur qui arrive : déjà déterrés
public partial class GameSession
{
    const int SuperIdsPerZone = 100;
    readonly Dictionary<int, SuperMound> superMounds = new Dictionary<int, SuperMound>();
    readonly Dictionary<int, (ItemType type, Vector3 pos)> superLoot = new Dictionary<int, (ItemType, Vector3)>();
    readonly HashSet<int> openedSupers = new HashSet<int>();
    // Hôte : joueurs qui maintiennent le clic sur chaque Super Monticule, fin des creusages en cours.
    readonly Dictionary<int, HashSet<string>> superHolders = new Dictionary<int, HashSet<string>>();
    readonly Dictionary<int, float> superDigEnds = new Dictionary<int, float>();
    // Joueur local : Super Monticule dont il maintient le clic ; fin de son creusage collectif.
    SuperMound superHeld;
    float superDigUntil = -1f;

    // V0.7.3 (Note 06) : modèles des Super Monticules et des objets qu'on y déterre chargés dès le lancement, pour que leur
    // première apparition ne fige pas le jeu.
    static bool lootPreloaded;

    static void PreloadSuperMoundArt()
    {
        if (lootPreloaded) return;
        lootPreloaded = true;
        for (int k = 1; k <= 4; k++) Resources.Load<GameObject>("Art/SuperMonticule" + k);
        foreach (var (type, _) in GameRules.SuperMoundLoot) Resources.Load<GameObject>("Art/" + Items.ModelName(type));
    }

    // Super Monticules d'une zone pour la manche ; renvoie leurs emplacements (les monticules ordinaires s'en écartent).
    List<Vector3> SpawnZoneSuperMounds(WorldBuilder.ZoneRefs zone)
    {
        var chosen = new List<Vector3>();
        var rnd = new System.Random(seed * 43 + round * 6151 + zone.index * 7349);
        // Les étoiles d'abord (mélangées entre elles), puis les autres emplacements.
        var stars = zone.superSpots.GetRange(0, zone.superPriority);
        var others = zone.superSpots.GetRange(zone.superPriority, zone.superSpots.Count - zone.superPriority);
        Shuffle(stars, rnd);
        Shuffle(others, rnd);
        stars.AddRange(others);
        // V0.7.12 : ceux des appartements fermés des Blockhaus d'abord, toujours présents.
        stars.InsertRange(0, zone.forcedSupers);
        int count = Mathf.Max(zone.forcedSupers.Count, Mathf.Min(GameRules.SuperMoundsInZone(zone.index), stars.Count));
        int paws = GameRules.SuperMoundPaws(Mathf.Max(1, net.Roster.Count));
        for (int k = 0; k < count; k++)
        {
            int id = zone.index * SuperIdsPerZone + k;
            Vector3 pos = stars[k];
            ItemType loot = RollSuperLoot(rnd);
            float yaw = (float)rnd.NextDouble() * 360f;
            chosen.Add(pos);
            superLoot[id] = (loot, pos);
            if (openedSupers.Contains(id) || superMounds.ContainsKey(id)) continue;
            superMounds[id] = SuperMound.Create(itemsRoot, id, loot, pos, yaw, paws);
        }
        return chosen;
    }

    static void Shuffle<T>(List<T> list, System.Random rnd)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    static ItemType RollSuperLoot(System.Random rnd)
    {
        double roll = rnd.NextDouble();
        foreach (var (type, chance) in GameRules.SuperMoundLoot)
        {
            if (roll < chance) return type;
            roll -= chance;
        }
        return GameRules.SuperMoundLoot[0].type;
    }

    // Nouvelle manche (ou nouvelle partie) : les Super Monticules restants disparaissent ; 'all' : leur état aussi.
    void ClearSuperMoundObjects()
    {
        foreach (var m in superMounds.Values) if (m != null) Destroy(m.gameObject);
        superMounds.Clear();
        superLoot.Clear();
        superHeld = null;
    }

    void ClearSuperMounds()
    {
        ClearSuperMoundObjects();
        openedSupers.Clear();
        superHolders.Clear();
        superDigEnds.Clear();
        superDigUntil = -1f;
        if (superApproaching && player != null) player.WalkTarget = null;
        if (superFacing != null && player != null) player.FaceYaw = null;
        superFacing = null;
        superApproaching = false;
    }

    // Nombre de joueurs changé : autant de traces que d'icônes sur un glyphe neutre.
    void RefreshSuperMoundPaws()
    {
        int paws = GameRules.SuperMoundPaws(Mathf.Max(1, net.Roster.Count));
        foreach (var m in superMounds.Values) if (m != null) m.SetPawCount(paws);
        if (net.IsHost) foreach (int id in new List<int>(superHolders.Keys)) CheckSuperHold(id);
    }

    // ================= Joueur local =================

    public void TouchSuperMound(SuperMound m)
    {
        if (m == null || m.Digging || superHeld == m || status.Dead || Eating) return;
        ReleaseSuperMound();
        superHeld = m;
        net.ToHost("UH|" + m.Id + "|1");
    }

    void ReleaseSuperMound()
    {
        if (superHeld == null) return;
        if (superHeld != null) net.ToHost("UH|" + superHeld.Id + "|0");
        superHeld = null;
    }

    // Le clic relâché, le tas plus visé (ou déterré), le personnage mort : la trace s'éteint.
    void UpdateSuperMounds()
    {
        if (superHeld != null)
        {
            if (interactor == null) interactor = player.GetComponent<PlayerInteractor>();
            bool held = Input.GetMouseButton(0) || Controls.Held(GameAction.Interact);
            if (superHeld == null || !held || status.Dead || superHeld.Digging || interactor == null || interactor.Current != superHeld) ReleaseSuperMound();
        }
        // V0.8.9 (19, Note 10) : course jusqu'au tas (arrivé, il s'arrête), puis tous creusent en même temps, au bout de la course la
        // plus longue (bloqué en chemin, il creuse là où il est).
        if (superApproaching && superDigUntil >= 0f && !status.Dead)
        {
            Vector3 to = player.WalkTarget.HasValue ? player.WalkTarget.Value - player.transform.position : Vector3.zero;
            to.y = 0f;
            if (to.magnitude <= 0.05f) player.WalkTarget = null;
            if (Time.time >= superApproachUntil) BeginSuperDig();
        }
        // V0.8.9 : pendant la course et le creusage, le personnage se tourne vers le tas (à la première personne, le regard aussi, en
        // douceur, une seule fois : la souris reste libre ensuite).
        if (superDigUntil >= 0f && superFacing != null && !status.Dead)
        {
            Vector3 d = superFacing.transform.position - player.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                player.FaceYaw = yaw;
                if (OrbitCamera.FirstPerson && !superFacedView && !superApproaching)
                {
                    float next = Mathf.MoveTowardsAngle(OrbitCamera.Yaw, yaw, SuperFaceTurnSpeed * Time.deltaTime);
                    OrbitCamera.Face(next);
                    if (Mathf.Abs(Mathf.DeltaAngle(next, yaw)) < 1f) superFacedView = true;
                }
            }
        }
        // Creusage collectif : le personnage creuse 1,2 seconde, immobile.
        if (superDigUntil >= 0f && (Time.time >= superDigUntil || status.Dead))
        {
            superDigUntil = -1f;
            superApproaching = false;
            superFacing = null;
            player.WalkTarget = null;
            player.FaceYaw = null;
            player.Digging = false;
        }
        if (!net.IsHost || superDigEnds.Count == 0) return;
        var done = new List<int>();
        foreach (var kv in superDigEnds) if (Time.time >= kv.Value) done.Add(kv.Key);
        foreach (int id in done)
        {
            superDigEnds.Remove(id);
            net.ToAll("UO|" + round + "|" + id);
            // L'objet déterré est posé au sol à la place du tas (ramassable comme une Balise).
            // V0.7.11 : le Mégaphone, le Collier à Laisse et les Lunettes PEACE ne se posent pas : ils restent à terre, à ramasser.
            if (superLoot.TryGetValue(id, out var loot))
            {
                if (Items.IsPlaceable(loot.type)) PlaceDevice(Beacon.KindOf(loot.type), loot.pos, Random.Range(0f, 360f), "");
                else AddDropped(loot.type, loot.pos, -1);
            }
        }
    }

    // V0.8.9 (19, Note 10) : course automatique vers le Super Monticule avant de creuser.
    bool superApproaching;
    float superApproachUntil;

    // Course prévue vers le tas depuis 'from' (centre du personnage) : point d'arrivée et durée (0 : déjà tout contre). Le même
    // calcul chez l'hôte (fin du creusage) et chez le joueur (sa course).
    static float SuperApproachPlan(SuperMound m, Vector3 from, out Vector3 spot)
    {
        spot = from;
        if (m == null) return 0f;
        Vector3 center = m.transform.position;
        // Bord du tas (sa collision, à plat) dans la direction du joueur.
        float edge = 0.5f;
        var cs = m.GetComponentsInChildren<Collider>();
        if (cs.Length > 0)
        {
            Bounds b = cs[0].bounds;
            foreach (var c in cs) b.Encapsulate(c.bounds);
            edge = Mathf.Min(b.extents.x, b.extents.z);
            center = new Vector3(b.center.x, center.y, b.center.z);
        }
        Vector3 away = from - center;
        away.y = 0f;
        float stop = edge + GameRules.SuperDigApproach;
        if (away.magnitude <= stop + 0.05f) return 0f;
        spot = center + away.normalized * stop;
        spot.y = from.y;
        return Mathf.Min(GameRules.SuperDigApproachTime, 0.1f + (away.magnitude - stop) / (GameRules.BaseSpeed * SuperRunPace));
    }

    // Allure de course prévue (le personnage court : 1,4 fois la marche les mains vides, 1,05 fois chargé).
    const float SuperRunPace = 1.2f;

    // 'run' : temps (envoyé par l'hôte) au bout duquel tous les joueurs commencent à creuser.
    // V0.8.9 : tas vers lequel le personnage se tourne (null : aucun) ; regard déjà tourné (première personne) ; vitesse du regard.
    SuperMound superFacing;
    bool superFacedView;
    const float SuperFaceTurnSpeed = 360f;

    void StartSuperApproach(SuperMound m, float run)
    {
        superApproaching = false;
        superFacing = m;
        superFacedView = false;
        if (run <= 0f) { BeginSuperDig(); return; }
        if (SuperApproachPlan(m, player.transform.position, out Vector3 spot) > 0f) player.WalkTarget = spot;
        superApproaching = true;
        superApproachUntil = Time.time + run;
    }

    // V0.8.9 : une fois arrivé, il creuse aussi longtemps qu'un monticule simple (1,2 s).
    void BeginSuperDig()
    {
        superApproaching = false;
        superDigUntil = Time.time + GameRules.DigDuration;
        player.WalkTarget = null;
        player.Digging = true;
        Bark();
    }

    // Bras droit tendu vers le Super Monticule (comme vers un glyphe neutre).
    bool ArmToSuperMound => superHeld != null && !status.Dead;

    // ================= Hôte =================

    void SetSuperHolder(int id, string who, bool on)
    {
        if (!superHolders.TryGetValue(id, out var set)) superHolders[id] = set = new HashSet<string>();
        bool valid = superLoot.ContainsKey(id) && !openedSupers.Contains(id) && !superDigEnds.ContainsKey(id) && phase != Phase.GameOver;
        if (on && valid) set.Add(who); else set.Remove(who);
        CheckSuperHold(id);
    }

    void CheckSuperHold(int id)
    {
        if (!superHolders.TryGetValue(id, out var set)) return;
        set.RemoveWhere(p => !net.Roster.ContainsKey(p));
        net.ToAll("UL|" + id + "|" + set.Count);
        if (set.Count < GameRules.SuperMoundPaws(Mathf.Max(1, net.Roster.Count)) || superDigEnds.ContainsKey(id)) return;
        superHolders.Remove(id);
        // V0.8.9 (19, Note 10) : les personnages courent d'abord jusqu'au tas ; il est déterré quand le plus éloigné a fini ses 1,2 s.
        float run = 0f;
        superMounds.TryGetValue(id, out var mound);
        foreach (var p in PlayerPresence.All)
            if (p != null && set.Contains(p.PlayerId)) run = Mathf.Max(run, SuperApproachPlan(mound, p.Position, out _));
        superDigEnds[id] = Time.time + run + GameRules.DigDuration;
        foreach (string p in set) noiseAt[p] = Time.time;
        net.ToAll("UD|" + round + "|" + id + "|" + string.Join(",", set) + "|" + NetworkGame.F(run));
    }

    void SendSuperMoundSnapshot(string to)
    {
        var sb = new StringBuilder();
        foreach (int id in openedSupers) { if (sb.Length > 0) sb.Append(','); sb.Append(id); }
        net.ToPeer(to, "UX|" + round + "|" + sb);
    }

    // Déterré : le tas disparaît (gerbe de terre si 'animate').
    void OpenSuperMound(int id, bool animate)
    {
        if (!openedSupers.Add(id)) return;
        superDigEnds.Remove(id);
        if (superMounds.TryGetValue(id, out var m) && m != null)
        {
            if (superHeld == m) superHeld = null;
            if (animate) m.Open();
            else Destroy(m.gameObject);
        }
        superMounds.Remove(id);
    }

    // ================= Réception =================

    bool HandleSuperMoundMessage(string from, string[] f, bool host)
    {
        switch (f[0])
        {
            case "UH" when host && f.Length >= 3:
                SetSuperHolder(NetworkGame.I(f[1]), from, f[2] == "1");
                return true;
            case "UL" when f.Length >= 3:
                if (superMounds.TryGetValue(NetworkGame.I(f[1]), out var lit) && lit != null) lit.SetPawsLit(NetworkGame.I(f[2]));
                return true;
            case "UD" when f.Length >= 4:
            {
                if (NetworkGame.I(f[1]) != round) return true;
                int id = NetworkGame.I(f[2]);
                // V0.8.9 : son Creuser et terre au moment où les joueurs s'agenouillent (au bout de la course), chez tous.
                float runTime = f.Length >= 5 ? NetworkGame.P(f[4]) : 0f;
                if (superMounds.TryGetValue(id, out var m) && m != null) m.StartDigging(runTime);
                if (superHeld != null && superHeld.Id == id) superHeld = null;
                // Les joueurs qui tenaient une trace creusent tous en même temps (ils aboient en commençant). V0.8.9 (19, Note 10) :
                // chacun court d'abord jusqu'au tas (de son côté), puis creuse jusqu'à ce qu'il soit déterré.
                foreach (string p in f[3].Split(','))
                {
                    if (p == net.MyId && !status.Dead)
                    {
                        // Commandes bloquées pendant la course ; le creusage (1,2 s) part du signal commun (BeginSuperDig) et
                        // finit quand le tas est déterré.
                        float run = f.Length >= 5 ? NetworkGame.P(f[4]) : 0f;
                        superDigUntil = Time.time + run + GameRules.DigDuration;
                        StartSuperApproach(m, run);
                    }
                }
                return true;
            }
            case "UO" when f.Length >= 3:
                if (NetworkGame.I(f[1]) == round) OpenSuperMound(NetworkGame.I(f[2]), true);
                return true;
            case "UX" when !host && f.Length >= 3:
                if (NetworkGame.I(f[1]) != round) return true;
                foreach (string s in f[2].Split(','))
                    if (s.Length > 0) OpenSuperMound(NetworkGame.I(s), false);
                return true;
        }
        return false;
    }
}
