using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// V0.6 : remaniement du terrain. Les zones se génèrent au fil de l'avancée des joueurs (la zone où ils se trouvent et les
// zones voisines) ; V0.7.11 : un Hub au sud de chaque zone, une Neutral Room au bout de chaque zone (ses trois glyphes ouvrent
// sa porte, vers le Hub suivant), certains glyphes sous boîtier de verre (V0.7.9) ; Sanction (La Tête de Cloche) ; Chenil où
// l'on peut se réfugier.
// Messages : GX|type|glyphe|écoulé (glyphe -1 : fin)              hôte -> tous : ordre d'un glyphe en cours (un seul à la fois)
//            NH|glyphe|0/1 -> NL|glyphe|icônes                    clic maintenu sur un glyphe
//            NG|glyphe -> NP|zone|type                            glyphe actionné (entendu par les joueurs de la zone)
//            SN                                                   joueur -> hôte : ordre non respecté, Sanction
public partial class GameSession
{
    // Zones générées (index 0 : Zone 1) ; nombre de zones à générer (fixé par l'hôte, au moins 2 : la Zone 1 et sa voisine).
    readonly List<WorldBuilder.ZoneRefs> zones = new List<WorldBuilder.ZoneRefs>();
    int zoneCount = GameRules.InitialZones;
    // Zone la plus lointaine atteinte par les joueurs au cours de la partie (hôte, V0.6.3 : chance du Jeton WOOF).
    int lastZone = 1;
    // V0.7.30 : seules les 6 premières zones existent (/tp N au plus jusque-là).
    const int MaxTeleportZone = GameRules.InitialZones;
    float zoneTimer;
    // Zones dont les entités de la manche sont apparues (Normal, Cauchemar) ; retirées si leurs entités sont supprimées.
    readonly HashSet<int> normalsSpawned = new HashSet<int>(), nightmaresSpawned = new HashSet<int>();

    // ================= Zones et Hubs =================

    // Génération en cours, étalée sur plusieurs images : au plus ce temps par image (bien plus derrière l'écran de chargement,
    // WorldStreamer.LoadingTimeLeft).
    const long ZoneBuildBudgetMs = 4;
    WorldBuilder.ZoneBuild zoneBuild;
    readonly Stopwatch zoneBuildWatch = new Stopwatch(), navBuildWatch = new Stopwatch();
    // Grille de navigation d'une zone (hôte) : au plus ce temps par image.
    const long NavBuildBudgetMs = 3;

    void StartNextZone()
    {
        int index = zones.Count + 1;
        hostChoices.TryGetValue(index, out string choices);
        zoneBuild = WorldBuilder.StartZoneBuild(worldRoot, seed, index, index > 1 ? zones[index - 2] : null, choices);
    }

    // À chaque image : avance la génération des zones qui manquent (les joueurs sont encore loin d'elles).
    void AdvanceZoneBuild()
    {
        if (zoneBuild == null)
        {
            if (zones.Count >= zoneCount || !HostChoicesReady(zones.Count + 1)) return;
            StartNextZone();
        }
        // Chargement : du temps est laissé à la navigation et au décor, s'il leur reste du travail.
        double share = 1.0 - (net.IsHost && zones.Exists(NavWanted) ? 0.3 : 0.0) - (WorldStreamer.Busy ? 0.3 : 0.0);
        zoneBuildWatch.Restart();
        do
        {
            if (zoneBuild.Steps.MoveNext()) { zoneSteps++; continue; }
            CompleteZoneBuild();
            // Ce qui a été reçu pendant sa génération (boîtiers brisés, portes ouvertes).
            UpdateDoors(true);
            return;
        }
        while (worldLoading ? WorldStreamer.LoadingTimeLeft(share) : zoneBuildWatch.ElapsedMilliseconds < ZoneBuildBudgetMs);
    }

    // Tout de suite (début de partie, /tp) : termine la zone en cours et génère celles qui manquent.
    void GenerateZonesNow()
    {
        while (zones.Count < zoneCount)
        {
            if (zoneBuild == null) StartNextZone();
            while (zoneBuild.Steps.MoveNext()) { }
            CompleteZoneBuild();
        }
    }

    void CompleteZoneBuild()
    {
        WorldBuilder.ZoneRefs zone = zoneBuild.Refs;
        WorldBuilder.Decisions choices = zoneBuild.Decisions;
        int index = zones.Count + 1;
        zoneBuild = null;
        // Étapes de cette zone : estimation pour la barre de chargement de la suivante.
        if (zoneSteps > 0) stepsPerZone = zoneSteps;
        zoneSteps = 0;
        zones.Add(zone);
        // V0.7.11 : le Hub N est au sud de la zone N. V0.7.30 : après la dernière zone, le Hub VII (cul-de-sac).
        if (index > 1) AddHubFixtures(WorldBuilder.BuildHub(worldRoot, index));
        if (index == GameRules.InitialZones) AddHubFixtures(WorldBuilder.BuildHub(worldRoot, GameRules.DeadEndHub));
        // V0.8 (17.3) : le Hub 0 (zone 5), construit avec sa zone ; ses écrans suivent ceux des autres Hubs.
        if (zone.hubZero != null)
        {
            HubZero.Dress(zone.hubZero);
            UpdateScreens();
        }
        SyncZoneSpots(zone);
        ShareChoices(zone, choices);
        if (itemsRound == round) SpawnZoneItems(zone);
        RefreshGlyphPaws();
    }

