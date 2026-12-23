using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Boucle de jeu : Hubs, manches, quota, gamelle, objets, Terminal, Chenils, logs, morts et réanimations,
// sérénité et Couvre Feu, entités (La Reine, La Tour, Le Pion, La Cloche, L'Araignée...), portes,
// Post-It, Balises et Téléporteurs (V0.7.11 : plus de Boussole ni de Station Curative). Zones, glyphes et Sanction : GameSession.Zones.cs.
// L'hôte fait autorité sur l'état de la partie ; chaque client gère les PV, la sérénité et l'inventaire de son personnage.
// Messages (en plus de ceux de NetworkGame) :
//   G|graine|manche|quota|progression|cagnotte|phase|temps|(0)|boîtiers|balise|bonus|(vide)|zones|hubs|(vide)|glyphes|scellées|ponts|zonesObjets
//                                                               hôte -> tous : état de la partie (boîtiers brisés, Hubs ouverts,
//                                                               glyphes actionnés : numéros séparés par des points ; zones
//                                                               scellées : dernière zone fermée). V0.7.11 : plus de Boussole ni
//                                                               d'Acquisition Room (champs gardés pour ne pas décaler les suivants).
//   IL|manche|id,id...   IR|manche|id                          objets déjà ramassés / ramassé
//   PK|id -> GV|type (0 = refusé)                              ramassage
//   BY|type|hub -> BO|ok|type|cagnotte[|raison]                 achat au Terminal (hub : celui du Terminal)
//   TU|1/0 -> TG|1/0, TS|id                                     prise / libération du Terminal
//   RV|cible|hub -> RA|cible|sauveteur|hub                      réanimation depuis un Chenil
//   DE|cause                                                    mort d'un joueur
//   LG|texte                                                    ligne de l'Écran de Logs
//   SC|manche|id,golds,morts;id,golds,morts...                  Tableau de Manche
//   PP|x|y|z|nx|ny|nz|texte -> PA|id|x|y|z|nx|ny|nz|texte       Post-It accroché
//   PD|id -> PX|id                                              Post-It retiré
//   OB|glyphe|case -> OU|case (-2 = refusé)                     Clé utilisée sur un boîtier de verre (case -1 : godmod, sans Clé)
//   HB|hub                                                      Bouton Rouge d'un Hub 2+ : ouvrir sa porte vers la zone suivante
//   EN|t|id,type,x,y,z,lacet,état,cible,événements,données;...  hôte -> tous : entités, t = heure d'envoi (canal rapide)
//   LK|id|1/0                                                   le joueur chassé regarde (ou non) La Reine
//   EH|dégâts|x|z|recul|type                                    hôte -> joueur : une entité vous frappe depuis (x, z)
//   TA                                                          hôte -> joueur : La Tour vous a repéré (alerte)
//   PS|entité -> PT|entité|objet                                le Pion vole un objet ramassable (0 : rien à voler)
//   NZ                                                          joueur -> hôte : saut (action bruyante, pour L'Araignée)
//   DR|objet|x|y|z -> IA|id|objet|x|y|z                         objet laissé à terre (mort, Pion), ramassable comme les autres
//   BN|x|y|z|appareil / BG|id                                   joueur -> hôte : poser / ramasser un appareil
//   BW|id|x|y|z|appareil|cap|joueur / BZ|id                     hôte -> tous : appareil posé / retiré (Balise,
//                                                               Téléporteur, Canon, objets uniques)
//   JO / JS|objet / JE                                          joueur -> hôte : ouvrir Rasput / lui vendre un objet / cliquer les mains vides
//   JX|état|sourire|frappé|victimes / JK / JN|raison                    hôte -> tous : état de Rasput ; -> joueur : coup mortel / refus
//   DF|durée                                                    hôte -> joueur : La Reine vous attaque, immobilisé
//   SK|hub -> SX|hub                                            Bouton Skip (confettis à côté du bouton)
//   BK|pitch -> BA|id|pitch                                     aboiement d'un joueur
//   GE|geste -> GS|id|geste                                     geste d'un joueur (ramasser, poser, utiliser, manger)
//   MD|monticule -> MS|manche|monticule / MN|monticule          creuser un monticule : début (tous) ou refus (joueur)
//   MO|manche|monticule   ML|manche|id,id...                   hôte -> tous : monticule creusé (objet libéré) / déjà creusés
//   (Télévision, appareils déjà posés : voir GameSession.Objects.cs ; Téléporteur Inversé : GameSession.Reverse.cs)
public partial class GameSession : MonoBehaviour, IEntityHost
{
    enum Phase { Waiting = 0, Running = 1, GameOver = 2 }

    static readonly Color HubAmbient = new Color(0.42f, 0.36f, 0.32f);
    // Hors du Hub : presque le noir complet (plus terrifiant).
    static readonly Color MazeAmbient = new Color(0.016f, 0.016f, 0.02f);
    // Voile lointain hors du Hub (rendu local) : les couloirs éloignés se fondent dans un gris à peine visible.
    static readonly Color FarFog = new Color(0.03f, 0.032f, 0.038f);
    const float HubFog = 0.01f, MazeFog = 0.11f;
    const float HubZeroAmbient = 0.78f;   // V0.8 : ambiance du Hub 0, un peu plus sombre que celle des autres Hubs
    // Lampe du personnage, hors du Hub : un halo court autour de lui.
    const float PlayerLightIntensity = 0.75f;
    const float EntitySyncInterval = 1f / 20f;

    public static GameSession Instance { get; private set; }

    NetworkGame net;
    PlayerController player;
    PlayerStatus status;
    PlayerPresence presence;
    CharacterAvatar avatar;
    OrbitCamera orbit;
    Light playerLight;
    GameHud hud;
    TerminalUI terminal;
    PostItUI postItUI;

    Transform worldRoot, itemsRoot, notesRoot, entitiesRoot;
    // Hub 1 (celui du départ) ; tous les Hubs générés, dans l'ordre, avec leurs boutons et leur Rasput.
    WorldBuilder.HubRefs hub;
    readonly List<WorldBuilder.HubRefs> hubs = new List<WorldBuilder.HubRefs>();
    readonly List<RedButton> buttons = new List<RedButton>();
    readonly List<SkipButton> skipButtons = new List<SkipButton>();
    readonly List<Rasput> rasputs = new List<Rasput>();
    RedButton button;
    Rasput rasput;
    BeaconNetwork beacons;
    // Chenils de chaque joueur, un par Hub (index : numéro du Hub - 1).
    readonly Dictionary<string, List<Kennel>> kennels = new Dictionary<string, List<Kennel>>();
    readonly Dictionary<int, ItemPickup> items = new Dictionary<int, ItemPickup>();
    readonly Dictionary<int, PostItNote> notes = new Dictionary<int, PostItNote>();
    readonly Dictionary<int, Entity> entities = new Dictionary<int, Entity>();
    // Objets laissés à terre (mort d'un joueur, Pion) : ids à partir de DropIdBase, objet, position et Pion voleur.
    const int DropIdBase = 100000;
    class Dropped { public ItemType type; public Vector3 pos; public int stolenBy = -1; }
    readonly Dictionary<int, Dropped> dropped = new Dictionary<int, Dropped>();
    int nextDropId;

    // État de la partie (autorité : hôte).
    int seed, builtSeed = -1, itemsRound = -1;
    // Génération d'objets de valeur multipliée selon le nombre de joueurs (x3 seul, x2 à deux, x1,5 à trois, x1,2 à quatre),
    // fixée par l'hôte.
    float valueBoost = 1f, itemsBoost = -1f;
    int round = 1, quota, progress, cash;
    Phase phase = Phase.Waiting;
    float timeLeft = GameRules.RoundDuration;
    // /timer (V0.6.13) : le timer de la manche est arrêté (synchronisé avec l'état de la partie).
    bool timerPaused;
    // Glyphes neutres dont le boîtier est brisé, puis actionnés (identifiants, V0.6.5), Hubs dont la porte vers la zone suivante
    // est ouverte, zones paires dont la porte du chapiteau est ouverte.
    readonly HashSet<int> brokenCases = new HashSet<int>();
    readonly HashSet<int> activatedGlyphs = new HashSet<int>();
    // Ponts suspendus cassés (V0.6.6) ; dernière zone à monticules (les 8 zones préparées ne sont remplies qu'à l'approche des joueurs).
    readonly HashSet<int> brokenBridges = new HashSet<int>();
    readonly HashSet<int> filledZones = new HashSet<int>();
    int itemZones = 2;
    readonly HashSet<int> openedHubs = new HashSet<int>();
    readonly HashSet<int> picked = new HashSet<int>();
    // Monticules de la manche (V0.4.6) : id = celui de l'objet qu'ils contiennent ; déjà creusés ; creusages en cours (hôte).
    readonly Dictionary<int, Mound> mounds = new Dictionary<int, Mound>();
    readonly Dictionary<int, (ItemType type, Vector3 pos)> moundLoot = new Dictionary<int, (ItemType, Vector3)>();
    readonly HashSet<int> dugMounds = new HashSet<int>();
    readonly Dictionary<int, float> digEnds = new Dictionary<int, float>();
    // Monticule creusé par le joueur local (-1 : aucun) et fin du creusage.
    int localDig = -1;
    float localDigEnd;
    readonly List<string> logs = new List<string>();
    // Texte affiché sur l'Écran des Logs, et ce dont il a été composé (UpdateScreens).
    string logsText, logsTextLast;
    int logsTextCount;
    Lang logsTextLang;
    // Occupant du Terminal de chaque Hub (numéro du Hub -> joueur) : un joueur par Terminal, mais un Terminal par Hub (avant : un
    // seul occupant pour tous les Hubs, un joueur au Hub 1 bloquait le Terminal du Hub 2).
    readonly Dictionary<int, string> terminalUsers = new Dictionary<int, string>();
    // Moment où l'hôte a confié le Terminal d'un Hub : le temps que l'état « Terminal ouvert » du joueur lui parvienne.
    readonly Dictionary<int, float> terminalGrantedAt = new Dictionary<int, float>();
    const float TerminalGrantGrace = 1.5f;
    // Tableau de Manche : golds gagnés et morts de chaque joueur depuis le début de la partie (toutes manches confondues).
    class RoundStats { public int golds, deaths; }
    readonly Dictionary<string, RoundStats> roundStats = new Dictionary<string, RoundStats>();
    int statsRound = 1;
    // Post-It accrochés (hôte : message complet, pour les joueurs qui arrivent).
    readonly Dictionary<int, string> noteMessages = new Dictionary<int, string>();
    readonly Dictionary<int, float> notePlacedAt = new Dictionary<int, float>();
    int nextNoteId, nextEntityId;
    // Balises posées (hôte : message complet, pour les joueurs qui arrivent).
    readonly Dictionary<int, string> beaconMessages = new Dictionary<int, string>();
    int nextBeaconId;
    // Rasput (hôte) : humeur, dernière activité (achat ou ouverture), fin du sourire et de la pénitence.
    Rasput.Mood rasputMood;
    float rasputActiveAt, rasputSmileUntil, rasputCooldownUntil;
    int rasputKills;
    bool hostCurfew;

    float syncTimer, regenAcc, serenityRegenAcc, curfewDrain, screenTimer, entityTimer;
    int pendingPickups;
    string spectateId;
    float invincibleUntil; // fin de l'invincibilité qui suit un /tp
    float deathAt = -100f;  // mort du joueur local : la caméra s'élève au-dessus du corps avant de suivre un autre joueur
    readonly Queue<float> barkTimes = new Queue<float>();
    readonly Dictionary<int, bool> watching = new Dictionary<int, bool>();
    // Hôte : dernière action bruyante de chaque joueur (L'Araignée), vols du Pion en attente de réponse.
    readonly Dictionary<string, float> noiseAt = new Dictionary<string, float>();
    readonly Dictionary<int, System.Action<ItemType>> pendingSteals = new Dictionary<int, System.Action<ItemType>>();
    // Téléportation (joueur local) : canalisation près d'un Téléporteur chargé, puis voyage en boule d'énergie.
    Beacon channelPad;
    AudioSource channelSound;
    float channelTime;
    List<Vector3> teleportPath;
    int teleportLeg;
    float teleportStartedAt;
    GameObject energyBall;
    public static bool Teleporting { get; private set; }

    public PlayerPresence LocalPresence => net.InGame ? presence : null;
    public bool LocalDead => status.Dead;
    // V0.8.3 (16.4) : où le joueur entend les voix : sa position, ou mort, celle du joueur qu'il regarde.
    public Vector3 VoiceListener
    {
        get
        {
            if (status.Dead && spectateId != null && net.Remotes.TryGetValue(spectateId, out var rp) && rp != null) return rp.transform.position;
            return player != null ? player.transform.position : Vector3.zero;
        }
    }
    public int LocalHp => status.Hp;
    public int Cash => cash;
    public bool IsHost => net.IsHost;
    public bool IsGameOver => phase == Phase.GameOver;
    // V0.7.31 (O20) : 6e case de l'inventaire.
    public bool HasSatchel => status.HasSatchel;
    public bool CanTakeSatchel => !status.HasSatchel && !satchelPending;
    public bool HasFreeSlot => status.FreeSlots - pendingPickups > 0;
    public ItemType SelectedItem => status.Selected >= 0 ? status[status.Selected] : ItemType.None;
    public IEnumerable<Entity> Entities => entities.Values;
    public bool CurfewActive => phase == Phase.Running && timeLeft <= GameRules.CurfewStart;

    public void Init(NetworkGame network, PlayerController localPlayer)
    {
        Instance = this;
        net = network;
        player = localPlayer;
        status = player.GetComponent<PlayerStatus>();
        presence = player.GetComponent<PlayerPresence>();
        avatar = player.GetComponent<CharacterAvatar>();
        orbit = FindObjectOfType<OrbitCamera>();
        status.Changed += RefreshHud;
        status.Changed += SaveInventoryIfChanged;
        Application.logMessageReceived += ReportError;
        player.Jumped += () => net.ToHost("NZ");

        ConfigureRendering();
        Entity.Host = this;
        GameAudio.Init();
        player.gameObject.AddComponent<Footsteps>();
        player.Landed += OnLanded;
        worldRoot = new GameObject("Monde").transform;
        hub = WorldBuilder.BuildHub(worldRoot);
        beacons = BeaconNetwork.Create(worldRoot, hub.beaconPosition, hub.beaconYaw);
        BloodMarks.Create(worldRoot);
        AddHubFixtures(hub);
        button = buttons[0];
        rasput = rasputs[0];
        itemsRoot = new GameObject("Objets").transform;
        itemsRoot.SetParent(worldRoot, false);
        notesRoot = new GameObject("PostIts").transform;
        notesRoot.SetParent(worldRoot, false);
        entitiesRoot = new GameObject("Entites").transform;
        entitiesRoot.SetParent(worldRoot, false);

        // Lampe portée par le joueur local, allumée hors du Hub.
        playerLight = new GameObject("LampeJoueur").AddComponent<Light>();
        playerLight.transform.SetParent(player.transform, false);
        playerLight.transform.localPosition = new Vector3(0f, 0.7f, 0.2f);
        playerLight.type = LightType.Point;
        playerLight.range = 6f;
        playerLight.intensity = PlayerLightIntensity;
        playerLight.color = new Color(0.95f, 0.92f, 0.85f);
        playerLight.shadows = LightShadows.None;
        playerLight.renderMode = LightRenderMode.ForcePixel;

        hud = gameObject.AddComponent<GameHud>();
        hud.Init(RestartGame, () => net.LeaveGame());
        terminal = gameObject.AddComponent<TerminalUI>();
        terminal.Init(this);
        postItUI = gameObject.AddComponent<PostItUI>();
        postItUI.Init(OnPostItWritten);
        Loc.Changed += OnLanguageChanged;
        // V0.4.7 : plus de brume autour du Roi.
        Shader.SetGlobalVectorArray("_RoiMist", new Vector4[4]);
        PasteReceiver.Ensure();
        PreloadSuperMoundArt();
        UpdateScreens();
    }

