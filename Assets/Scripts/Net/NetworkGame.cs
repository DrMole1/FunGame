using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Gère le lobby, la connexion (hôte / client), la liste des joueurs et la synchronisation des déplacements.
// La logique de partie (quota, objets, Terminal...) est dans GameSession.
// Protocole texte, champs séparés par '|' :
//   J|nom|teinte|skin|code|version    client -> hôte : je rejoins la partie (code : V0.8.1, pour revenir en cours de partie)
//   VS|version                        hôte -> client : sa version (GameRules.NetVersion), avant tout le reste ; différente : refus
//   P|id|nom|teinte|skin|chenil       hôte -> clients : un joueur est présent (ou a changé de skin)
//   K|skin                            client -> hôte : changement de skin en jeu
//   S|id|x|y|z|yaw|anim|pv|flags|t[|inclinaison]   état d'un joueur, t = heure d'envoi (canal rapide ; l'hôte relaie ceux des clients,
//                                     cf. PeerNet.jslib) ; dans sa niche (V0.8.1) : cap et inclinaison de sa caméra
//   L|id                              hôte -> clients : un joueur est parti
//   KK / FULL                         hôte -> client : expulsé / partie complète
// Les autres messages sont transmis à GameSession.
public class NetworkGame : MonoBehaviour
{
    public const string ObjectName = "NetworkManager";
    // Messages envoyés à tous par le joueur concerné, sans passer par une décision de l'hôte : un client n'est relié qu'à lui, il les
    // transmet donc aux autres (chute, tir et arrivée du Canon, mort au loin).
    static readonly HashSet<string> Relayed = new HashSet<string> { "FP", "CF", "CA", "DK" };
    // Client : l'hôte a annoncé la même version que la nôtre.
    bool hostVersionOk;
    // Client : dernier envoi de la demande J (0 : connexion pas encore ouverte).
    float joinSentAt;
    const float JoinRetryDelay = 1f;
    const string IdPrefix = "fungame-cube-";
    const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    const float SendInterval = 1f / 20f;
    // Image plus longue que ceci chez l'hôte : son onglet était probablement en arrière-plan.
    const float HostStallWarning = 3f;
    const float ConnectTimeout = 15f;
    // V0.7.30 : hôte déconnecté = tous les clients déconnectés. Un client qui ne reçoit plus rien de l'hôte pendant ce délai
    // (onglet fermé, plantage, coupure réseau : la fermeture WebRTC n'est pas toujours signalée) revient au lobby.
    const float HostSilenceTimeout = 15f;
    float lastHostDataAt;
    public const int FlagDead = 1, FlagSneak = 2, FlagTeleport = 4, FlagHidden = 8, FlagCannonball = 16, FlagTerminal = 32, FlagCorpseGone = 64;
    // V0.6.13 : Protocole en main, assis à l'arrivée dans la partie (il se relève), bras tendu vers un glyphe neutre.
    public const int FlagProtocol = 128, FlagSitting = 256, FlagGlyphArm = 512, FlagSeated = 1024;
    // V0.7.11 : document tenu (3 bits à partir de FlagDocumentShift : Protocole, Notice, Journaux), Lunettes PEACE portées, Sac à Os
    // dans le dos, Mégaphone en main.
    public const int FlagDocumentShift = 11, FlagGlasses = 1 << 14, FlagBoneBag = 1 << 15, FlagMegaphone = 1 << 16;
    // Nombre d'Os du Sac à Os (4 bits, 0 à 15).
    public const int FlagBonesShift = 17;
    // V0.7.31 : 4e bit du document tenu (Notice 2 = 8).
    public const int FlagDocumentHigh = 1 << 21;
    // V0.8.1 : dans sa niche (sa tête dépasse) ; le cap envoyé est alors celui de sa caméra, et son inclinaison suit en 11e champ.
    public const int FlagKennel = 1 << 22;

    enum State { Lobby, Hosting, Joining, InGame }

    public class PlayerInfo
    {
        public string name;
        public float hue;
        public int character;
        public int slot;
    }

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static NetworkGame Instance { get; private set; }

    State state = State.Lobby;
    bool isHost;
    string myId, hostId, roomCode, myName;
    // Pseudo laissé vide au lobby : le joueur porte le nom de son skin, et en change avec lui en cours de partie.
    bool nameFromSkin;
    float myHue, sendTimer, connectTimer;
    int mySkin;

    PlayerController localPlayer;
    CharacterLibrary library;
    LobbyUI ui;
    GameSession session;
    readonly Dictionary<string, PlayerInfo> roster = new Dictionary<string, PlayerInfo>();
    readonly Dictionary<string, RemotePlayer> remotes = new Dictionary<string, RemotePlayer>();