    // Partie quittée ou nouvelle graine : seuls restent le Hub 1 et ses équipements.
    void DestroyZones()
    {
        // Génération abandonnée (nouvelle graine).
        if (zoneBuild != null && zoneBuild.Refs != null && zoneBuild.Refs.root != null) Destroy(zoneBuild.Refs.root);
        zoneBuild = null;
        foreach (var z in zones)
        {
            // Une porte de Neutral Room scellée a quitté sa zone.
            if (z.door != null) Destroy(z.door.gameObject);
            if (z.root != null) Destroy(z.root);
        }
        zones.Clear();
        ClearWorldSync();
        for (int i = hubs.Count - 1; i >= 1; i--)
        {
            if (hubs[i].root != null) Destroy(hubs[i].root.gameObject);
            hubs.RemoveAt(i);
            buttons.RemoveAt(i);
            skipButtons.RemoveAt(i);
            rasputs.RemoveAt(i);
        }
        beacons.RemoveHubsAbove(1);
        foreach (var list in kennels.Values)
            for (int i = list.Count - 1; i >= 1; i--)
            {
                if (list[i] != null) Destroy(list[i].gameObject);
                list.RemoveAt(i);
            }
        ClearGlyphState();
    }

    // Équipements d'un Hub : Bouton Rouge, Bouton Skip, Terminal, Rasput, Balise principale, Chenils (identiques au Hub 1).
    // V0.7.30 : le Hub VII n'a ni Bouton Rouge ni Balise principale.
    void AddHubFixtures(WorldBuilder.HubRefs h)
    {
        hubs.Add(h);
        bool deadEnd = h.index == GameRules.DeadEndHub;
        buttons.Add(deadEnd ? null : RedButton.Create(h.buttonAnchor, h.index));
        var skip = SkipButton.Create(h.skipAnchor, h.index);
        skip.gameObject.SetActive(CanSkipRound);
        skipButtons.Add(skip);
        TerminalStation.Create(h.terminalAnchor, h.index);
        var p = Rasput.Create(h.rasputAnchor);
        rasputs.Add(p);
        if (h.index > 1)
        {
            if (!deadEnd) beacons.AddHub(h.index, h.beaconPosition, h.beaconYaw);
            p.SetState(rasputs[0].State, false, "");
            p.SetKills(rasputs[0].Kills);
            OnRosterChanged();
            UpdateScreens();
        }
        h.hubProbe.RenderProbe();
    }