    static void ConfigureRendering()
    {
        // Réglage "Éclairage" du menu pause. À 6 (Haut), assez pour presque tous les morceaux de murs (jusqu'à 8 lampes).
        LightQuality.Apply();
        ResolutionScale.Apply();
        QualitySettings.shadows = ShadowQuality.Disable;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.black;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.skybox = null;
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f;
            // Au-delà, le brouillard du labyrinthe masque tout : inutile de le dessiner (V0.7.23 : ajusté au brouillard, UpdateAtmosphere).
            cam.farClipPlane = BaseFar;
        }
    }

    // ================= Cycle de vie =================

    public void StartAsHost()
    {
        BeginTutorialMode();
        seed = Random.Range(1, int.MaxValue);
        round = 1;
        quota = GameRules.QuotaForRound(1);
        progress = cash = 0;
        phase = Phase.Waiting;
        timeLeft = GameRules.RoundDuration;
        ClearProgress();
        picked.Clear();
        logs.Clear();
        terminalUsers.Clear();
        roundStats.Clear();
        statsRound = 1;
        noteMessages.Clear();
        notePlacedAt.Clear();
        nextNoteId = nextEntityId = nextBeaconId = nextDropId = 0;
        dropped.Clear();
        hostCurfew = false;
        ResetHubFixtures();
        valueBoost = GameRules.ValueBoost(net.Roster.Count);
        ApplyWorld();
        if (InTutorial)
        {
            StartTutorial();
            return;
        }
        PlaceUniquesWhenReady();
    }

    // Balises et Rasput au début d'une partie.
    void ResetHubFixtures()
    {
        beaconMessages.Clear();
        hubZeroMetronomePlaced = false;
        bellZones.Clear();
        tvZones.Clear();
        rabbitZones.Clear();
        wellBellZones.Clear();
        ClearNightmareKills();
        beacons.Clear();
        bellObsession = -1;
        rasputMood = Rasput.Mood.Closed;
        rasputSmileUntil = rasputCooldownUntil = 0f;
        rasputKills = 0;
        foreach (var p in rasputs) if (p != null)
        {
            p.SetState(Rasput.Mood.Closed, false, "");
            p.SetKills(0);
        }
    }

    // ================= Postures du joueur local (V0.6.13) =================

    // Protocole en main (7.10), assis à l'arrivée (note 06 du chapitre 3), bras tendu vers un glyphe neutre (9.3).
    public static bool HoldingProtocol { get; private set; }
    // V0.7.11 : document tenu (Protocole, Notice, Journaux) ; Lunettes PEACE et Sac à Os dans l'inventaire ; Mégaphone en main.
    public static DocumentKind HeldDocument { get; private set; }
    public static bool WearingGlasses { get; private set; }
    public static bool WearingBoneBag { get; private set; }
    public static bool HoldingMegaphone { get; private set; }
    public static bool SittingUp { get; private set; }
    public static bool ArmToGlyph { get; private set; }
    ProtocolView protocolView;
    bool sitPending;
    float sitUntil = -10f;

    void UpdateLocalPoses()
    {
        UpdateGlyphHold();
        // Note 06 : à l'apparition dans le Hub de départ, assis au sol 0,3 seconde, puis il se relève ; ni déplacement, ni saut,
        // ni danse, ni accroupissement, ni aboiement pendant ce temps (InputLocked).
        if (sitPending && !worldLoading && !status.Dead)
        {
            sitPending = false;
            sitUntil = Time.time + CharacterAvatar.SitHold + CharacterAvatar.StandUpDuration;
            avatar.PlaySitUp();
            // V0.7.14 : la caméra (à 7 m) se rapproche dès que le personnage commence à se lever.
            OrbitCamera.BeginJoinApproach(Time.time + CharacterAvatar.SitHold);
        }
        int slot = status.Selected;
        ItemType selected = slot >= 0 ? status[slot] : ItemType.None;
        bool free = !status.Dead && !InCannon && !CannonFlying && !Teleporting && !InKennel && !Sliding && phase != Phase.GameOver;
        HoldingProtocol = free && ProtocolBoard.IsDocument(selected);
        HeldDocument = HoldingProtocol ? ProtocolBoard.KindOf(selected) : DocumentKind.Protocole;
        avatar.SetHolding(HoldingProtocol, HeldDocument);
        WearingGlasses = !status.Dead && status.Has(ItemType.Lunettes);
        WearingBoneBag = !status.Dead && BoneBagSlot() >= 0;
        HoldingMegaphone = free && selected == ItemType.Megaphone;
        avatar.SetEquipment(WearingGlasses, WearingBoneBag, HoldingMegaphone);
        // V0.7.2 : bras tendu aussi vers un Super Monticule dont le joueur allume une trace.
        ArmToGlyph = (glyphHeld != null || ArmToSuperMound) && !status.Dead;
        avatar.SetArmRaised(ArmToGlyph);
        if (protocolView == null && Camera.main != null) protocolView = ProtocolView.Create(Camera.main);
        if (protocolView != null) protocolView.Show(HoldingProtocol && OrbitCamera.FirstPerson && !TerminalUI.IsOpen && !PostItUI.IsOpen && !GameHud.GameOverVisible, HeldDocument);

    }

    public void OnLocalEnter()
    {
        sitPending = true;
        audioMuteUntil = Time.unscaledTime + 2f;
        // V0.7.8 (chapitre 17, Note 01) : la boule d'énergie est prête (et ses matériaux chargés) avant le premier voyage :
        // plus de création au moment du départ.
        if (energyBall == null && player != null) energyBall = BuildEnergyBall(player.transform);
        presence.PlayerId = net.MyId;
        hud.Show(true);
        hud.HideGameOver();
        status.ClearInventory();
        ResetSatchel();
        GiveStartingItems();
        pendingPickups = 0;
        ResetHunger();
        ReviveLocal(SpawnPoint(), GameRules.MaxHp);
        if (InTutorial) FaceTutorialDoor();
        if (phase == Phase.GameOver) OnGameOver();
        OnRosterChanged();
        RefreshHud();
    }

    // Note 04 du chapitre 7 (V0.5) : l'hôte commence la partie avec une Balise dans la case 1.
    void GiveStartingItems()
    {
        if (net.IsHost && !InTutorial) status.Add(ItemType.Balise);
    }

    // Le Bouton Rouge du Hub de départ a été enclenché : plus personne ne peut rejoindre (chapitre 9.2, V0.6.6).
    public bool RoundStarted => phase != Phase.Waiting;

    public void ResetSession()
    {
        EndTutorial();
        if (Sliding) LeaveToboggan(false);
        worldLoading = uniquesPending = WorldStreamer.Loading = false;
        zipperEnd = -1f;
        loadingSounds = false;
        GameAudio.SetLoading(false);
        LoadingScreen.Hide();
        BloodMarks.Clear();
        bleeds.Clear();
        terminal.Close(false);
        postItUI.Close();
        hud.Show(false);
        WipedOut = quotaFailed = false;
        allDeadSince = -1f;
        GameAudio.CancelDeathSequence();
        ClearEntities();
        DestroyZones();
        waitingSpotChecks.Clear();
        waitingChoices.Clear();
        builtSeed = itemsRound = -1;
        ClearItems();
        ClearMounds();
        dugMounds.Clear();
        digEnds.Clear();
        EndLocalDig();
        ResetCannon();
        ResetJetons();
        ResetReverseTeleporters();
        ClearNotes();
        LeaveKennel(false);
        foreach (var list in kennels.Values) foreach (var k in list) if (k != null) Destroy(k.gameObject);
        kennels.Clear();
        ResetGlyphs();
        ClearSuperMounds();
        phase = Phase.Waiting;
        round = 1;
        quota = GameRules.QuotaForRound(1);
        progress = cash = 0;
        timeLeft = GameRules.RoundDuration;
        ClearProgress();
        ResetRejoinSession();
        logs.Clear();
        terminalUsers.Clear();
        roundStats.Clear();
        statsRound = 1;
        noteMessages.Clear();
        notePlacedAt.Clear();
        hostCurfew = false;
        dropped.Clear();
        Godmode = false;
        EndTeleport(false);
        ResetHubFixtures();
        status.ClearInventory();
        ResetSatchel();
        // V0.7.13 (Note 10) : de retour au lobby, plus de Lunettes PEACE, de Sac à Os, de Mégaphone ni de Collier.
        WearingGlasses = WearingBoneBag = HoldingMegaphone = false;
        if (avatar != null)
        {
            avatar.SetEquipment(false, false, false);
            avatar.SetCollar(false);
        }
        status.SetDead(false);
        status.SetHp(GameRules.MaxHp);
        status.SetSerenity(GameRules.MaxSerenity);
        ResetHunger();
        player.SpeedFactor = 1f;
        presence.Alive = true;
        spectateId = null;
        if (orbit != null) orbit.target = player.transform;
        hub.door.SetOpen(false, true);
        button.SetRaised(true, false);
        rasputKills = 0;
        foreach (var p in rasputs) if (p != null)
        {
            p.SetState(Rasput.Mood.Closed, false, "");
            p.SetKills(0);
        }
        UpdateScreens();
    }

    // Construit les zones (nouvelle graine, puis celles que l'hôte a fait générer) et répartit les objets de la manche.
    void ApplyWorld()
    {
        // Avant de poser les monticules : leur nombre dépend de la valeur du Canard Coloré, donc de la manche. Mise à jour plus tard,
        // l'hôte comptait avec la manche précédente, et un joueur arrivé en cours de partie avec la bonne.
        Items.CurrentRound = round;
        bool rebuilt = false;
        if (seed != builtSeed)
        {
            ClearEntities();
            DestroyZones();
            builtSeed = seed;
            itemsRound = -1;
            rebuilt = true;
        }
        // Nouvelle graine : écran de chargement le temps de générer les premières zones (chapitre 9.2) ; AdvanceZoneBuild s'en charge.
        if (rebuilt)
        {
            worldLoading = WorldStreamer.Loading = true;
            loadingShown = 0;
            // Tout de suite, sans attendre UpdateWorldLoading : aucune image du Hub entre les deux.
            LoadingScreen.Show(0);
        }
        if (itemsRound != round || itemsBoost != valueBoost) SpawnItems();
        else foreach (var z in zones) SpawnZoneItems(z);
        hub.door.SetOpen(phase != Phase.Waiting);
        bool animate = !rebuilt && Time.unscaledTime > audioMuteUntil;
        button.SetRaised(phase == Phase.Waiting, animate);
        UpdateDoors(animate);
        UpdateScreens();
    }

    // Objets de valeur de la manche dans chaque zone (chapitre 10 : pourcentage du quota). V0.4.6 : ils sont enfouis dans
    // des monticules de terre ; le contenu de chacun (V0.4.7 : Os 85 %, Canard 10 %, Le Réveil 5 %) est tiré d'après la
    // graine, chez tous les joueurs.
    void SpawnItems()
    {
        bool newRound = itemsRound != round;
        // Passage à la manche suivante : les objets déterrés disparaissent dans une petite animation, sans son.
        ClearItems(newRound);
        ClearMounds();
        ClearSuperMoundObjects();
        if (newRound)
        {
            dugMounds.Clear();
            digEnds.Clear();
            EndLocalDig();
            openedSupers.Clear();
            superHolders.Clear();
            superDigEnds.Clear();
            // (L'hôte vide sa liste lui-même.)
            if (!net.IsHost) picked.Clear();
        }
        itemsRound = round;
        itemsBoost = valueBoost;
        moundLoot.Clear();
        filledZones.Clear();
        foreach (var z in zones) SpawnZoneItems(z);
        // Les objets laissés à terre restent d'une manche à l'autre.
        foreach (var kv in dropped) items[kv.Key] = ItemPickup.Create(itemsRoot, kv.Key, kv.Value.type, kv.Value.pos);
    }

    // Monticules d'une zone pour la manche (chapitre 10, V0.6 : 120 + 30 x nZone - 10 x nManche % du quota), tirés d'après
    // la graine chez tous les joueurs. Identifiants : numéro de zone x 10000 + rang.
    void SpawnZoneItems(WorldBuilder.ZoneRefs zone)
    {
        if (zone.index > itemZones || !filledZones.Add(zone.index)) return;
        // V0.7.2 : les Super Monticules d'abord ; les monticules s'en tiennent à l'écart (0,4 m de leur bord au moins).
        var supers = SpawnZoneSuperMounds(zone);
        float keepOff = WorldBuilder.SuperMoundReach + 0.6f;
        var rnd = new System.Random(seed * 31 + round * 7919 + zone.index * 104729);
        var spots = zone.itemSpots.FindAll(p => !supers.Exists(q => new Vector2(q.x - p.x, q.z - p.z).magnitude < keepOff));
        for (int i = spots.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (spots[i], spots[j]) = (spots[j], spots[i]);
        }
        // V0.7.12 : les deux monticules des appartements fermés des Blockhaus d'abord, toujours présents.
        spots.InsertRange(0, zone.forcedMounds);
        int count = Mathf.Max(zone.forcedMounds.Count, Mathf.Min(GameRules.MoundsForRound(round, zone.index, valueBoost), spots.Count, MoundIdsPerZone));
        // V0.7.11 (17.5) : durant les 5 premières manches, un monticule simple de plus dans la Zone 1, avec un vieux Journal.
        ItemType journal = zone.index == 1 ? RoundJournal() : ItemType.None;
        if (journal != ItemType.None) count = Mathf.Min(count + 1, spots.Count, MoundIdsPerZone);
        for (int k = 0; k < count; k++)
        {
            int id = zone.index * MoundIdsPerZone + k;
            ItemType loot = Items.RollMound(rnd, zone.index);
            // V0.7.21 (11.3) : un monticule de cimetière (au pied d'une croix ou d'une pierre tombale) contient toujours un Os.
            if (zone.boneSpots.Contains(spots[k])) loot = ItemType.Os;
            if (journal != ItemType.None && k == count - 1) loot = journal;
            float yaw = (float)rnd.NextDouble() * 360f;
            moundLoot[id] = (loot, spots[k]);
            if (!dugMounds.Contains(id)) mounds[id] = moundPool.Count > 0 ? moundPool.Pop().Reuse(id, loot, spots[k], yaw) : Mound.Create(itemsRoot, id, loot, spots[k], yaw);
            else if (!picked.Contains(id) && loot != ItemType.Reveil) items[id] = ItemPickup.Create(itemsRoot, id, loot, spots[k]);
        }
        // V0.7.19 (11.3) : les Colliers à Laisse au cou des cibles humaines de deux cachots du Château, ramassables (de retour à
        // chaque manche, comme les monticules).
        for (int k = 0; k < zone.collarSpots.Count; k++)
        {
            int id = zone.index * MoundIdsPerZone + CollarIdOffset + k;
            if (picked.Contains(id) || items.ContainsKey(id)) continue;
            var collar = ItemPickup.Create(itemsRoot, id, ItemType.Collier, zone.collarSpots[k]);
            // V0.7.20 (Note 02) : inscrit parmi les objets à terre, sans quoi l'hôte refusait de le donner (objet O16 ramassable).
            items[id] = collar;
            // Il ne flotte pas : il entoure le cou.
            foreach (var bob in collar.GetComponentsInChildren<Bobbing>()) Destroy(bob);
        }
    }

    const int CollarIdOffset = 9900;

    const int MoundIdsPerZone = 10000;

    void ClearItems(bool vanishDug = false)
    {
        foreach (var kv in items)
            if (kv.Value == null) continue;
            else if (vanishDug && kv.Key < DropIdBase) Fx.Vanish(kv.Value.gameObject);
            else Destroy(kv.Value.gameObject);
        items.Clear();
    }

    readonly Stack<Mound> moundPool = new Stack<Mound>();

    void ClearMounds()
    {
        foreach (var m in mounds.Values)
            if (m != null)
            {
                m.Recycle();
                moundPool.Push(m);
            }
        mounds.Clear();
    }

    // ================= Monticules =================

    // Le joueur local creuse : il court d'abord jusqu'à 0,4 m du monticule (s'il en est plus loin), puis creuse
    // 1,2 seconde sans bouger, sauter ni interagir ; il aboie en commençant.
    public void RequestDig(Mound mound)
    {
        if (localDig >= 0 || status.Dead || mound.Digging) return;
        localDig = mound.Id;
        Vector3 away = player.transform.position - mound.transform.position;
        away.y = 0f;
        if (away.magnitude > GameRules.DigApproach + 0.05f)
        {
            Vector3 spot = mound.transform.position + away.normalized * GameRules.DigApproach;
            spot.y = player.transform.position.y;
            player.WalkTarget = spot;
            // Bloqué en chemin (mur, autre joueur) : il creuse quand même, là où il est.
            localDigEnd = Time.time + 0.5f + away.magnitude / GameRules.BaseSpeed;
            digApproaching = true;
            return;
        }
        StartLocalDig(mound);
    }

    bool digApproaching;

    void UpdateDigApproach()
    {
        if (!mounds.TryGetValue(localDig, out var mound) || mound == null || mound.Digging) { EndLocalDig(); return; }
        Vector3 to = player.WalkTarget.HasValue ? player.WalkTarget.Value - player.transform.position : Vector3.zero;
        to.y = 0f;
        if (to.magnitude > 0.05f && Time.time < localDigEnd) return;
        player.WalkTarget = null;
        digApproaching = false;
        StartLocalDig(mound);
    }

    void StartLocalDig(Mound mound)
    {
        localDigEnd = Time.time + GameRules.DigDuration;
        player.Digging = true;
        Bark();
        mound.StartDigging();
        net.ToHost("MD|" + mound.Id);
    }

    void EndLocalDig()
    {
        localDig = -1;
        digApproaching = false;
        if (player == null) return;
        player.Digging = false;
        player.WalkTarget = null;
    }

    void UpdateDigs()
    {
        if (localDig >= 0 && status.Dead) EndLocalDig();
        else if (digApproaching) UpdateDigApproach();
        else if (localDig >= 0 && Time.time >= localDigEnd) EndLocalDig();
        if (!net.IsHost || digEnds.Count == 0) return;
        var done = new List<int>();
        foreach (var kv in digEnds) if (Time.time >= kv.Value) done.Add(kv.Key);
        foreach (int id in done)
        {
            digEnds.Remove(id);
            net.ToAll("MO|" + round + "|" + id);
        }
    }

    // Monticule creusé : il disparaît (dernière gerbe de terre si 'animate') et libère son objet, à ramasser ; ou bien
    // Le Réveil en sort (créé par l'hôte).
    void OpenMound(int id, bool animate)
    {
        if (!dugMounds.Add(id)) return;
        if (mounds.TryGetValue(id, out var m) && m != null)
        {
            if (animate) m.Open();
            else Destroy(m.gameObject);
        }
        mounds.Remove(id);
        if (!moundLoot.TryGetValue(id, out var loot)) return;
        if (loot.type == ItemType.Reveil)
        {
            if (net.IsHost && animate) SpawnReveil(loot.pos);
            return;
        }
        if (!picked.Contains(id) && !items.ContainsKey(id)) items[id] = ItemPickup.Create(itemsRoot, id, loot.type, loot.pos);
    }

    void RemoveItem(int id)
    {
        dropped.Remove(id);
        if (items.TryGetValue(id, out var it))
        {
            if (it != null) Destroy(it.gameObject);
            items.Remove(id);
        }
    }

    void ClearNotes()
    {
        foreach (var n in notes.Values) if (n != null) Destroy(n.gameObject);
        notes.Clear();
    }

    // ================= Mise à jour =================

    void Update()
    {
        bool inGame = net.InGame;
        SittingUp = inGame && Time.time < sitUntil;
        // FX8 : bandes noires seulement pendant le Game Over (fondu au noir et écran GAME OVER), pas pendant l'explosion du quota.
        PostFx.GameOverCinematic = inGame && WipedOut;
        PlayerController.InputLocked = SittingUp || !inGame || TerminalUI.IsOpen || PostItUI.IsOpen || ControlsUI.IsOpen || phase == Phase.GameOver || Teleporting || localDig >= 0 || CannonFlying || InKennel || Eating || superDigUntil >= 0f || Sliding || worldLoading;
        OrbitCamera.CursorLockBlocked = TerminalUI.IsOpen || PostItUI.IsOpen || GameHud.GameOverVisible;

        if (phase == Phase.Running && !WipedOut && !timerPaused)
        {
            timeLeft = Mathf.Max(0f, timeLeft - Time.deltaTime);
            if (net.IsHost && inGame && timeLeft <= 0f) EndRound();
        }
        if (net.IsHost && inGame) UpdateHostRasput();
        if (net.IsHost && inGame)
        {
            syncTimer += Time.unscaledDeltaTime;
            if (syncTimer >= 1f) BroadcastState();
            UpdateHostCurfew();
            UpdateHostWipeOut();
            if (!InTutorial) UpdateHostZones();
            UpdateHostBridges();
            UpdateHostGlyphs();
            SimulateEntities();
        }
        if (inGame) OpenReadyDoors();

        UpdateEntities();
        UpdateAtmosphere();
        UpdateGameSounds(inGame);
        if (!inGame)
        {
            OrbitCamera.Dread = 0f;
            FilmGrain.Obsessed = false;
            HoldingProtocol = ArmToGlyph = false;
            if (protocolView != null) protocolView.Show(false);
            // V0.7.24 (Note 04) : de retour au lobby (partie quittée, expulsion, mort), plus aucun effet des Lunettes PEACE : UpdatePeace
            // ne tourne qu'en partie, et le voile rose et les arcs-en-ciel restaient figés à l'écran.
            ClearPeace();
            return;
        }
        UpdateRejoin();
        UpdateLocalPoses();

        presence.Alive = !status.Dead;
        presence.Sneaking = player.Sneaking;

        // Régénération dans le Hub.
        bool inHub = WorldBuilder.IsInHub(player.transform.position);
        if (!status.Dead && status.Hp < GameRules.MaxHp && inHub)
        {
            regenAcc += GameRules.HubRegenPerSecond * Time.deltaTime;
            int add = Mathf.FloorToInt(regenAcc);
            if (add > 0)
            {
                regenAcc -= add;
                status.SetHp(status.Hp + add);
            }
        }
        else regenAcc = 0f;
        // Pendant le Couvre Feu, seulement dans un Hub : +10 par seconde ; sinon, +2 par seconde partout.
        float serenityRate = CurfewActive ? (inHub ? GameRules.CurfewRegenPerSecond : 0f)
                           : GameRules.CalmSerenityRegenPerSecond;
        // Proie d'un Cauchemar : aucune régénération, nulle part.
        if (!status.Dead && status.Serenity < GameRules.MaxSerenity && serenityRate > 0f && !IsPrey)
        {
            serenityRegenAcc += serenityRate * Time.deltaTime;
            int add = Mathf.FloorToInt(serenityRegenAcc);
            if (add > 0)
            {
                serenityRegenAcc -= add;
                status.SetSerenity(status.Serenity + add);
            }
        }
        else serenityRegenAcc = 0f;

        // Dans sa niche, on peut encore aboyer (ordre "Aboie !").
        if ((!PlayerController.InputLocked || InKennel) && !status.Dead && Controls.Down(GameAction.Bark)) TryBark();
        UpdateDigs();
        UpdateKennel();
        UpdateCannon();
        UpdateJetons();
        UpdateToboggans();
        UpdateTeleport();
        UpdateReverseTeleporters();
        player.Dancing = channelPad != null || reverseOn != 0;

        UpdateObjects();
        UpdatePerfume();
        UpdateRavineFall();
        UpdateNewItems();
        UpdateCloches();
        UpdateRoi();
        UpdateCurfewDrain();
        UpdateDarkTowerDrain();
        UpdatePreyDrain();
        UpdateDespair();
        UpdateGlyphOrders();
        AdvanceZoneBuild();
        UpdateWorldLoading();
        UpdateZoneVisibility();
        UpdateSuperMounds();
        UpdateDisco();
        UpdateHunger();
        UpdateAmbienceCues();
        UpdateControlScreen();
        UpdateV732();
        UpdateWatching();
        UpdateDread();
        UpdateV083();
        UpdateCorpseDrag();
        UpdateBlood();
        UpdateRoundSpawnSound();
        UpdateSpectate();

        screenTimer -= Time.unscaledDeltaTime;
        if (screenTimer <= 0f)
        {
            screenTimer = 0.2f;
            UpdateScreens();
            UpdateKennels();
        }

        var target = player.GetComponent<PlayerInteractor>().Current;
        string prompt = target != null ? target.Prompt : "";
        if (CanSkipTeleport) hud.SetPrompt("[" + Controls.Label(GameAction.Jump) + "] " + Loc.T("Passer"));
        else hud.SetPrompt(string.IsNullOrEmpty(prompt) ? "" : target.InfoOnly ? prompt : "[" + Controls.Label(GameAction.Interact) + "] " + prompt);
        // En dernier : la fin du Tutoriel quitte la partie.
        UpdateTutorial();
    }

    float farFogAmount;
    float outdoorBlend;
    const float OutdoorAmbientGain = 5f, OutdoorFogScale = 0.45f;
    // V0.7.23 (Note 08) : distance de vue (45 m, jusqu'à 80 m) ; brouillard (exponentiel au carré) à 99,5 % au bout de la vue.
    // V0.8.8 (performances) : jusqu'à 50 m seulement (d'abord 60 m ; ravins, cours du Château) : au-delà, la caméra dessinait 2 à 3 fois plus d'objets
    // pour presque rien de visible ; le brouillard s'épaissit juste assez pour rester opaque au bout de la vue.
    const float BaseFar = 45f, MaxFar = 50f, FogOpaque = 2.3f;

    bool IsOutdoors(Vector3 p)
    {
        int zone = WorldBuilder.ZoneAt(p);
        if (zone < 1 || zone > zones.Count || zones[zone - 1] == null) return false;
        var f = zones[zone - 1].outdoors;
        return f != null && f(p);
    }
    static readonly Color PeaceAmbient = new Color(0.32f, 0.2f, 0.26f);

    // V0.7.15 (14) : environnement (Échiquier, Château ou Blockhaus) où se trouve le point, pour la musique d'ambiance.
    TerrainKind EnvironmentAt(Vector3 p)
    {
        int zone = WorldBuilder.ZoneAt(p);
        if (zone < 1 || zone > zones.Count || zones[zone - 1] == null || zones[zone - 1].maze == null) return TerrainKind.Echiquier;
        var m = zones[zone - 1].maze;
        return m.CellAt(p, out int i, out int j) ? m.TerrainAt(i, j) : TerrainKind.Echiquier;
    }

    void UpdateAtmosphere()
    {
        Camera cam = Camera.main;
        // V0.8 (17.3) : le Hub 0 a l'ambiance d'un Hub (pas de brouillard du labyrinthe), un peu plus sombre.
        bool hubZero = cam != null && WorldBuilder.InHubZero(cam.transform.position);
        bool inHub = cam == null || hubZero || WorldBuilder.IsInHub(cam.transform.position);
        float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
        // Hors du Hub, selon la luminosité (base +50 %, courbe lissée de très sombre à très lumineux).
        Brightness.Tick(Time.unscaledDeltaTime);
        float bright = Brightness.Factor;
        // V0.7.11 (7.15) : avec les Lunettes PEACE, la vision tire sur le rose et la luminosité est légèrement augmentée (Couvre Feu
        // compris).
        // V0.7.13 : dehors (cours du Château, ravin du Blockhaus), l'ambiance est plus lumineuse et le brouillard plus léger : on
        // distingue les remparts, les fenêtres d'en face.
        bool outside = !inHub && player != null && IsOutdoors(player.transform.position);
        outdoorBlend = Mathf.MoveTowards(outdoorBlend, outside ? 1f : 0f, Time.deltaTime * 1.5f);
        Color baseAmbient = MazeAmbient * Mathf.Lerp(1f, OutdoorAmbientGain, outdoorBlend);
        Color mazeAmbient = WearingGlasses ? Color.Lerp(baseAmbient * bright, PeaceAmbient, 0.6f) : baseAmbient * bright;
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, inHub ? (hubZero ? HubAmbient * HubZeroAmbient : HubAmbient) : mazeAmbient, k);
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, inHub ? HubFog : MazeFog * Mathf.Lerp(1f, OutdoorFogScale, outdoorBlend) / bright, k);
        // V0.7.23 (Note 08) : le brouillard doit être opaque au bout de la vue. Dehors (ravins, cours) ou avec une forte luminosité, il
        // laissait voir jusqu'à un quart des murs lumineux à 45 m : la vue s'arrêtait net sur une ligne droite. La caméra voit plus loin
        // quand le brouillard est léger (jusqu'à MaxFar), et au-delà le brouillard s'épaissit juste assez.
        if (cam != null)
        {
            float far = inHub ? BaseFar : Mathf.Clamp(FogOpaque / Mathf.Max(0.0001f, RenderSettings.fogDensity), BaseFar, MaxFar);
            cam.farClipPlane = far;
            if (!inHub) RenderSettings.fogDensity = Mathf.Max(RenderSettings.fogDensity, FogOpaque / far);
        }
        // Pendant la mort, la lampe éclaire encore le corps puis faiblit, jusqu'au noir.
        bool dying = status.Dead && OrbitCamera.DeathView >= 0f;
        playerLight.enabled = net.InGame && (!status.Dead || dying) && !WorldBuilder.IsInHub(player.transform.position) && !WorldBuilder.InHubZero(player.transform.position);
        float lamp = PlayerLightIntensity * bright * (WearingGlasses ? 1.35f : 1f);
        playerLight.intensity = dying ? lamp * (1f - Mathf.Clamp01(OrbitCamera.DeathView / OrbitCamera.DeathViewDuration)) : lamp;
        ChalkLight.SetPlayer(playerLight);

        farFogAmount = Mathf.Lerp(farFogAmount, inHub ? 0f : 1f, k);
        RenderSettings.fogColor = FarFog * farFogAmount;

        // Couvre Feu (chapitre 10.1, V0.6.8) : les néons s'éteignent et la musique du labyrinthe se coupe ; tout revient à la manche suivante.
        bool curfew = net.InGame && CurfewActive;
        FlickerLight.CurfewWarning = net.InGame && phase == Phase.Running && timeLeft > GameRules.CurfewStart && timeLeft <= GameRules.CurfewStart + GameRules.CurfewWarning;
        WorldStreamer.SetPower(Mathf.MoveTowards(FlickerLight.Power, curfew ? 0f : 1f, Time.deltaTime / (curfew ? GameRules.CurfewPowerOff : GameRules.CurfewPowerOn)));
        GameAudio.CurfewLevel = curfew ? 1f : 0f;
        if (player != null) GameAudio.Environment = EnvironmentAt(player.transform.position);
        // V0.7.16 (Note 01) : plus de musique dans un ravin (Blockhaus et douve du Château).
        // V0.7.21 (11.3) : ni dans le dernier étage plongé dans le noir d'une Tour ou d'un Donjon.
        GameAudio.InRavine = player != null && (IsOutdoors(player.transform.position) || DarkTowerRoom.Contains(player.transform.position));
    }

    // Sons liés à l'état de la partie, détectés chez tous les clients (hôte compris) par changement d'état :
    // quota validé, game over, générateur qui s'éteint (Couvre Feu), tic-tac de la dernière minute.
    int soundRound = 1, lastTickSecond = -1;
    float audioMuteUntil;
    bool soundCurfew;

    void UpdateGameSounds(bool inGame)
    {
        // Pas de fanfare ni de buzzer en rejoignant une partie déjà commencée : on se cale sur l'état reçu.
        bool mute = !inGame || Time.unscaledTime < audioMuteUntil;
        bool curfew = CurfewActive;
        if (!mute)
        {
            // V0.8.4 : le son du Bouton Rouge (BoutonRouge) est joué à chaque appui (message BS), plus au lancement de la partie.
            if (phase == Phase.Running && round > soundRound) GameAudio.Play2D("fanfare", 0.8f);
            // V0.9.2 (14, Generateur_OFF) : entendu de tous les joueurs, dans un Hub ou non.
            if (curfew && !soundCurfew) GameAudio.Play2D("generator_off", 1f);
        }
        soundRound = round;
        soundCurfew = curfew;

        int second = Mathf.CeilToInt(timeLeft);
        if (!mute && phase == Phase.Running && second <= 60 && second > 0 && second != lastTickSecond)
        {
            bool last = second <= 10;
            GameAudio.Play3D(last ? "tock" : "tick", NearestHub(player.transform.position).timerText.transform.position, last ? 1f : 0.6f, 30f, 0f, second % 2 == 0 ? 1f : 0.85f);
        }
        lastTickSecond = second;
    }

    // ---------- Le Roi : flash, lumières affolées (GameSession.Objects.cs), chaîne ----------

    int chainedBy = -1, chainPresses, chainPressesNeeded = GameRules.RoiBreakPresses;
    float chainedAt;

    void UpdateRoi()
    {
        UpdateRoiEffects();
        Vector3 me = player.transform.position;

        // Enchaîné : immobilisé (la caméra reste libre) et traîné vers le Roi ; 3 appuis sur Espace rompent la chaîne (2 pour
        // les chaînes relancées au cours de la même agression, V0.6.12),
        // et une barre d'espace s'agite à l'écran.
        hud.SetChainPrompt(chainedBy >= 0);
        if (chainedBy < 0) return;
        bool held = entities.TryGetValue(chainedBy, out var holder) && holder is Roi chainer
            && chainer.Current == Roi.State.Pull && chainer.TargetId == net.MyId;
        // (L'état du Roi arrive un peu après le message de la chaîne.)
        if (status.Dead || holder == null || !held && Time.time - chainedAt > 0.6f)
        {
            ReleaseChain();
            return;
        }
        player.Immobilize(0.2f);
        Vector3 to = holder.transform.position - me;
        to.y = 0f;
        player.Pull = to.magnitude > 0.4f ? to.normalized * GameRules.BaseSpeed * GameRules.RoiPullMultiplier : Vector3.zero;
        if (!PlayerController.InputLocked && Controls.Down(GameAction.Jump) && ++chainPresses >= chainPressesNeeded)
        {
            net.ToHost("RB|" + chainedBy);
            ReleaseChain();
        }
    }

    void ReleaseChain()
    {
        chainedBy = -1;
        chainPresses = 0;
        player.Pull = null;
        player.ReleaseImmobilize();
    }

    // Couvre Feu (V0.6.8) : dans le labyrinthe, hors des Hubs, -1 de sérénité par seconde.
    void UpdateCurfewDrain()
    {
        Vector3 p = player.transform.position;
        // V0.7.11 (7.16) : au-delà de 5 Os dans le Sac à Os, -4 % de vitesse par Os (40 % au plus).
        player.SpeedFactor = FallSpeedFactor() * (1f - Items.BoneBagSlow(BagBones));
        bool draining = !status.Dead && !Teleporting && !CannonFlying && !Sliding && !InKennel && CurfewActive && zones.Count > 0
            && WorldBuilder.ZoneAt(p) > 0 && !WorldBuilder.IsInHub(p);
        if (!draining || Godmode)
        {
            curfewDrain = 0f;
            return;
        }
        // curfewDrain : points de sérénité perdus pas encore retirés (fraction).
        curfewDrain += GameRules.CurfewLossPerSecond * Time.deltaTime;
        int loss = Mathf.FloorToInt(curfewDrain);
        if (loss <= 0) return;
        curfewDrain -= loss;
        status.SetSerenity(status.Serenity - loss);
    }

    // V0.7.21 (11.3) : dans le dernier étage plongé dans le noir d'une Tour ou d'un Donjon, -1 de sérénité par seconde et la caméra
    // tremble légèrement.
    float darkTowerDrain;

    void UpdateDarkTowerDrain()
    {
        bool inside = player != null && !status.Dead && !Teleporting && !CannonFlying && !Sliding && DarkTowerRoom.Contains(player.transform.position);
        if (!inside) { darkTowerDrain = 0f; return; }
        OrbitCamera.Shake(GameRules.DarkTowerShake);
        if (Godmode) return;
        darkTowerDrain += GameRules.DarkTowerLossPerSecond * Time.deltaTime;
        int loss = Mathf.FloorToInt(darkTowerDrain);
        if (loss <= 0) return;
        darkTowerDrain -= loss;
        status.SetSerenity(status.Serenity - loss);
    }

    // Le personnage local est la proie d'un Cauchemar. Calculé chez chaque joueur d'après l'état déjà reçu des entités (aucun
    // message réseau en plus). Une entité cachée ou en veille ne compte pas : son dernier état connu n'est plus à jour.
    bool IsPrey
    {
        get
        {
            if (phase != Phase.Running || InTutorial || status.Dead || Teleporting || CannonFlying || InCannon || Sliding || InKennel || Godmode) return false;
            foreach (var e in entities.Values)
                if (e != null && e.isActiveAndEnabled && e.Hunts(net.MyId) && !InStandby(e)) return true;
            return false;
        }
    }

    float preyDrain;

    void UpdatePreyDrain()
    {
        if (!IsPrey) { preyDrain = 0f; return; }
        preyDrain += Time.deltaTime;
        int loss = Mathf.FloorToInt(preyDrain / GameRules.PreySerenityInterval);
        if (loss <= 0) return;
        preyDrain -= loss * GameRules.PreySerenityInterval;
        status.SetSerenity(status.Serenity - loss);
    }

    // Note 02 du chapitre 3.4 (V0.4.10) : à 0 de sérénité, le personnage ne meurt plus d'un coup ; il perd 15 PV par
    // seconde, d'un bloc (non lissé), avec l'animation de dégâts, jusqu'à ce qu'il regagne de la sérénité.
    float despairTimer;
    // Cause de mort à 0 de sérénité (message DE), avec sa propre phrase dans le journal.
    const string DespairCause = "désespoir";

    void UpdateDespair()
    {
        if (status.Dead || status.Serenity > 0 || Teleporting || CannonFlying || Sliding || InKennel)
        {
            despairTimer = 0f;
            return;
        }
        despairTimer += Time.deltaTime;
        if (despairTimer < 1f) return;
        despairTimer -= 1f;
        DamageLocal(GameRules.DespairDamagePerSecond, DespairCause, null, false, true);
    }

    // Un joueur mort voit la caméra d'un autre joueur (clic pour changer).
    void UpdateSpectate()
    {
        if (deathFxAt >= 0f && status.Dead && Time.time >= deathFxAt) PlayDeathFx(deathFxSound);
        if (!status.Dead || orbit == null)
        {
            OrbitCamera.DeathView = -1f;
            hud.SetSpectate("");
            return;
        }
        // Quota non atteint : la caméra reste sur le personnage qu'elle suivait, qui vient d'exploser.
        if (phase == Phase.GameOver)
        {
            OrbitCamera.DeathView = -1f;
            hud.SetSpectate("");
            return;
        }
        // D'abord, la caméra s'élève lentement au-dessus de son propre corps.
        float sinceDeath = Time.time - deathAt;
        if (sinceDeath < OrbitCamera.DeathViewDuration && phase != Phase.GameOver)
        {
            orbit.target = player.transform;
            // Avant (Rasput), la caméra garde sa place habituelle.
            OrbitCamera.DeathView = sinceDeath >= 0f ? sinceDeath : -1f;
            hud.SetSpectate("");
            return;
        }
        OrbitCamera.DeathView = -1f;
        var alive = new List<RemotePlayer>();
        foreach (var rp in net.Remotes.Values) if (rp != null && !rp.Dead) alive.Add(rp);
        RemotePlayer current = alive.Find(r => r.PlayerId == spectateId);
        if (current == null || (Input.GetMouseButtonDown(0) && OrbitCamera.Looking && Time.frameCount != OrbitCamera.LockFrame))
        {
            int idx = current == null ? 0 : (alive.IndexOf(current) + 1) % alive.Count;
            current = alive.Count > 0 ? alive[idx] : null;
            spectateId = current != null ? current.PlayerId : null;
        }
        orbit.target = current != null ? SpectateTarget(current) : player.transform;
        string end = phase == Phase.GameOver ? "" : "\n" + Loc.T("Un autre joueur peut vous réanimer depuis votre Chenil, dans le Hub.");
        hud.SetSpectate(current != null
            ? Loc.F("Vous êtes mort. Vous regardez {0} (clic : changer de joueur).", current.PlayerName) + end
            : Loc.T("Vous êtes mort.") + end);
    }

    // Le joueur regardé se téléporte : la caméra ne suit pas la boule d'énergie à travers le labyrinthe (traverser des
    // zones à 70 m/s fait capturer reflets, afficher zones et allumer lampes sans arrêt, et l'hôte relaie tout : chacun
    // en pâtirait). Elle reste au point de départ, puis passe au point d'arrivée après un fondu au noir.
    Transform spectateHold;
    string spectateHoldId;

    Transform SpectateTarget(RemotePlayer rp)
    {
        if (rp.Teleporting)
        {
            if (spectateHoldId != rp.PlayerId)
            {
                if (spectateHold == null) spectateHold = new GameObject("PointDeVueSpectateur").transform;
                spectateHold.position = rp.TeleportFrom;
                spectateHoldId = rp.PlayerId;
            }
            return spectateHold;
        }
        if (spectateHoldId == rp.PlayerId) hud.FadeFromBlack();
        spectateHoldId = null;
        return rp.transform;
    }

    // Nouvelle langue : HUD et écrans du chapiteau retraduits tout de suite.
    void OnLanguageChanged()
    {
        if (hud != null && status != null) RefreshHud();
        if (hub != null && skipButtons.Count > 0) UpdateScreens();
    }

    // Écrans de tous les Hubs (V0.6 : l'Écran des Logs n'existe que dans le Hub 1).
    void UpdateScreens()
    {
        int seconds = Mathf.CeilToInt(timeLeft);
        string time = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        string quotaLine = Loc.F("Quota : {0} / {1}", progress, quota), cashLine = Loc.F("Gamelle : {0}", Items.Price(cash));
        string board = RoundBoardText();
        // V0.7.35 : texte des Logs recomposé seulement quand les logs ou la langue changent (avant : 5 fois par seconde).
        int lastLogs = logs.Count;
        string lastLine = lastLogs > 0 ? logs[lastLogs - 1] : null;
        if (logsText == null || lastLogs != logsTextCount || !ReferenceEquals(lastLine, logsTextLast) || Loc.Current != logsTextLang)
        {
            logsText = string.Join("\n", logs.ConvertAll(Loc.Line));
            logsTextCount = lastLogs; logsTextLast = lastLine; logsTextLang = Loc.Current;
        }
        // V0.7 : les gamelles physiques des Hubs se remplissent selon la gamelle commune.
        HubBowl.Amount = cash;
        foreach (var h in hubs)
        {
            if (h.timerText != null) h.timerText.text = time;
            h.quotaText.text = quotaLine;
            h.cashText.text = cashLine;
            if (h.roundBoardText != null) h.roundBoardText.text = board;
            if (h.logText != null) h.logText.text = logsText;
        }
        foreach (var z in zones)
        {
            var h0 = z.hubZero;
            if (h0 == null || h0.root == null) continue;
            h0.timerText.text = time;
            h0.quotaText.text = quotaLine;
            if (h0.cashText != null) h0.cashText.text = cashLine;
            // V0.8.2 (17.3) : l'Écran des manches du Hub 0 affiche l'Expérience 114.
            if (h0.roundBoardText != null) h0.roundBoardText.text = HubZero.BoardText(experienceSubjects > 0 ? experienceSubjects : net.Roster.Count);
        }
        foreach (var b in skipButtons) if (b != null && b.gameObject.activeSelf != CanSkipRound) b.gameObject.SetActive(CanSkipRound);
    }

    // Classement des joueurs connectés : croquettes gagnées depuis le début de la partie, puis morts.
    string RoundBoardText()
    {
        var rows = new List<(string name, int golds, int deaths)>();
        foreach (var kv in net.Roster)
        {
            roundStats.TryGetValue(kv.Key, out var s);
            rows.Add((kv.Value.name, s?.golds ?? 0, s?.deaths ?? 0));
        }
        rows.Sort((a, b) => a.golds != b.golds ? b.golds.CompareTo(a.golds) : a.deaths.CompareTo(b.deaths));
        var sb = new StringBuilder("<size=110>" + Loc.F("Manche {0}", statsRound) + "</size>\n");
        for (int i = 0; i < rows.Count; i++)
            sb.Append('\n').Append(i + 1).Append(". ").Append(rows[i].name).Append(" : ")
              .Append(Items.Price(rows[i].golds)).Append(" · ").Append(Loc.N(rows[i].deaths, "{0} mort|{0} morts", rows[i].deaths));
        return sb.ToString();
    }

    RoundStats StatsOf(string id)
    {
        if (!roundStats.TryGetValue(id, out var s)) roundStats[id] = s = new RoundStats();
        return s;
    }

    string StatsMsg()
    {
        var sb = new StringBuilder("SC|" + statsRound + "|");
        bool first = true;
        foreach (var kv in roundStats)
        {
            if (!first) sb.Append(';');
            first = false;
            sb.Append(kv.Key).Append(',').Append(kv.Value.golds).Append(',').Append(kv.Value.deaths);
        }
        return sb.ToString();
    }

    // Les croquettes et les morts se cumulent sur toute la partie : elles ne repartent de zéro qu'à une nouvelle partie
    // ('clear'), pas à chaque nouvelle manche.
    void ResetRoundStats(int newRound, bool clear)
    {
        if (clear) roundStats.Clear();
        statsRound = newRound;
        net.ToAll(StatsMsg());
    }

    void RefreshHud()
    {
        hud.SetHealth(status.Hp, status.Dead);
        hud.SetHunger(status.Hunger, status.Dead);
        hud.SetSerenity(status.Serenity, status.Dead);
        hud.SetInventory(status);
    }

    // ================= Chenils =================

    public void OnRosterChanged()
    {
        RefreshGlyphPaws();
        RefreshSuperMoundPaws();
        var present = new HashSet<string>(net.Roster.Keys);
        var toRemove = new List<string>();
        foreach (var id in kennels.Keys) if (!present.Contains(id)) toRemove.Add(id);
        foreach (var id in toRemove)
        {
            foreach (var k in kennels[id]) if (k != null) Destroy(k.gameObject);
            kennels.Remove(id);
        }
        if (!net.InGame && !net.IsHost) return;
        foreach (var kv in net.Roster)
        {
            if (!kennels.TryGetValue(kv.Key, out var list)) kennels[kv.Key] = list = new List<Kennel>();
            // Un Chenil par joueur dans chaque Hub.
            while (list.Count < hubs.Count)
            {
                var h = hubs[list.Count];
                int slot = Mathf.Clamp(kv.Value.slot, 0, h.kennelPositions.Length - 1);
                list.Add(Kennel.Create(worldRoot, h.kennelPositions[slot], h.kennelRotations[slot], kv.Key, h.index));
            }
        }
        UpdateKennels();
    }

    void UpdateKennels()
    {
        foreach (var kv in kennels)
            foreach (var kennel in kv.Value)
                UpdateKennelSign(kv.Key, kennel);
    }

    // Panneau du Chenil : pseudo, PV, distance (depuis ce Chenil) et état du joueur.
    void UpdateKennelSign(string id, Kennel kennel)
    {
        if (kennel == null || !net.Roster.TryGetValue(id, out var info)) return;
        Vector3 pos;
        int hp;
        bool dead;
        if (id == net.MyId)
        {
            pos = player.transform.position; hp = status.Hp; dead = status.Dead;
        }
        else if (net.Remotes.TryGetValue(id, out var rp) && rp != null)
        {
            pos = rp.transform.position; hp = rp.Dead ? 0 : rp.Hp; dead = rp.Dead;
        }
        else return;
        Vector3 d = pos - kennel.transform.position;
        d.y = 0f;
        kennel.SetInfo(info.name, hp, d.magnitude, dead);
        // Un joueur ne peut pas se réanimer lui-même.
        if (id == net.MyId) kennel.TargetDead = false;
    }

    Kennel KennelOf(string id, int hubIndex) =>
        kennels.TryGetValue(id, out var list) && hubIndex >= 1 && hubIndex <= list.Count ? list[hubIndex - 1] : null;

    // Devant le Chenil du joueur dans le Hub donné.
    Vector3 KennelSpawn(string id, int hubIndex)
    {
        var k = KennelOf(id, hubIndex);
        if (k != null)
        {
            Vector3 p = k.transform.position + k.transform.forward * 1.5f;
            return new Vector3(p.x, k.transform.position.y + 0.95f, p.z);
        }
        return SpawnPoint();
    }

    // ================= Joueur local =================

    // Autour du centre du Hub I (V0.7.30 : plus aucun Hub n'est fermé).
    Vector3 SpawnPoint()
    {
        if (InTutorial) return tutorial.spawn;
        Vector2 c = Random.insideUnitCircle.normalized * Random.Range(2.5f, 5f);
        return WorldBuilder.HubCenter(1) + new Vector3(c.x, 0.95f, c.y);
    }

    public void RespawnInHub()
    {
        player.Teleport(SpawnPoint(), InTutorial ? 0f : Random.Range(0f, 360f));
    }

    // GDD 3.7 (V0.9.2) : niveau visé des effets du manque de sérénité (SerenityFx) : 0 (aucun) à 1 (0 de sérénité). Aucun dans le
    // Tutoriel, mort (même en regardant un allié : 'status' reste celui du joueur local), en fin de partie, ni pendant les 10 secondes
    // qui suivent une réanimation.
    const float SerenityFxReviveCalm = 10f;
    float serenityFxCalmUntil = -100f;

    public float SerenityFxTarget =>
        InTutorial || status == null || status.Dead || phase == Phase.GameOver || Time.time < serenityFxCalmUntil
            ? 0f : 1f - Mathf.Clamp01(status.Serenity / (float)GameRules.MaxSerenity);

    // Non précisé dans le GDD : un personnage réanimé retrouve toute sa sérénité.
    void ReviveLocal(Vector3 position, int hp)
    {
        serenityFxCalmUntil = Time.time + SerenityFxReviveCalm;
        deathAt = -100f;
        deathFxAt = -1f;
        OrbitCamera.DeathView = -1f;
        KillCam.Stop();
        OrbitCamera.FallWatchEye = null;
        hud.ClearDeath();
        GameAudio.CancelDeathSequence();
        status.SetDead(false);
        status.SetHp(hp);
        status.SetSerenity(GameRules.MaxSerenity);
        // V0.7.2 (3.5) : il revient avec la faim qu'il avait en mourant, au moins 1.
        status.SetHunger(Mathf.Max(1, status.Hunger));
        presence.Alive = true;
        ResetCorpse();
        avatar.SetDead(false);
        player.SetFrozen(false);
        player.Teleport(position, Mathf.Atan2(-position.x, -position.z) * Mathf.Rad2Deg);
        spectateId = null;
        if (orbit != null) orbit.target = player.transform;
        RefreshHud();
    }

    // /timer (hôte, V0.6.13) : arrête le timer de la manche, ou le fait repartir s'il est arrêté.
    public string ToggleTimer()
    {
        if (!net.IsHost) return null;
        timerPaused = !timerPaused;
        BroadcastState();
        return Loc.T(timerPaused ? "Timer arrêté." : "Le timer reprend.");
    }

    // /open N (hôte, V0.6.13) : ouvre la porte par laquelle on entre dans la zone N et celle par laquelle on en sort.
    // V0.7.11 : entrée = porte du Hub N, sortie = porte de la Neutral Room de la zone N (vers le Hub N + 1).
    public string OpenZoneDoors(int zone)
    {
        if (!net.IsHost || zone < 1 || zone > MaxTeleportZone) return null;
        // V0.8.8 (19, Note 10) : ouvrir la zone 5 ainsi y allume aussi la Lumière Rouge, comme le Bouton Rouge du Hub V.
        if (zone >= 2 && openedHubs.Add(zone)) OnHubButtonV083(zone);
        ForceNeutralDoor(zone);
        UpdateDoors(true);
        BroadcastState();
        return Loc.F("Portes de la Zone {0} ouvertes.", zone.ToString());
    }

    void ForceNeutralDoor(int door)
    {
        for (int t = 0; t < GameRules.GlyphTypes; t++)
        {
            int id = GameRules.NeutralGlyphId(door, t);
            brokenCases.Add(id);
            activatedGlyphs.Add(id);
        }
    }

    // /godmod (hôte) : achats gratuits au Terminal, aucun dégât, aucune perte de sérénité, jamais immobilisé.
    public bool Godmode { get; private set; }

    public string SetGodmode(bool on)
    {
        if (!net.IsHost) return null;
        Godmode = on;
        if (on) player.ReleaseImmobilize();
        return Loc.T(on ? "Godmod activé : achats gratuits, invincible, sérénité intacte, jamais immobilisé." : "Godmod désactivé.");
    }

    bool Invincible => Time.time < invincibleUntil || Godmode || CannonFlying || InCannon || InKennel || Sliding;

    // Dégâts reçus par le personnage local. Le Hub est un endroit sûr (sauf face au Réveil, 'inHub') ; juste après un /tp,
    // aucun dégât. 'state' : dégâts de faim ou de sérénité à zéro (V0.9.2, 14 : son Degat_Etat, joueur concerné seulement).
    public void DamageLocal(int amount, string cause, Entity by = null, bool inHub = false, bool state = false)
    {
        // 18 : aucun dégât dans le Tutoriel.
        if (InTutorial || status.Dead || phase == Phase.GameOver || !net.InGame) return;
        if (WorldBuilder.IsInHub(player.transform.position) && !inHub || Invincible || Teleporting) return;
        status.SetHp(status.Hp - amount);
        // Tué face au visage de l'entité (KillCam) : pas de voile rouge par-dessus.
        if (status.Hp > 0 || !FilmsKill(by)) hud.FlashDamage();
        if (state) GameAudio.Play2D("degat_etat", 1f, 0.05f);
        else GameAudio.Play2D("hurt", 0.9f, 0.08f);
        // Son de l'entité qui blesse sans tuer (Pion, Araignée). GDD 12 (V0.5.2) : entendu par tous (l'hôte le relaie)
        // ou seulement par le joueur touché, selon l'entité.
        if (status.Hp > 0)
        {
            if (by != null && by.HurtSound != null)
            {
                if (by.SoundsShared) net.ToHost("HL|" + by.Id);
                else by.PlayHurtSound();
            }
            return;
        }
        // Son de mise à mort de l'entité (GDD 12), même règle.
        if (by != null)
        {
            if (by.SoundsShared) net.ToHost("KL|" + by.Id);
            else by.PlayKillSound();
        }
        // Note 03 (V0.4.3) : tué par un Cauchemar (ou par la Tête de Cloche, "horriblement"), la caméra plonge environ
        // 1,5 seconde dans ses yeux, puis le corps s'effondre.
        killerId = by != null ? by.Id : -1;
        // V0.8.4 : tué par Baba Yaga aussi, la caméra reste sur l'endroit de sa mort pendant qu'elle traîne le corps.
        if (by != null && (by.Kind == EntityKind.TeteDeCloche || by.Kind == EntityKind.BabaYaga)) OrbitCamera.DeathSpot = player.transform.position;
        // La caméra suit son visage pendant tout le face-à-face (KillCam), Baba Yaga comprise.
        if (FilmsKill(by))
        {
            float stare = by.Kind == EntityKind.TeteDeCloche ? GameRules.TeteStareDuration
                : by.Kind == EntityKind.BabaYaga ? GameRules.BabaStareDuration
                : by.Kind == EntityKind.Roi ? GameRules.RoiStareDuration
                : by.Kind == EntityKind.Tour ? GameRules.TourStareDuration : GameRules.NightmareStareDuration;
            if (by.FilmsExecution) stare += GameRules.ExecutionHold;
            KillCam.Kill(by, stare, player.transform);
            KillLocal(cause, stare);
        }
        else KillLocal(cause);
    }

    // Cauchemar ou Sanction : sa victime voit son visage de tout près.
    static bool FilmsKill(Entity e) => e != null && (e.Nightmare || e.Kind == EntityKind.TeteDeCloche || e.Kind == EntityKind.BabaYaga);

    // fxDelay : la mort est immédiate, mais le râle, l'écran rouge et l'animation du corps attendent la fin d'un face-à-face
    // (Cauchemar, Note 03 du chapitre 3.4). itemsLost : tout l'inventaire est supprimé, rien ne tombe ni n'est posé (chute dans
    // un ravin).
    void KillLocal(string cause, float fxDelay = 0f, bool itemsLost = false)
    {
        if (status.Dead || InTutorial) return;
        OrbitCamera.FallWatchEye = null;
        status.SetDead(true);
        zeroHpAt = Time.time;
        EndTeleport(false);
        channelPad = null;
        StopChannelSound();
        // V0.7 : tout tombe à terre, sauf les Balises, Téléporteurs, Canons et Post-It, détruits (Items.LeftOnDeath) ; ce
        // qui se pose est posé près du corps.
        var left = new List<ItemType>();
        var unique = new List<ItemType>();
        if (cause != null && !itemsLost)
            for (int i = 0; i < GameRules.MaxInventorySize; i++)
                if (Items.LeftOnDeath(status[i])) left.Add(status[i]);
                else if (Items.IsPlaceable(status[i])) unique.Add(status[i]);
        status.ClearInventory();
        pendingPickups = 0;
        presence.Alive = false;
        player.SetFrozen(true);
        // Capsule désactivée : les objets tombent jusqu'au sol.
        foreach (var type in left) DropNear(type, player.transform.position, type == ItemType.Cle ? 0.15f : 0.9f);
        // Les objets uniques (Télévision, Trampoline, Cloche Décorative), peluches et boules à facettes se retrouvent posés
        // près du corps.
        foreach (var type in unique) PlaceNear(type, player.transform.position);
        terminal.Close();
        postItUI.Close();
        if (fxDelay > 0f)
        {
            deathFxAt = Time.time + fxDelay;
            deathAt = deathFxAt;
            deathFxSound = cause != null;
        }
        else PlayDeathFx(cause != null);
        // V0.6.13 : l'entité qui a tué (pour le Cauchemar le plus meurtrier de chaque zone).
        if (cause != null) net.ToHost("DE|" + cause + "|" + killerId);
        // V0.8.8 (3.4, Note 09) : les autres joueurs vivants hors des Hubs entendent Chien_Mort_Lointain, venant d'ici.
        if (cause != null)
        {
            Vector3 at = player.transform.position;
            net.ToAll("DK|" + NetworkGame.F(at.x) + "|" + NetworkGame.F(at.y) + "|" + NetworkGame.F(at.z));
        }
        killerId = -1;
        RefreshHud();
    }

    int killerId = -1;

    // V0.8.8 (3.4, Note 09) : mort d'un autre joueur, entendue par les vivants hors des Hubs (Hub 0 compris), dans la direction
    // du corps. Volume minimal garanti : la source est ramenée à DistantDeathEar mètres de l'oreille, dans cette direction, et
    // le volume baisse avec la distance réelle sans descendre sous DistantDeathMinVolume.
    const float DistantDeathEar = 8f, DistantDeathFar = 150f, DistantDeathMinVolume = 0.35f;

    void PlayDistantDeath(Vector3 at)
    {
        if (!net.InGame || status.Dead || player == null) return;
        Vector3 me = player.transform.position;
        if (InAnyHub(me)) return;
        Vector3 ear = ListenerPosition;
        Vector3 d = at - ear;
        float dist = d.magnitude;
        Vector3 source = dist > DistantDeathEar ? ear + d / dist * DistantDeathEar : at;
        float volume = Mathf.Lerp(1f, DistantDeathMinVolume, Mathf.Clamp01(dist / DistantDeathFar));
        GameAudio.Play3D("chien_mort_lointain", source, volume, DistantDeathEar * 3f, 0.03f);
    }

    static bool InAnyHub(Vector3 at) => WorldBuilder.IsInHub(at) || WorldBuilder.InHubZero(at);

    float deathFxAt = -1f, zeroHpAt;
    bool deathFxSound;

    void PlayDeathFx(bool sound)
    {
        deathFxAt = -1f;
        avatar.SetDead(true);
        // Au game over, l'accord lugubre remplace les râles. Déjà lancé (long face-à-face, Rasput) : la séquence de la mort
        // l'interromprait, et il resterait muet.
        if (!sound || WipedOut) return;
        // GDD 12 (V0.4.10) : le râle (Perso_Mort) se joue 1 s après que le personnage est tombé à 0 PV (après le
        // face-à-face d'un Cauchemar, plus long, il suit aussitôt).
        float delay = Mathf.Max(0f, zeroHpAt + GameRules.DeathSoundDelay - Time.time);
        GameAudio.Play3DDelayed("death", player.transform.position, 1f, 30f, 0.06f, delay);
        // Le râle, un silence total, puis un cœur qui s'arrête ; l'écran rougit et s'assombrit, la caméra quitte le corps.
        GameAudio.PlayDeathSequence(delay);
        hud.PlayDeath();
        deathAt = Time.time;
    }

    public void UseSelectedItem()
    {
        int slot = status.Selected;
        if (slot < 0 || Eating) return;
        // V0.7.12 (Note 01) : le Sac à Os se pose au sol comme les Peluches (avec les os qu'il contient).
        if (Items.IsColoredDuck(status[slot]) || Items.IsZoneBell(status[slot]) || Items.IsBoneBag(status[slot]))
        {
            TryPlaceBeacon(slot, Beacon.KindOf(status[slot]));
            return;
        }
        switch (status[slot])
        {
            case ItemType.Balise:
                TryPlaceBeacon(slot, DeviceKind.Beacon);
                break;
            case ItemType.Teleporteur:
                TryPlaceBeacon(slot, DeviceKind.Teleporter);
                break;
            case ItemType.Canon:
                TryPlaceBeacon(slot, DeviceKind.Canon);
                break;
            case ItemType.Television:
            case ItemType.Trampoline:
            case ItemType.ClocheDecorative:
            case ItemType.Protocole:
            case ItemType.Canard:
            case ItemType.PelucheLapin:
            case ItemType.PeluchePingouin:
            case ItemType.PelucheSinge:
            case ItemType.PelucheChat:
            case ItemType.BouleDisco:
            // V0.7.12 (Note 01) : posés au sol en visant le sol ; le Métronome bat dès qu'il est posé.
            case ItemType.Metronome:
            case ItemType.SuperBalle:
            case ItemType.Notice:
            // V0.7.31 : la Notice 2 et la Clef à Molette aussi.
            case ItemType.Notice2:
            case ItemType.ClefMolette:
            // V0.8.2 (17.4, S6) : la Notice LIV aussi.
            case ItemType.NoticeLiv:
            // V0.8.3 : Notice 3 (V0.8.5 : plus de Statuette).
            case ItemType.Notice3:
            // V0.8.6 (17.4, S7) : la Lettre LIV aussi.
            case ItemType.LettreLiv:
            // V0.7.27 (17.4, S4) : la Liste des Sujets se remet au sol.
            case ItemType.ListeSujets:
            // V0.7.27 : la Cassette aussi se pose au sol en visant le sol (17.4).
            case ItemType.Cassette:
                TryPlaceBeacon(slot, Beacon.KindOf(status[slot]));
                break;
            case ItemType.PostIt:
                TryPlacePostIt(slot);
                break;
            case ItemType.Cle:
                hud.Toast(Loc.T("Visez le boîtier de verre d'un glyphe pour le briser avec la Clé."));
                break;
        }
    }

    // ================= Post-It =================

    int postItSlot = -1;
    Vector3 postItPos, postItNormal;

    // Viser un mur (assez proche) ouvre la saisie du message.
    void TryPlacePostIt(int slot)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        bool wall = Physics.Raycast(ray, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(hit.normal.y) < 0.5f
            && hit.collider.GetComponentInParent<Interactable>() == null
            && Vector3.Distance(hit.point, player.transform.position) <= GameRules.InteractRange + 1f;
        if (!wall)
        {
            hud.Toast(Loc.T("Visez un mur tout proche pour y accrocher le Post-It."));
            return;
        }
        postItSlot = slot;
        postItPos = hit.point;
        postItNormal = hit.normal;
        postItUI.Open();
    }

    void OnPostItWritten(string text)
    {
        text = SanitizeNote(text);
        if (postItSlot < 0 || status.Dead || status[postItSlot] != ItemType.PostIt || text.Length == 0) return;
        status.RemoveAt(postItSlot);
        postItSlot = -1;
        Gesture(PlayerGesture.Use);
        net.ToHost("PP|" + NetworkGame.F(postItPos.x) + "|" + NetworkGame.F(postItPos.y) + "|" + NetworkGame.F(postItPos.z)
            + "|" + NetworkGame.F(postItNormal.x) + "|" + NetworkGame.F(postItNormal.y) + "|" + NetworkGame.F(postItNormal.z) + "|" + text);
    }

    static string SanitizeNote(string text)
    {
        text = (text ?? "").Replace("|", "").Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", "").Trim();
        return text.Length > Items.PostItMaxChars ? text.Substring(0, Items.PostItMaxChars) : text;
    }

    public void RemovePostIt(int id) => net.ToHost("PD|" + id);

    // ================= Balises =================

    // Viser le sol (assez près) pose la Balise (ou le Téléporteur, le Canon).
    // Le Téléporteur et le Canon se posent hors du Hub ; les Balises et les
    // objets uniques, partout (et se ramassent de la même façon). La Balise du Hub initiale ne change pas.
    void TryPlaceBeacon(int slot, DeviceKind kind)
    {
        string what = Items.Get(status[slot]).name;
        Camera cam = Camera.main;
        if (cam == null) return;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        // La Boule de Disco se pose au sol ou au plafond (elle y pend au bout d'une chaînette).
        bool disco = Beacon.IsDiscoKind(kind);
        bool aimed = Physics.Raycast(ray, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Interactable>() == null;
        bool ceiling = disco && aimed && hit.normal.y < -0.7f && Vector3.Distance(hit.point, player.transform.position) <= GameRules.InteractRange + 4f;
        bool ground = aimed && hit.normal.y > 0.7f && Vector3.Distance(hit.point, player.transform.position) <= GameRules.InteractRange + 1.5f;
        if (!ground && !ceiling)
        {
            hud.Toast(disco ? Loc.F("Visez le sol ou le plafond, tout près de vous, pour y poser : {0}.", what)
                            : Loc.F("Visez le sol, tout près de vous, pour y poser : {0}.", what));
            return;
        }
        if (WorldBuilder.IsInHub(hit.point) && !Items.IsPlaceable(status[slot]) && kind != DeviceKind.Beacon)
        {
            hud.Toast(Loc.F("{0} : à poser hors du Hub.", what));
            return;
        }
        if (kind == DeviceKind.Canon && NearWall(hit.point, hit.collider, 1f))
        {
            hud.Toast(Loc.F("{0} : à poser à plus d'1 mètre d'un mur.", what));
            return;
        }
        status.RemoveAt(slot);
        Gesture(PlayerGesture.Place);
        // Tourné vers le joueur qui le pose (la Télévision lui présente son écran).
        Vector3 back = player.transform.position - hit.point;
        float yaw = back.sqrMagnitude > 0.01f ? Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg : 0f;
        net.ToHost("BN|" + NetworkGame.F(hit.point.x) + "|" + NetworkGame.F(hit.point.y) + "|" + NetworkGame.F(hit.point.z) + "|" + (int)kind
            + "|" + NetworkGame.F(yaw) + "|" + (ceiling ? 1 : 0));
    }

    // Un mur (ni le sol visé, ni un joueur, une entité ou un objet) à moins de 'distance' du point, à l'horizontale.
    static bool NearWall(Vector3 point, Collider ground, float distance)
    {
        foreach (float height in new[] { 0.3f, 1.2f })
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                foreach (var h in Physics.RaycastAll(point + Vector3.up * height, dir, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var c = h.collider;
                    if (c == ground || c.GetComponentInParent<Interactable>() != null || c.GetComponentInParent<PlayerController>() != null
                        || c.GetComponentInParent<RemotePlayer>() != null || c.GetComponentInParent<Entity>() != null) continue;
                    return true;
                }
            }
        return false;
    }

    public void InteractBeacon(Beacon beacon)
    {
        // V0.7.2 : plus de Chargeur, les Balises des Hubs ne s'actionnent pas.
        if (beacon.IsHub || Eating) return;
        // V0.7.31 (O20) : la Sacoche ne prend pas de place, elle en donne ; aucun message.
        if (beacon.Kind == DeviceKind.Sacoche)
        {
            TakeSatchel(beacon);
            return;
        }
        // V0.7.24 (17.4, S3) : la Cassette en main, la Télévision visée la lit au lieu d'être ramassée.
        if (beacon.Kind == DeviceKind.Television && SelectedItem == ItemType.Cassette)
        {
            UseCassette(beacon);
            return;
        }
        if (!HasFreeSlot)
        {
            hud.Toast(Loc.T("Votre inventaire est plein !"));
            return;
        }
        pendingPickups++;
        Gesture(PlayerGesture.PickUp);
        net.ToHost("BG|" + beacon.Id);
    }

    // ================= Rasput =================

    string RasputMsg(string attacked) => "JX|" + (int)rasputMood + "|" + (Time.time < rasputSmileUntil ? 1 : 0) + "|" + attacked + "|" + rasputKills;

    void SetRasput(Rasput.Mood mood, string attacked = "")
    {
        rasputMood = mood;
        net.ToAll(RasputMsg(attacked));
    }

    // Sans achat pendant 10 secondes (ou à la fin de la partie), Rasput rentre dans sa boîte.
    void UpdateHostRasput()
    {
        if (rasputMood == Rasput.Mood.Closed) return;
        if (phase != Phase.Running && !InTutorial || Time.time - rasputActiveAt > GameRules.RasputIdleClose) SetRasput(Rasput.Mood.Closed);
    }

    public void InteractRasput()
    {
        if (rasputs[0].State == Rasput.Mood.Closed)
        {
            net.ToHost("JO");
            return;
        }
        int slot = status.Selected;
        ItemType type = slot >= 0 ? status[slot] : ItemType.None;
        // 18 : le Rasput du Tutoriel n'achète que les Os (une Balise vendue ne pourrait plus tracer le chemin) et une case vide ne l'énerve pas.
        if (InTutorial && type != ItemType.Os)
        {
            if (type != ItemType.None) hud.Toast(Loc.T("Rasput n'en veut pas."));
            else GameAudio.Play2D("error", 0.35f);
            return;
        }
        if (type == ItemType.None)
        {
            net.ToHost("JE");
            return;
        }
        // V0.6.14 : les objets secrets (Carte Magnétique 1) ne se vendent pas.
        if (Items.IsSecret(type))
        {
            hud.Toast(Loc.T("Rasput n'en veut pas."));
            return;
        }
        // V0.7.11 (7.16) : le Sac à Os ne se vend pas, mais ses Os, si : il reste dans l'inventaire, vidé.
        if (Items.IsBoneBag(type))
        {
            if (Items.BonesIn(type) == 0)
            {
                hud.Toast(Loc.T("Rasput n'en veut pas."));
                return;
            }
            status.Replace(slot, Items.BoneBagOf(0));
            Gesture(PlayerGesture.Use);
            net.ToHost("JS|" + (int)type);
            GameAudio.Play2D("register", 0.8f);
            GameAudio.Play2D("sell_bell", 0.7f);
            return;
        }
        // L'objet quitte l'inventaire, l'hôte crédite quota et gamelle (V0.6.10 : lots d'arcade au prorata du quota).
        status.RemoveAt(slot);
        Gesture(PlayerGesture.Use);
        net.ToHost("JS|" + (int)type);
        GameAudio.Play2D("register", 0.8f);
        GameAudio.Play2D("sell_bell", 0.7f);
    }

    // ================= Boîtiers de verre des glyphes (V0.6.5 ; V0.7.9 : pairs ou impairs) =================

    // La Clé en main brise le boîtier et disparaît ; en godmod (hôte), un clic suffit, sans Clé.
    public void BreakGlyphCase(Glyph g)
    {
        int slot = SelectedItem == ItemType.Cle ? status.Selected : -1;
        if (slot < 0 && !Godmode) return;
        Gesture(PlayerGesture.Use);
        net.ToHost("OB|" + g.Id + "|" + slot);
    }

    // Geste du personnage local, joué tout de suite et relayé aux autres joueurs par l'hôte.
    void Gesture(PlayerGesture g)
    {
        if (avatar != null) avatar.PlayGesture(g);
        net.ToHost("GE|" + (int)g);
    }

    // ================= Entités =================

    // /spawn : fait apparaître l'entité 'id' dans la zone de l'hôte (la Zone 1 depuis un Hub). Retourne le message du Terminal.
    public string SpawnEntity(int id)
    {
        if (!net.IsHost) return Loc.T("Commande Incorrecte.");
        if (zones.Count == 0 || phase == Phase.GameOver) return Loc.T("Impossible pour le moment.");
        var rnd = new System.Random(seed + nextEntityId * 131 + Mathf.RoundToInt(Time.time * 10f));
        int zone = Mathf.Clamp(WorldBuilder.ZoneAt(player.transform.position), 1, zones.Count);
        string z = zone.ToString();
        switch (id)
        {
            case 1: return Loc.T("Les Lasers ne peuvent plus apparaître une fois le terrain généré.");
            case 2: return SpawnAt<Reine>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("La Reine rôde désormais dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 3: return SpawnAt<Tour>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("La Tour arpente désormais la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 4: return SpawnPions(zone, rnd) > 0 ? Loc.F("Des Pions s'installent dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 5: return SpawnAt<Cloche>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("La Cloche attend dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 6: return SpawnAt<Fou>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Le Fou sourit désormais dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 7: return SpawnAt<Roi>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Le Roi arpente désormais la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 8: return SpawnAt<Cavalier>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Le Cavalier galope désormais dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 9: return phase == Phase.Running ? SpawnReveilNearHost(rnd) : Loc.T("Impossible pour le moment.");
            case 10: return SpawnTete(net.MyId) ? Loc.T("La Tête de Cloche vous traque...") : Loc.T("Impossible pour le moment.");
            // V0.7.29 : Pion Dominateur (12) et Pion Nerveux (13), seuls. V0.7.30 : Pion Hypnotiseur (14) et Pion Roi des Canards (15).
            case 12: return SpawnPions(zone, rnd, Pion.Variant.Dominateur) > 0 ? Loc.F("Un Pion Dominateur s'installe dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 13: return SpawnPions(zone, rnd, Pion.Variant.Nerveux) > 0 ? Loc.F("Un Pion Nerveux s'installe dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 14: return SpawnPions(zone, rnd, Pion.Variant.Hypnotiseur) > 0 ? Loc.F("Un Pion Hypnotiseur s'installe dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 15: return SpawnPions(zone, rnd, Pion.Variant.RoiCanards) > 0 ? Loc.F("Un Pion Roi des Canards s'installe dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            // V0.7.32 : Cloches Améliorées.
            case 16: return SpawnAt<ClocheAilee>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Une Cloche Ailée survole désormais la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 17: return SpawnAt<ClocheRessort>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Une Cloche à Ressort bondit désormais dans la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 18: return SpawnAt<ClocheAlerte>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Une Cloche d'Alerte arpente désormais la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            case 19: return SpawnAt<ClocheCombat>(zone, rnd, GameRules.EntitySpawnClearance) != null ? Loc.F("Une Cloche de Combat arpente désormais la Zone {0}...", z) : Loc.T("Impossible pour le moment.");
            // V0.8.3 : Baba Yaga (Sanction de la Lumière Rouge), à 25 m de l'hôte.
            case 20: return SpawnBaba(net.MyId) ? Loc.T("Baba Yaga vous observe...") : Loc.T("Impossible pour le moment.");
            default: return Loc.F("Aucune entité n'a l'ID {0}.", id);
        }
    }

    // ================= Cauchemar le plus meurtrier (chapitre 9, V0.6.13) =================

    // Hôte : à partir de la manche 3, le Cauchemar qui a tué le plus de joueurs dans une zone à la manche précédente y apparaît
    // (à la place d'un des choix aléatoires) ; aucun mort par un Cauchemar dans cette zone : règle annulée. Le même Cauchemar
    // le plus meurtrier 3 manches de suite : seule cette entité apparaît dans la zone, jusqu'à la fin de la partie.
    const int TopKillerFromRound = 3, TopKillerLockStreak = 3;
    readonly Dictionary<int, Dictionary<EntityKind, int>> nightmareKills = new Dictionary<int, Dictionary<EntityKind, int>>();
    readonly Dictionary<int, (EntityKind kind, int streak)> topKillers = new Dictionary<int, (EntityKind, int)>();
    readonly Dictionary<int, EntityKind> lockedNightmares = new Dictionary<int, EntityKind>();

    void RecordNightmareKill(int entityId)
    {
        // Les morts de la manche 1 ne comptent pas (la règle s'applique dès la manche 3, d'après la manche 2).
        if (round < TopKillerFromRound - 1 || !entities.TryGetValue(entityId, out var e) || e == null || !e.Nightmare) return;
        int zone = Mathf.Max(1, e.Zone);
        if (!nightmareKills.TryGetValue(zone, out var kills)) nightmareKills[zone] = kills = new Dictionary<EntityKind, int>();
        kills.TryGetValue(e.Kind, out int n);
        kills[e.Kind] = n + 1;
    }

    // Fin de manche : Cauchemar le plus meurtrier de chaque zone (à égalité, celui de la manche d'avant s'il en fait partie).
    void CloseNightmareRound()
    {
        var zonesSeen = new HashSet<int>(topKillers.Keys);
        zonesSeen.UnionWith(nightmareKills.Keys);
        foreach (int zone in zonesSeen)
        {
            if (!nightmareKills.TryGetValue(zone, out var kills) || kills.Count == 0)
            {
                topKillers.Remove(zone);
                continue;
            }
            bool hadTop = topKillers.TryGetValue(zone, out var before);
            int best = 0;
            foreach (int n in kills.Values) best = Mathf.Max(best, n);
            EntityKind top = default;
            bool found = false;
            if (hadTop && kills.TryGetValue(before.kind, out int beforeKills) && beforeKills == best) { top = before.kind; found = true; }
            if (!found) foreach (var kv in kills) if (kv.Value == best) { top = kv.Key; break; }
            int streak = hadTop && before.kind == top ? before.streak + 1 : 1;
            topKillers[zone] = (top, streak);
            if (streak >= TopKillerLockStreak && !lockedNightmares.ContainsKey(zone)) lockedNightmares[zone] = top;
        }
        nightmareKills.Clear();
    }

    void ClearNightmareKills()
    {
        nightmareKills.Clear();
        topKillers.Clear();
        lockedNightmares.Clear();
    }

    // Entités de type Cauchemar (La Reine, La Tour, Le Fou, Le Roi, Le Cavalier) : l'une d'elles, au hasard. 'index' : rang du
    // Cauchemar dans la zone pour cette manche (le premier peut être le plus meurtrier de la manche précédente).
    // V0.7.11 (11.3, 11.4) : au Château et dans les Blockhaus, une entité Cauchemar de chaque côté du rempart extérieur ou du ravin.
    int spawnSide = -1;

    void SpawnNightmare(int zone, System.Random rnd, int index = 0)
    {
        spawnSide = zone >= 1 && zone <= zones.Count && zones[zone - 1].sideOf != null ? index % 2 : -1;
        try { SpawnNightmareKind(zone, rnd, index); }
        finally { spawnSide = -1; }
    }

    void SpawnNightmareKind(int zone, System.Random rnd, int index)
    {
        if (lockedNightmares.TryGetValue(zone, out var locked))
        {
            SpawnKind(locked, zone, rnd);
            return;
        }
        if (index == 0 && round >= TopKillerFromRound && topKillers.TryGetValue(zone, out var top))
        {
            SpawnKind(top.kind, zone, rnd);
            return;
        }
        switch (rnd.Next(5))
        {
            case 0: SpawnAt<Reine>(zone, rnd, GameRules.EntitySpawnClearance); break;
            case 1: SpawnAt<Tour>(zone, rnd, GameRules.EntitySpawnClearance); break;
            case 2: SpawnAt<Fou>(zone, rnd, GameRules.EntitySpawnClearance); break;
            case 3: SpawnAt<Cavalier>(zone, rnd, GameRules.EntitySpawnClearance); break;
            default: SpawnAt<Roi>(zone, rnd, GameRules.EntitySpawnClearance); break;
        }
    }

    // Entités de type Normal (un groupe de Pions, La Cloche) : l'une d'elles, au hasard.
    void SpawnNormal(int zone, System.Random rnd)
    {
        if (rnd.Next(2) == 0) SpawnPions(zone, rnd);
        else SpawnCloche(zone, rnd);
    }

    // V0.7.32 (8.5) : à partir de la zone 3, une Cloche a 10 % de chance de naître dans chacune des quatre variantes améliorées.
    void SpawnCloche(int zone, System.Random rnd)
    {
        EntityKind kind = EntityKind.Cloche;
        if (zone >= GameRules.ClocheVariantMinZone)
        {
            int k = (int)(rnd.NextDouble() / GameRules.ClocheVariantChance);
            if (k < 4) kind = (EntityKind)((int)EntityKind.ClocheAilee + k);
        }
        SpawnKind(kind, zone, rnd);
    }

    // "Faire apparaître un Pion", c'est faire apparaître un groupe de 1 à 3 Pions, côte à côte.
    // V0.7.29 (8.4) : à partir de la zone 3, chaque Pion du groupe a 10 % de chance de naître Pion Dominateur et 10 % Pion
    // Nerveux ; un seul Pion Amélioré par groupe au plus. 'forced' (commande /spawn 12 ou 13) : un seul Pion, de cette variante.
    // V0.7.30 : 10 % de plus pour le Pion Hypnotiseur et 10 % pour le Pion Roi des Canards (/spawn 14 et 15).
    int SpawnPions(int zone, System.Random rnd, Pion.Variant forced = Pion.Variant.Normal)
    {
        var first = SpawnAt<Pion>(zone, rnd, GameRules.EntitySpawnClearance);
        if (first == null) return 0;
        if (forced != Pion.Variant.Normal)
        {
            first.Breed = forced;
            return 1;
        }
        var group = new List<Pion> { first };
        MazeNav nav = zones[zone - 1].nav;
        int count = 1 + rnd.Next(3);
        for (int k = 1; k < count; k++)
        {
            Vector3 offset = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward * 1.2f;
            int node = nav.NodeAt(first.transform.position + offset);
            Vector3 pos = node >= 0 ? nav.Position(node) : first.transform.position;
            var pion = Entity.Create<Pion>(entitiesRoot, nextEntityId++, pos, (float)rnd.NextDouble() * 360f, nav);
            pion.Zone = zone;
            pion.Home = first.Home;
            entities[pion.Id] = pion;
            group.Add(pion);
        }
        if (zone >= GameRules.PionVariantMinZone)
            foreach (var pion in group)
            {
                double roll = rnd.NextDouble();
                if (roll < GameRules.PionDominateurChance) pion.Breed = Pion.Variant.Dominateur;
                else if ((roll -= GameRules.PionDominateurChance) < GameRules.PionNerveuxChance) pion.Breed = Pion.Variant.Nerveux;
                else if ((roll -= GameRules.PionNerveuxChance) < GameRules.PionHypnotiseurChance) pion.Breed = Pion.Variant.Hypnotiseur;
                else if ((roll -= GameRules.PionHypnotiseurChance) < GameRules.PionRoiCanardsChance) pion.Breed = Pion.Variant.RoiCanards;
                else continue;
                break;
            }
        return count;
    }

    // Sur la grille de navigation de la zone (1, 2, 3...), loin du Hub, des joueurs (au moins 20 m, note 01 du chapitre 8)
    // (V0.7.10 : plus de Balise Améliorée) ; sans emplacement valable, l'entité n'apparaît pas.
    T SpawnAt<T>(int zone, System.Random rnd, float playerClearance) where T : Entity
    {
        if (zone < 1 || zone > zones.Count) return null;
        MazeNav nav = zones[zone - 1].nav;
        if (!nav.Ready) nav.BuildAll();
        int node = -1;
        for (int attempt = 0; attempt < (spawnSide >= 0 ? 200 : 60) && node < 0; attempt++)
        {
            int candidate = nav.RandomNode(0, rnd, Vector3.zero, 0f);
            if (candidate < 0) continue;
            Vector3 p = nav.Position(candidate);
            bool blocked = WorldBuilder.IsInHub(p) || spawnSide >= 0 && zones[zone - 1].sideOf(p) != spawnSide;
            // V0.7.25 (chapitre 8, Note 03) : ni dans les Tours et Donjons, ni dans les appartements fermés et les cages d'escalier des
            // Blockhaus, ni sur les ponts et dans les ravins.
            if (zones[zone - 1].SpawnForbidden(p)) blocked = true;
            foreach (var pl in PlayerPresence.All)
                if (pl.Alive && Vector3.Distance(pl.Position, p) < playerClearance) blocked = true;
            if (!blocked) node = candidate;
        }
        if (node < 0) return null;
        var e = Entity.Create<T>(entitiesRoot, nextEntityId++, nav.Position(node), (float)rnd.NextDouble() * 360f, nav);
        e.Zone = zone;
        entities[e.Id] = e;
        return e;
    }

    // Clients : l'entité ne se déplace pas elle-même (l'hôte la simule), elle n'a besoin que de la grille de sa zone.
    Entity CreateEntity(EntityKind kind, int id, Vector3 pos, float yaw)
    {
        int zone = Mathf.Clamp(WorldBuilder.ZoneAt(pos), 1, Mathf.Max(1, zones.Count));
        MazeNav nav = zones.Count > 0 ? zones[zone - 1].nav : null;
        switch (kind)
        {
            case EntityKind.Tour: return Entity.Create<Tour>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Pion: return Entity.Create<Pion>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Cloche: return Entity.Create<Cloche>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.ClocheAilee: return Entity.Create<ClocheAilee>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.ClocheRessort: return Entity.Create<ClocheRessort>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.ClocheAlerte: return Entity.Create<ClocheAlerte>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.ClocheCombat: return Entity.Create<ClocheCombat>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Fou: return Entity.Create<Fou>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Roi: return Entity.Create<Roi>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Cavalier: return Entity.Create<Cavalier>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.Reveil: return Entity.Create<Reveil>(entitiesRoot, id, pos, yaw, nav);
            case EntityKind.TeteDeCloche: return WatchTete(Entity.Create<TeteDeCloche>(entitiesRoot, id, pos, yaw, nav));
            case EntityKind.BabaYaga: return Entity.Create<BabaYaga>(entitiesRoot, id, pos, yaw, nav);
            default: return Entity.Create<Reine>(entitiesRoot, id, pos, yaw, nav);
        }
    }

    static string EntityName(EntityKind kind)
    {
        switch (kind)
        {
            case EntityKind.Tour: return "La Tour";
            case EntityKind.Pion: return "Le Pion";
            case EntityKind.Cloche: return "La Cloche";
            case EntityKind.ClocheAilee: return "La Cloche Ailée";
            case EntityKind.ClocheRessort: return "La Cloche à Ressort";
            case EntityKind.ClocheAlerte: return "La Cloche d'Alerte";
            case EntityKind.ClocheCombat: return "La Cloche de Combat";
            case EntityKind.Fou: return "Le Fou";
            case EntityKind.Roi: return "Le Roi";
            case EntityKind.Cavalier: return "Le Cavalier";
            case EntityKind.Reveil: return "Le Réveil";
            case EntityKind.TeteDeCloche: return "La Tête de Cloche";
            case EntityKind.BabaYaga: return "Baba Yaga";
            default: return "La Reine";
        }
    }

    float GroundBelow(Vector3 p)
    {
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 3f, p.z), Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (IsStructure(hit.transform) && hit.point.y > best) best = hit.point.y;
        return float.IsNegativeInfinity(best) ? 0f : best;
    }

    void ClearEntities()
    {
        foreach (var d in entities.Values) if (d != null) Destroy(d.gameObject);
        entities.Clear();
        standbyEntities.Clear();
        bellPulses.Clear();
        knownEntities.Clear();
        watching.Clear();
        pendingSteals.Clear();
        lastEntityTime = double.NegativeInfinity;
        // V0.7.33 : entités cachées (clients) et suivi des envois par joueur (hôte).
        foreach (var d in lingering.Values) if (d != null) Destroy(d.gameObject);
        lingering.Clear();
        lingerHideAt.Clear();
        removedEntities.Clear();
        sentExtras.Clear();
    }

    // Copies réutilisées d'une image à l'autre (les entités peuvent apparaître ou disparaître pendant le parcours).
    readonly List<Entity> entityBuffer = new List<Entity>();

    void SimulateEntities()
    {
        if (phase == Phase.Running)
        {
            entityBuffer.Clear();
            entityBuffer.AddRange(entities.Values);
            foreach (var d in entityBuffer) if (d != null && !InStandby(d))
            {
                // V0.8.9 (8, Note 04) : sa proie n'est plus dans la partie (déconnectée) : recherche, ou départ d'une Sanction.
                if (!string.IsNullOrEmpty(d.TargetId) && !net.Roster.ContainsKey(d.TargetId)) d.PreyGone();
                d.ApplyShove(Time.deltaTime);
                d.Simulate(Time.deltaTime, PlayerPresence.All);
                // V0.7.28 : aucune entité ne peut être au même endroit qu'une autre.
                if (d != null) d.KeepApart(entityBuffer);
            }
        }
        // Le Réveil a explosé : il quitte la partie (et disparaît chez les autres avec l'envoi suivant).
        entityBuffer.Clear();
        entityBuffer.AddRange(entities.Values);
        foreach (var d in entityBuffer)
            if (d != null && d.Expired)
            {
                entities.Remove(d.Id);
                watching.Remove(d.Id);
                Destroy(d.gameObject);
            }
        entityTimer += Time.unscaledDeltaTime;
        if (entityTimer < EntitySyncInterval) return;
        // Rythme régulier : le temps en trop est reporté sur l'envoi suivant.
        entityTimer = Mathf.Min(entityTimer - EntitySyncInterval, EntitySyncInterval);
        // V0.7.33 : un message par joueur, avec les seules entités de sa zone (cf. SendEntityStates).
        SendEntityStates();
    }

    void UpdateEntities()
    {
        foreach (var d in entities.Values) if (d != null && !InStandby(d)) d.Present(net.IsHost, Time.deltaTime);
    }

    // ---------- Demandes des entités (hôte) ----------

    public void Hit(Entity entity, string targetId, int damage, float knockback)
    {
        Vector3 p = entity.transform.position;
        net.ToPeer(targetId, "EH|" + damage + "|" + NetworkGame.F(p.x) + "|" + NetworkGame.F(p.z) + "|" + NetworkGame.F(knockback) + "|" + (int)entity.Kind
            + "|" + entity.Id);
    }

    public void Immobilize(Entity entity, string targetId, float seconds) => net.ToPeer(targetId, "DF|" + NetworkGame.F(seconds) + "|" + entity.Id);

    public void Alert(Entity entity, string targetId) => net.ToPeer(targetId, "TA");

    // V0.9.2 : Pion Nerveux qui va tirer : le regard du joueur visé est tiré vers lui (message NV : entité, durée, 1 si
    // la caméra est rendue dès qu'elle pointe vers l'entité : arme sortie, pour tous les joueurs proches).
    public void LockLook(Entity entity, string targetId, float seconds, bool untilAimed = false) =>
        net.ToPeer(targetId, "NV|" + entity.Id + "|" + NetworkGame.F(seconds) + "|" + (untilAimed ? 1 : 0));

    int lockLookEntity = -1;
    float lockLookSince, lockLookUntil;
    bool lockLookUntilAimed;

    // Point regardé de force (les yeux de l'entité), tant que dure le verrou ; null sinon.
    Vector3? LockedLook()
    {
        if (lockLookEntity < 0 || Time.time >= lockLookUntil || status.Dead || !entities.TryGetValue(lockLookEntity, out var e) || e == null)
        {
            lockLookEntity = -1;
            return null;
        }
        Vector3 eyes = e.transform.TransformPoint(e.EyesLocal);
        Camera cam = Camera.main;
        if (lockLookUntilAimed && cam != null && Time.time - lockLookSince >= GameRules.NerveuxGlanceMin)
        {
            Vector3 to = eyes - cam.transform.position, fwd = cam.transform.forward;
            if (Vector2.Angle(new Vector2(fwd.x, fwd.z), new Vector2(to.x, to.z)) < AttentionDoneAngle)
            {
                lockLookEntity = -1;
                return null;
            }
        }
        return eyes;
    }

    // RC|roi|1|appuis : chaîne accrochée (appuis sur Espace pour la rompre : 3, puis 2 dans la même agression, V0.6.12).
    public void Chain(Entity entity, string targetId, bool on) => net.ToPeer(targetId, "RC|" + entity.Id + "|" + (on ? 1 : 0)
        + "|" + (entity is Roi roi ? roi.BreakPresses : GameRules.RoiBreakPresses));

    public IEnumerable<Vector3> BeaconPositions()
    {
        foreach (var b in beacons.Placed)
            if (b != null && b.Kind == DeviceKind.Beacon) yield return b.transform.position;
    }

    public void Swap(Entity entity, string targetId, Vector3 position) =>
        net.ToPeer(targetId, "FS|" + NetworkGame.F(position.x) + "|" + NetworkGame.F(position.y) + "|" + NetworkGame.F(position.z));

    public void Steal(Entity entity, string targetId, System.Action<ItemType> done)
    {
        pendingSteals[entity.Id] = done;
        net.ToPeer(targetId, "PS|" + entity.Id);
    }

    public void DropStolen(Entity entity, ItemType type, Vector3 position)
    {
        if (type == ItemType.None) return;
        // V0.7.2 : une Cloche Décorative volée est reposée au sol plus loin (posée comme une Balise, sans tinter).
        if (Items.IsBell(type))
        {
            PlaceDevice(Beacon.KindOf(type), position, Random.Range(0f, 360f), "");
            return;
        }
        AddDropped(type, new Vector3(position.x, position.y + 0.05f, position.z), entity.Id);
    }

    public float NoiseAge(string playerId) => noiseAt.TryGetValue(playerId, out float t) ? Time.time - t : float.MaxValue;

    // ---------- Objets laissés à terre ----------

    string DropMsg(int id, Dropped d) => "IA|" + id + "|" + (int)d.type + "|" + NetworkGame.F(d.pos.x) + "|" + NetworkGame.F(d.pos.y)
        + "|" + NetworkGame.F(d.pos.z) + "|" + d.stolenBy;

    // Hôte : nouvel objet à terre, annoncé à tous.
    void AddDropped(ItemType type, Vector3 pos, int stolenBy)
    {
        int id = DropIdBase + nextDropId++;
        net.ToAll(DropMsg(id, new Dropped { type = type, pos = pos, stolenBy = stolenBy }));
    }

    // Joueur local : l'objet tombe au sol, à moins de 'spread' mètres du personnage.
    void DropNear(ItemType type, Vector3 center, float spread = 0.9f)
    {
        Vector2 o = Random.insideUnitCircle * spread;
        Vector3 probe = center + new Vector3(o.x, 0.5f, o.y);
        Vector3 pos = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : center + Vector3.down * 0.9f;
        net.ToHost("DR|" + (int)type + "|" + NetworkGame.F(pos.x) + "|" + NetworkGame.F(pos.y) + "|" + NetworkGame.F(pos.z));
    }

    // ---------- La Reine regardée, La Cloche qui obnubile ----------

    // Le joueur chassé signale à l'hôte s'il regarde La Reine (elle accélère alors) ou Le Cavalier (il se fige alors) ;
    // chacun signale si sa caméra voit Le Fou.
    void UpdateWatching()
    {
        Camera cam = Camera.main;
        foreach (var e in entities.Values)
        {
            bool looking = false;
            if (e is Reine d)
            {
                bool chased = d.Current != Reine.State.Wander && d.TargetId == net.MyId && !status.Dead;
                if (chased && cam != null)
                {
                    Vector3 chest = d.transform.position + Vector3.up * d.ChestHeight;
                    Vector3 to = chest - cam.transform.position;
                    looking = Vector3.Angle(cam.transform.forward, to) < 32f && to.magnitude < 40f
                        && !Physics.Linecast(cam.transform.position, chest, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                }
            }
            else if (e is Fou fou)
                looking = !status.Dead && !Teleporting && cam != null && CameraSees(cam, fou, GameRules.FouSightRange);
            else if (e is Cavalier cav)
                looking = cav.Current == Cavalier.State.Chase && cav.TargetId == net.MyId && !status.Dead && cam != null
                    && CameraSeesBody(cam, cav, GameRules.CavalierChaseDistance) && FacesCavalier(cav);
            // V0.7.30 (8.14) : chacun signale s'il regarde la pendule du Pion Hypnotiseur.
            else if (e is Pion hypno && (hypno.PendulumOut || watching.ContainsKey(e.Id)))
                looking = hypno.PendulumOut && LooksAtPendulum(cam, hypno);
            else continue;
            watching.TryGetValue(e.Id, out bool before);
            if (looking == before) continue;
            watching[e.Id] = looking;
            net.ToHost("LK|" + e.Id + "|" + (looking ? 1 : 0));
        }
    }

    // V0.4.10 : à moins de 3 m du Cavalier (avant : 7 m), le personnage doit en plus lui faire face (pas seulement la caméra).
    bool FacesCavalier(Cavalier cav)
    {
        Vector3 to = cav.transform.position - player.transform.position;
        to.y = 0f;
        if (to.magnitude >= GameRules.CavalierFaceDistance) return true;
        Vector3 facing = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        return to.sqrMagnitude < 0.0001f || Vector3.Angle(facing, to) < GameRules.CavalierFaceAngle;
    }

    // Pulsations cardiaques (GDD 8, Note 02, V0.4.8) : un Cauchemar à moins de 10 m que la caméra voit (marche discrète
    // sans effet sur la distance) et qui ne s'éloigne pas, ou un Cauchemar ou une Sanction (V0.6.9) qui traque le personnage ;
    // plus il est proche, plus le cœur bat vite.
    const float DreadSightRange = 10f, DreadChaseRange = 30f;

    void UpdateDread()
    {
        Camera cam = Camera.main;
        float dread = 0f;
        if (!status.Dead && !Teleporting && cam != null && !WorldBuilder.IsInHub(player.transform.position))
            foreach (var e in entities.Values)
            {
                bool sanction = e is TeteDeCloche tete && tete.Current == TeteDeCloche.State.Hunt
                    || e is BabaYaga baba && baba.Hunting;
                if (e == null || !e.Nightmare && !sanction) continue;
                float d = Vector3.Distance(player.transform.position, e.transform.position);
                // Traqué : la tension ne descend pas sous un plancher, même de loin.
                if (e.TargetId == net.MyId)
                    dread = Mathf.Max(dread, Mathf.Lerp(0.35f, 1f, 1f - Mathf.Clamp01(d / DreadChaseRange)));
                if (e.Nightmare && d < DreadSightRange && !e.MovingAwayFrom(player.transform.position) && CameraSees(cam, e, DreadSightRange + 6f))
                    dread = Mathf.Max(dread, Mathf.Lerp(0.25f, 1f, 1f - d / DreadSightRange));
            }
        // Note 07 du chapitre 3.4 (V0.6.7) : en dessous de 15 PV, les pulsations cardiaques sont permanentes.
        if (!status.Dead && status.Hp < GameRules.LowHealthHeartbeat) dread = Mathf.Max(dread, GameRules.LowHealthDread);
        // Chapitre 15.3 (V0.7) : un joueur proche qui regarde le cadavre pendant son spasme a des pulsations cardiaques
        // et perd 20 points de sérénité (une fois par spasme).
        var corpse = SecretCorpse.Current;
        if (corpse != null && corpse.Twitching && !status.Dead && cam != null)
        {
            Vector3 c = corpse.Center;
            float d = Vector3.Distance(cam.transform.position, c);
            Vector3 vp = cam.WorldToViewportPoint(c);
            bool sees = d <= GameRules.CorpseScareRange && vp.z > 0f && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.1f && vp.y < 0.9f
                && !Physics.Linecast(cam.transform.position, c + Vector3.up * 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (sees)
            {
                dread = Mathf.Max(dread, 0.9f);
                if (corpse.ConsumeScare() && !Godmode)
                    status.SetSerenity(status.Serenity - GameRules.CorpseScareSerenity);
            }
        }
        OrbitCamera.Dread = Mathf.Max(dread, TutorialDread());
        // V0.6.13 (FX5) : les couleurs se séparent à l'approche d'un Cauchemar (à moins de 15 m).
        float nearest = float.MaxValue;
        if (!status.Dead)
            foreach (var e in entities.Values)
                if (e != null && e.Nightmare) nearest = Mathf.Min(nearest, Vector3.Distance(player.transform.position, e.transform.position));
        PostFx.NightmareProximity = Mathf.Clamp01(1f - nearest / 15f);
        // À la mort, le battement de cœur s'estompe progressivement (GDD 12, Battement_Coeur).
        OrbitCamera.Dying = status.Dead;
    }

    // V0.7.4 (Note 07) : n'importe quelle partie du corps à l'écran et à découvert (un bras, une jambe qui dépasse d'un coin de
    // mur ou du bord de l'écran) suffit : chaque os de son squelette animé est testé (au plus BodyPoints), en plus des points
    // de l'axe (tête, buste, jambes).
    const int BodyPoints = 48;
    static readonly Dictionary<int, Transform[]> bodyBones = new Dictionary<int, Transform[]>();

    static bool CameraSeesBody(Camera cam, Entity e, float range)
    {
        if (CameraSees(cam, e, range)) return true;
        if (!bodyBones.TryGetValue(e.Id, out var bones) || bones == null || bones.Length == 0 || bones[0] == null)
        {
            var set = new List<Transform>();
            foreach (var smr in e.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var bone in smr.bones)
                    if (bone != null && !set.Contains(bone)) set.Add(bone);
            // Un sur deux, un sur trois... s'il y en a trop.
            int step = Mathf.Max(1, Mathf.CeilToInt(set.Count / (float)BodyPoints));
            var picked = new List<Transform>();
            for (int i = 0; i < set.Count; i += step) picked.Add(set[i]);
            bodyBones[e.Id] = bones = picked.ToArray();
        }
        Vector3 from = cam.transform.position;
        foreach (var bone in bones)
        {
            if (bone == null) continue;
            Vector3 point = bone.position;
            Vector3 v = cam.WorldToViewportPoint(point);
            if (v.z <= 0f || v.z > range || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
            if (!Physics.Linecast(from, point, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.collider.transform.IsChildOf(e.transform)) return true;
        }
        return false;
    }

    // L'entité (Le Fou, Le Cavalier) est à l'écran, à portée, et un point de son corps (tête, buste ou jambes) n'est caché
    // par aucun mur.
    static bool CameraSees(Camera cam, Entity e, float range)
    {
        Vector3 from = cam.transform.position;
        foreach (float h in new[] { e.EyesLocal.y, e.ChestHeight, 0.6f })
        {
            Vector3 point = e.transform.position + Vector3.up * h;
            Vector3 v = cam.WorldToViewportPoint(point);
            if (v.z <= 0f || v.z > range || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
            if (!Physics.Linecast(from, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    // Obnubilé par une Cloche ou une Tête de Cloche : la caméra est forcée de la regarder. Une Cloche Décorative qui vient de
    // tinter fixe aussi le regard. V0.6 (note 07 du chapitre 14) : chaque fois qu'un son de cloche obnubile le joueur, il
    // perd 20 de sérénité (plus de dégâts toutes les 2 secondes).
    readonly HashSet<int> obsessedBy = new HashSet<int>();
    readonly List<int> obsessedNow = new List<int>();
    readonly Dictionary<int, int> bellPulses = new Dictionary<int, int>();

    void UpdateCloches()
    {
        Entity nearest = null;
        float best = float.MaxValue;
        obsessedNow.Clear();
        if (!status.Dead && !Teleporting && !InKennel)
            foreach (var e in entities.Values)
                if (e is Cloche c && c.Obsesses(net.MyId) || e is TeteDeCloche t && t.Obsesses(net.MyId))
                {
                    obsessedNow.Add(e.Id);
                    float d = (e.transform.position - player.transform.position).sqrMagnitude;
                    if (d < best) { best = d; nearest = e; }
                }
        // Une Cloche qui vient de l'obnubiler (la Tête de Cloche, elle, à chacun de ses coups : voir WatchTete).
        foreach (int id in obsessedNow)
            if (entities.TryGetValue(id, out var e) && e is Cloche ringer)
            {
                // V0.7.32 : la Cloche d'Alerte et la Cloche de Combat frappent de nouveau à chaque tintement.
                bool again = ringer.RingsAgain && bellPulses.TryGetValue(id, out int heard) && heard != ringer.Pulse;
                bellPulses[id] = ringer.Pulse;
                if (obsessedBy.Contains(id) && !again) continue;
                LoseBellSerenity();
                OrbitCamera.BellStrike();
            }
        obsessedBy.Clear();
        foreach (int id in obsessedNow) obsessedBy.Add(id);
        // Une Tête de Cloche dont le joueur s'est libéré pourra de nouveau lui donner le zoom brusque.
        if (teteStruck.Count > 0) teteStruck.RemoveWhere(id => !obsessedBy.Contains(id));
        Vector3? bell = BellLook() ?? TvLook();
        OrbitCamera.ForcedLook = nearest is Cloche look ? look.LookPoint : nearest != null ? nearest.transform.position + Vector3.up * nearest.EyesLocal.y : bell;
        FilmGrain.Obsessed = OrbitCamera.ForcedLook.HasValue;
        // Note 13 (V0.6.13) : l'attention attirée par un double aboiement passe après les Cloches.
        if (!OrbitCamera.ForcedLook.HasValue) OrbitCamera.ForcedLook = AttentionLook();
        // V0.9.2 : le Pion Nerveux qui va tirer passe avant tout le reste (le grain d'obnubilation n'en dépend pas).
        Vector3? locked = LockedLook();
        if (locked.HasValue) OrbitCamera.ForcedLook = locked;
        OrbitCamera.GlanceZoom = locked.HasValue && lockLookUntilAimed;
    }

    // ================= Attirer l'attention (note 13 du chapitre 3, V0.6.13) =================

    // Un joueur X qui aboie 2 fois de suite, très rapprochées : chaque autre joueur en vie qui le voit (aucun mur ni obstacle
    // entre eux) voit sa caméra tourner vite vers X, sans pouvoir la contrôler, jusqu'à ce qu'elle pointe vers X (y compris
    // pendant l'ordre "Aboie !").
    const float AttentionBarkWindow = 0.6f, AttentionDoneAngle = 4f, AttentionMaxTime = 2.5f;

    // Hôte : dernier aboiement de chaque joueur (double aboiement contre les Pions).
    readonly Dictionary<string, float> hostLastBark = new Dictionary<string, float>();

    // V0.7 (8.4) : double aboiement à 7 m ou moins d'un Pion curieux : 20 % de chance qu'il fuie (il redevient normal et ne
    // peut plus être curieux pendant 1 minute).
    void ScarePions(string barkerId)
    {
        PlayerPresence barker = null;
        foreach (var p in PlayerPresence.All) if (p != null && p.PlayerId == barkerId) barker = p;
        if (barker == null) return;
        foreach (var e in entities.Values)
            if (e is Pion pion && pion.Current == Pion.State.Curious && pion.Breed == Pion.Variant.Normal
                && Vector3.Distance(pion.transform.position, barker.Position) <= GameRules.PionScareRange
                && Random.value < GameRules.PionScareChance)
                pion.Scare();
    }
    readonly Dictionary<string, float> lastBarkHeard = new Dictionary<string, float>();
    string attentionTo;
    float attentionSince;

    void HeardBark(string barkerId)
    {
        bool twice = lastBarkHeard.TryGetValue(barkerId, out float last) && Time.time - last <= AttentionBarkWindow;
        lastBarkHeard[barkerId] = twice ? -10f : Time.time;
        if (!twice || status.Dead || Teleporting || InKennel || !net.InGame) return;
        // V0.7.11 (Note 01) : deux aboiements d'un autre joueur libèrent de l'emprise d'une cloche (objet ou entité).
        if (bellObsession >= 0 || ObsessedByEntity())
        {
            bellObsession = -1;
            bellImmuneUntil = Time.time + Cloche.ReleaseImmunity;
            net.ToHost("OR");
        }
        if (!net.Remotes.TryGetValue(barkerId, out var rp) || rp == null || rp.Dead || !InDirectSight(rp)) return;
        attentionTo = barkerId;
        attentionSince = Time.time;
    }

    // Ligne de vue entre les deux têtes ; le corps du joueur visé ne compte pas comme un obstacle.
    bool InDirectSight(RemotePlayer rp)
    {
        Vector3 from = player.transform.position + Vector3.up * 0.6f, to = rp.transform.position + Vector3.up * 0.6f;
        if (!Physics.Linecast(from, to, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
        return hit.collider.GetComponentInParent<RemotePlayer>() == rp;
    }

    Vector3? AttentionLook()
    {
        if (attentionTo == null) return null;
        if (!net.Remotes.TryGetValue(attentionTo, out var rp) || rp == null || rp.Dead || status.Dead || Teleporting
            || Time.time - attentionSince > AttentionMaxTime)
        {
            attentionTo = null;
            return null;
        }
        Vector3 target = rp.transform.position + Vector3.up * 0.6f;
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 to = target - cam.transform.position, fwd = cam.transform.forward;
            float yawGap = Vector2.Angle(new Vector2(fwd.x, fwd.z), new Vector2(to.x, to.z));
            // La caméra pointe vers X : le joueur reprend la main.
            if (yawGap < AttentionDoneAngle && Time.time - attentionSince > 0.1f)
            {
                attentionTo = null;
                return null;
            }
        }
        return target;
    }

    // V0.7.19 (7.4) : Télévision chargée (une cloche balance sur son écran). Un joueur devant l'écran (du côté où il regarde) qui le
    // voit sans obstacle en est obnubilé : la caméra le fixe, et à chaque balancement il entend la cloche (depuis l'écran) et perd
    // de la sérénité. Calculé chez chaque joueur (l'état des Télévisions découle des Balises, déjà partagées) : rien sur le réseau.
    readonly Dictionary<TvScreen, int> tvSwingsSeen = new Dictionary<TvScreen, int>();
    // V0.8.9 : tintements entendus (à chaque balancement, seulement obnubilé), le son Cloche, un sur deux plus grave.
    readonly Dictionary<TvScreen, int> tvRingsHeard = new Dictionary<TvScreen, int>();
    const float TvBellVolume = 0.8f, TvBellLowPitch = 0.88f;
    bool tvBellLow;

    Vector3? TvLook()
    {
        if (status.Dead || Teleporting || InKennel || !net.InGame || Time.time < bellImmuneUntil) { tvSwingsSeen.Clear(); tvRingsHeard.Clear(); return null; }
        Vector3 head = player.transform.position + Vector3.up * 0.6f;
        TvScreen watched = null;
        float best = float.MaxValue;
        foreach (var tv in TvScreen.All)
        {
            if (tv == null || !tv.Charged || tv.PlayingCassette) { if (tv != null) { tvSwingsSeen.Remove(tv); tvRingsHeard.Remove(tv); } continue; }
            Vector3 point = tv.ScreenPoint;
            bool facing = Vector3.Dot(head - point, tv.ScreenNormal) > 0.05f && BellInSight(point);
            if (!facing) { tvSwingsSeen.Remove(tv); tvRingsHeard.Remove(tv); continue; }
            if (!tvRingsHeard.TryGetValue(tv, out int heard)) heard = tv.Rings;
            if (tv.Rings > heard)
            {
                tvBellLow = !tvBellLow;
                GameAudio.Play3D("bell_deco", point, TvBellVolume, GameRules.BellSightRange, 0f, tvBellLow ? TvBellLowPitch : 1f);
            }
            tvRingsHeard[tv] = tv.Rings;
            // Obnubilé depuis ce tintement : les suivants le frappent.
            if (!tvSwingsSeen.TryGetValue(tv, out int seen)) seen = tv.Swings;
            if (tv.Swings > seen)
            {
                // V0.8.9 : le son vient de la Télévision elle-même, à chaque balancement (TvScreen.RingSwing).
                OrbitCamera.BellStrike();
                LoseBellSerenity();
            }
            tvSwingsSeen[tv] = tv.Swings;
            float d = (point - head).sqrMagnitude;
            if (d < best) { best = d; watched = tv; }
        }
        return watched != null ? watched.ScreenPoint : (Vector3?)null;
    }

    void LoseBellSerenity()
    {
        if (status.Dead || Godmode || InKennel) return;
        status.SetSerenity(status.Serenity - GameRules.BellObsessionSerenity);
    }

    bool NearDevice(Beacon b)
    {
        Vector3 feet = player.transform.position + Vector3.down * 0.9f;
        Vector3 d = b.transform.position - feet;
        return Mathf.Abs(d.y) < 1.2f && new Vector2(d.x, d.z).magnitude < GameRules.DeviceRange;
    }

    // ---------- Téléporteur ----------

    // Moins d'1 m d'un Téléporteur chargé : 3 secondes de canalisation, puis voyage en boule d'énergie le long des liens
    // jusqu'à la Balise principale de son Hub. Pendant le voyage : aucune action (la caméra reste libre), ni dégâts ni perte
    // de sérénité.
    void UpdateTeleport()
    {
        if (Teleporting)
        {
            // La Balise du Hub tombe à 0 : la téléportation se rompt.
            if (status.Dead || phase == Phase.GameOver) { EndTeleport(true); return; }
            // V0.7.4 : au bout de 5 secondes de voyage, un saut fait arriver tout de suite (le transport le long du flux est passé).
            if (CanSkipTeleport && Controls.Down(GameAction.Jump)) { SkipTeleport(); return; }
            TravelStep(Time.deltaTime);
            return;
        }
        Beacon pad = null;
        if (!status.Dead && phase != Phase.GameOver && !PlayerController.InputLocked)
            foreach (var b in beacons.Placed)
                if (b != null && b.Kind == DeviceKind.Teleporter && b.Charged && NearDevice(b)) { pad = b; break; }
        if (pad != channelPad)
        {
            channelPad = pad;
            channelTime = 0f;
            // Le son de canalisation dure toute l'attente ; il est coupé si le joueur s'éloigne.
            StopChannelSound();
            if (pad != null) channelSound = GameAudio.Play2D("teleport_charge", 0.6f);
        }
        if (pad == null) return;
        channelTime += Time.deltaTime;
        if (channelTime < GameRules.TeleportChannel) return;
        channelPad = null;
        var path = beacons.PathToHub(pad);
        if (path == null) return;
        // Le trajet finit à la Balise principale d'un Hub : la boule prend la couleur de son flux.
        Beacon arrivalHub = beacons.NearestHub(path[path.Count - 1]);
        StartTeleport(pad.transform.position, path, Beacon.ColorIndex(arrivalHub != null ? arrivalHub.HubIndex : 1));
    }

    void StopChannelSound()
    {
        // La source a pu être reprise par un autre son entre-temps : on ne coupe que la canalisation.
        if (channelSound != null && channelSound.isPlaying && channelSound.clip == SoundBank.Get("teleport_charge")) channelSound.Stop();
        channelSound = null;
    }

    // 'padPos' : disque du Téléporteur (ou du Téléporteur Inversé) ; 'arrival' : point d'arrivée (null : à côté de la Balise
    // principale du Hub où mène le trajet).
    // 'fluxColor' (V0.7.4, Note 06) : couleur du flux suivi (0 bleu, 1 violet, 2 vert, 3 orange, 4 cyan).
    void StartTeleport(Vector3 padPos, List<Vector3> path, int fluxColor, Vector3? arrival = null)
    {
        Teleporting = true;
        presence.Teleporting = true;
        teleportArrival = arrival;
        // Avalé par le Téléporteur : la boule part du disque.
        path.Insert(0, padPos + Vector3.up * 0.9f);
        teleportPath = path;
        teleportLeg = 0;
        teleportStartedAt = Time.time;
        // Le trajet est envoyé une fois : les autres joueurs le rejouent eux-mêmes, sans dépendre des positions reçues
        // (à 70 m/s, le moindre paquet en retard faisait saccader la boule).
        // V0.7.4 : "TJ" (et non plus "TS", déjà pris par l'occupant du Terminal : le trajet n'était jamais relayé).
        // V0.7.7 : avec l'heure de départ (horloge des positions envoyées) : les autres joueurs rejouent le trajet sur la même
        // ligne de temps que les positions, même si le trajet leur arrive en retard (relais de l'hôte, canal fiable).
        var sb = new System.Text.StringBuilder("TJ|" + fluxColor + "|" + NetworkGame.Clock());
        foreach (var p in path) sb.Append('|').Append(NetworkGame.F(p.x)).Append('|').Append(NetworkGame.F(p.y)).Append('|').Append(NetworkGame.F(p.z));
        net.ToHost(sb.ToString());
        player.SetFrozen(true);
        avatar.SetHidden(true);
        if (energyBall == null) energyBall = BuildEnergyBall(player.transform);
        TintEnergyBall(energyBall, fluxColor);
        energyBall.SetActive(true);
        terminal.Close();
        postItUI.Close();
        GameAudio.Play3D("teleport", padPos, 1f, 25f, 0f);
    }

    void TravelStep(float dt)
    {
        float move = GameRules.TeleportSpeed * dt;
        Vector3 pos = player.transform.position;
        while (move > 0f && teleportLeg < teleportPath.Count)
        {
            Vector3 goal = teleportPath[teleportLeg];
            float d = Vector3.Distance(pos, goal);
            if (d <= move) { pos = goal; move -= d; teleportLeg++; }
            else { pos += (goal - pos) / d * move; move = 0f; }
        }
        player.transform.position = pos;
        // V0.7.8 (Note 01) : le corps physique suit tout de suite (pas de retour en arrière au pas de physique suivant).
        player.Body.position = pos;
        if (teleportLeg >= teleportPath.Count) EndTeleport(true, true);
    }

    // "[sauter] Passer" (V0.7.4) : proposé après 5 secondes de voyage (Téléporteur ou Téléporteur Inversé).
    bool CanSkipTeleport => Teleporting && teleportPath != null && Time.time - teleportStartedAt >= GameRules.TeleportSkipDelay;

    void SkipTeleport()
    {
        if (teleportPath.Count > 0) player.transform.position = teleportPath[teleportPath.Count - 1];
        teleportLeg = teleportPath.Count;
        EndTeleport(true, true);
    }

    // Fin du voyage : à côté de la Balise du Hub ou de la Balise de destination du Téléporteur Inversé (arrivée), ou là où il
    // s'est rompu.
    void EndTeleport(bool restore, bool arrived = false)
    {
        if (!Teleporting) return;
        Teleporting = false;
        presence.Teleporting = false;
        if (energyBall != null) energyBall.SetActive(false);
        avatar.SetHidden(false);
        // V0.7.4 : le personnage n'est plus figé, même quand le voyage est interrompu sans retour (mort, nouvelle partie).
        player.SetFrozen(false);
        if (!restore) return;
        Vector3 pos = player.transform.position;
        // Téléporteur Inversé : à côté de la Balise de destination.
        if (arrived && teleportArrival.HasValue) pos = SafeArrival(teleportArrival.Value);
        else if (arrived && teleportPath != null && teleportPath.Count > 0)
        {
            // À côté de la Balise principale du Hub où mène le trajet, vers le centre de ce Hub.
            Beacon root = beacons.NearestHub(teleportPath[teleportPath.Count - 1]);
            if (root != null)
            {
                Vector3 hubPos = root.transform.position, center = WorldBuilder.HubCenter(root.HubIndex);
                Vector3 toCenter = new Vector3(center.x - hubPos.x, 0f, center.z - hubPos.z).normalized;
                pos = SafeArrival(new Vector3(hubPos.x, hubPos.y + 0.95f, hubPos.z) + toCenter * 1.3f);
            }
            else pos = SafeArrival(teleportPath[teleportPath.Count - 1]);
        }
        else pos = SafeArrival(pos);
        player.Teleport(pos, player.transform.eulerAngles.y);
        if (arrived) GameAudio.Play3D("revive", pos, 0.7f, 20f, 0f, 1.3f);
    }

    // V0.7.6 (Note 05) : point d'arrivée sûr. Le point prévu (à côté d'une Balise) peut tomber dans un mur, un obstacle ou au
    // bord d'un vide : on cherche autour, de plus en plus loin, une place libre pour la capsule du personnage, posée sur un sol.
    Vector3 SafeArrival(Vector3 wanted)
    {
        const float Radius = 0.36f, Half = 0.9f;
        int mask = Physics.DefaultRaycastLayers & ~(1 << 2);
        foreach (float dist in new[] { 0f, 0.8f, 1.6f, 2.4f })
            for (int k = 0; k < (dist == 0f ? 1 : 8); k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 p = wanted + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * dist;
                if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 c = new Vector3(p.x, ground.point.y + Half + 0.05f, p.z);
                if (Physics.CheckCapsule(c + Vector3.down * (Half - Radius - 0.02f), c + Vector3.up * (Half - Radius), Radius, mask, QueryTriggerInteraction.Ignore))
                    continue;
                // Pas à travers un mur : le chemin depuis le point prévu est dégagé.
                if (dist > 0f && Physics.Linecast(wanted, c, mask, QueryTriggerInteraction.Ignore)) continue;
                return c;
            }
        return wanted;
    }

    // Boule d'énergie : sphère lumineuse et halo bleu, à la place du personnage.
    public static GameObject BuildEnergyBall(Transform parent)
    {
        var ball = new GameObject("BouleEnergie");
        ball.transform.SetParent(parent, false);
        var core = GameArt.Prim(PrimitiveType.Sphere, ball.transform, Vector3.zero, Vector3.one * 0.35f, EnergyCore(0));
        core.name = "Coeur";
        core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var aura = GameArt.Prim(PrimitiveType.Sphere, ball.transform, Vector3.zero, Vector3.one * 0.8f, GameArt.GhostAura);
        aura.name = "Aura";
        aura.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var light = new GameObject("Lueur").AddComponent<Light>();
        light.transform.SetParent(ball.transform, false);
        light.type = LightType.Point;
        light.color = BallLight(0);
        light.range = 5f;
        light.intensity = 2f;
        light.shadows = LightShadows.None;
        ball.SetActive(false);
        return ball;
    }

    // V0.7.4 (Note 06) : la boule a la couleur du flux qu'elle suit ; bleue pour un flux bleu (comme avant), violette, verte,
    // orange ou cyan sinon (couleurs des Balises principales des Hubs).
    static Material EnergyCore(int color) => color <= 0
        ? GameArt.Emissive("EnergyCore", new Color(0.6f, 0.85f, 1f), new Color(1.2f, 1.8f, 3f))
        : GameArt.Emissive("EnergyCore" + color, BeaconNetwork.FluxCore(color), BeaconNetwork.FluxColor(color) * 3f);

    static Color BallLight(int color) => color <= 0 ? new Color(0.4f, 0.7f, 1f) : Beacon.HubColor(color + 1);

    public static void TintEnergyBall(GameObject ball, int color)
    {
        if (ball == null) return;
        color = Mathf.Clamp(color, 0, 4);   // V0.8.7 : cyan (Hub V) compris
        var core = ball.transform.Find("Coeur");
        if (core != null) core.GetComponent<Renderer>().sharedMaterial = EnergyCore(color);
        var aura = ball.transform.Find("Aura");
        if (aura != null) aura.GetComponent<Renderer>().sharedMaterial = color == 0 ? GameArt.GhostAura : GameArt.GhostAuraTinted("Boule" + color, Beacon.HubColor(color + 1));
        var light = ball.GetComponentInChildren<Light>(true);
        if (light != null) light.color = BallLight(color);
    }

    // ================= Actions (interactions) =================

    public void RequestPickup(ItemPickup item)
    {
        if (Eating) return;
        // V0.7.11 (7.16) : un Os va dans le Sac à Os (s'il a de la place), même l'inventaire plein.
        bool intoBag = item.Type == ItemType.Os && BoneBagSlot() >= 0 && BagBones < Items.BoneBagMax;
        if (!HasFreeSlot && !intoBag)
        {
            hud.Toast(Loc.T("Votre inventaire est plein !"));
            return;
        }
        pendingPickups++;
        Gesture(PlayerGesture.PickUp);
        net.ToHost("PK|" + item.Id);
    }

    public void PressButton(int hubIndex = 1)
    {
        // Hub 1, joueur non hôte : il ne peut pas l'activer ; il entend seul Ascenseur_OFF à la place de BoutonRouge.
        if (hubIndex == 1 && !net.IsHost)
        {
            var anchor = hubs.Count > 0 && hubs[0] != null ? hubs[0].buttonAnchor : null;
            if (anchor != null) GameAudio.Play3D("ascenseur_off", anchor.position + Vector3.up, 1f, 20f, 0.03f);
            else GameAudio.Play2D("ascenseur_off", 1f);
            hud.Toast(Loc.T("Seul l'hôte de la partie peut appuyer sur le Bouton Rouge."));
            return;
        }
        // V0.8.4 : chaque appui fait entendre le son BoutonRouge aux joueurs présents dans ce Hub (relayé par l'hôte).
        net.ToHost("BP|" + hubIndex);
        // Hubs 2 et suivants : le Bouton Rouge ouvre seulement la porte vers la zone suivante (n'importe quel joueur).
        if (hubIndex > 1)
        {
            net.ToHost("HB|" + hubIndex);
            return;
        }
        if (phase != Phase.Waiting) return;
        phase = Phase.Running;
        RegisterPlayers();
        experienceSubjects = net.Roster.Count;
        timeLeft = GameRules.RoundDuration;
        // Le nombre de joueurs au départ fixe la quantité d'objets de valeur (personne n'a encore pu en ramasser).
        valueBoost = GameRules.ValueBoost(net.Roster.Count);
        ApplyWorld();
        StartRoundEntities();
        BroadcastState();
    }

    public void RequestTerminal(int hub)
    {
        // L'hôte vérifie au moment de la demande si un autre joueur a réellement le Terminal de ce Hub ouvert.
        net.ToHost("TU|1|" + hub);
    }

    // Côté hôte : le Terminal d'un Hub n'est occupé que si son utilisateur est encore là et l'a vraiment ouvert,
    // ou vient de le recevoir (son état « Terminal ouvert » n'est peut-être pas encore arrivé).
    bool TerminalBusyFor(string requester, int hub)
    {
        if (!terminalUsers.TryGetValue(hub, out string user) || user.Length == 0 || user == requester || !net.Roster.ContainsKey(user)) return false;
        if (terminalGrantedAt.TryGetValue(hub, out float granted) && Time.time - granted < TerminalGrantGrace) return true;
        if (user == net.MyId) return TerminalUI.IsOpen;
        return net.Remotes.TryGetValue(user, out var rp) && rp.InTerminal && !rp.Dead;
    }

    // Côté hôte : Terminal (Hub) occupé par ce joueur, ou -1.
    int TerminalHubOf(string user)
    {
        foreach (var kv in terminalUsers) if (kv.Value == user) return kv.Key;
        return -1;
    }

    public void ReleaseTerminal() => net.ToHost("TU|0");

    // V0.8 (17.3) : Terminal du Hub 0 (rien à vendre) : ouvert tout de suite, sans demander l'hôte.
    public void OpenMuteTerminal()
    {
        if (status.Dead || phase == Phase.GameOver) return;
        terminal.OpenMute();
    }

    public void RequestRevive(string playerId, int hubIndex = 1)
    {
        if (status.Dead || playerId == net.MyId) return;
        net.ToHost("RV|" + playerId + "|" + hubIndex);
    }

    // Le Hub du Terminal utilisé accompagne l'achat (Téléporteur Inversé).
    public void Buy(ItemDef def) => net.ToHost("BY|" + (int)def.type + "|" + CurrentHub());

    public string Kick(string playerName) => net.Kick(playerName);

    public void Toast(string message) => hud.Toast(message);

    // Aboiement : son spatialisé entendu par tous les joueurs. Le pitch varie au hasard entre -1 et +1 demi-ton.
    // Note 12 du chapitre 3.1 (V0.6.8) : 2 charges, chacune revient 1,2 seconde après avoir été consommée.
    // V0.7.11 (Note 04) : plus d'aboiements illimités pendant l'ordre "Aboie !" : les 2 charges valent aussi pendant l'ordre.
    void TryBark()
    {
        while (barkTimes.Count > 0 && Time.time - barkTimes.Peek() >= GameRules.BarkRecharge) barkTimes.Dequeue();
        if (barkTimes.Count >= GameRules.BarkCharges) return;
        Bark();
    }

    // Aboiement sans condition (il consomme tout de même une charge).
    void Bark()
    {
        barkTimes.Enqueue(Time.time);
        lastBarkAt = Time.time;
        tutorialBarks++;
        float pitch = Mathf.Pow(2f, Random.Range(-1f, 1f) / 12f);
        // V0.7.11 (7.11) : avec le Mégaphone devant la bouche, l'aboiement porte plus loin et projette une onde de choc.
        bool megaphone = HoldingMegaphone;
        PlayBark(player.transform, pitch, megaphone);
        if (megaphone) MegaphoneWave(player.transform, net.MyId);
        net.ToHost("BK|" + NetworkGame.F(pitch) + (megaphone ? "|1" : ""));
    }

    static void PlayBark(Transform who, float pitch, bool megaphone = false)
    {
        GameAudio.Play3DSmooth("bark", who.position + Vector3.up * 0.8f, megaphone ? 1.6f : 1f, GameRules.BarkRange * (megaphone ? MegaphoneRangeFactor : 1f), pitch);
        if (megaphone) GameAudio.Play3D("shockwave", who.position + Vector3.up * 0.8f + who.forward, 0.9f, GameRules.BarkRange, 0.05f);
        if (who.TryGetComponent(out CharacterAvatar avatar)) avatar.PlayGesture(PlayerGesture.Bark);
    }

    // Bouton Skip : si le quota est atteint, l'hôte passe à la manche suivante. Retourne un refus, ou null si envoyé.
    public bool CanSkipRound => phase == Phase.Running && progress >= quota;

    // 'hubIndex' : Hub du Bouton Skip pressé (confettis à côté de lui).
    public string RequestSkipRound(int hubIndex)
    {
        if (phase != Phase.Running) return Loc.T("Aucune manche n'est en cours.");
        if (!CanSkipRound) return Loc.T("Le quota de la manche n'est pas encore atteint.");
        net.ToHost("SK|" + hubIndex);
        return null;
    }

    // /tp (hôte) : téléporte le personnage à 3 mètres de l'ennemi le plus proche ("enemy"), de la porte entre la Zone 1 et la
    // Zone 2 ("door"), d'un joueur (son pseudo), dans la zone N ("/tp N", V0.6 : générée d'abord si besoin) ou dans le Hub N
    // ("/tp hub N", V0.6.9 : le Hub 1 est le Hub de départ) ou près du cadavre de la Carte Magnétique 1 ("/tp s1"). Retourne le
    // message à afficher, ou null si la commande est invalide.
    // Le personnage est ensuite invincible pendant quelques secondes.
    public string Teleport(string target)
    {
        string result = TeleportTo(target);
        if (result != null)
        {
            // Pendant 5 secondes : ni dégâts, ni immobilisation (y compris par La Reine).
            invincibleUntil = Time.time + GameRules.TeleportInvincibility;
            player.ReleaseImmobilize();
        }
        return result;
    }

    string TeleportTo(string target)
    {
        if (!net.IsHost || status.Dead) return null;
        Vector3 here = player.transform.position;
        string lower = target.ToLowerInvariant();
        if (lower == "enemy")
        {
            Entity nearest = null;
            foreach (var d in entities.Values)
                if (d != null && (nearest == null || (d.transform.position - here).sqrMagnitude < (nearest.transform.position - here).sqrMagnitude))
                    nearest = d;
            if (nearest == null) return null;
            TeleportNear(nearest.transform.position);
            return Loc.F("Téléporté près de {0}.", nearest.DisplayName);
        }
        string[] words = lower.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
        // V0.8.8 (17.6) : "/tp close x" : devant la salle fermée de Blockhaus x ("/close" les numérote), retour au Terminal 30 s après.
        if (words.Length == 2 && words[0] == "close")
            return int.TryParse(words[1], out int closedId) ? TeleportToClosedRoom(closedId) : null;
        if (words.Length == 2 && words[0] == "hub" && int.TryParse(words[1], out int hubNumber))
        {
            // V0.8 (17.3) : "/tp hub 0", dans le Hub 0 (construit avec la zone 5), face au tunnel caché.
            if (hubNumber == 0)
            {
                if (!PrepareZone(GameRules.PaintingRoomZone)) return null;
                var h0 = zones[GameRules.PaintingRoomZone - 1].hubZero;
                if (h0 == null || h0.root == null) return null;
                Vector3 inside = h0.root.TransformPoint(new Vector3(0f, 0.95f, 3f));
                player.Teleport(inside, h0.root.eulerAngles.y + 180f);
                return Loc.F("Téléporté dans le Hub {0}.", "0");
            }
            // Le Hub N se construit avec la zone N (V0.7.30 : le Hub VII, sans Balise, avec la Zone 6).
            if (hubNumber < 1 || hubNumber > GameRules.DeadEndHub || hubNumber > 1 && !PrepareZone(Mathf.Min(hubNumber, GameRules.InitialZones))) return null;
            Beacon hubBeacon = beacons.GetHub(hubNumber);
            if (hubBeacon != null) TeleportNear(hubBeacon.transform.position);
            else player.Teleport(WorldBuilder.HubCenter(hubNumber) + new Vector3(0f, 0.95f, 3f), 0f);
            return Loc.F("Téléporté dans le Hub {0}.", GameRules.Roman(hubNumber));
        }
        // V0.7.14 (chapitre 4) : "/tp chateau" et "/tp blockhaus" : dans la zone la plus proche qui contient cette structure, devant
        // une de ses entrées (un passage du rempart, un pont du ravin), sinon à l'entrée de la zone.
        if (lower == "chateau" || lower == "château" || lower == "blockhaus")
        {
            TerrainKind kind = lower == "blockhaus" ? TerrainKind.Blockhaus : TerrainKind.Chateau;
            int from = Mathf.Max(1, WorldBuilder.ZoneAt(here));
            int best = 0;
            for (int d = 0; d <= MaxTeleportZone && best == 0; d++)
                foreach (int z in new[] { from + d, from - d })
                    if (z >= 1 && z <= MaxTeleportZone && Terrains.StructureOf(seed, z) == kind) { best = z; break; }
            if (best == 0 || !PrepareZone(best)) return null;
            var zr = zones[best - 1];
            Vector3 spot = zr.structureEntry ?? zr.entrance;
            player.Teleport(new Vector3(spot.x, GroundBelow(spot) + 0.95f, spot.z), 0f);
            return Loc.F("Téléporté dans la Zone {0} ({1}).", best.ToString(), Terrains.Name(kind));
        }
        if (int.TryParse(lower, out int zoneNumber))
        {
            if (!PrepareZone(zoneNumber)) return null;
            Vector3 at = zones[zoneNumber - 1].entrance;
            player.Teleport(new Vector3(at.x, GroundBelow(at) + 0.95f, at.z), 0f);
            return Loc.F("Téléporté dans la Zone {0}.", zoneNumber.ToString());
        }
        if (lower == "door")
        {
            if (zones.Count == 0 || zones[0].door == null) return null;
            Transform door = zones[0].door.transform;
            // Côté Zone 1, face à la porte.
            Vector3 p = door.position + door.forward * 3f;
            player.Teleport(new Vector3(p.x, GroundBelow(p) + 0.95f, p.z), door.eulerAngles.y + 180f);
            return Loc.T("Téléporté devant la porte de la Neutral Room de la Zone 1.");

        }
        // Chapitre 15 (V0.7) : "/tp s1" près de la Tête de Cloche inanimée qui détient la Carte Magnétique 1 (V0.8.8 : zone du
        // premier Blockhaus).
        if (lower == "s1")
        {
            if (!PrepareZone(Terrains.SecretCorpseZone(seed)) || SecretCorpse.Current == null) return null;
            // Sur la plateforme, à côté de sa main gauche (celle de la carte) ; sinon autour, au sol.
            Transform corpse = SecretCorpse.Current.transform;
            bool placed = false;
            foreach (Vector3 side in new[] { -corpse.right, corpse.right, -corpse.forward, corpse.forward })
            {
                Vector3 spot = corpse.position + side * 1.1f;
                if (!Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - corpse.position.y) > 0.3f) continue;
                player.Teleport(new Vector3(spot.x, hit.point.y + 0.95f, spot.z), Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg);
                placed = true;
                break;
            }
            if (!placed) TeleportNear(corpse.position);
            return Loc.T("Téléporté près de la Tête de Cloche inanimée.");
        }
        // V0.7.32 (17.6) : près du chien (Perso 9), s'il est présent.
        if (lower == "chien")
        {
            if (dogState != DogPresent || !PrepareZone(GameRules.SecretDogZone)) return null;
            TeleportNear(dogPos);
            return Loc.T("Téléporté près du chien.");
        }
        foreach (var rp in net.Remotes.Values)
        {
            if (rp == null || !string.Equals(rp.PlayerName, target, System.StringComparison.OrdinalIgnoreCase)) continue;
            TeleportNear(rp.transform.position);
            return Loc.F("Téléporté près de {0}.", rp.PlayerName);
        }
        return null;
    }

    // Point libre à 3 m de 'target' (sans mur entre les deux), posé au sol, personnage tourné vers la cible.
    // Génère au besoin les zones jusqu'à 'number' ; faux si cette zone n'est pas accessible.
    bool PrepareZone(int number)
    {
        if (number < 1 || number > MaxTeleportZone) return false;
        if (number > zoneCount)
        {
            zoneCount = number;
            ApplyWorld();
            BroadcastState();
        }
        GenerateZonesNow();
        UpdateDoors(true);
        return true;
    }

    void TeleportNear(Vector3 target)
    {
        Vector3 from = target + Vector3.up * 1f;
        Vector3 spot = target;
        for (int k = 0; k < 8; k++)
        {
            float a = k * 45f * Mathf.Deg2Rad;
            Vector3 candidate = target + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 3f;
            if (Physics.Linecast(from, candidate + Vector3.up * 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            spot = candidate;
            break;
        }
        float ground = Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point.y : target.y;
        Vector3 look = target - spot;
        player.Teleport(new Vector3(spot.x, ground + 0.95f, spot.z), look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : 0f);
    }

    // ================= Hôte =================

    string StateMsg() => "G|" + seed + "|" + round + "|" + quota + "|" + progress + "|" + cash + "|" + (int)phase + "|" + NetworkGame.F(timeLeft)
        // Le 9e champ (anciens sujets de test du Terminal, V0.6.10) : V0.8.2, nombre de joueurs au premier Bouton Rouge (Écran des
        // manches du Hub 0, "Nombre de sujets").
        + "|" + experienceSubjects + "|" + JoinIds(brokenCases) + "|1" + "|" + NetworkGame.F(valueBoost) + "|0"
        + "|" + zoneCount + "|" + JoinIds(openedHubs) + "||" + JoinIds(activatedGlyphs) + "|0|" + JoinIds(brokenBridges) + "|" + itemZones + "|" + (timerPaused ? 1 : 0)
        // V0.6.14 (chapitre 15) : Carte Magnétique 1 prise, porte de la Control Room ouverte.
        + "|" + SecretFlags
        // V0.7.5 : écran de la Control Room (caractères saisis, déverrouillé, zone des caméras).
        + "|" + ControlState
        // V0.8.3 : zones à Lumière Rouge, drapeaux (champs 23 et 24 ; le 25, joueur qui tenait la Statuette, reste vide depuis la V0.8.5).
        + "|" + V083State;

    static string JoinIds(HashSet<int> ids) => string.Join(".", ids);

    static void ReadIds(string field, HashSet<int> ids)
    {
        ids.Clear();
        foreach (string id in field.Split('.')) if (id.Length > 0) ids.Add(NetworkGame.I(id));
    }

    void BroadcastState()
    {
        syncTimer = 0f;
        PeerNet.Broadcast(StateMsg());
        UpdateScreens();
    }

    // Tout ce qu'un joueur qui arrive en cours de partie doit connaître.
    public void SendSnapshot(string to)
    {
        net.ToPeer(to, StateMsg());
        var ids = new StringBuilder();
        foreach (int id in picked) { if (ids.Length > 0) ids.Append(','); ids.Append(id); }
        var dug = new StringBuilder();
        foreach (int id in dugMounds) { if (dug.Length > 0) dug.Append(','); dug.Append(id); }
        net.ToPeer(to, "ML|" + round + "|" + dug);
        net.ToPeer(to, "IL|" + round + "|" + ids);
        foreach (string line in logs) net.ToPeer(to, "LG|" + line);
        net.ToPeer(to, "TS|");
        foreach (var kv in terminalUsers) net.ToPeer(to, "TS|" + kv.Key + "|" + kv.Value);
        net.ToPeer(to, StatsMsg());
        foreach (string note in noteMessages.Values) net.ToPeer(to, note);
        // Appareils déjà posés : sans animation de pose ni tintement.
        foreach (string beacon in beaconMessages.Values) net.ToPeer(to, "BV" + beacon.Substring(2));
        SendReverseSnapshot(to);
        SendObjectSnapshot(to);
        SendJetonSnapshot(to);
        foreach (var kv in dropped) net.ToPeer(to, DropMsg(kv.Key, kv.Value));
        net.ToPeer(to, RasputMsg(""));
        SendGlyphSnapshot(to);
        SendSuperMoundSnapshot(to);
        SendPerfumeSnapshot(to);
        SendNewItemsSnapshot(to);
    }

    // Journal : modèle français et arguments, traduits à l'affichage chez chaque joueur (Loc.Line).
    void Log(string fr, params string[] args) => LogN(-1, fr, args);

    void LogN(int n, string fr, params string[] args)
    {
        string line = PeerNet.LocalNow.ToString("HH:mm") + " : " + Loc.Encode(fr, n, args);
        net.ToAll("LG|" + line);
    }

    // Le Couvre Feu se répand quand le Compteur de Temps affiche 3 minutes (V0.6).
    void UpdateHostCurfew()
    {
        bool active = CurfewActive;
        if (active && !hostCurfew)
        {
            Log("Le Couvre Feu se déclenche.");
        }
        hostCurfew = active;
    }

    public void OnPlayerJoined(string id, bool rejoined)
    {
        if (net.Roster.TryGetValue(id, out var info)) Log(rejoined ? "Le sujet {0} est reconnecté." : "Le sujet {0} est connecté.", info.name);
        OnRosterChanged();
    }

    public void OnPlayerLeft(string id, string playerName)
    {
        ForgetCollarsOf(id);
        ForgetEntitySync(id);
        savedInventories.Remove(id);
        if (net.IsHost)
        {
            Log("Le sujet {0} est déconnecté.", playerName);
            foreach (var kv in terminalUsers) if (kv.Value == id) { net.ToAll("TS|" + kv.Key + "|"); break; }
        }
        OnRosterChanged();
    }

    void EndRound()
    {
        if (WipedOut) return;
        if (progress >= quota)
        {
            int done = round;
            CloseNightmareRound();
            round++;
            quota = GameRules.QuotaForRound(round);
            progress = 0;
            timeLeft = GameRules.RoundDuration;
            picked.Clear();
            valueBoost = GameRules.ValueBoost(net.Roster.Count);
            Log("Le quota de la manche {0} est validé ! Nouveau quota : {1}", done.ToString(), quota.ToString());
            if (hostCurfew) Log("Le Couvre Feu se réinitialise. Pour le moment.");
            hostCurfew = false;
            ResetRoundStats(round, false);
            RollRedZones();
            ApplyWorld();
            StartRoundEntities();
            BroadcastState();
        }
        else
        {
            phase = Phase.GameOver;
            timeLeft = 0f;
            hostCurfew = false;
            ClearEntities();
            // Le Terminal, fermé sans être libéré, redevient libre pour tout le monde.
            net.ToAll("TS|");
            BroadcastState();
            OnGameOver();
        }
    }

    void RestartGame()
    {
        if (!net.IsHost) return;
        seed = Random.Range(1, int.MaxValue);
        round = 1;
        quota = GameRules.QuotaForRound(1);
        progress = cash = 0;
        phase = Phase.Waiting;
        timeLeft = GameRules.RoundDuration;
        ClearProgress();
        picked.Clear();
        noteMessages.Clear();
        notePlacedAt.Clear();
        dropped.Clear();
        valueBoost = GameRules.ValueBoost(net.Roster.Count);
        ResetRoundStats(1, true);
        ResetHubFixtures();
        net.ToAll("TS|");
        net.ToAll(RasputMsg(""));
        ApplyWorld();
        BroadcastState();
        ResetGlyphs();
        ClearSuperMounds();
        OnRestart();
        // Après OnRestart (qui retire les appareils posés) : les objets uniques de la nouvelle partie.
        PlaceUniquesWhenReady();
    }

    // Tous les joueurs connectés sont morts : fondu au noir, puis GAME OVER et retour au lobby (décidé par l'hôte, message WO).
    public bool WipedOut { get; private set; }
    float allDeadSince = -1f;
    // Laisse la dernière mort se jouer avant le fondu.
    const float WipeOutDelay = 2f;

    void UpdateHostWipeOut()
    {
        bool allDead = !WipedOut && phase != Phase.GameOver && net.Roster.Count > 0;
        if (allDead)
            foreach (var id in net.Roster.Keys)
                if (!IsDeadForHost(id)) { allDead = false; break; }
        if (!allDead)
        {
            allDeadSince = -1f;
            return;
        }
        if (allDeadSince < 0f) allDeadSince = Time.time;
        if (Time.time - allDeadSince >= WipeOutDelay)
        {
            net.ToAll("TS|");
            net.ToAll("WO");
        }
    }

    void OnWipeOut()
    {
        if (WipedOut) return;
        WipedOut = true;
        terminal.Close(false);
        postItUI.Close();
        OrbitCamera.LockCursor(false);
        hud.PlayWipeOut();
        GameAudio.PlayWipeOutSequence(GameHud.WipeFadeDuration, GameHud.WipeSilence);
    }

    // Quota non atteint : tous les personnages encore en vie explosent (membres projetés, mare de sang, explosion du
    // Réveil), puis la même fin que lorsque plus personne n'est en vie (fondu au noir, GAME OVER en gros plan, sous-titre
    // de fin et bouton de retour au lobby), le temps de voir l'explosion.
    const float QuotaBlastView = 2.5f;
    bool quotaFailed;

    void OnGameOver()
    {
        if (WipedOut || quotaFailed) return;
        quotaFailed = true;
        // V0.7.13 (Note 10) : game over : inventaire vidé (à la mort, plus bas), Colliers retirés.
        ClearCollars();
        terminal.Close(false);
        postItUI.Close();
        ClearEntities();
        if (!status.Dead) LeaveHidingPlaces();
        ExplodePlayers();
        if (!status.Dead) KillLocal(null);
        StartCoroutine(WipeOutAfter(QuotaBlastView));
    }

    System.Collections.IEnumerator WipeOutAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (quotaFailed && net.InGame) OnWipeOut();
    }

    // Le joueur local sort de sa niche, du Canon (ou de son vol en boulet), du toboggan (à la sortie du tube) ou de sa
    // téléportation, pour exploser à l'air libre.
    void LeaveHidingPlaces()
    {
        if (InKennel) LeaveKennel(true);
        if (Teleporting) EndTeleport(true);
        if (Sliding)
        {
            StopSlideSound();
            LeaveToboggan(true);
        }
        if (InCannon) LeaveCannon(true);
        if (CannonFlying) Land();
    }

    // ================= Fermeture éclair de Mirkov (GDD 3.1, V0.6.13) =================

    // Un autre joueur clique sur la fermeture éclair dans le dos de Mirkov : le son Zip, puis une explosion qui tue tous les
    // joueurs à 5 mètres ou moins (membres qui explosent et mare de sang). Messages : ZP|joueur -> ZX|joueur|x|y|z.
    public const float ZipperBlastRadius = 5f, ZipperBlastDelay = 0.7f;

    public void PullZipper(string ownerId)
    {
        if (status.Dead || ownerId == net.MyId) return;
        Gesture(PlayerGesture.Use);
        net.ToHost("ZP|" + ownerId);
    }

    void OnZipperPulled(string ownerId)
    {
        if (phase == Phase.GameOver || !net.Roster.TryGetValue(ownerId, out var info) || info.character != MirkovZipper.Skin) return;
        foreach (var p in PlayerPresence.All)
        {
            if (p == null || p.PlayerId != ownerId || !p.Alive) continue;
            Vector3 c = p.Position;
            net.ToAll("ZX|" + ownerId + "|" + NetworkGame.F(c.x) + "|" + NetworkGame.F(c.y) + "|" + NetworkGame.F(c.z));
            return;
        }
    }

    System.Collections.IEnumerator ZipperBlast(Vector3 center)
    {
        GameAudio.Play3D("zipper", center + Vector3.up * 0.3f, 1f, 30f, 0f);
        yield return new WaitForSeconds(ZipperBlastDelay);
        if (!net.InGame || phase == Phase.GameOver) yield break;
        bool any = false;
        foreach (var p in new List<PlayerPresence>(PlayerPresence.All))
        {
            if (p == null || !p.Alive || Vector3.Distance(p.Position, center) > ZipperBlastRadius) continue;
            bool local = p == presence;
            if (local && (status.Dead || Godmode)) continue;
            if (local) LeaveHidingPlaces();
            else if (p.TryGetComponent(out RemotePlayer rp)) rp.RevealBody();
            if (p.TryGetComponent(out CharacterAvatar av) && av.Explode(p.transform.position))
            {
                BlowUp(p.transform.position);
                any = true;
            }
            if (local) KillLocal("une fermeture éclair");
        }
        if (!any) BlowUp(center);
    }

    // Chaque client fait exploser les personnages encore en vie chez lui (purement visuel) ; un joueur distant caché
    // (niche, Canon, toboggan, téléportation) réapparaît là où il est pour exploser. Les morts n'explosent pas.
    void ExplodePlayers()
    {
        foreach (var p in new List<PlayerPresence>(PlayerPresence.All))
        {
            if (p == null || !p.Alive || !p.TryGetComponent(out CharacterAvatar av)) continue;
            if (p.TryGetComponent(out RemotePlayer rp)) rp.RevealBody();
            Vector3 center = p.transform.position;
            if (!av.Explode(center)) continue;
            BlowUp(center);
        }
    }

    static void BlowUp(Vector3 at)
    {
        GameAudio.Play3D("reveil_boom", at, 1f, 40f, 0.05f);
        Vector3 ground = Physics.Raycast(at, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point : at + Vector3.down;
        Fx.Explosion(at, ground, Gibs.Blood);
        Fx.Burst(at, Gibs.Blood, 45, 7f, 0.07f, 1.4f, 1.8f);
        // La mare de sang sous le corps, et des éclaboussures autour.
        BloodMarks.Stamp(BloodMarks.Kind.Pool, at, Random.Range(0f, 360f), 2.6f);
        for (int k = 0; k < 6; k++)
        {
            Vector2 o = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.6f);
            BloodMarks.Stamp(BloodMarks.Kind.Drop, at + new Vector3(o.x, 0f, o.y), Mathf.Atan2(o.x, o.y) * Mathf.Rad2Deg, Random.Range(0.4f, 0.8f));
        }
        Camera cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, at);
            if (d < 12f) OrbitCamera.Shake(Mathf.Lerp(0.9f, 0.15f, d / 12f));
        }
    }

    void OnRestart()
    {
        ResetReverseTeleporters();
        quotaFailed = false;
        hud.HideGameOver();
        dropped.Clear();
        status.ClearInventory();
        ResetSatchel();
        GiveStartingItems();
        pendingPickups = 0;
        ClearNotes();
        LeaveKennel(false);
        // Nouvelle partie : les Balises posées disparaissent.
        beacons.Clear();
        bellObsession = -1;
        ResetHunger();
        ReviveLocal(SpawnPoint(), GameRules.MaxHp);
    }

    // ================= Réception =================

    public void HandleMessage(string from, string[] f, string raw)
    {
        bool host = net.IsHost;
        if (HandleRejoinMessage(from, f, host)) return;
        if (HandleZoneMessage(from, f, host)) return;
        if (HandleCannonMessage(from, f, host)) return;
        if (HandleJetonMessage(from, f, host)) return;
        if (HandleSuperMoundMessage(from, f, host)) return;
        if (HandleHungerMessage(from, f, host)) return;
        if (HandleReverseMessage(from, f, host)) return;
        if (HandleSecretMessage(from, f, host)) return;
        if (HandleControlMessage(from, f, host)) return;
        if (HandleV732Message(from, f, host)) return;
        if (HandlePerfumeMessage(from, f, host)) return;
        if (HandleNewItemsMessage(from, f, host)) return;
        if (HandleV725Message(from, f, host)) return;
        switch (f[0])
        {
            case "G" when !host && f.Length >= 10:
            {
                Phase before = phase;
                seed = NetworkGame.I(f[1]);
                round = NetworkGame.I(f[2]);
                quota = NetworkGame.I(f[3]);
                progress = NetworkGame.I(f[4]);
                cash = NetworkGame.I(f[5]);
                phase = (Phase)Mathf.Clamp(NetworkGame.I(f[6]), 0, 2);
                timeLeft = NetworkGame.P(f[7]);
                experienceSubjects = NetworkGame.I(f[8]);
                ReadIds(f[9], brokenCases);
                if (f.Length >= 12) valueBoost = Mathf.Clamp(NetworkGame.P(f[11]), 1f, 3f);
                if (f.Length >= 14) zoneCount = Mathf.Max(1, NetworkGame.I(f[13]));
                if (f.Length >= 15) ReadIds(f[14], openedHubs);
                if (f.Length >= 17) ReadIds(f[16], activatedGlyphs);
                if (f.Length >= 19) ReadIds(f[18], brokenBridges);
                if (f.Length >= 20) itemZones = Mathf.Max(2, NetworkGame.I(f[19]));
                timerPaused = f.Length >= 21 && f[20] == "1";
                ApplySecretFlags(f.Length >= 22 ? NetworkGame.I(f[21]) : 0);
                if (f.Length >= 23) ApplyControlState(f[22]);
                ReadV083State(f);
                ApplyWorld();
                if (net.InGame)
                {
                    if (before != Phase.GameOver && phase == Phase.GameOver) OnGameOver();
                    else if (before == Phase.GameOver && phase != Phase.GameOver) OnRestart();
                }
                break;
            }
            case "WO":
                if (net.InGame) OnWipeOut();
                break;
            // ---------- Monticules ----------
            case "MD" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                if (mounds.ContainsKey(id) && !dugMounds.Contains(id) && !digEnds.ContainsKey(id))
                {
                    digEnds[id] = Time.time + GameRules.DigDuration;
                    noiseAt[from] = Time.time;
                    net.ToAll("MS|" + round + "|" + id);
                }
                else net.ToPeer(from, "MN|" + id);
                break;
            }
            case "MS" when f.Length >= 3:
                if (NetworkGame.I(f[1]) == round && mounds.TryGetValue(NetworkGame.I(f[2]), out var digMound) && digMound != null)
                    digMound.StartDigging();
                break;
            case "MN" when f.Length >= 2:
                if (localDig == NetworkGame.I(f[1])) EndLocalDig();
                break;
            case "MO" when f.Length >= 3:
                if (NetworkGame.I(f[1]) == round) OpenMound(NetworkGame.I(f[2]), true);
                break;
            case "ML" when !host && f.Length >= 3:
                if (NetworkGame.I(f[1]) != round) break;
                foreach (string s in f[2].Split(','))
                    if (s.Length > 0) OpenMound(NetworkGame.I(s), false);
                break;
            case "IL" when !host && f.Length >= 3:
                if (NetworkGame.I(f[1]) != round) break;
                foreach (string s in f[2].Split(','))
                    if (s.Length > 0)
                    {
                        // Gardé : ses zones pas encore générées ne doivent pas reposer un objet déjà ramassé.
                        picked.Add(NetworkGame.I(s));
                        RemoveItem(NetworkGame.I(s));
                    }
                break;
            case "IR" when f.Length >= 3:
                if (NetworkGame.I(f[1]) != round) break;
                if (items.TryGetValue(NetworkGame.I(f[2]), out var taken) && taken != null)
                    GameAudio.Play3D(Items.IsDuck(taken.Type) ? "duck" : "pop", taken.transform.position, 0.9f, 15f, 0.1f);
                picked.Add(NetworkGame.I(f[2]));
                RemoveItem(NetworkGame.I(f[2]));
                break;
            case "PK" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                if (items.TryGetValue(id, out var it) && it != null && !picked.Contains(id))
                {
                    picked.Add(id);
                    noiseAt[from] = Time.time;
                    // Ramasser un objet volé par un Pion : il attaque sur-le-champ.
                    if (dropped.TryGetValue(id, out var drop) && drop.stolenBy >= 0
                        && entities.TryGetValue(drop.stolenBy, out var thief) && thief is Pion pion)
                        pion.Provoke(from);
                    net.ToAll("IR|" + round + "|" + id);
                    net.ToPeer(from, "GV|" + (int)it.Type);
                }
                else net.ToPeer(from, "GV|0");
                break;
            }
            case "GV" when f.Length >= 2:
            {
                pendingPickups = Mathf.Max(0, pendingPickups - 1);
                var type = (ItemType)NetworkGame.I(f[1]);
                if (type == ItemType.Sacoche)
                {
                    GainSatchel();
                    break;
                }
                if (type != ItemType.None && !status.Dead)
                {
                    // V0.7.11 (7.16) : un Os ramassé avec le Sac à Os (qui a de la place) va dans le sac.
                    if (type == ItemType.Os && BoneBagSlot() >= 0 && BagBones < Items.BoneBagMax) AddBagBones(1);
                    else status.Add(type);
                    AbsorbBones();
                }

                break;
            }
            case "BY" when host && f.Length >= 2:
            {
                ItemDef def = Items.Get(NetworkGame.I(f[1]));
                if (def == null || def.buyPrice <= 0) break;
                // Le Téléporteur Inversé ne s'achète qu'une fois par Hub (celui du Terminal où il est acheté).
                int buyHub = f.Length >= 3 ? Mathf.Max(1, NetworkGame.I(f[2])) : 1;
                if (def.type == ItemType.TeleporteurInverse && reversePads.ContainsKey(buyHub))
                {
                    net.ToPeer(from, "BO|0|" + (int)def.type + "|" + cash + "|owned");
                    break;
                }
                // En godmod, l'hôte achète pour 0 gold.
                int price = from == net.MyId && Godmode ? 0 : def.buyPrice;
                if (cash >= price)
                {
                    cash -= price;
                    if (def.type == ItemType.TeleporteurInverse) net.ToAll("VN|" + buyHub);
                    Log("Le sujet {0} a acheté {1} pour {2}.", NameOf(from), Loc.Tr(def.frName), Loc.Pr(price));
                    BroadcastState();
                    net.ToPeer(from, "BO|1|" + (int)def.type + "|" + cash);
                }
                else net.ToPeer(from, "BO|0|" + (int)def.type + "|" + cash);
                break;
            }
            case "BO" when f.Length >= 4:
            {
                bool ok = f[1] == "1";
                ItemDef def = Items.Get(NetworkGame.I(f[2]));
                if (ok && def != null && def.inventory) status.Add(def.type);
                if (ok && def != null && def.type == ItemType.Balise) tutorialBought++;
                // V0.7.11 (7.9) : le Parfum Odorant parfume l'acheteur pendant 8 minutes (rien dans l'inventaire).
                if (ok && def != null && def.type == ItemType.ParfumOdorant) StartPerfume();

                GameAudio.Play2D(ok ? "register" : "error", 0.7f, 0f, ok ? 1.15f : 1f);
                terminal.OnBuyResult(ok, def, NetworkGame.I(f[3]), f.Length >= 5 && f[4] == "owned");
                break;
            }
            case "TU" when host && f.Length >= 2:
            {
                int held = TerminalHubOf(from);
                if (f[1] == "1")
                {
                    int hub = f.Length >= 3 ? NetworkGame.I(f[2]) : 0;
                    if (!TerminalBusyFor(from, hub))
                    {
                        // Un joueur n'occupe qu'un Terminal à la fois.
                        if (held >= 0 && held != hub) net.ToAll("TS|" + held + "|");
                        terminalGrantedAt[hub] = Time.time;
                        net.ToAll("TS|" + hub + "|" + from);
                        net.ToPeer(from, "TG|1");
                    }
                    else net.ToPeer(from, "TG|0");
                }
                else if (held >= 0) net.ToAll("TS|" + held + "|");
                break;
            }
            case "TG" when f.Length >= 2:
                if (f[1] == "1" && !status.Dead && phase != Phase.GameOver) terminal.Open();
                else if (f[1] == "1") ReleaseTerminal();
                else hud.Toast(Loc.T("Un autre sujet utilise déjà le Terminal"));
                break;
            // "TS|" : tous les Terminaux libres ; "TS|hub|joueur" : occupant du Terminal d'un Hub (vide : libre).
            case "TS" when f.Length >= 2:
                if (f.Length >= 3)
                {
                    int hub = NetworkGame.I(f[1]);
                    if (f[2].Length > 0) terminalUsers[hub] = f[2];
                    else terminalUsers.Remove(hub);
                }
                else terminalUsers.Clear();
                UpdateScreens();
                break;
            case "RV" when host && f.Length >= 2:
            {
                string target = f[1];
                if (target == from || !net.Roster.ContainsKey(target) || IsDeadForHost(from) || !IsDeadForHost(target)) break;
                net.ToAll("RA|" + target + "|" + from + "|" + (f.Length >= 3 ? f[2] : "1"));
                Log("Le sujet {0} a été réanimé par {1}.", NameOf(target), NameOf(from));
                if (net.Remotes.TryGetValue(target, out var rp)) rp.SetStatus(AnimState.Idle, 1, 0);
                break;
            }
            case "RA" when f.Length >= 3:
            {
                int at = f.Length >= 4 ? NetworkGame.I(f[3]) : 1;
                GameAudio.Play3D("revive", KennelSpawn(f[1], at), 0.9f, 30f, 0f);
                if (f[1] == net.MyId && status.Dead && phase != Phase.GameOver)
                {
                    ReviveLocal(KennelSpawn(net.MyId, at), 1);
                    hud.Toast(Loc.F("{0} vous a réanimé !", NameOf(f[2])));
                }
                break;
            }
            case "DE" when host && f.Length >= 2:
                if (f.Length >= 3) RecordNightmareKill(NetworkGame.I(f[2]));
                StatsOf(from).deaths++;
                net.ToAll(StatsMsg());
                // V0.7.25 (EE5) : tué par le téléphone piégé.
                if (f[1] == TrappedPhoneCause) Log("Le joueur {0} est décédé de mort naturelle provoquée.", NameOf(from));
                else if (f[1] == DespairCause) Log("Le joueur {0} est mort de désespoir.", NameOf(from));
                else Log("Le sujet {0} est mort par {1}.", NameOf(from), Loc.Tr(f[1]));
                break;
            case "DK" when f.Length >= 4:
                if (from != net.MyId) PlayDistantDeath(new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3])));
                break;
            case "SC" when f.Length >= 3:
                // L'hôte tient déjà ses statistiques à jour.
                if (host) break;
                statsRound = NetworkGame.I(f[1]);
                roundStats.Clear();
                foreach (string entry in f[2].Split(';'))
                {
                    string[] p = entry.Split(',');
                    if (p.Length >= 3) roundStats[p[0]] = new RoundStats { golds = NetworkGame.I(p[1]), deaths = NetworkGame.I(p[2]) };
                }
                UpdateScreens();
                break;
            case "LG" when raw.Length > 3:
                logs.Add(raw.Substring(3));
                if (logs.Count > GameRules.LogLines) logs.RemoveRange(0, logs.Count - GameRules.LogLines);
                UpdateScreens();
                break;

            // ---------- Post-It ----------
            case "PP" when host && f.Length >= 8:
            {
                noiseAt[from] = Time.time;
                string text = SanitizeNote(f[7]);
                // Mots interdits (15.2, V0.7.10) : déjà refusés à la saisie ; l'hôte ignore un Post-It qui en contiendrait un.
                if (text.Length == 0 || ForbiddenWords.Contains(text)) break;
                int id = nextNoteId++;
                string msg = "PA|" + id + "|" + f[1] + "|" + f[2] + "|" + f[3] + "|" + f[4] + "|" + f[5] + "|" + f[6] + "|" + text;
                noteMessages[id] = msg;
                notePlacedAt[id] = Time.time;
                net.ToAll(msg);
                break;
            }
            case "PA" when f.Length >= 9:
            {
                int id = NetworkGame.I(f[1]);
                if (notes.ContainsKey(id)) break;
                var pos = new Vector3(NetworkGame.P(f[2]), NetworkGame.P(f[3]), NetworkGame.P(f[4]));
                var normal = new Vector3(NetworkGame.P(f[5]), NetworkGame.P(f[6]), NetworkGame.P(f[7])).normalized;
                notes[id] = PostItNote.Create(notesRoot, id, pos, normal, SanitizeNote(f[8]));
                GameAudio.Play3D("postit", pos, 0.7f, 12f, 0.1f);
                break;
            }
            case "PD" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                // Pas de retrait pendant les 2 secondes qui suivent la pose.
                if (notePlacedAt.TryGetValue(id, out float placed) && Time.time - placed < Items.PostItLockSeconds) break;
                notePlacedAt.Remove(id);
                if (noteMessages.Remove(id)) net.ToAll("PX|" + id);
                break;
            }
            case "PX" when f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                if (notes.TryGetValue(id, out var note) && note != null)
                {
                    GameAudio.Play3D("postit", note.transform.position, 0.6f, 12f, 0.1f, 0.8f);
                    Destroy(note.gameObject);
                }
                notes.Remove(id);
                break;
            }

            // ---------- Balises ----------
            case "BN" when host && f.Length >= 4:
            {
                noiseAt[from] = Time.time;
                var kind = f.Length >= 5 ? (DeviceKind)Mathf.Clamp(NetworkGame.I(f[4]), 0, (int)Beacon.MaxKind) : DeviceKind.Beacon;
                var pos = new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3]));
                int placedId = PlaceDevice(kind, pos, f.Length >= 6 ? NetworkGame.P(f[5]) : Random.Range(0f, 360f), from, f.Length >= 7 && f[6] == "1");
                OfferToPions(placedId, kind, pos);
                // V0.7.22 (8.11) : une Balise posée près d'un Jeton Noir.
                if (kind == DeviceKind.Beacon) JetonsOnBeaconPlaced(placedId, pos);
                break;
            }
            // BV : appareil déjà posé (joueur qui arrive), sans animation.
            case "BW" when f.Length >= 5:
            case "BV" when f.Length >= 5:
            {
                bool live = f[0] == "BW";
                var pos = new Vector3(NetworkGame.P(f[2]), NetworkGame.P(f[3]), NetworkGame.P(f[4]));
                var kind = f.Length >= 6 ? (DeviceKind)Mathf.Clamp(NetworkGame.I(f[5]), 0, (int)Beacon.MaxKind) : DeviceKind.Beacon;
                float yaw = f.Length >= 7 ? NetworkGame.P(f[6]) : float.NaN;
                string placer = f.Length >= 8 ? f[7] : "";
                // 9e champ : 1 (boule à facettes au plafond) ou longueur de la chaîne d'une Cloche suspendue (V0.6.13).
                float hang = f.Length >= 9 ? NetworkGame.P(f[8]) : 0f;
                Beacon placedDevice = beacons.Add(NetworkGame.I(f[1]), pos, kind, yaw, hang > 0f, Beacon.IsBellKind(kind) ? hang : 0f);
                if (live && placer.Length > 0) GameAudio.Play3D("pop", pos, 0.8f, 15f, 0.1f, 0.8f);
                OnDevicePlaced(placedDevice, placer, live);
                break;
            }
            case "BG" when host && f.Length >= 2:
            {
                int id = NetworkGame.I(f[1]);
                Beacon device = beacons.Get(id);
                // V0.7.30 : un Canon posé ne se ramasse plus.
                if (device != null && device.Kind != DeviceKind.Canon && beaconMessages.Remove(id))
                {
                    noiseAt[from] = Time.time;
                    net.ToAll("BZ|" + id);
                    net.ToPeer(from, "GV|" + (int)device.Item);
                    OnOfficeDevicePicked(id);
                }
                else net.ToPeer(from, "GV|0");
                break;
            }
            case "BZ" when f.Length >= 2:
            {
                Beacon b = beacons.Get(NetworkGame.I(f[1]));
                if (b != null) GameAudio.Play3D("pop", b.transform.position, 0.8f, 15f, 0.1f);
                // V0.7.30 : un Canon détruit libère sa place (le joueur qui était dedans en ressort, UpdateInsideCannon).
                cannonOccupants.Remove(NetworkGame.I(f[1]));
                beacons.Remove(NetworkGame.I(f[1]));
                break;
            }

            // ---------- Rasput ----------
            case "JO" when host:
                if (rasputMood != Rasput.Mood.Closed) break;
                if (phase != Phase.Running && !InTutorial) net.ToPeer(from, "JN|0");
                else if (Time.time < rasputCooldownUntil) net.ToPeer(from, "JN|1");
                else
                {
                    rasputActiveAt = Time.time;
                    SetRasput(Rasput.Mood.Open);
                }
                break;
            case "JS" when host && f.Length >= 2:
            {
                var sold = (ItemType)NetworkGame.I(f[1]);
                ItemDef def = Items.Get(sold);
                if (def == null) break;
                // Une peluche vaut une part du quota de la manche en cours.
                // V0.7.27 : le Sac à Os se vend avec ses Os, comme si chacun était vendu (le type reçu porte leur nombre ; Items.Get le
                // ramène au Sac vide, qui ne valait rien : les Os disparaissaient sans rien rapporter).
                int value = Items.SellValue(sold, quota);
                progress += value;
                cash += value;
                if (sold == ItemType.Os) tutorialSold++;
                StatsOf(from).golds += value;
                net.ToAll(StatsMsg());
                if (Items.IsBoneBag(sold))
                    LogN(Items.BonesIn(sold), "Le sujet {0} a vendu {1} Os pour {2}.|Le sujet {0} a vendu {1} Os pour {2}.", NameOf(from), Items.BonesIn(sold).ToString(), Loc.Pr(value));
                else Log("Le sujet {0} a vendu {1} pour {2}.", NameOf(from), Loc.Tr(def.frName), Loc.Pr(value));
                BroadcastState();
                // Un achat le rend heureux (3 s de sourire) et le calme.
                rasputActiveAt = Time.time;
                rasputSmileUntil = Time.time + GameRules.RasputSmile;
                SetRasput(Rasput.Mood.Open);
                break;
            }
            case "JE" when host:
                if (rasputMood == Rasput.Mood.Open) SetRasput(Rasput.Mood.Angry);
                else if (rasputMood == Rasput.Mood.Angry)
                {
                    // Coup de tête mortel, puis il rentre dans sa boîte : 5 s avant de pouvoir le rappeler.
                    rasputCooldownUntil = Time.time + GameRules.RasputCooldown;
                    rasputSmileUntil = 0f;
                    rasputKills++;
                    SetRasput(Rasput.Mood.Closed, from);
                    net.ToPeer(from, "JK");
                }
                break;
            case "JX" when f.Length >= 5:
                foreach (var p in rasputs) if (p != null)
                {
                    p.SetState((Rasput.Mood)Mathf.Clamp(NetworkGame.I(f[1]), 0, 2), f[2] == "1", f[3]);
                    p.SetKills(NetworkGame.I(f[4]));
                }
                break;
            case "JK":
                if (!status.Dead && !Invincible)
                {
                    // Droit dans les yeux de Rasput, puis la mort (la caméra ne quitte le corps qu'après).
                    KillCam.Kill(NearestRasput(), GameRules.RasputStareDuration, player.transform);
                    KillLocal("Rasput", GameRules.RasputStareDuration);
                    // V0.9.2 (14) : Rasput_Tuer, entendu du joueur tué seulement.
                    GameAudio.Play2D("rasput_tuer", 1f);
                }
                break;
            case "JN" when f.Length >= 2:
                GameAudio.Play2D("error", 0.35f);
                break;

            // ---------- Boîtiers de verre des glyphes (V0.7.9 : pairs ou impairs) ----------
            case "OB" when host && f.Length >= 3:
            {
                int glyphId = NetworkGame.I(f[1]);
                Glyph glyph = FindGlyph(glyphId);
                // En godmod, l'hôte brise aussi un boîtier sans Clé.
                bool god = from == net.MyId && Godmode;
                bool ok = glyph != null && glyph.Boxed && phase != Phase.GameOver && (god || NetworkGame.I(f[2]) >= 0) && !brokenCases.Contains(glyphId);
                net.ToPeer(from, "OU|" + (ok ? f[2] : "-2"));
                if (!ok) break;
                brokenCases.Add(glyphId);
                // V0.7.3 (Note 04) : rien n'est écrit sur l'Écran des Logs.
                UpdateDoors(true);
                BroadcastState();
                break;
            }
            case "FP" when f.Length >= 5:
            {
                var at = new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3]));
                StampPaws(at, NetworkGame.P(f[4]));
                // V0.8.6 (14) : son Chute, entendu par tous, spatialisé.
                GameAudio.Play3D("chute", at, 1f, 30f, 0.05f);
                break;
            }
            // V0.8.4 : appui sur le Bouton Rouge du Hub 'hub' (BP : vers l'hôte ; BS : relayé à tous).
            case "BP" when host && f.Length >= 2:
                net.ToAll("BS|" + NetworkGame.I(f[1]));
                break;
            case "BS" when f.Length >= 2:
            {
                int h = NetworkGame.I(f[1]);
                if (h < 1 || h > hubs.Count || hubs[h - 1] == null || hubs[h - 1].buttonAnchor == null || player == null) break;
                // Entendu seulement des joueurs présents dans ce Hub, spatialisé depuis le bouton.
                if (WorldBuilder.HubAt(player.transform.position) != h) break;
                // Sans variation de hauteur : sa durée est exactement celle de la montée de la porte (HubDoor).
                GameAudio.Play3D("bouton_rouge", hubs[h - 1].buttonAnchor.position + Vector3.up, 1f, 40f, 0f);
                break;
            }
            case "HB" when host && f.Length >= 2:
            {
                int h = NetworkGame.I(f[1]);
                if (h < 2 || h > hubs.Count || openedHubs.Contains(h) || phase == Phase.GameOver) break;
                openedHubs.Add(h);
                OnHubButtonV083(h);
                UpdateDoors(true);
                BroadcastState();
                break;
            }
            case "OU" when f.Length >= 2:
            {
                int slot = NetworkGame.I(f[1]);
                if (slot >= 0 && slot < GameRules.MaxInventorySize && status[slot] == ItemType.Cle)
                    status.RemoveAt(slot);
                else if (slot == -2) hud.Toast(Loc.T("Ce boîtier ne peut pas être brisé."));
                break;
            }

            // ---------- Aboiements ----------
            case "BK" when host && f.Length >= 2:
            {
                noiseAt[from] = Time.time;
                // Note 12 du chapitre 3.1 (V0.6.8) : les Cauchemars à 15 m ou moins se tournent vers celui qui aboie.
                foreach (var p in PlayerPresence.All)
                    if (p != null && p.PlayerId == from)
                        foreach (var e in entities.Values) if (e != null) e.HearBark(p);
                // V0.7 (Pion, 8.4) : un double aboiement près d'un Pion curieux peut le faire fuir.
                bool twiceHost = hostLastBark.TryGetValue(from, out float lastHostBark) && Time.time - lastHostBark <= AttentionBarkWindow;
                hostLastBark[from] = Time.time;
                if (twiceHost) ScarePions(from);
                float pitch = Mathf.Clamp(NetworkGame.P(f[1]), 0.9f, 1.1f);
                bool megaphone = f.Length >= 3 && f[2] == "1";
                PeerNet.Broadcast("BA|" + from + "|" + NetworkGame.F(pitch) + (megaphone ? "|1" : ""));
                // L'hôte l'entend aussi (son propre aboiement est déjà joué).
                if (from != net.MyId && net.Remotes.TryGetValue(from, out var hostHeard) && hostHeard != null)
                {
                    PlayBark(hostHeard.transform, pitch, megaphone);
                    if (megaphone) MegaphoneWave(hostHeard.transform, from);
                    HeardBark(from);
                }
                // Les entités de type "normale" dans le cône sont repoussées (hôte).
                if (megaphone) ShoveEntitiesFrom(from);
                break;
            }
            case "ZP" when host && f.Length >= 2:
                OnZipperPulled(f[1]);
                break;
            case "ZX" when f.Length >= 5:
                StartCoroutine(ZipperBlast(new Vector3(NetworkGame.P(f[2]), NetworkGame.P(f[3]), NetworkGame.P(f[4]))));
                break;
            case "BA" when f.Length >= 3:
                if (f[1] != net.MyId && net.Remotes.TryGetValue(f[1], out var barker) && barker != null)
                {
                    bool megaphone = f.Length >= 4 && f[3] == "1";
                    PlayBark(barker.transform, NetworkGame.P(f[2]), megaphone);
                    if (megaphone) MegaphoneWave(barker.transform, f[1]);
                    HeardBark(f[1]);
                }

                break;

            // ---------- Gestes (ramasser, poser, utiliser, manger) ----------
            case "GE" when host && f.Length >= 2:
            {
                int g = NetworkGame.I(f[1]);
                if (g <= (int)PlayerGesture.Bark || g > (int)PlayerGesture.Eat) break;
                PeerNet.Broadcast("GS|" + from + "|" + g);
                if (from != net.MyId && net.Remotes.TryGetValue(from, out var gesturer) && gesturer != null
                    && gesturer.TryGetComponent(out CharacterAvatar ga))
                {
                    ga.PlayGesture((PlayerGesture)g);
                    if (g == (int)PlayerGesture.Eat) PlayEatSound(gesturer.transform);
                }
                break;
            }
            case "GS" when f.Length >= 3:
                if (f[1] != net.MyId && net.Remotes.TryGetValue(f[1], out var other) && other != null
                    && other.TryGetComponent(out CharacterAvatar oa))
                {
                    oa.PlayGesture((PlayerGesture)NetworkGame.I(f[2]));
                    if (NetworkGame.I(f[2]) == (int)PlayerGesture.Eat) PlayEatSound(other.transform);
                }
                break;

            // ---------- Passer la manche ----------
            case "SK" when host:
            {
                if (phase != Phase.Running || progress < quota) break;
                // Bouton Skip (V0.6) : des confettis explosent joyeusement à côté de lui, chez tous.
                if (f.Length >= 2 && NetworkGame.I(f[1]) > 0) net.ToAll("SX|" + f[1]);
                // 10 croquettes par tranche complète de 10 secondes restant au Compteur de Temps ; V0.8.8 : 300 au plus.
                int bonus = Mathf.Min(GameRules.SkipBonusMax, Mathf.FloorToInt(timeLeft / GameRules.SkipBonusSlice) * GameRules.SkipBonusPerSlice);
                cash += bonus;
                LogN(bonus, "Le sujet {0} passe la manche {1} : {2} ajoutée à la gamelle.|Le sujet {0} passe la manche {1} : {2} ajoutées à la gamelle.",
                    NameOf(from), round.ToString(), Loc.Pr(bonus));
                EndRound();
                break;
            }
            case "SX" when f.Length >= 2:
            {
                int h = NetworkGame.I(f[1]);
                if (h >= 1 && h <= skipButtons.Count && skipButtons[h - 1] != null)
                {
                    Transform at = skipButtons[h - 1].transform;
                    foreach (float side in new[] { -1f, 1f })
                        Fx.CircusConfetti(at.position + at.right * side * 0.9f + Vector3.down * 0.8f);
                }
                break;
            }

            // ---------- Entités ----------
            case "EN" when !host && f.Length >= 3:
                ReceiveEntities(NetworkGame.D(f[1]), f[2]);
                break;
            case "LK" when host && f.Length >= 3:
                if (entities.TryGetValue(NetworkGame.I(f[1]), out var watched) && watched is Reine watchedReine && watched.TargetId == from)
                    watchedReine.Watched = f[2] == "1";
                else if (watched is Fou watchedFou) watchedFou.SetLooking(from, f[2] == "1");
                else if (watched is Cavalier watchedCav && watched.TargetId == from) watchedCav.Watched = f[2] == "1";
                else if (watched is Pion watchedPion) watchedPion.SetLooking(from, f[2] == "1");
                break;
            // V0.7.30 (8.15) : un joueur prend le canard à roulettes d'un Pion Roi des Canards.
            case "RD" when host && f.Length >= 2:
                HandleRollingDuck(from, NetworkGame.I(f[1]));
                break;
            case "RC" when f.Length >= 3:
            {
                int roiId = NetworkGame.I(f[1]);
                if (f[2] != "1") { if (chainedBy == roiId) ReleaseChain(); break; }
                // Invincible (godmod, /tp, boule d'énergie) : la chaîne se rompt aussitôt.
                if (status.Dead || Invincible || Teleporting) { net.ToHost("RB|" + roiId); break; }
                chainedBy = roiId;
                chainedAt = Time.time;
                chainPresses = 0;
                chainPressesNeeded = f.Length >= 4 ? Mathf.Max(1, NetworkGame.I(f[3])) : GameRules.RoiBreakPresses;
                break;
            }
            case "RB" when host && f.Length >= 2:
                if (entities.TryGetValue(NetworkGame.I(f[1]), out var chainer) && chainer is Roi chainRoi) chainRoi.BreakFree(from);
                break;
            case "FS" when f.Length >= 4:
                // Le Fou prend votre place : vous voilà à la sienne, la vue secouée en zoom, sous une pluie de confettis.
                if (!status.Dead && !Invincible && !Teleporting)
                {
                    var feet = new Vector3(NetworkGame.P(f[1]), NetworkGame.P(f[2]), NetworkGame.P(f[3]));
                    player.Teleport(feet + Vector3.up * 0.95f, player.transform.eulerAngles.y);
                    OrbitCamera.ZoomPunch();
                    Fx.CircusConfetti(feet);
                }
                break;
            case "NV" when f.Length >= 3:
                if (!status.Dead && !Invincible && !Teleporting)
                {
                    bool untilAimed = f.Length >= 4 && f[3] == "1";
                    // Déjà visé, juste avant un tir : un autre Pion qui sort son arme ne détourne pas son regard.
                    if (untilAimed && lockLookEntity >= 0 && !lockLookUntilAimed && Time.time < lockLookUntil) break;
                    lockLookEntity = NetworkGame.I(f[1]);
                    lockLookSince = Time.time;
                    lockLookUntil = Time.time + NetworkGame.P(f[2]);
                    lockLookUntilAimed = untilAimed;
                }
                break;
            case "DF" when f.Length >= 2:
                if (status.Dead || Invincible || Teleporting) break;
                player.Immobilize(NetworkGame.P(f[1]));
                // Saisi par un Cauchemar ou une Sanction : le coup mortel suit, la caméra est déjà sur son visage. La Tour, elle, charge
                // de loin : le regard du joueur, qui n'a plus la main, se tourne vite vers elle ; son visage vient à l'impact.
                if (f.Length >= 3 && !InTutorial && !WorldBuilder.IsInHub(player.transform.position)
                    && entities.TryGetValue(NetworkGame.I(f[2]), out var captor) && FilmsKill(captor))
                {
                    if (captor.Kind != EntityKind.Tour) KillCam.Capture(captor, NetworkGame.P(f[1]), player.transform);
                    else
                    {
                        lockLookEntity = captor.Id;
                        lockLookSince = Time.time;
                        lockLookUntil = Time.time + NetworkGame.P(f[1]);
                        lockLookUntilAimed = false;
                    }
                }
                break;
            case "EH" when f.Length >= 6:
            {
                if (status.Dead || Invincible || Teleporting) break;
                var from2 = new Vector3(NetworkGame.P(f[2]), player.transform.position.y, NetworkGame.P(f[3]));
                entities.TryGetValue(f.Length >= 7 ? NetworkGame.I(f[6]) : -1, out var hitter);
                var hitKind = (EntityKind)NetworkGame.I(f[5]);
                // Le Réveil blesse aussi dans le Hub.
                // V0.7.29 : un Pion Amélioré est nommé d'après sa variante (Le Pion Nerveux).
                string hitName = hitter is Pion hitPion ? hitPion.DisplayName : EntityName(hitKind);
                DamageLocal(NetworkGame.I(f[1]), hitName, hitter, hitKind == EntityKind.Reveil);
                if (!status.Dead && NetworkGame.P(f[4]) > 0f) player.Knockback(player.transform.position - from2, NetworkGame.P(f[4]));
                break;
            }
            case "TA":
                if (!status.Dead) GameAudio.Play2D("tour_alert", 0.8f);
                break;
            case "KL" when host && f.Length >= 2:
                net.ToAll("EK|" + f[1]);
                break;
            case "EK" when f.Length >= 2:
                if (entities.TryGetValue(NetworkGame.I(f[1]), out var killer) && killer != null) killer.PlayKillSound();
                break;
            // Trajet d'une téléportation : l'hôte le relaie à tous avec l'identifiant de son auteur.
            case "TJ" when host && f.Length >= 6:
                net.ToAll("TP|" + from + raw.Substring(2));
                break;
            // TP|auteur|couleur|heure de départ|x|y|z|...
            case "TP" when f.Length >= 7:
                if (f[1] != net.MyId && net.Remotes.TryGetValue(f[1], out var traveller) && traveller != null)
                {
                    var tpPath = new List<Vector3>();
                    for (int i = 4; i + 2 < f.Length; i += 3)
                        tpPath.Add(new Vector3(NetworkGame.P(f[i]), NetworkGame.P(f[i + 1]), NetworkGame.P(f[i + 2])));
                    traveller.PlayTeleport(tpPath, NetworkGame.I(f[2]), NetworkGame.D(f[3]));
                }
                break;
            case "HL" when host && f.Length >= 2:
                net.ToAll("EW|" + f[1]);
                break;
            case "EW" when f.Length >= 2:
                if (entities.TryGetValue(NetworkGame.I(f[1]), out var hurter) && hurter != null) hurter.PlayHurtSound();
                break;
            case "NZ" when host:
                noiseAt[from] = Time.time;
                break;
            case "PS" when f.Length >= 2:
            {
                // Le Pion vous vole un objet ramassable (le premier trouvé dans l'inventaire).
                int slot = -1;
                for (int i = 0; i < GameRules.MaxInventorySize && slot < 0; i++)
                    if (Items.Stealable(status[i])) slot = i;
                ItemType stolen = slot >= 0 && !status.Dead ? status.RemoveAt(slot) : ItemType.None;
                net.ToHost("PT|" + f[1] + "|" + (int)stolen);
                break;
            }
            case "PT" when host && f.Length >= 3:
            {
                int id = NetworkGame.I(f[1]);
                if (pendingSteals.TryGetValue(id, out var done))
                {
                    pendingSteals.Remove(id);
                    done((ItemType)NetworkGame.I(f[2]));
                }
                break;
            }
            case "DR" when host && f.Length >= 5:
            {
                var type = (ItemType)NetworkGame.I(f[1]);
                if (!Items.LeftOnDeath(type)) break;
                AddDropped(type, new Vector3(NetworkGame.P(f[2]), NetworkGame.P(f[3]), NetworkGame.P(f[4])), -1);
                break;
            }
            case "IA" when f.Length >= 6:
            {
                int id = NetworkGame.I(f[1]);
                var drop = new Dropped { type = (ItemType)NetworkGame.I(f[2]), pos = new Vector3(NetworkGame.P(f[3]), NetworkGame.P(f[4]), NetworkGame.P(f[5])) };
                if (f.Length >= 7) drop.stolenBy = NetworkGame.I(f[6]);
                if (items.ContainsKey(id) || drop.type == ItemType.None) break;
                dropped[id] = drop;
                items[id] = ItemPickup.Create(itemsRoot, id, drop.type, drop.pos);
                break;
            }
        }
    }


    bool IsDeadForHost(string id)
    {
        if (id == net.MyId) return status.Dead;
        return net.Remotes.TryGetValue(id, out var rp) && rp != null && rp.Dead;
    }

    string NameOf(string id) => net.Roster.TryGetValue(id, out var info) ? info.name : "?";
}