    public bool IsHost => isHost;
    public bool InGame => state == State.InGame;
    public string MyId => myId;
    // V0.8.3 (16.4) : code de la partie (vide en Solo) et identifiant de l'hôte (chat vocal).
    public string RoomCode => roomCode ?? "";
    public string HostId => hostId;
    public string MyName => myName;
    public int MySkin => mySkin;
    public int SkinCount => library.Count;
    // Noms des personnages (Perso 1 à 8, V0.4.8 : Perso 5 à 8), affichés dans les menus de choix du skin.
    static readonly string[] SkinNames = { "Snoops", "Grumble", "Princess", "Jerk", "Karen", "Peepoo", "Gladys", "Mirkov" };
    public string SkinName(int i) => i >= 0 && i < SkinNames.Length ? SkinNames[i] : "Perso " + (i + 1);
    public PlayerController LocalPlayer => localPlayer;
    // Type concret (et non IReadOnlyDictionary) : parcourir la liste, ses Keys ou ses Values à chaque image ne crée aucun
    // déchet mémoire (dans le navigateur, le ramasse-miettes fige le jeu à chaque passage). À ne pas modifier hors de NetworkGame.
    public Dictionary<string, PlayerInfo> Roster => roster;
    public IReadOnlyDictionary<string, RemotePlayer> Remotes => remotes;

#if UNITY_STANDALONE && !UNITY_EDITOR
    // Build Windows : même niveau de qualité graphique que la version navigateur ("High"), avant les réglages du jeu
    // (éclairage, ombres) qui s'y ajoutent.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void MatchWebQuality()
    {
        int high = System.Array.IndexOf(QualitySettings.names, "High");
        if (high >= 0) QualitySettings.SetQualityLevel(high, true);
        // V0.7.6 (14.1) : pas de barre de titre Windows : plein écran fenêtré, sans bordure (même si une fenêtre avait été
        // choisie à un lancement précédent ; "-windowed" en ligne de commande garde une fenêtre, pour les tests).
        if (CommandLine("-windowed").Length == 0)
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindObjectOfType<NetworkGame>() == null)
            new GameObject(ObjectName).AddComponent<NetworkGame>();
    }

    void Awake()
    {
        Instance = this;
        gameObject.name = ObjectName;
        VoiceChat.Attach(this);
        SerenityFx.Attach(gameObject);
        Application.runInBackground = true;

        localPlayer = FindObjectOfType<PlayerController>(true);
        library = localPlayer.GetComponent<CharacterLibrary>();
        SetLayerRecursive(localPlayer.gameObject, 2); // Ignore Raycast : invisible pour la visée et la caméra
        if (!localPlayer.TryGetComponent(out PlayerStatus _)) localPlayer.gameObject.AddComponent<PlayerStatus>();
        if (!localPlayer.TryGetComponent(out PlayerInteractor _)) localPlayer.gameObject.AddComponent<PlayerInteractor>();
        var presence = localPlayer.gameObject.AddComponent<PlayerPresence>();
        presence.IsLocal = true;

        session = gameObject.AddComponent<GameSession>();
        session.Init(this, localPlayer);

        mySkin = Mathf.Clamp(PlayerPrefs.GetInt("skin", 0), 0, Mathf.Max(0, library.Count - 1));
        ui = gameObject.AddComponent<LobbyUI>();
        string room = RoomFromUrl();
        ui.Init(this, PlayerPrefs.GetString("playerName", ""), room);
        ShowLobbyPreview();
#if UNITY_STANDALONE && !UNITY_EDITOR
        Debug.Log("Ligne de commande : partie " + (room.Length > 0 ? room : "-") + (CommandLine("-autojoin").Length > 0 ? ", rejointe aussitôt" : ""));
        if (room.Length > 0 && CommandLine("-autojoin").Length > 0) JoinGame(PlayerPrefs.GetString("playerName", ""), room);
        else if (CommandLine("-autohost").Length > 0) HostGame(PlayerPrefs.GetString("playerName", ""));
#endif
    }

    void Update()
    {
        if (state == State.Hosting || state == State.Joining)
        {
            connectTimer += Time.unscaledDeltaTime;
            // Demande renvoyée jusqu'à la réponse : un hôte .exe n'écoute la connexion qu'une image après son ouverture, et la première
            // demande, partie aussitôt, pouvait se perdre. L'hôte ignore celles d'un joueur déjà inscrit.
            if (state == State.Joining && joinSentAt > 0f && Time.unscaledTime - joinSentAt >= JoinRetryDelay) SendJoin();
            if (connectTimer > ConnectTimeout)
                ReturnToLobby(Loc.T("Délai de connexion dépassé. Réessayez."));
            return;
        }
        if (state != State.InGame) return;

        if (!isHost)
        {
            // Onglet du client lui-même figé un moment : on ne compte pas ce temps-là.
            if (Time.unscaledDeltaTime > 1f) lastHostDataAt = Time.unscaledTime;
            else if (Time.unscaledTime - lastHostDataAt > HostSilenceTimeout)
            {
                ReturnToLobby(Loc.T("La connexion avec l'hôte a été perdue."));
                return;
            }
        }

        // Le navigateur fige un onglet en arrière-plan : chez l'hôte, La Reine et le relais s'arrêtent pour tous.
        if (isHost && roster.Count > 1 && Time.unscaledDeltaTime > HostStallWarning)
            session.Toast(Loc.T("Votre onglet était en arrière-plan : la partie était figée pour les autres joueurs. Gardez-le au premier plan."));

        Transform t = localPlayer.transform;
        // Tombé hors du monde (sous la fosse la plus profonde de sa zone : nZone x 4 m) : retour au Hub.
        // V0.7.19 (Note 01) : un personnage mort (tombé dans un ravin) y reste : pas de retour au Hub.
        // V0.8.5 : jamais pendant la chute dans la boîte de Rasput (elle mène toujours au Bureau SYM).
        if (!session.LocalDead && !session.InSymTransit && t.position.y < -(4f * Mathf.Max(1, WorldBuilder.ZoneAt(t.position)) + 20f))
            session.RespawnInHub();

        sendTimer += Time.unscaledDeltaTime;
        if (sendTimer >= SendInterval)
        {
            // Rythme régulier : le temps en trop est reporté sur l'envoi suivant.
            sendTimer = Mathf.Min(sendTimer - SendInterval, SendInterval);
            Vector3 p = t.position;
            int flags = (session.LocalDead ? FlagDead : 0) | (localPlayer.Sneaking ? FlagSneak : 0) | (GameSession.Teleporting ? FlagTeleport : 0)
                | (GameSession.Hidden ? FlagHidden : 0) | (GameSession.CannonFlying ? FlagCannonball : 0) | (TerminalUI.IsOpen ? FlagTerminal : 0) | (GameSession.CorpseGone ? FlagCorpseGone : 0)
                | (GameSession.HoldingProtocol ? FlagProtocol : 0) | (GameSession.SittingUp ? FlagSitting : 0) | (GameSession.ArmToGlyph ? FlagGlyphArm : 0)
                | (PlayerController.SeatedOnFloor ? FlagSeated : 0)
                | (((int)GameSession.HeldDocument & 7) << FlagDocumentShift) | ((int)GameSession.HeldDocument > 7 ? FlagDocumentHigh : 0) | (GameSession.WearingGlasses ? FlagGlasses : 0)
                | (GameSession.WearingBoneBag ? FlagBoneBag : 0) | (GameSession.HoldingMegaphone ? FlagMegaphone : 0)
                | (GameSession.LocalBagBones << FlagBonesShift);
            // V0.8.1 : dans sa niche, les autres voient sa tête tournée là où regarde sa caméra.
            Camera cam = GameSession.InKennel && !session.LocalDead ? Camera.main : null;
            if (cam != null) flags |= FlagKennel;
            float yaw = cam != null ? cam.transform.eulerAngles.y : t.eulerAngles.y;

            string msg = "S|" + myId + "|" + F(p.x) + "|" + F(p.y) + "|" + F(p.z) + "|" + F(yaw)
                + "|" + (int)localPlayer.CurrentAnimState + "|" + session.LocalHp + "|" + flags + "|" + Clock()
                + (cam != null ? "|" + F(Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x)) : "");
            if (isHost) PeerNet.BroadcastFast(msg);
            else PeerNet.SendFast(hostId, msg);
        }
    }

    // ---------- Envoi ----------

    // L'hôte traite ses propres requêtes localement, comme celles des clients.
    public void ToHost(string msg)
    {
        if (isHost) Dispatch(myId, msg);
        else PeerNet.Send(hostId, msg);
    }

    public void ToAll(string msg)
    {
        PeerNet.Broadcast(msg);
        Dispatch(myId, msg);
    }

    public void ToPeer(string id, string msg)
    {
        if (id == myId) Dispatch(myId, msg);
        else PeerNet.Send(id, msg);
    }

    // ---------- Actions du lobby ----------

    public void HostGame(string playerName)
    {
        if (NameRefused(playerName)) return;
        BeginSession(playerName);
        isHost = true;
        state = State.Hosting;
        roomCode = RandomCode();
        ui.ShowConnecting(Loc.T("Création de la partie…"));
        PeerNet.Host(IdPrefix + roomCode);
    }

    // Partie solo : l'hôte joue seul, sans connexion au serveur ni code pour rejoindre.
    public void SoloGame(string playerName)
    {
        if (NameRefused(playerName)) return;
        BeginSession(playerName);
        isHost = true;
        state = State.Hosting;
        roomCode = "";
        OnNetOpen("solo");
    }

    // 18 : le Tutoriel, joué seul comme une partie solo (aucune connexion).
    public void TutorialGame(string playerName)
    {
        if (NameRefused(playerName)) return;
        session.PrepareTutorial();
        SoloGame(playerName);
    }

    public void JoinGame(string playerName, string code)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0)
        {
            ui.ShowLobby(Loc.T("Entrez le code de la partie à rejoindre."));
            return;
        }
        if (NameRefused(playerName)) return;
        BeginSession(playerName);
        isHost = false;
        hostVersionOk = false;
        joinSentAt = 0f;
        state = State.Joining;
        roomCode = code;
        hostId = IdPrefix + code;
        ui.ShowConnecting(Loc.F("Connexion à la partie {0}…", code));
        PeerNet.Join(hostId);
    }

    // V0.7.30 : l'hôte qui quitte prévient d'abord tous les clients (HQ), qui reviennent au lobby.
    // V0.8.1 : ses connexions ne sont fermées qu'une fois HQ parti (avant, elles l'étaient aussitôt et HQ se perdait : les clients
    // restaient jusqu'à 15 s dans une partie figée).
    public void LeaveGame()
    {
        bool hostQuit = isHost && state == State.InGame;
        if (hostQuit) PeerNet.HostQuit();
        ReturnToLobby("", !hostQuit);
    }

    public void CopyInviteLink() => PeerNet.CopyText(InviteLink());

    // Choix du skin : dans le lobby (aperçu) ou en jeu (synchronisé).
    // V0.6.14 (Note 07 du chapitre 3.1) : plus de changement dès que le Bouton Rouge est enclenché, jusqu'à la fin de la partie.
    public void SelectSkin(int index)
    {
        if (library.Count == 0 || state == State.InGame && session.RoundStarted) return;
        mySkin = (index % library.Count + library.Count) % library.Count;
        PlayerPrefs.SetInt("skin", mySkin);
        PlayerPrefs.Save();
        localPlayer.GetComponent<CharacterAvatar>().SetCharacter(library, mySkin);
        // Note 02 du chapitre 6.1 (V0.7.10) : dans le lobby, la caméra revient vite face au nouveau skin.
        if (state != State.InGame) OrbitCamera.ReturnToLobbyHome();
        // "1" : le pseudo suit le skin (l'hôte le renomme).
        if (state == State.InGame) ToHost("K|" + mySkin + "|" + (nameFromSkin ? "1" : "0"));
    }

    // Commande /kick de l'hôte. Retourne le nom exact du joueur expulsé, ou null.
    public string Kick(string playerName)
    {
        if (!isHost) return null;
        foreach (var kv in roster)
        {
            if (kv.Key == myId || !string.Equals(kv.Value.name, playerName, System.StringComparison.OrdinalIgnoreCase)) continue;
            PeerNet.Send(kv.Key, "KK");
            PeerNet.Kick(kv.Key);
            string n = kv.Value.name;
            OnPeerDisconnected(kv.Key);
            // V0.8.1 : un joueur expulsé ne peut pas revenir en cours de partie.
            session.TakeDeparted(n);
            return n;
        }
        return null;
    }

    void BeginSession(string playerName)
    {
        // Pseudo laissé vide : le joueur prend le nom de son personnage (skin). Ce nom n'est pas retenu comme pseudo,
        // pour suivre le skin choisi la fois suivante.
        bool blank = string.IsNullOrWhiteSpace(playerName);
        nameFromSkin = blank;
        myName = blank ? SanitizeName(SkinName(mySkin)) : SanitizeName(playerName);
        myHue = Random.value;
        connectTimer = 0f;
        PlayerPrefs.SetString("playerName", blank ? "" : myName);
        PlayerPrefs.Save();
        // Écran de chargement dès le clic (solo, héberger, rejoindre), connexion comprise : le personnage n'apparaît jamais dans le Hub
        // avant la génération. En cas d'échec, ReturnToLobby l'enlève (ResetSession).
        LoadingScreen.Show(0);
    }

    // ---------- Callbacks du plugin JS (SendMessage) ----------

    void OnNetOpen(string id)
    {
        myId = id;
        if (state == State.Hosting && roomCode.Length > 0) Debug.Log("Partie hébergée : " + roomCode);
        if (state == State.Hosting)
        {
            var me = new PlayerInfo { name = myName, hue = myHue, character = mySkin, slot = 0 };
            roster[myId] = me;
            session.StartAsHost();
            EnterGame(me);
            session.OnPlayerJoined(myId, false);
        }
        // En mode Joining, on attend OnPeerConnected de l'hôte.
    }

    void OnNetError(string type)
    {
        if (state == State.InGame)
        {
            Debug.LogWarning("PeerNet: " + type);
            return;
        }
        if (state == State.Hosting && type == "unavailable-id")
        {
            roomCode = RandomCode();
            PeerNet.Host(IdPrefix + roomCode);
            return;
        }
        if (state == State.Lobby) return;
        ReturnToLobby(ErrorMessage(type));
    }

    void OnPeerConnected(string peerId)
    {
        // Côté hôte, on attend le message J du nouveau joueur.
        // Côté client, on entre en jeu à la réception de notre propre P.
        if (state == State.Joining && peerId == hostId)
            SendJoin();
    }

    void SendJoin()
    {
        joinSentAt = Time.unscaledTime;
        PeerNet.Send(hostId, "J|" + myName + "|" + F(myHue) + "|" + mySkin + "|" + roomCode + "|" + GameRules.NetVersion);
    }

    void OnPeerDisconnected(string peerId)
    {
        if (state != State.InGame) return;
        if (isHost)
        {
            if (roster.TryGetValue(peerId, out var info))
            {
                // V0.8.1 : position, état et inventaire gardés, pour un retour avec le même pseudo.
                remotes.TryGetValue(peerId, out var gone);
                session.SaveDeparted(peerId, info, gone);
                roster.Remove(peerId);
                PeerNet.Broadcast("L|" + peerId);
                session.OnPlayerLeft(peerId, info.name);
            }
            RemoveRemote(peerId);
        }
        // V0.7.30 : même pendant l'écran de GAME OVER, l'hôte parti déconnecte tous les clients.
        else if (peerId == hostId) ReturnToLobby(Loc.T("L'hôte a quitté la partie."));
    }

    void OnNetData(string payload)
    {
        int nl = payload.IndexOf('\n');
        if (nl < 0 || (state != State.InGame && state != State.Joining)) return;
        // Un client n'accepte que les messages de l'hôte.
        string from = payload.Substring(0, nl);
        if (!isHost && from != hostId) return;
        if (!isHost) lastHostDataAt = Time.unscaledTime;
        string msg = payload.Substring(nl + 1);
        if (isHost) RelayToOthers(from, msg);
        Dispatch(from, msg);
    }

    void RelayToOthers(string from, string msg)
    {
        int bar = msg.IndexOf('|');
        if (bar < 0 || !Relayed.Contains(msg.Substring(0, bar)) || !roster.ContainsKey(from)) return;
        foreach (string id in roster.Keys)
            if (id != myId && id != from) PeerNet.Send(id, msg);
    }

    static string WrongVersion(string hostVersion) =>
        Loc.F("Impossible de rejoindre : votre version du jeu ({0}) n'est pas celle de l'hôte ({1}).", GameRules.NetVersion, hostVersion);

    // V0.8.3 (16.4) : paquet de voix capté par le navigateur ("rms" + saut de ligne + "base64").
    void OnVoiceChunk(string payload)
    {
        int nl = payload.IndexOf('\n');
        if (nl < 0) return;
        GetComponent<VoiceChat>()?.OnCaptured(payload.Substring(nl + 1), P(payload.Substring(0, nl)));
    }

    void Dispatch(string from, string msg)
    {
        string[] f = msg.Split('|');
        if ((f[0] == "V" || f[0] == "VO") && VoiceChat.Handle(from, f, msg)) return;
        switch (f[0])
        {
            case "J" when isHost && from != myId && f.Length >= 4:
                HandleJoin(from, f);
                break;
            case "VS" when !isHost && state == State.Joining && f.Length >= 2:
                if (f[1] == GameRules.NetVersion) hostVersionOk = true;
                else ReturnToLobby(WrongVersion(f[1]));
                break;
            case "P" when f.Length >= 6:
            {
                // Hôte d'avant ce contrôle : il n'annonce pas sa version.
                if (!isHost && state == State.Joining && !hostVersionOk)
                {
                    ReturnToLobby(WrongVersion("?"));
                    break;
                }
                var info = new PlayerInfo { name = f[2], hue = P(f[3]), character = I(f[4]), slot = I(f[5]) };
                if (isHost) break; // l'hôte a déjà mis à jour sa liste
                roster[f[1]] = info;
                if (f[1] != myId)
                {
                    if (remotes.TryGetValue(f[1], out var existing))
                    {
                        existing.SetCharacter(library, info.character);
                        existing.SetName(info.name);
                    }
                    else SpawnRemote(f[1], info);
                }
                else if (state == State.Joining)
                    EnterGame(info);
                else
                    myName = info.name;
                session.OnRosterChanged();
                break;
            }
            case "K" when isHost && f.Length >= 2:
                // Plus de changement de skin dès que le Bouton Rouge est activé, jusqu'à la fin de la partie.
                if (session.RoundStarted) break;
                if (roster.TryGetValue(from, out var pi))
                {
                    pi.character = Mathf.Clamp(I(f[1]), 0, library.Count - 1);
                    // Pseudo tiré du skin : il prend le nom du nouveau skin (numéroté s'il est déjà porté).
                    if (f.Length >= 3 && f[2] == "1") pi.name = UniqueName(SanitizeName(SkinName(pi.character)), from);
                    if (remotes.TryGetValue(from, out var rp0))
                    {
                        rp0.SetCharacter(library, pi.character);
                        rp0.SetName(pi.name);
                    }
                    if (from == myId) myName = pi.name;
                    PeerNet.Broadcast(PlayerMsg(from, pi));
                    session.OnRosterChanged();
                }
                break;
            case "S" when f.Length >= 10:
                // L'hôte n'accepte d'un client que son propre état.
                if (isHost && f[1] != from) break;
                if (remotes.TryGetValue(f[1], out var rp))
                    rp.SetTarget(D(f[9]), new Vector3(P(f[2]), P(f[3]), P(f[4])), P(f[5]), (AnimState)Mathf.Clamp(I(f[6]), 0, (int)AnimState.Dance3), I(f[7]), I(f[8]),
                        f.Length >= 11 ? P(f[10]) : 0f);
                break;
            case "L" when !isHost && f.Length >= 2:
                if (roster.TryGetValue(f[1], out var left))
                {
                    roster.Remove(f[1]);
                    session.OnPlayerLeft(f[1], left.name);
                }
                RemoveRemote(f[1]);
                break;
            case "HQ" when !isHost:
                ReturnToLobby(Loc.T("L'hôte a quitté la partie."));
                break;
            case "KK" when !isHost:
                ReturnToLobby(Loc.T("Vous avez été expulsé de la partie par l'hôte."));
                break;
            case "STARTED" when !isHost:
                ReturnToLobby(Loc.T("Impossible de rejoindre. La partie a déjà commencé (seuls ses joueurs peuvent revenir, avec le même pseudo)."));
                break;
            case "FULL" when !isHost:
                ReturnToLobby(Loc.F("La partie est complète ({0} joueurs maximum).", GameRules.MaxPlayers));
                break;
            default:
                session.HandleMessage(from, f, msg);
                break;
        }
    }

    void HandleJoin(string from, string[] f)
    {
        if (state != State.InGame || roster.ContainsKey(from)) return;
        // Autre version : le monde et les messages pourraient différer. (Un jeu d'avant ce contrôle ne connaît pas VS : il reçoit KK.)
        if (f.Length < 6 || f[5] != GameRules.NetVersion)
        {
            Debug.LogWarning("Joueur refusé, version différente : " + (f.Length < 6 ? "?" : f[5]));
            PeerNet.Send(from, f.Length < 6 ? "KK" : "VS|" + GameRules.NetVersion);
            PeerNet.Kick(from);
            return;
        }
        PeerNet.Send(from, "VS|" + GameRules.NetVersion);
        // Chapitre 9.2 (V0.6.6) : plus d'arrivée une fois le Bouton Rouge du Hub de départ enclenché.
        // V0.8.1 : sauf pour un joueur inscrit au départ de la partie qui revient avec le même pseudo (plantage, coupure) : il
        // retrouve sa place, son skin, sa position et son inventaire. Seulement en multijoueur, avec le code de cette partie, et tant
        // que l'hôte y joue (il la tient en mémoire : partie quittée ou relancée, plus aucun retour possible).
        GameSession.Departed back = null;
        if (session.RoundStarted)
        {
            string wanted = SanitizeName(f[1]);
            if (CanRejoin(f))
            {
                DropStaleConnection(wanted);
                back = session.TakeDeparted(wanted);
            }
            if (back == null)
            {
                PeerNet.Send(from, "STARTED");
                PeerNet.Kick(from);
                return;
            }
        }
        if (roster.Count >= GameRules.MaxPlayers)
        {
            PeerNet.Send(from, "FULL");
            PeerNet.Kick(from);
            if (back != null) session.KeepDeparted(back);
            return;
        }
        var info = back != null
            ? new PlayerInfo { name = back.info.name, hue = back.info.hue, character = back.info.character, slot = SlotFree(back.info.slot) ? back.info.slot : FreeSlot() }
            : new PlayerInfo
            {
                name = UniqueName(SanitizeName(f[1])),
                hue = P(f[2]),
                character = Mathf.Clamp(I(f[3]), 0, Mathf.Max(0, library.Count - 1)),
                slot = FreeSlot(),
            };
        foreach (var kv in roster)
            PeerNet.Send(from, PlayerMsg(kv.Key, kv.Value));
        session.SendSnapshot(from);
        roster[from] = info;
        PeerNet.Broadcast(PlayerMsg(from, info));
        SpawnRemote(from, info);
        if (back != null) session.SendRejoin(from, back);
        session.OnPlayerJoined(from, back != null);
    }

    // V0.8.1 : retour possible seulement dans une partie multijoueur (avec un code ; pas en solo), si le joueur a demandé ce code-là,
    // et si l'hôte est toujours dans cette partie.
    bool CanRejoin(string[] f) =>
        Multiplayer && state == State.InGame && f.Length >= 5 && string.Equals(f[4], roomCode, System.StringComparison.OrdinalIgnoreCase);

    // Partie multijoueur (hébergée avec un code), et non partie solo.
    public bool Multiplayer => !string.IsNullOrEmpty(roomCode);

    // V0.8.1 : un joueur qui revient alors que son ancienne connexion figure encore dans la partie (le navigateur planté ne l'a pas
    // fermée) : si elle ne donne plus signe de vie, elle est retirée (son état est sauvegardé) pour lui laisser la place.
    void DropStaleConnection(string playerName)
    {
        foreach (var kv in roster)
        {
            if (kv.Key == myId || !string.Equals(kv.Value.name, playerName, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (remotes.TryGetValue(kv.Key, out var rp) && rp != null && Time.unscaledTime - rp.LastHeardAt < StaleConnection) return;
            string old = kv.Key;
            PeerNet.Kick(old);
            OnPeerDisconnected(old);
            return;
        }
    }

    const float StaleConnection = 3f;

    bool SlotFree(int slot)
    {
        foreach (var p in roster.Values) if (p.slot == slot) return false;
        return slot >= 0 && slot < GameRules.MaxPlayers;
    }

    // ---------- Partie ----------

    void ShowLobbyPreview()
    {
        GameObject go = localPlayer.gameObject;
        go.SetActive(true);
        go.GetComponent<CharacterAvatar>().SetCharacter(library, mySkin);
        go.GetComponent<CharacterAvatar>().SetDead(false);
        localPlayer.SetFrozen(true);
        // Note 02 du chapitre 6.1 (V0.7.10) : le personnage fait face à la caméra, le Terminal derrière lui.
        Vector3 spot = new Vector3(0f, library.height * 0.5f, -4f);
        float homeYaw = LobbyHomeYaw(spot);
        localPlayer.Teleport(spot, homeYaw + 180f);
        OrbitCamera.SetLobbyHome(homeYaw);
        if (go.TryGetComponent(out NameTag tag)) tag.Show(false);
        PlayerController.InputLocked = true;
        OrbitCamera.ControlsEnabled = false;
    }

    // Cap de la caméra du lobby : du personnage vers le Terminal le plus proche (la caméra, devant lui, le voit en arrière-plan).
    static float LobbyHomeYaw(Vector3 spot)
    {
        Transform best = null;
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t.name == "TerminalAnchor" && (best == null || (t.position - spot).sqrMagnitude < (best.position - spot).sqrMagnitude)) best = t;
        if (best == null) return 180f;
        Vector3 d = best.position - spot;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    void EnterGame(PlayerInfo me)
    {
        state = State.InGame;
        sendTimer = 0f;
        lastHostDataAt = Time.unscaledTime;
        myName = me.name;

        GameObject go = localPlayer.gameObject;
        go.GetComponent<CharacterAvatar>().SetCharacter(library, me.character);
        // Le joueur ne voit pas son propre pseudo (seulement celui des autres).
        localPlayer.SetFrozen(false);
        PlayerController.InputLocked = false;
        OrbitCamera.ControlsEnabled = true;
        // GDD 20, Note 01 : pas de menu pause en arrivant dans la partie.
        OrbitCamera.ResumeGame();
        OrbitCamera.StartJoinZoom();

        session.OnLocalEnter();
        ui.ShowHud(roomCode, isHost);
        UpdatePlayerCount();
    }

    void ReturnToLobby(string message, bool closeNet = true)
    {
        if (closeNet) PeerNet.Leave();
        foreach (var rp in remotes.Values)
            if (rp != null) Destroy(rp.gameObject);
        remotes.Clear();
        roster.Clear();
        state = State.Lobby;
        isHost = false;
        session.ResetSession();
        ShowLobbyPreview();
        ui.ShowLobby(message);
    }

    void SpawnRemote(string id, PlayerInfo info)
    {
        if (remotes.ContainsKey(id)) return;
        remotes[id] = RemotePlayer.Create(id, info.name, HueColor(info.hue), library, info.character, new Vector3(0f, library.height * 0.5f, 0f));
        UpdatePlayerCount();
        session.OnRosterChanged();
    }

    void RemoveRemote(string id)
    {
        if (remotes.TryGetValue(id, out var rp))
        {
            if (rp != null) Destroy(rp.gameObject);
            remotes.Remove(id);
        }
        UpdatePlayerCount();
        session.OnRosterChanged();
    }

    void UpdatePlayerCount() => ui.SetPlayerCount(remotes.Count + 1);

    int FreeSlot()
    {
        for (int s = 0; s < GameRules.MaxPlayers; s++)
        {
            bool used = false;
            foreach (var p in roster.Values) if (p.slot == s) used = true;
            if (!used) return s;
        }
        return 0;
    }

    // Deux joueurs ne peuvent pas porter le même pseudo (utile pour /kick). 'self' : joueur renommé, ignoré.
    string UniqueName(string n, string self = null)
    {
        string candidate = n;
        for (int k = 2; ; k++)
        {
            bool taken = false;
            foreach (var kv in roster)
                if (kv.Key != self && string.Equals(kv.Value.name, candidate, System.StringComparison.OrdinalIgnoreCase)) taken = true;
            if (!taken) return candidate;
            candidate = n + k;
        }
    }

    // ---------- Utilitaires ----------

    const string WebUrl = "https://drmole1.github.io/FunGame/";

    string InviteLink()
    {
        string url = Application.absoluteURL;
        // Build Windows : le lien mène à la version navigateur (un joueur du .exe, lui, saisit le code).
        if (string.IsNullOrEmpty(url)) url = WebUrl;
        int cut = url.IndexOfAny(new[] { '?', '#' });
        if (cut >= 0) url = url.Substring(0, cut);
        return url + "?room=" + roomCode;
    }

    static string RoomFromUrl()
    {
        string url = Application.absoluteURL;
        // Build Windows : "-room CODE" en ligne de commande (avec "-autojoin", la partie est rejointe aussitôt).
        if (string.IsNullOrEmpty(url)) return CommandLine("-room").ToUpperInvariant();
        int q = url.IndexOf('?');
        if (q < 0) return "";
        foreach (string part in url.Substring(q + 1).Split('&', '#'))
            if (part.StartsWith("room=", System.StringComparison.OrdinalIgnoreCase))
                return part.Substring(5).ToUpperInvariant();
        return "";
    }

    static string CommandLine(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase))
                return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "1";
        return "";
    }

    static string RandomCode()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 6; i++) sb.Append(CodeAlphabet[Random.Range(0, CodeAlphabet.Length)]);
        return sb.ToString();
    }

    // Mots interdits (GDD 15.2, V0.7.10) : la validation du pseudo est bloquée, avec un message dans le menu du lobby.
    bool NameRefused(string playerName)
    {
        if (!ForbiddenWords.Contains(playerName)) return false;
        ui.ShowLobby(Loc.T("Ce pseudo contient un mot interdit."));
        return true;
    }

    public static string SanitizeName(string n)
    {
        // Pseudo interdit reçu malgré tout (client modifié) : l'hôte le remplace.
        if (ForbiddenWords.Contains(n)) n = "";
        n = (n ?? "").Replace("|", "").Replace("\n", "").Replace("\r", "").Replace("<", "").Replace(">", "").Trim();
        if (n.Length > 16) n = n.Substring(0, 16);
        return n.Length == 0 ? "Joueur" : n;
    }

    static string ErrorMessage(string type)
    {
        switch (type)
        {
            case "peer-unavailable": return Loc.T("Partie introuvable. Vérifiez le code.");
            case "editor": return Loc.T("Rejoindre une partie ne fonctionne que dans la version navigateur.");
            case "peerjs-missing": return Loc.T("Bibliothèque réseau non chargée. Vérifiez votre connexion internet.");
            case "browser-incompatible": return Loc.T("Votre navigateur ne supporte pas WebRTC.");
            case "network":
            case "server-error":
            case "socket-error":
            case "socket-closed": return Loc.T("Impossible de joindre le serveur de connexion.");
            default: return Loc.F("Erreur réseau ({0}).", type);
        }
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
    }

    static string PlayerMsg(string id, PlayerInfo info) =>
        "P|" + id + "|" + info.name + "|" + F(info.hue) + "|" + info.character + "|" + info.slot;
    public static Color HueColor(float hue) => Color.HSVToRGB(hue, 0.6f, 0.95f);
    public static string F(float v) => v.ToString("0.###", Inv);
    // V0.7.33 : au centimètre près (positions des entités, envoyées 20 fois par seconde).
    public static string F2(float v) => v.ToString("0.##", Inv);
    public static float P(string s) => float.TryParse(s, NumberStyles.Float, Inv, out float v) ? v : 0f;
    public static int I(string s) => int.TryParse(s, NumberStyles.Integer, Inv, out int v) ? v : 0;
    public static double D(string s) => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : 0.0;
    // Horloge locale (s) jointe aux états envoyés, pour les rejouer au bon rythme chez les autres.
    public static string Clock() => Time.realtimeSinceStartupAsDouble.ToString("0.###", Inv);
}