    WorldBuilder.HubRefs NearestHub(Vector3 p)
    {
        WorldBuilder.HubRefs best = hub;
        float bestDist = float.MaxValue;
        foreach (var h in hubs)
        {
            float d = (h.center - p).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = h; }
        }
        return best;
    }

    Rasput NearestRasput()
    {
        Rasput best = rasputs[0];
        float bestDist = float.MaxValue;
        foreach (var p in rasputs)
        {
            if (p == null) continue;
            float d = (p.transform.position - player.transform.position).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = p; }
        }
        return best;
    }

    // Collisions du bâti d'une zone (sols, murs, rampes), sans le décor.
    bool IsStructure(Transform t)
    {
        foreach (var z in zones) if (t.IsChildOf(z.structure)) return true;
        return false;
    }

    // Nouvelle partie : boîtiers, glyphes, Hubs et portes de chapiteau refermés ; la Zone 1 et la Zone 2 à générer.
    void ClearProgress()
    {
        ClearPerfume();
        ClearNewItems();
        ResetSecret();
        // V0.8.1 : nouvelle partie : plus de joueurs inscrits, ni de joueurs partis à attendre.
        ClearRejoin();
        brokenCases.Clear();
        activatedGlyphs.Clear();
        doorLogs.Clear();
        openedHubs.Clear();
        brokenBridges.Clear();
        itemZones = 2;
        zoneCount = GameRules.InitialZones;
        lastZone = 1;
        normalsSpawned.Clear();
        nightmaresSpawned.Clear();
        zoneEmptySince.Clear();
        pausedZones.Clear();
    }

    // Porte de la Neutral Room de la zone 'door' (vers le Hub door + 1) : ouverte quand ses trois glyphes sont actionnés.
    bool DoorOpen(int door)
    {
        for (int t = 0; t < GameRules.GlyphTypes; t++)
            if (!activatedGlyphs.Contains(GameRules.NeutralGlyphId(door, t))) return false;
        return true;
    }

    // La porte attend aussi l'arrivée de la dernière impulsion (CablePulse).
    bool DoorReady(WorldBuilder.ZoneRefs z)
    {
        if (!DoorOpen(z.doorNumber)) return false;
        foreach (var g in z.neutralGlyphs) if (Time.time < g.PulseArrival) return false;
        return true;
    }

    // Hôte : portes dont l'ouverture est à annoncer sur l'Écran des Logs.
    readonly HashSet<int> doorLogs = new HashSet<int>();

    // À chaque image, chez tous : portes dont la dernière impulsion vient d'arriver.
    void OpenReadyDoors()
    {
        foreach (var z in zones)
        {
            if (z.door == null || z.door.IsOpen && !doorLogs.Contains(z.doorNumber) || !DoorReady(z)) continue;
            if (!z.door.IsOpen) z.door.SetOpen(true, false);
            if (doorLogs.Remove(z.doorNumber) && net.IsHost)
                Log("Tous les glyphes de la Zone {0} sont actionnés : la porte du chapiteau s'ouvre !", z.doorNumber.ToString());
        }
    }

    // Zone accessible (V0.7.11) : la Zone 1, une zone dont le Hub (au sud) a ouvert sa porte.
    bool ZoneUnlocked(int zone) => zone == 1 || openedHubs.Contains(zone);

    // V0.7.30 (Note 03) : zone où se trouve au moins un joueur.
    bool ZoneOccupied(int zone)
    {
        foreach (var p in PlayerPresence.All)
            if (p != null && p.isActiveAndEnabled && WorldBuilder.ZoneAt(p.Position) == zone) return true;
        return false;
    }

    // Glyphes, portes des Neutral Rooms (refermées si leur zone est scellée), portes des Hubs 2+.
    void UpdateDoors(bool animate)
    {
        UpdateTutorialGlyphs(animate);
        foreach (var z in zones)
        {
            // Plusieurs glyphes d'un coup : commande (/open, /tp), pas d'impulsion, la porte s'ouvre tout de suite.
            int fresh = 0;
            foreach (var g in z.neutralGlyphs) if (!g.Activated && activatedGlyphs.Contains(g.Id)) fresh++;
            foreach (var g in z.neutralGlyphs) g.SetState(brokenCases.Contains(g.Id), activatedGlyphs.Contains(g.Id), animate, fresh == 1);
            foreach (var b in z.bridges)
            {
                bool wasBroken = b.Broken;
                b.SetBroken(brokenBridges.Contains(b.Id), animate);
                // V0.7.14 (Note 08) : les entités passent sur les ponts ; plus sur un pont cassé.
                if (b.Broken && !wasBroken && z.nav != null) z.nav.Cut(b.Covers);
            }
            UpdateLockedDoors(z, animate);
            if (z.door != null)
            {
                bool open = DoorReady(z);
                if (open != z.door.IsOpen || !animate) z.door.SetOpen(open, !animate);
            }
        }
        for (int i = 1; i < hubs.Count; i++)
        {
            bool open = openedHubs.Contains(hubs[i].index);
            if (hubs[i].door != null) hubs[i].door.SetOpen(open, !animate);
            // 18 : le Bouton Rouge du Tutoriel reste sous le sol jusqu'à l'étape 9 (UpdateTutorial l'en fait sortir).
            if (buttons[i] != null) buttons[i].SetRaised(!open && (!InTutorial || tutorialButtonOut), animate);
        }
    }

    // Grille de navigation à calculer maintenant ? Pendant le chargement, seulement celles des deux premières zones ; les autres à la fin
    // de la fermeture éclair puis en arrière-plan : leurs portes sont loin d'être ouvertes.
    bool NavWanted(WorldBuilder.ZoneRefs z) => !z.nav.Ready && (!worldLoading || zipperEnd >= 0f && zoneBuild == null || z.index <= 2);

    // Hôte : génération des zones (celle des joueurs et la suivante), grilles de navigation, entités de la manche et
    // suppression des entités trop loin des joueurs (9.2, Optimisation et Performance).
    void UpdateHostZones()
    {
        // La grille de navigation se calcule en arrière-plan, quelques colonnes par image, une zone à la fois. V0.7.30 : toutes les
        // zones (6 au plus), celles qui sont ouvertes ou occupées d'abord : une zone qui s'ouvre peut recevoir ses entités aussitôt.
        WorldBuilder.ZoneRefs navZone = null;
        foreach (var z in zones)
        {
            if (!NavWanted(z)) continue;
            if (ZoneUnlocked(z.index) || ZoneOccupied(z.index)) { navZone = z; break; }
            if (navZone == null) navZone = z;
        }
        if (navZone != null)
        {
            double share = WorldStreamer.Busy ? 0.7 : 1.0;
            navBuildWatch.Restart();
            do navZone.nav.BuildStep(1);
            while (!navZone.nav.Ready && (worldLoading ? WorldStreamer.LoadingTimeLeft(share) : navBuildWatch.ElapsedMilliseconds < NavBuildBudgetMs));
        }
        zoneTimer -= Time.unscaledDeltaTime;
        if (zoneTimer > 0f) return;
        zoneTimer = 0.5f;
        int furthest = 1;
        foreach (var p in PlayerPresence.All)
            if (p != null && p.isActiveAndEnabled) furthest = Mathf.Max(furthest, WorldBuilder.ZoneAt(p.Position));
        lastZone = Mathf.Max(lastZone, furthest);
        // Les monticules n'apparaissent qu'autour des zones atteintes, même si les suivantes sont déjà générées.
        // V0.7.30 : plus aucune zone générée au-delà des 6 premières.
        if (furthest + 1 > itemZones)
        {
            itemZones = furthest + 1;
            ApplyWorld();
            BroadcastState();
        }
        PlaceHangingBells();
        if (phase != Phase.Running) return;
        CullEntities();
        PopulateZones();
    }

    // Hôte (V0.6.13) : les Cloches Décoratives suspendues des zones 2+, une fois par partie et par zone générée.
    readonly HashSet<int> bellZones = new HashSet<int>();

    void PlaceHangingBells()
    {
        if (worldLoading || phase == Phase.GameOver) return;
        foreach (var z in zones)
        {
            if (z.index < 2 || z.index > Items.MaxBellZone || !bellZones.Add(z.index)) continue;
            var rnd = new System.Random(seed * 31 + z.index * 977);
            foreach (var (pos, chain) in z.bellSpots)
                PlaceDevice((DeviceKind)((int)DeviceKind.BellZone + z.index), pos, (float)rnd.NextDouble() * 360f, "", false, chain);
        }
        // V0.9.2 : la Cloche Décorative de chaque puits du Château (une Cloche de la zone, comme celles suspendues en hauteur).
        foreach (var z in zones)
        {
            if (z.wellBellSpots.Count == 0 || !wellBellZones.Add(z.index)) continue;
            var kind = z.index >= 2 && z.index <= Items.MaxBellZone ? (DeviceKind)((int)DeviceKind.BellZone + z.index) : DeviceKind.Bell;
            foreach (var (pos, chain, yaw) in z.wellBellSpots) PlaceDevice(kind, pos, yaw, "", false, chain);
        }
        // V0.7.19 (11.4) : deux Télévisions ramassables sur des commodes de chaque Blockhaus, une fois par partie.
        foreach (var z in zones)
        {
            if (z.tvSpots.Count == 0 || !tvZones.Add(z.index)) continue;
            foreach (var (pos, yaw) in z.tvSpots) PlaceDevice(DeviceKind.Television, pos, yaw, "");
        }
        // V0.8.9 : Peluches Lapin au sol d'un étage sur deux des Tours et du Donjon du Château (V0.9.2 : dernier étage compris), une fois par partie.
        foreach (var z in zones)
        {
            if (z.rabbitSpots.Count == 0 || !rabbitZones.Add(z.index)) continue;
            foreach (var (pos, yaw) in z.rabbitSpots) PlaceDevice(DeviceKind.Lapin, pos, yaw, "");
        }
    }

    readonly HashSet<int> tvZones = new HashSet<int>(), rabbitZones = new HashSet<int>(), wellBellZones = new HashSet<int>();

    // V0.7.30 (Note 01) : plus de fermeture des zones trop en arrière (6 zones seulement, Hub VII en cul-de-sac).

    // ================= Zones trop loin pour être vues =================

    // Tous, pour ce joueur seulement : on ne dessine et n'anime que la zone de la caméra (et du personnage) et ses voisines. La
    // caméra voit à 45 m, une zone en fait 170. Un délai évite de tout rebasculer à chaque passage d'une limite de zone.
    const float ZoneVisibilityInterval = 0.25f, ZoneHideDelay = 5f;
    float zoneVisibilityTimer;

    void UpdateZoneVisibility()
    {
        zoneVisibilityTimer -= Time.unscaledDeltaTime;
        if (zoneVisibilityTimer > 0f) return;
        zoneVisibilityTimer = ZoneVisibilityInterval;
        Camera cam = Camera.main;
        int body = WorldBuilder.ZoneAt(player.transform.position), eye = cam != null ? WorldBuilder.ZoneAt(cam.transform.position) : 0;
        // V0.8 : le Hub 0 et son tunnel sont hors des limites de la zone 5, mais construits (et dessinés) avec elle.
        if (body < 1 && WorldBuilder.NearHubZero(player.transform.position)) body = GameRules.PaintingRoomZone;
        if (eye < 1 && cam != null && WorldBuilder.NearHubZero(cam.transform.position)) eye = GameRules.PaintingRoomZone;
        if (body < 1) body = eye;
        if (eye < 1) eye = body;
        // V0.7.5 : la zone montrée par les caméras de sécurité de la Control Room reste dessinée.
        if (body < 1)
        {
            foreach (var z in zones)
                if (z.root.activeSelf && z.index == controlFeedZone)
                {
                    z.lastNeeded = Time.unscaledTime;
                    z.ShowVisuals();
                }
            return;
        }

        bool hidOne = false;
        foreach (var z in zones)
        {
            if (!z.root.activeSelf) continue;
            if (Mathf.Abs(z.index - body) <= 1 || Mathf.Abs(z.index - eye) <= 1 || z.index == controlFeedZone)
            {
                z.lastNeeded = Time.unscaledTime;
                z.ShowVisuals();
            }
            // Une seule par passage, et jamais tant que du décor reste à poser (il ne serait pas caché).
            else if (!hidOne && !z.VisualsHidden && !WorldStreamer.Busy && Time.unscaledTime - z.lastNeeded > ZoneHideDelay)
            {
                z.HideVisuals();
                hidOne = true;
            }
        }
    }

    // Début de manche : les entités de la manche précédente disparaissent pour laisser place à d'autres.
    void StartRoundEntities()
    {
        ClearEntities();
        normalsSpawned.Clear();
        nightmaresSpawned.Clear();
        if (phase == Phase.Running) PopulateZones();
    }

    // V0.6 : à chaque manche, 2 entités de type Normal et 2 de type Cauchemar par zone (grille prête).
    // V0.7.30 (gestion d'apparition des entités) : dans toutes les zones ouvertes, et seulement elles ; une zone qui s'ouvre en
    // cours de manche reçoit ses entités à ce moment-là.
    // Manche 1 : les Normal après 2 minutes de jeu, et un seul Cauchemar, dans la Zone 1, après 3 minutes.
    // V0.8.1 : aux manches suivantes, les Normal après 30 secondes de jeu et les Cauchemars après 90 secondes.
    void PopulateZones()
    {
        float played = GameRules.RoundDuration - timeLeft;
        bool first = round <= GameRules.LateSpawnRound;
        foreach (var z in zones)
        {
            if (!ZoneUnlocked(z.index) || !z.nav.Ready) continue;
            var rnd = new System.Random(seed * 17 + round * 613 + z.index * 7907 + nextEntityId * 131);
            if (played >= (first ? GameRules.LateNormalsDelay : GameRules.NormalsDelay) && normalsSpawned.Add(z.index))
                for (int k = 0; k < GameRules.NormalsPerZone; k++) SpawnNormal(z.index, rnd);
            bool nightmares = first ? z.index == 1 && played >= GameRules.LateNightmareDelay : played >= GameRules.NightmareDelay;
            if (nightmares && nightmaresSpawned.Add(z.index))
                for (int k = 0, n = first ? 1 : GameRules.NightmaresPerZone; k < n; k++) SpawnNightmare(z.index, rnd, k);
        }
    }

    // GDD 12 (V0.6.11) : Spawn_Manche, une seule fois par manche, quand les Cauchemars apparaissent ; entendu par chaque joueur
    // qui n'est pas dans un Hub (à ce moment-là). Chaque joueur le détecte lui-même (première entité Cauchemar de la manche),
    // une fois l'heure d'apparition atteinte : les Cauchemars de la manche précédente, pas encore effacés, ne comptent pas.
    int roundSpawnHeard = -1;

    void UpdateRoundSpawnSound()
    {
        if (phase != Phase.Running || roundSpawnHeard == round) return;
        float played = GameRules.RoundDuration - timeLeft;
        float delay = round <= GameRules.LateSpawnRound ? GameRules.LateNightmareDelay : GameRules.NightmareDelay;
        if (played < delay - 1f) return;
        bool any = false;
        foreach (var e in entities.Values) if (e != null && e.Nightmare) { any = true; break; }
        if (!any) return;
        roundSpawnHeard = round;
        if (!WorldBuilder.IsInHub(player.transform.position)) GameAudio.Play2D("round_spawn", 1f);
    }

    // V0.7.30 (gestion d'apparition des entités, remplace la veille de la V0.7) : une zone sans joueur pendant 10 secondes est mise
    // en pause, ses entités avec : elles restent où elles sont, figées (plus de simulation) et ne sont plus envoyées sur le réseau
    // (les autres joueurs les retirent). Dès qu'un joueur y entre, elles se réactivent et le décompte est annulé. Une entité qui
    // apparaît (ou réapparaît, après un Jeton Noir ou un Canon) dans une zone sans joueur est mise en pause tout de suite. En fin
    // de manche, les entités en pause sont supprimées avec les autres (ClearEntities).
    readonly HashSet<int> standbyEntities = new HashSet<int>();
    readonly HashSet<int> knownEntities = new HashSet<int>();
    readonly Dictionary<int, float> zoneEmptySince = new Dictionary<int, float>();
    readonly HashSet<int> pausedZones = new HashSet<int>();

    void CullEntities()
    {
        foreach (var z in zones)
        {
            if (ZoneOccupied(z.index))
            {
                zoneEmptySince.Remove(z.index);
                pausedZones.Remove(z.index);
            }
            else if (!zoneEmptySince.TryGetValue(z.index, out float since)) zoneEmptySince[z.index] = Time.time;
            else if (Time.time - since >= GameRules.ZonePauseDelay) pausedZones.Add(z.index);
        }
        foreach (var e in entities.Values)
        {
            if (e == null) continue;
            bool fresh = knownEntities.Add(e.Id);
            bool active;
            if (e.Zone <= 0 || e is TeteDeCloche || e is BabaYaga || !zoneEmptySince.ContainsKey(e.Zone)) active = true;
            else if (pausedZones.Contains(e.Zone) || fresh) active = false;
            else active = !standbyEntities.Contains(e.Id);
            if (active == !standbyEntities.Contains(e.Id)) continue;
            if (active) standbyEntities.Remove(e.Id);
            else
            {
                standbyEntities.Add(e.Id);
                watching.Remove(e.Id);
            }
            e.gameObject.SetActive(active);
        }
    }

    bool InStandby(Entity e) => standbyEntities.Contains(e.Id);

    // ================= Glyphes =================

    // Tous : ordres en cours (début, glyphe qui l'a déclenché). V0.7.9 : un seul à la fois.
    class Order
    {
        public int glyph;
        public float start;          // Time.time chez ce joueur
        public bool sanctioned;      // joueur local déjà sanctionné pour cet ordre
        public bool sat;             // "Assis !" (V0.7.4) : le joueur local s'est assis avant le délai
        public AudioSource sound;
    }
    readonly Order[] orders = new Order[GameRules.GlyphTypes];
    float glyphTimer, lastBarkAt = -100f;
    // Sons des glyphes un peu baissés.
    const float GlyphVolume = 0.75f;

    Glyph FindGlyph(int id)
    {
        if (InTutorial) return TutorialGlyph(id);
        int zone = id / 100;
        if (zone < 1 || zone > zones.Count) return null;
        foreach (var g in zones[zone - 1].neutralGlyphs) if (g.Id == id) return g;
        return null;
    }

    // 18 : dans le Tutoriel, un ordre dure jusqu'à ce que l'étape soit réussie.
    bool OrderActive(int type) => orders[type] != null && (InTutorial || Time.time - orders[type].start < GameRules.GlyphDuration[type]);

    // V0.7.9 (9.3) : un glyphe fait entendre son ordre ; tant qu'il dure, les autres glyphes ne sont plus interactifs.
    public bool OrderPlaying
    {
        get
        {
            for (int t = 0; t < orders.Length; t++) if (OrderActive(t)) return true;
            return false;
        }
    }

    // Hôte : icônes allumées sur les glyphes, et "A la niche !" qui s'arrête plus tôt.
    void UpdateHostGlyphs()
    {
        glyphTimer -= Time.unscaledDeltaTime;
        if (glyphTimer > 0f) return;
        glyphTimer = 0.4f;
        CheckKennelOrder();
        CheckGlyphHolds();
    }

    // Hôte (V0.6.1) : "A la niche !" s'arrête avant la fin des 30 secondes dès que tous les joueurs en vie sont dans leur
    // niche (un joueur caché qui n'est pas dans un Canon est dans sa niche).
    void CheckKennelOrder()
    {
        const int kennelOrder = 1;
        if (InTutorial || !OrderActive(kennelOrder)) return;
        int alive = 0;
        foreach (var p in PlayerPresence.All)
        {
            if (p == null || !p.isActiveAndEnabled || !p.Alive) continue;
            alive++;
            bool inKennel = p.PlayerId == net.MyId ? InKennel : p.InCannon && !cannonOccupants.ContainsValue(p.PlayerId);
            if (!inKennel) return;
        }
        if (alive > 0) EndOrder(kennelOrder);
    }

    // Hôte : l'ordre cesse chez tous avant la fin.
    void EndOrder(int type) => net.ToAll("GX|" + type + "|-1|0");

    void StopOrder(int type)
    {
        var order = orders[type];
        orders[type] = null;
        if (order == null) return;
        if (order.sound != null) GameAudio.ReleaseLoop(order.sound);
        // V0.7.9 : l'icône de l'ordre quitte progressivement le bas de l'écran.
        if (hud != null) hud.HideOrder(type);
    }

    // Glyphe actionné (une seule fois ; boîtier brisé s'il en a un) : tant que le clic est maintenu sur le glyphe, le joueur y
    // allume une icône (bras droit tendu vers l'avant).
    Glyph glyphHeld;
    PlayerInteractor interactor;

    public void TouchGlyph(Glyph g)
    {
        if (g == null || glyphHeld == g) return;
        ReleaseGlyph();
        glyphHeld = g;
        net.ToHost("NH|" + g.Id + "|1");
    }

    void ReleaseGlyph()
    {
        if (glyphHeld == null) return;
        net.ToHost("NH|" + glyphHeld.Id + "|0");
        glyphHeld = null;
    }

    // Le clic relâché, le glyphe plus visé (ou actionné), le personnage mort : l'icône s'éteint.
    void UpdateGlyphHold()
    {
        if (glyphHeld == null) return;
        if (interactor == null) interactor = player.GetComponent<PlayerInteractor>();
        bool held = Input.GetMouseButton(0) || Controls.Held(GameAction.Interact);
        if (!held || status.Dead || glyphHeld.Activated || interactor == null || interactor.Current != glyphHeld) ReleaseGlyph();
    }

    // Icônes de chaque glyphe selon le nombre de joueurs en jeu.
    void RefreshGlyphPaws()
    {
        int count = GameRules.GlyphPaws(Mathf.Max(1, net.Roster.Count));
        foreach (var z in zones)
        {
            foreach (var g in z.neutralGlyphs) g.SetPawCount(count);
        }
    }

    // Hôte : joueurs qui maintiennent le clic sur chaque glyphe.
    readonly Dictionary<int, HashSet<string>> glyphHolders = new Dictionary<int, HashSet<string>>();

    void SetGlyphHolder(int id, string who, bool on)
    {
        Glyph g = FindGlyph(id);
        if (!glyphHolders.TryGetValue(id, out var set)) glyphHolders[id] = set = new HashSet<string>();
        bool valid = g != null && phase != Phase.GameOver && (!g.Boxed || brokenCases.Contains(id)) && !activatedGlyphs.Contains(id) && !OrderPlaying;
        if (on && valid) set.Add(who); else set.Remove(who);
        CheckGlyphHold(id);
    }

    // Hôte : toutes les icônes allumées en même temps, le glyphe est actionné.
    void CheckGlyphHold(int id)
    {
        if (!glyphHolders.TryGetValue(id, out var set)) return;
        set.RemoveWhere(p => !net.Roster.ContainsKey(p));
        // Un autre glyphe fait entendre son ordre : les icônes s'éteignent.
        if (OrderPlaying) set.Clear();
        net.ToAll("NL|" + id + "|" + set.Count);
        Glyph g = FindGlyph(id);
        if (g == null || set.Count < GameRules.GlyphPaws(Mathf.Max(1, net.Roster.Count))) return;
        glyphHolders.Remove(id);
        ActivateGlyph(g);
    }

    void CheckGlyphHolds()
    {
        foreach (int id in new List<int>(glyphHolders.Keys)) if (glyphHolders[id].Count > 0) CheckGlyphHold(id);
    }

    // Hôte : glyphe actionné. Son ordre s'impose à tous (son en boucle partout, icône en bas à droite de l'écran) ; un seul ordre
    // à la fois. La porte de la Neutral Room s'ouvre quand les trois glyphes de la zone le sont.
    void ActivateGlyph(Glyph g)
    {
        if (g == null || phase == Phase.GameOver || (g.Boxed && !brokenCases.Contains(g.Id)) || OrderPlaying || !activatedGlyphs.Add(g.Id)) return;
        // Le son du glyphe se joue alors en boucle chez tous les joueurs (hors manche : une fois, pour la zone).
        if (phase == Phase.Running || InTutorial) net.ToAll("GX|" + g.Type + "|" + g.Id + "|0");
        else net.ToAll("NP|" + g.Zone + "|" + g.Type);
        if (DoorOpen(g.Zone)) doorLogs.Add(g.Zone);

        UpdateDoors(true);
        BroadcastState();
    }

    void ResetGlyphs()
    {
        for (int t = 0; t < orders.Length; t++) StopOrder(t);
        ClearGlyphState();
        hud.HideOrder(-1, true);
    }

    void ClearGlyphState()
    {
        glyphHolders.Clear();
        glyphHeld = null;
        for (int t = 0; t < orders.Length; t++) StopOrder(t);
    }

    void SendGlyphSnapshot(string to)
    {
        for (int t = 0; t < orders.Length; t++)
            if (OrderActive(t)) net.ToPeer(to, "GX|" + t + "|" + orders[t].glyph + "|" + NetworkGame.F(Time.time - orders[t].start));
    }

    // Joueur local : ordres en cours respectés (sinon, la Sanction).
    void UpdateGlyphOrders()
    {
        if (InTutorial) return;
        for (int t = 0; t < orders.Length; t++)
        {
            var order = orders[t];
            if (order == null) continue;
            float elapsed = Time.time - order.start;
            if (elapsed >= GameRules.GlyphDuration[t])
            {
                // "A la niche !" : à la fin des 30 secondes, il faut être dans sa niche. Puis l'ordre cesse (chez chacun).
                if (t == 1) CheckOrder(order, InKennel);
                StopOrder(t);
                continue;
            }
            if (t == 0)
            {
                // V0.7.4 : toujours pas assis au bout de 3,5 secondes : la Sanction. V0.8.3 (10.2) : assis avant 3,5 s puis relevé
                // avant 6 secondes : la Sanction (avant : avant la fin de l'ordre) ; au-delà, il peut se relever.
                bool seated = InKennel || PlayerController.SeatedOnFloor;
                if (seated && elapsed < GameRules.GlyphSitDelay) order.sat = true;
                if (!seated && (order.sat ? elapsed < GameRules.GlyphSitHold : elapsed >= GameRules.GlyphSitDelay)) CheckOrder(order, false);
            }
            else if (t == 2)
                CheckOrder(order, InKennel || Time.time - Mathf.Max(lastBarkAt, order.start) <= GameRules.GlyphBarkGap);
        }
    }

    void CheckOrder(Order order, bool obeyed)
    {
        // En téléportation, le joueur ne peut ni s'asseoir ni aboyer : il n'est pas sanctionné.
        if (obeyed || order.sanctioned || status.Dead || Teleporting || phase != Phase.Running || !net.InGame) return;
        order.sanctioned = true;
        net.ToHost("SN");
    }

    // ================= Sanction : La Tête de Cloche =================

    // Hôte : elle apparaît à 30 m du joueur sanctionné (une seule à ses trousses à la fois).
    bool SpawnTete(string playerId)
    {
        PlayerPresence prey = null;
        foreach (var p in PlayerPresence.All) if (p != null && p.PlayerId == playerId) prey = p;
        if (prey == null || !prey.Alive || zones.Count == 0) return false;
        foreach (var e in entities.Values) if (e is TeteDeCloche t && t.TargetId == playerId && t.Current == TeteDeCloche.State.Hunt) return false;
        int zone = Mathf.Clamp(WorldBuilder.ZoneAt(prey.Position), 1, zones.Count);
        MazeNav nav = zones[zone - 1].nav;
        if (!nav.Ready) nav.BuildAll();
        var rnd = new System.Random(seed + nextEntityId * 389 + Mathf.RoundToInt(Time.time * 10f));
        float d = GameRules.TeteSpawnDistance;
        // V0.7.25 (chapitre 8, Note 03) : jamais dans un endroit interdit (Tours, appartements fermés, cages d'escalier, ponts, ravins).
        var refsZ = zones[zone - 1];
        System.Func<Vector3, bool> allowed = q => !refsZ.SpawnForbidden(q) && !WorldBuilder.IsInHub(q);
        // V0.8.4 : tirée dans l'anneau autour du joueur (RandomNode pouvait la faire naître à l'autre bout de la zone) ; en dernier
        // recours seulement, n'importe où à plus de 15 m.
        int node = nav.RingNode(0, rnd, prey.Position, d - 4f, d + 4f, allowed);
        if (node < 0) node = nav.RingNode(0, rnd, prey.Position, 15f, 60f, allowed);
        if (node < 0) node = nav.RandomNode(0, rnd, prey.Position, 15f, float.MaxValue, allowed);
        if (node < 0) return false;
        var tete = WatchTete(Entity.Create<TeteDeCloche>(entitiesRoot, nextEntityId++, nav.Position(node), (float)rnd.NextDouble() * 360f, nav));
        tete.Zone = zone;
        tete.Setup(playerId);
        entities[tete.Id] = tete;
        return true;
    }

    // Chaque coup de marteau sur sa cloche coûte 20 de sérénité aux joueurs qu'elle obnubile (note 07 du chapitre 14). Le coup qui
    // obnubile le joueur local lui donne aussi le zoom brusque (chapitre 3.4) et, une seule fois par entité, le son TeteDeCloche_Vue.
    readonly HashSet<int> teteStruck = new HashSet<int>();

    TeteDeCloche WatchTete(TeteDeCloche tete)
    {
        tete.Rang += () =>
        {
            if (tete == null || !tete.Obsesses(net.MyId)) return;
            LoseBellSerenity();
            if (status.Dead || Teleporting || InKennel || !teteStruck.Add(tete.Id)) return;
            OrbitCamera.BellStrike();
            if (tete.SightVoiced) return;
            tete.SightVoiced = true;
            GameAudio.Play3D("tete_vue", tete.transform.position + Vector3.up * tete.EyesLocal.y, 1f, GameRules.TeteSightRange + 20f, 0f);
        };
        return tete;
    }

    // ================= Chenil (note 05 du chapitre 4) =================

    // Dans sa niche : caméra à l'intérieur, tournée vers l'extérieur (on peut la bouger un peu) ; le personnage est
    // invincible, aucune entité ne peut le prendre pour cible (les poursuites s'arrêtent) et il ne peut pas y mourir.
    // Un clic (interagir) ou un saut l'en fait sortir.
    static Kennel kennelInside;
    float kennelEnteredAt;
    public static bool InKennel => kennelInside != null;
    // Caché aux yeux des autres et des entités : dans un Canon ou dans sa niche.
    public static bool Hidden => InCannon || InKennel || Sliding;

    public void EnterKennel(Kennel k)
    {
        if (k == null || InKennel || status.Dead || Teleporting || InCannon || CannonFlying || localDig >= 0 || phase == Phase.GameOver) return;
        kennelInside = k;
        kennelEnteredAt = Time.time;
        EndTeleport(false);
        terminal.Close();
        postItUI.Close();
        player.SetFrozen(true);
        player.Teleport(k.transform.position + Vector3.up * 0.95f, k.transform.eulerAngles.y);
        avatar.SetHidden(true);
        OrbitCamera.KennelEye = k.Eye;
        OrbitCamera.KennelYaw = k.transform.eulerAngles.y;
        // 18 : dans le Tutoriel, le regard se tourne vers l'entrée du Hub, d'où approche la Tête de Cloche.
        if (InTutorial) OrbitCamera.FaceLevel(k.transform.eulerAngles.y);
        GameAudio.Play3D("pop", k.transform.position, 0.7f, 15f, 0.1f, 0.7f);
        Gesture(PlayerGesture.Use);
    }

    void UpdateKennel()
    {
        if (!InKennel) return;
        if (status.Dead || kennelInside == null || phase == Phase.GameOver) { LeaveKennel(!status.Dead); return; }
        // 18 : la niche du Tutoriel ne se quitte plus.
        if (InTutorial) return;
        if (Time.time - kennelEnteredAt < 0.3f || TerminalUI.IsOpen || PostItUI.IsOpen || ControlsUI.IsOpen) return;
        if (Controls.Pressed(GameAction.Interact) || Controls.Down(GameAction.Jump)) LeaveKennel(true);
    }

    // Sortie : devant la niche, face à l'extérieur.
    void LeaveKennel(bool placeOutside)
    {
        if (kennelInside == null) return;
        Kennel k = kennelInside;
        kennelInside = null;
        OrbitCamera.KennelEye = null;
        if (player == null) return;
        avatar.SetHidden(false);
        player.SetFrozen(false);
        if (placeOutside && k != null)
        {
            Vector3 p = k.transform.position + k.transform.forward * 1.3f;
            player.Teleport(new Vector3(p.x, k.transform.position.y + 0.95f, p.z), k.transform.eulerAngles.y);
        }
    }

    // ================= Godmod : Balise posée d'un clic (V0.6 ; V0.7.10 : Balise, plus de Balise Améliorée) =================

    // Case d'inventaire vide sélectionnée : un clic sur le sol pose une Balise (sans rien retirer de l'inventaire).
    public void GodPlaceBeacon()
    {
        if (!Godmode || !net.IsHost) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.normal.y <= 0.7f || hit.collider.GetComponentInParent<Interactable>() != null
            || Vector3.Distance(hit.point, player.transform.position) > GameRules.InteractRange + 1.5f) return;
        Gesture(PlayerGesture.Place);
        Vector3 back = player.transform.position - hit.point;
        float yaw = back.sqrMagnitude > 0.01f ? Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg : 0f;
        net.ToHost("BN|" + NetworkGame.F(hit.point.x) + "|" + NetworkGame.F(hit.point.y) + "|" + NetworkGame.F(hit.point.z) + "|" + (int)DeviceKind.Beacon
            + "|" + NetworkGame.F(yaw));
    }

    // ================= Réception =================

    bool HandleZoneMessage(string from, string[] f, bool host)
    {
        switch (f[0])
        {
            case "GX" when f.Length >= 4:
            {
                int type = NetworkGame.I(f[1]), glyph = NetworkGame.I(f[2]);
                if (type < 0 || type >= orders.Length) return true;
                StopOrder(type);
                if (glyph < 0) return true;
                // Un seul ordre à la fois (V0.7.9).
                for (int t = 0; t < orders.Length; t++) if (t != type) StopOrder(t);
                float elapsed = NetworkGame.P(f[3]);
                var order = new Order { glyph = glyph, start = Time.time - elapsed };
                // Le son du glyphe, partout, en boucle, pendant toute la durée de l'ordre. V0.7.9 : plus de texte sous le glyphe
                // ni d'ordre sonore ; l'icône de l'ordre s'affiche en bas à droite de l'écran (elle clignote 3 fois en arrivant).
                order.sound = GameAudio.Loop2D(Glyph.Sounds[type], 0.85f * GlyphVolume);
                orders[type] = order;
                hud.ShowOrder(type, elapsed > 0.5f);
                return true;
            }
            case "NG" when host && f.Length >= 2:
                ActivateGlyph(FindGlyph(NetworkGame.I(f[1])));
                return true;
            // V0.6.13 : clic maintenu (1) ou relâché (0) sur un glyphe ; NL : icônes allumées.
            case "NH" when host && f.Length >= 3:
                SetGlyphHolder(NetworkGame.I(f[1]), from, f[2] == "1");
                return true;
            case "NL" when f.Length >= 3:
            {
                Glyph g = FindGlyph(NetworkGame.I(f[1]));
                if (g != null) g.SetPawsLit(NetworkGame.I(f[2]));
                return true;
            }
            case "NP" when f.Length >= 3:
            {
                int zone = NetworkGame.I(f[1]), type = NetworkGame.I(f[2]);
                if (zone < 1 || zone > zones.Count || type < 0 || type >= Glyph.Sounds.Length) return true;
                if (WorldBuilder.ZoneAt(player.transform.position) == zone) GameAudio.Play2D(Glyph.Sounds[type], 0.9f * GlyphVolume);
                return true;
            }
            // Ballons des Hubs (V0.6.9) : envoyés seulement quand un joueur en pousse un ; chacun simule ensuite le même trajet.
            case "BH" when host && f.Length >= 6:
                net.ToAll("BL|" + from + "|" + string.Join("|", f, 1, 5));
                return true;
            case "BL" when f.Length >= 7:
                if (f[1] != net.MyId && HubBall.All.TryGetValue(NetworkGame.I(f[2]), out var kicked) && kicked != null)
                    kicked.Apply(NetworkGame.P(f[3]), NetworkGame.P(f[4]), NetworkGame.P(f[5]), NetworkGame.P(f[6]));
                return true;
            // Emplacements des monticules (GameSession.SpotSync).
            case "ZV" when host && f.Length >= 4:
                AnswerSpotCheck(from, NetworkGame.I(f[1]), NetworkGame.I(f[2]), f[3]);
                return true;
            case "ZD" when host && f.Length >= 3:
                AnswerChoices(from, NetworkGame.I(f[1]), NetworkGame.I(f[2]));
                return true;
            case "ZL" when !host && f.Length >= 6:
                ReceiveChoices(NetworkGame.I(f[1]), NetworkGame.I(f[2]), NetworkGame.I(f[3]), NetworkGame.I(f[4]), f[5]);
                return true;
            case "ZF" when host && f.Length >= 4:
                CheckPrint(from, NetworkGame.I(f[1]), NetworkGame.I(f[2]), f[3]);
                return true;
            case "ZS" when !host && f.Length >= 6:
                ReceiveSpots(NetworkGame.I(f[1]), NetworkGame.I(f[2]), NetworkGame.I(f[3]), NetworkGame.I(f[4]), f[5]);
                return true;
            case "SN" when host:
                SpawnTete(from);
                return true;
        }
        return false;
    }
}
