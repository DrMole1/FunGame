using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Lobby de connexion (pseudo, skin, héberger / rejoindre) et menu de pause en jeu (Échap).
// Style du GDD (6.1) : fond noir opaque et boutons / champs en coups de pinceau.
public class LobbyUI : MonoBehaviour
{
    static readonly Color PanelBlack = new Color(0.09f, 0.09f, 0.1f, 1f);
    // Hauteur du fond du menu (le panneau fait 700 pour un écran de référence de 720).
    const float LobbyBackdropHeight = 900f;
    // Même rouge que le titre du Lobby, une fois assombri par la texture du coup de pinceau.
    static readonly Color HostRed = UiKit.MenuButtonColor(new Color(0.87f, 0.065f, 0.12f));
    static readonly Color JoinBlue = new Color(0.12f, 0.2f, 0.45f);
    static readonly Color FieldGrey = new Color(0.27f, 0.27f, 0.29f);
    static readonly Color NeutralGrey = new Color(0.33f, 0.33f, 0.35f);

    NetworkGame net;

    GameObject lobbyPanel, pausePanel, hintPanel;
    // Fond peint du lobby (plus haut que le panneau) : la zone survolée qui assombrit la scène.
    RectTransform lobbyBackdrop;
    Text resumeLabel;
    GameObject resumeButton;
    InputField nameField, codeField;
    Button hostButton, joinButton, soloButton, tutorialButton;
    Text statusText, roomText, countText, lobbySkin, pauseSkin;
    readonly System.Collections.Generic.List<Text> musicLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> sfxLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> brightLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> grainLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> lightLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> resolutionLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> particleLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> sensitivityLabels = new System.Collections.Generic.List<Text>();
    readonly System.Collections.Generic.List<Text> motionLabels = new System.Collections.Generic.List<Text>();
    Text versionText;
    bool inGame;
    // Drapeaux des langues, en bas à droite (lobby et menu pause).
    GameObject langRow;
    readonly System.Collections.Generic.Dictionary<Lang, MenuButtonHover> flags = new System.Collections.Generic.Dictionary<Lang, MenuButtonHover>();
    // Contrôles du menu pause (touches modifiables) et fenêtre "Modifier Contrôles".
    readonly System.Collections.Generic.List<Text> controlLines = new System.Collections.Generic.List<Text>();
    ControlsUI controlsUI;
    // Panneau des contrôles (à droite du menu pause) : son survol assombrit aussi la scène.
    RectTransform controlsPanel;
    // Partie en cours, pour retraduire le menu pause quand la langue change.
    string roomCode;
    bool roomHost;
    int playerCount = 1;

    public void Init(NetworkGame network, string savedName, string roomFromUrl)
    {
        net = network;
        var canvas = UiKit.CreateCanvas(transform, "LobbyCanvas", 100);
        BuildLobby(canvas.transform, savedName, roomFromUrl);
        BuildPause(canvas.transform);
        BuildVersion(canvas.transform);
        BuildLanguages(canvas.transform);
        MenuButtonHover.AddTo(lobbyPanel);
        MenuButtonHover.AddTo(pausePanel);
        TextShake.AddTo(canvas.gameObject);
        Loc.Changed += OnLanguageChanged;
        ShowLobby(roomFromUrl.Length > 0 ? Loc.T("Invitation reçue : choisissez un pseudo puis cliquez sur Rejoindre.") : "");
    }

    void OnDestroy()
    {
        Loc.Changed -= OnLanguageChanged;
        Controls.Changed -= RefreshControlsList;
    }

    void OnLanguageChanged()
    {
        RefreshVolumes();
        foreach (var kv in flags) kv.Value.Selected = kv.Key == Loc.Current;
        RefreshRoom();
        SetPlayerCount(playerCount);
        RefreshControlsList();
    }

    // ---------- États ----------

    public void ShowLobby(string message)
    {
        inGame = false;
        if (controlsUI != null) controlsUI.Close(false);
        // Nouvelle arrivée au lobby ; un simple message d'erreur, menu déjà affiché, ne le fait pas repartir.
        if (!lobbyPanel.activeSelf || !lobbyShown)
        {
            StartLobbySlide();
            ScreenFade.FromBlack(LobbyFadeTime);
        }
        lobbyShown = true;
        lobbyPanel.SetActive(true);
        versionText.gameObject.SetActive(true);
        pausePanel.SetActive(false);
        hintPanel.SetActive(false);
        SetInteractable(true);
        SetStatus(message);
        RefreshSkin();
    }

    // Arrivée au lobby : l'écran part d'un noir opaque et s'éclaircit.
    const float LobbyFadeTime = 0.5f;
    // Arrivée du menu du lobby : tout le panneau attend hors de l'écran, à gauche, puis glisse jusqu'à sa place en ralentissant.
    const float LobbyX = 40f, LobbyHiddenX = -620f, LobbySlideDelay = 0.3f, LobbySlideTime = 1.8f;
    // Part du trajet (en temps) où le menu prend sa vitesse : il démarre sans à-coup, puis ralentit jusqu'à l'arrêt.
    const float LobbySlideStart = 0.15f;
    // Une image longue ne fait pas sauter le menu.
    const float LobbySlideMaxFrame = 0.05f;
    // Le lancement de la scène fige quelques images : le départ attend autant d'images fluides de suite, sans dépasser LobbySettleMax.
    const int LobbySettleFrames = 10;
    const float LobbySettleMax = 1.5f;
    bool lobbyShown;
    float lobbySlide = 1f, lobbyWait;
    int lobbySmoothFrames;

    void StartLobbySlide()
    {
        lobbySlide = lobbyWait = 0f;
        lobbySmoothFrames = 0;
        PlaceLobby();
    }

    void UpdateLobbySlide()
    {
        // Attend que la scène soit visible (fin du logo Unity dans les builds).
        if (lobbySlide >= 1f || !lobbyPanel.activeSelf || !UnityEngine.Rendering.SplashScreen.isFinished) return;
        float step = Mathf.Min(Time.unscaledDeltaTime, LobbySlideMaxFrame);
        if (lobbySlide <= 0f)
        {
            lobbyWait += step;
            lobbySmoothFrames = Time.unscaledDeltaTime < LobbySlideMaxFrame ? lobbySmoothFrames + 1 : 0;
            if (lobbyWait < LobbySlideDelay || lobbySmoothFrames < LobbySettleFrames && lobbyWait < LobbySlideDelay + LobbySettleMax) return;
        }
        lobbySlide = Mathf.Min(1f, lobbySlide + step / LobbySlideTime);
        PlaceLobby();
    }

    void PlaceLobby() =>
        ((RectTransform)lobbyPanel.transform).anchoredPosition = new Vector2(Mathf.Lerp(LobbyHiddenX, LobbyX, LobbyEase(lobbySlide)), 0f);

    // Part du chemin parcourue (0 à 1) : la vitesse monte en douceur pendant LobbySlideStart, puis diminue sans cesse jusqu'à zéro
    // (parabole d'élan, puis ralentissement cubique ; position et vitesse se raccordent).
    static float LobbyEase(float t)
    {
        const float a = LobbySlideStart, rest = 1f - a;
        // Vitesse au raccord, pour que les deux parties fassent un chemin de 1.
        const float speed = 1f / (a * 0.5f + rest / 3f);
        if (t < a) return speed * t * t / (2f * a);
        float left = (1f - t) / rest;
        return 1f - speed * rest / 3f * left * left * left;
    }

    // Message d'état masqué quand il est vide : le menu garde sa place en bas de l'écran.
    void SetStatus(string message)
    {
        statusText.text = message;
        statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    public void ShowConnecting(string message)
    {
        SetInteractable(false);
        SetStatus(message);
    }

    public void ShowHud(string code, bool isHost)
    {
        inGame = true;
        lobbyPanel.SetActive(false);
        versionText.gameObject.SetActive(false);
        // Partie solo : pas de code, ni de nombre de joueurs. (V0.7.24, Note 01 : plus de bouton "Copier le lien d'invitation".)
        bool solo = string.IsNullOrEmpty(code);
        roomCode = code;
        roomHost = isHost;
        RefreshRoom();
        countText.gameObject.SetActive(!solo);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        RefreshSkin();
    }

    // V0.7.24 (Note 01) : le panneau de droite dépasse de l'écran en haut et en bas (pics du pinceau cachés) : sa hauteur ne dépend plus
    // de son contenu (avant : FitPausePanel, à la hauteur de ses lignes).
    const float PauseOverflow = 80f;

    void RefreshRoom()
    {
        if (!inGame) return;
        roomText.text = GameSession.InTutorial ? "<b>" + Loc.T("Tutoriel") + "</b>" : string.IsNullOrEmpty(roomCode) ? Loc.T("<b>Partie solo</b>")
            : Loc.F(roomHost ? "Vous hébergez la partie  <b>{0}</b>" : "Partie  <b>{0}</b>", roomCode);
    }

    public void SetPlayerCount(int count)
    {
        playerCount = count;
        countText.text = Loc.N(count, "{0} joueur connecté (max {1})|{0} joueurs connectés (max {1})", count, GameRules.MaxPlayers);
    }

    void SetInteractable(bool on)
    {
        nameField.interactable = on;
        codeField.interactable = on;
        hostButton.interactable = on;
        joinButton.interactable = on;
        soloButton.interactable = on;
        tutorialButton.interactable = on;
    }

    void ChangeSkin(int delta)
    {
        net.SelectSkin(net.MySkin + delta);
        RefreshSkin();
        GameAudio.Play2D("skin", 0.6f, 0.05f);
    }

    // Choix du skin dans le menu pause : seulement tant que le Bouton Rouge n'est pas enclenché ; sans lui, le panneau raccourcit.
    GameObject pauseSkinLabel;

    void UpdatePauseSkin()
    {
        bool canChange = GameSession.Instance == null || !GameSession.Instance.RoundStarted;
        if (pauseSkinLabel.activeSelf == canChange) return;
        pauseSkinLabel.SetActive(canChange);
        pauseSkin.transform.parent.gameObject.SetActive(canChange);
    }

    void RefreshSkin()
    {
        string n = net.SkinCount > 0 ? net.SkinName(net.MySkin) : "-";
        lobbySkin.text = n;
        if (pauseSkin != null) pauseSkin.text = n;
    }

    // Menu pause affiché (ou sa fenêtre "Modifier Contrôles") : l'interface du Tutoriel s'efface.
    public static bool PauseOpen { get; private set; }

    void Update()
    {
        // Menu de pause : visible quand la souris est libérée.
        // Après avoir quitté le Terminal ou un Post-It avec Échap, pas de menu pause : on revient directement au jeu.
        bool paused = inGame && Cursor.lockState != CursorLockMode.Locked && !TerminalUI.IsOpen && !PostItUI.IsOpen && !GameHud.GameOverVisible
            && !OrbitCamera.ResumePending;
        PauseOpen = paused;
        // Fenêtre "Modifier Contrôles" ouverte : les menus pause (gauche, droite, drapeaux) s'effacent, pour la clarté,
        // et reviennent à sa fermeture.
        // Pendant le chargement : aucun menu (ni clic ni survol sur des boutons invisibles).
        bool loading = LoadingScreen.Visible;
        bool pauseMenus = paused && !ControlsUI.IsOpen && !loading;
        if (pausePanel.activeSelf != pauseMenus) pausePanel.SetActive(pauseMenus);
        if (pauseMenus) { UpdatePauseSkin(); UpdateVoiceRow(); }
        if (hintPanel.activeSelf != pauseMenus) hintPanel.SetActive(pauseMenus);
        if (loading && lobbyPanel.activeSelf) lobbyPanel.SetActive(false);
        UpdateLobbySlide();
        bool flagsShown = (lobbyPanel.activeSelf || pauseMenus) && !loading;
        if (langRow.activeSelf != flagsShown) langRow.SetActive(flagsShown);
        // V0.7.23 (Note 03) : dans le menu pause (sans numéro de version dessous), les drapeaux descendent un peu.
        // V0.7.24 : dans le menu pause, ils font partie du panneau noir de droite : tout en bas, centrés sur sa largeur.
        var langRect = (RectTransform)langRow.transform;
        SetFlagGap(inGame ? FlagGapPause : FlagGapLobby);
        Vector2 flagsPos = inGame ? new Vector2(PausePanelRight - (PausePanelWidth - langRect.sizeDelta.x) * 0.5f, FlagsPauseY)
            : new Vector2(FlagsLobbyX, FlagsLobbyY);
        if (langRect.anchoredPosition != flagsPos) langRect.anchoredPosition = flagsPos;
        // Souris sur le menu du lobby ou le menu pause : la scène s'assombrit (fondu dans FilmGrain).
        FilmGrain.MenuHover = Hovered(lobbyBackdrop) || Hovered(pausePanel.transform as RectTransform) || Hovered(controlsPanel)
            || controlsUI.Hovered;
        // V0.7.4 (Note 04) : dans le lobby, le personnage reste visible, éclairé par un projecteur.
        FilmGrain.Spotlit = !inGame && lobbyPanel.activeSelf && !loading && NetworkGame.Instance != null && NetworkGame.Instance.LocalPlayer != null
            ? NetworkGame.Instance.LocalPlayer.transform : null;
        // Clignotement lent, en fondu.
        if (paused && resumeLabel != null)
        {
            var c = resumeLabel.color;
            c.a = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 2.6f));
            resumeLabel.color = c;
        }
    }

    // ---------- Construction ----------

    // Version du jeu, discrète, en bas à droite de l'écran du lobby.
    void BuildVersion(Transform root)
    {
        versionText = UiKit.Label(root, GameRules.Version, 16, FontStyle.Bold, new Color(1f, 1f, 1f, 0.75f), 24, TextAnchor.LowerRight);
        var rt = UiKit.Place(versionText.gameObject, new Vector2(1f, 0f), new Vector2(-16f, 12f));
        rt.sizeDelta = new Vector2(200f, 24f);
        // Avant l'ombre : celle-ci reprend les lettres déjà décalées.
        versionText.gameObject.AddComponent<TextShake>();
        versionText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    // Drapeaux des langues, juste au-dessus du numéro de version ; même place dans le menu pause.
    // La langue choisie garde son cadre beige.
    const float FlagsLobbyX = -16f, FlagsLobbyY = 44f, FlagsPauseY = 26f;
    // Écart entre deux drapeaux : plus large dans le menu pause (V0.7.24), où ils ont toute la largeur du panneau.
    const float FlagW = 48f, FlagH = 32f, FlagGapLobby = 10f, FlagGapPause = 26f;
    readonly System.Collections.Generic.List<RectTransform> flagRects = new System.Collections.Generic.List<RectTransform>(),
        auraRects = new System.Collections.Generic.List<RectTransform>();
    float flagGap = -1f;

    void SetFlagGap(float gap)
    {
        if (Mathf.Approximately(gap, flagGap)) return;
        flagGap = gap;
        for (int i = 0; i < flagRects.Count; i++)
        {
            flagRects[i].anchoredPosition = new Vector2(i * (FlagW + gap), 0f);
            auraRects[i].anchoredPosition = new Vector2(i * (FlagW + gap) - 4f, 0f);
        }
        var rt = (RectTransform)langRow.transform;
        rt.sizeDelta = new Vector2(flagRects.Count * FlagW + (flagRects.Count - 1) * gap, FlagH);
    }
    // Panneau de droite du menu pause : largeur et marge au bord droit de l'écran.
    const float PausePanelWidth = 390f, PausePanelRight = -16f;

    void BuildLanguages(Transform root)
    {
        Lang[] langs = { Lang.En, Lang.Fr, Lang.Es, Lang.Ru };
        const float w = FlagW, h = FlagH, gap = FlagGapLobby;
        langRow = new GameObject("Langues", typeof(RectTransform));
        langRow.transform.SetParent(root, false);
        var rt = UiKit.Place(langRow, new Vector2(1f, 0f), new Vector2(FlagsLobbyX, FlagsLobbyY));
        rt.sizeDelta = new Vector2(langs.Length * w + (langs.Length - 1) * gap, h);
        for (int i = 0; i < langs.Length; i++)
        {
            Lang lang = langs[i];
            var go = new GameObject("Drapeau" + lang, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(langRow.transform, false);
            var frt = (RectTransform)go.transform;
            flagRects.Add(frt);
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(i * (w + gap), 0f);
            frt.sizeDelta = new Vector2(w, h);
            var img = go.GetComponent<Image>();
            img.sprite = Flags.Get(lang);
            go.GetComponent<Button>().targetGraphic = img;
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                Loc.Set(lang);
                GameAudio.Play2D("pop", 0.6f);
            });
            // Aura : cadre beige uni juste derrière le drapeau (4 px de chaque côté).
            var auraGo = new GameObject("Aura" + lang, typeof(RectTransform), typeof(Image));
            auraGo.transform.SetParent(langRow.transform, false);
            auraGo.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
            var art = (RectTransform)auraGo.transform;
            auraRects.Add(art);
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0.5f);
            art.anchoredPosition = new Vector2(i * (w + gap) - 4f, 0f);
            art.sizeDelta = new Vector2(w + 8f, h + 8f);
            var auraImg = auraGo.GetComponent<Image>();
            auraImg.raycastTarget = false;
            var hover = go.AddComponent<MenuButtonHover>();
            hover.UseFrame(auraImg);
            hover.Selected = lang == Loc.Current;
            flags[lang] = hover;
        }
    }

    // Le titre du jeu est une image (Assets/Sprite/Title).
    const float TitleHeight = 170f;

    void BuildTitle(Transform parent)
    {
        var box = new GameObject("Titre", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        box.transform.SetParent(parent, false);
        box.GetComponent<LayoutElement>().preferredHeight = TitleHeight;
        var image = box.GetComponent<Image>();
        image.sprite = GameArt.TitleImage;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    // Fond noir un peu plus large que la colonne des éléments (460), qui garde sa taille et sa place.
    const float LobbyBackdropWidth = 500f;
    const int LobbyBackdropSeed = 1;
    // Flèches du Lobby (skin, volumes) rapprochées d'autant, de chaque côté, de l'option qu'elles entourent.
    const int LobbyArrowInset = 20;
    const float NameRowHeight = 44f, NameTitleGap = 10f;

    void BuildLobby(Transform root, string savedName, string roomFromUrl)
    {
        lobbyPanel = UiKit.Panel(root, "Lobby", new Vector2(460, 780));
        // À gauche : le personnage choisi reste visible au centre de l'écran.
        // Calé en bas : sous l'espace de l'ancien bouton "Quitter", le même écart (8) qu'entre lui et le champ du code.
        // Toute la hauteur de l'écran : les lignes s'étirent pour la remplir, le titre reste visible en haut.
        var lobbyRect = UiKit.Place(lobbyPanel, Vector2.zero, new Vector2(LobbyX, 0));
        lobbyRect.anchorMax = new Vector2(0f, 1f);
        lobbyRect.sizeDelta = new Vector2(460, 0);
        var layout = UiKit.Column(lobbyPanel, 36, 8);
        layout.childAlignment = TextAnchor.LowerCenter;
        Transform p = lobbyPanel.transform;

        // Fond peint plus haut que le panneau : les extrémités du coup de pinceau sortent de l'écran.
        lobbyPanel.GetComponent<Image>().color = Color.clear;
        var backdrop = UiKit.Panel(p, "Fond", new Vector2(LobbyBackdropWidth, LobbyBackdropHeight));
        backdrop.AddComponent<LayoutElement>().ignoreLayout = true;
        lobbyBackdrop = backdrop.GetComponent<RectTransform>();
        lobbyBackdrop.anchorMin = lobbyBackdrop.anchorMax = new Vector2(0.5f, 0f);
        lobbyBackdrop.anchoredPosition = new Vector2(0f, LobbyBackdropHeight * 0.5f - 90f);
        backdrop.transform.SetAsFirstSibling();
        UiKit.Paint(backdrop, PanelBlack, LobbyBackdropSeed);
        backdrop.GetComponent<Image>().raycastTarget = false;
        ChalkEdges.Create(lobbyBackdrop, lobbyBackdrop.sizeDelta, LobbyBackdropSeed);
        BuildTitle(p);

        // La hauteur gagnée sur la ligne du pseudo devient de l'espace sous le titre (les autres lignes gardent leur taille).
        UiKit.Spacer(p, NameTitleGap);
        // Libellé à gauche de la zone de saisie, aligné sur ceux des volumes. Laissé vide, le pseudo devient le nom du skin choisi.
        var nameRow = UiKit.Row(p, NameRowHeight, 8);
        nameRow.GetComponent<LayoutElement>().flexibleHeight = 0f;
        var nameLabel = UiKit.Label(nameRow.transform, "Pseudo", 16, FontStyle.Bold, UiKit.MutedText, NameRowHeight, TextAnchor.MiddleLeft);
        nameLabel.GetComponent<LayoutElement>().preferredWidth = 118;
        nameField = UiKit.Field(nameRow.transform, "Votre pseudo", savedName, 16);
        nameField.GetComponent<LayoutElement>().flexibleWidth = 1;
        UiKit.Paint(nameField.gameObject, FieldGrey, 2);
        // Partie seul, sans connexion ni code pour rejoindre.
        var soloGo = UiKit.Button(p, "Partie Solo", HostRed, 48, () => net.SoloGame(nameField.text));
        UiKit.Paint(soloGo, HostRed, 8);
        soloButton = soloGo.GetComponent<Button>();
        var hostGo = UiKit.Button(p, "Héberger une partie", HostRed, 54, () => net.HostGame(nameField.text));
        UiKit.Paint(hostGo, HostRed, 5);
        hostButton = hostGo.GetComponent<Button>();
        var tutorialGo = UiKit.Button(p, "Tutoriel", JoinBlue, 48, () => net.TutorialGame(nameField.text));
        UiKit.Paint(tutorialGo, JoinBlue, 10);
        tutorialButton = tutorialGo.GetComponent<Button>();
        foreach (var go in new[] { soloGo, hostGo, tutorialGo }) MenuButtonHover.Fast(go);

        // V0.9.1 (Note 02) : "Skin" et son sélecteur sur la même ligne, alignés sur les volumes.
        var skinRow = UiKit.Row(p, 40, 8);
        var skinLabel = UiKit.Label(skinRow.transform, "Skin", 15, FontStyle.Bold, UiKit.MutedText, 40, TextAnchor.MiddleLeft);
        skinLabel.GetComponent<LayoutElement>().preferredWidth = 118;
        OneLineText.Apply(skinLabel, 15);
        lobbySkin = UiKit.Selector(skinRow.transform, 40, () => ChangeSkin(-1), () => ChangeSkin(1));
        lobbySkin.transform.parent.GetComponent<LayoutElement>().flexibleWidth = 1;
        OneLineText.Apply(lobbySkin, 20);
        SquareArrows(lobbySkin, 40);
        PaintSelector(lobbySkin, 3);
        // Survol des flèches du skin : zoom progressif sur le personnage (menu du lobby seulement, pas le menu pause).
        foreach (var b in lobbySkin.transform.parent.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<LobbySkinZoom>();
        // Même hauteur que la ligne du skin : toutes les flèches ont la même taille.
        VolumeRows(p, 40, 20, false);
        // Même retrait sur les trois lignes : les flèches restent alignées en deux colonnes.
        foreach (var label in new[] { lobbySkin, musicLabels[musicLabels.Count - 1], sfxLabels[sfxLabels.Count - 1] })
            label.transform.parent.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(LobbyArrowInset, LobbyArrowInset, 0, 0);

        UiKit.Spacer(p, 4);
        statusText = UiKit.Label(p, "", 16, FontStyle.Normal, new Color(1f, 0.82f, 0.45f), 48);
        statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
        statusText.gameObject.SetActive(false);
        UiKit.Label(p, "Rejoindre une partie", 16, FontStyle.Bold, UiKit.MutedText, 22, TextAnchor.MiddleLeft);
        var row = UiKit.Row(p, 54, 10);
        codeField = UiKit.Field(row.transform, "Ecrire un Code", roomFromUrl, 8);   // V0.7.26 (Note 07)
        codeField.characterValidation = InputField.CharacterValidation.Alphanumeric;
        codeField.GetComponent<LayoutElement>().flexibleWidth = 1;
        UiKit.Paint(codeField.gameObject, FieldGrey, 6);
        // Entrée dans le champ code = rejoindre.
        codeField.onEndEdit.AddListener(_ =>
        {
            if (joinButton.interactable && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)))
                net.JoinGame(nameField.text, codeField.text);
        });
        var joinGo = UiKit.Button(row.transform, "Rejoindre", JoinBlue, 54,
            () => net.JoinGame(nameField.text, codeField.text));
        joinGo.GetComponent<LayoutElement>().preferredWidth = 150;
        UiKit.Paint(joinGo, JoinBlue, 7);
        joinButton = joinGo.GetComponent<Button>();
        TypingSound(nameField);
        TypingSound(codeField);
        // Sous le champ du code. V0.7.17 (16.1) : plus de bouton "Quitter" ; un espace de même hauteur à sa place (les autres boutons
        // gardent leur position et leur taille).
        // V0.8 (Note 04) : build .exe seulement, le bouton "Quitter" ferme l'application (même place, même hauteur que l'espace).
        // V0.9.0 : rouge, comme "Partie Solo" et "Héberger une partie".
#if UNITY_STANDALONE && !UNITY_EDITOR
        var quitGo = UiKit.Button(p, "Quitter", HostRed, 48, Application.Quit);
        UiKit.Paint(quitGo, HostRed, 9);
        MenuButtonHover.Fast(quitGo);
        // Autant d'espace au-dessus du titre que sous le bouton "Quitter", quel que soit le format de l'écran. Même total (38)
        // que dans le navigateur : les lignes gardent leur taille. 18 et 20 : compense les marges transparentes des images.
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.padding = new RectOffset(36, 36, 18, 20);
#else
        UiKit.Spacer(p, 48);
        layout.padding = new RectOffset(36, 36, 30, 8);
#endif
    }

    // Volumes de la musique et des effets sonores (GDD 6.1 et 6.2), luminosité, sensibilité de la souris et grain, par pas de 10 %.
    // Luminosité, sensibilité et grain : dans le menu pause seulement.
    void VolumeRows(Transform p, float height, int seed, bool brightness)
    {
        musicLabels.Add(VolumeRow(p, "Musique", height, seed, step => GameAudio.MusicVolume = Step(GameAudio.MusicVolume, step)));
        sfxLabels.Add(VolumeRow(p, "Effets sonores", height, seed + 2, step => GameAudio.SfxVolume = Step(GameAudio.SfxVolume, step)));
        // V0.8.3 (6.2, Note 06) : volume des voix des autres joueurs (100 % à 10 %, puis Désactivé), en multijoueur seulement.
        if (brightness)
        {
            Text voice = VoiceRow(p, height, seed + 16);
            voiceLabels.Add(voice);
            voiceRow = voice.transform.parent.parent.gameObject;
        }
        // Luminosité hors du Hub (50 % par défaut), dans le menu pause seulement (le lobby est déjà plein).
        if (brightness) brightLabels.Add(VolumeRow(p, "Luminosité", height, seed + 4, step => Brightness.Value = Step(Brightness.Value, step)));
        // Sensibilité de la souris pour la caméra, sous la luminosité (Note 05, V0.5).
        if (brightness) sensitivityLabels.Add(VolumeRow(p, "Sensibilité", height, seed + 6, step => MouseSensitivity.Value = Step(MouseSensitivity.Value, step)));
        // Inclinaison, balancement des pas et secousses de la caméra (mal des transports).
        if (brightness) motionLabels.Add(VolumeRow(p, "Mouv. caméra", height, seed + 18, step => CameraMotion.Value = Step(CameraMotion.Value, step)));
        // Grain d'écran, dans le menu pause seulement.
        if (brightness) grainLabels.Add(VolumeRow(p, "Grain", height, seed + 8, step => FilmGrain.Value = Step(FilmGrain.Value, step)));
        // Nombre de lampes par objet (Bas, Standard, Haut).
        if (brightness)
        {
            Text light = VolumeRow(p, "Éclairage", height, seed + 10, step => LightQuality.Value += step);
            // Toujours sur une seule ligne : à cette taille, "Standard" et ses traductions tiennent entre les deux flèches.
            OneLineText.Apply(light, 15);
            lightLabels.Add(light);
            // V0.7.22 (Note 05 du Menu Pause) : nombre de particules (V0.7.23 : Très Peu, Peu, Normal, Maximal).
            Text particles = VolumeRow(p, "Particules", height, seed + 14, step => ParticleDensity.Value += step);
            OneLineText.Apply(particles, 15);
            particleLabels.Add(particles);
            // Part de la résolution de l'écran (100 % par défaut). V0.7.6 (14.1) : version navigateur seulement.
#if !UNITY_STANDALONE || UNITY_EDITOR
            resolutionLabels.Add(VolumeRow(p, "Résolution", height, seed + 12, step => ResolutionScale.Value += step));
#endif
        }
        RefreshVolumes();
    }

    static bool Hovered(RectTransform rect) =>
        rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, null);

    static float Step(float value, int step) => Mathf.Round(value * 10f + step) / 10f;

    // V0.8.3 : "Chat Vocal" : 100 %, 90 %... 10 %, Désactivé (le pas vers le bas depuis 10 % désactive, vers le haut réactive à 10 %).
    readonly System.Collections.Generic.List<Text> voiceLabels = new System.Collections.Generic.List<Text>();
    GameObject voiceRow;

    Text VoiceRow(Transform p, float height, int seed)
    {
        Text t = VolumeRow(p, "Chat Vocal", height, seed, step => VoiceChat.Volume = Mathf.Clamp01(Step(VoiceChat.Volume, step)));
        OneLineText.Apply(t, 15);
        return t;
    }

    // Menu pause : le Chat Vocal n'existe qu'en multijoueur (pas en Solo).
    void UpdateVoiceRow()
    {
        if (voiceRow == null) return;
        bool show = net != null && net.InGame && net.RoomCode.Length > 0;
        if (voiceRow.activeSelf != show) voiceRow.SetActive(show);
    }

    Text VolumeRow(Transform p, string title, float height, int seed, System.Action<int> change)
    {
        var row = UiKit.Row(p, height, 8);
        var label = UiKit.Label(row.transform, title, 15, FontStyle.Bold, UiKit.MutedText, height, TextAnchor.MiddleLeft);
        label.GetComponent<LayoutElement>().preferredWidth = 118;
        // V0.8.3 (6.2) : traduit, le titre tient sur sa ligne quelle que soit la langue (il rétrécit au lieu de déborder ou de passer
        // à la ligne).
        // V0.8.4 (Note 01) : jamais sur deux lignes (OneLineText), ni le titre ni l'option.
        OneLineText.Apply(label, 15);
        void Change(int step)
        {
            change(step);
            RefreshVolumes();
            GameAudio.Play2D("pop", 0.6f);
        }
        Text value = UiKit.Selector(row.transform, height, () => Change(-1), () => Change(1));
        value.transform.parent.GetComponent<LayoutElement>().flexibleWidth = 1;
        value.fontSize = 17;
        OneLineText.Apply(value, 17);
        SquareArrows(value, height);
        PaintSelector(value, seed);
        return value;
    }

    void RefreshVolumes()
    {
        foreach (var t in musicLabels) t.text = Mathf.RoundToInt(GameAudio.MusicVolume * 100f) + " %";
        foreach (var t in sfxLabels) t.text = Mathf.RoundToInt(GameAudio.SfxVolume * 100f) + " %";
        foreach (var t in brightLabels) t.text = Mathf.RoundToInt(Brightness.Value * 100f) + " %";
        foreach (var t in sensitivityLabels) t.text = Mathf.RoundToInt(MouseSensitivity.Value * 100f) + " %";
        foreach (var t in motionLabels) t.text = Mathf.RoundToInt(CameraMotion.Value * 100f) + " %";
        foreach (var t in grainLabels) t.text = Mathf.RoundToInt(FilmGrain.Value * 100f) + " %";
        foreach (var t in lightLabels) t.text = LightQuality.Label;
        foreach (var t in resolutionLabels) t.text = ResolutionScale.Label;
        foreach (var t in particleLabels) t.text = ParticleDensity.Label;
        foreach (var t in voiceLabels) t.text = VoiceChat.Label;
    }

    // V0.9.1 (Note 03) : flèches carrées (Lobby et menu pause), avant leur coup de pinceau, qui prend leurs proportions.
    static void SquareArrows(Text label, float size)
    {
        foreach (var b in label.transform.parent.GetComponentsInChildren<Button>())
        {
            b.GetComponent<LayoutElement>().preferredWidth = size;
            b.gameObject.AddComponent<SquareButton>();
        }
    }

    // V0.9.1 (Note 05) : chaque caractère saisi ou effacé fait le même son que dans le Terminal.
    static void TypingSound(InputField field) => field.onValueChanged.AddListener(_ => GameAudio.Play2D("key", 0.3f, 0.2f));

    // Boutons "<" et ">" d'un sélecteur, en coups de pinceau.
    static void PaintSelector(Text label, int seed)
    {
        foreach (var b in label.transform.parent.GetComponentsInChildren<Button>())
            UiKit.Paint(b.gameObject, NeutralGrey, seed++);
    }

    void BuildPause(Transform root)
    {
        // À droite (V0.7.23, Note 03 ; avant : à gauche) : partie, skin (avant le Bouton Rouge), volumes et réglages graphiques, quitter.
        // V0.7.24 (Note 01) : sur toute la hauteur de l'écran, et au-delà : les pics du coup de pinceau (en haut et en bas) sortent de
        // l'écran. Les réglages sont en haut ; les drapeaux, en bas, ne les recouvrent plus.
        pausePanel = UiKit.Panel(root, "Pause", new Vector2(PausePanelWidth, 734));
        UiKit.Paint(pausePanel, PanelBlack, 11);
        ChalkEdges.Create((RectTransform)pausePanel.transform, new Vector2(PausePanelWidth, 734), 11);
        var pauseRect = UiKit.Place(pausePanel, new Vector2(1f, 1f), new Vector2(PausePanelRight, 0));
        pauseRect.anchorMin = new Vector2(1f, 0f);
        pauseRect.offsetMin = new Vector2(pauseRect.offsetMin.x, -PauseOverflow);
        pauseRect.offsetMax = new Vector2(pauseRect.offsetMax.x, PauseOverflow);
        UiKit.Column(pausePanel, 34, 8).padding.top = (int)PauseOverflow + 26;
        Transform p = pausePanel.transform;

        roomText = UiKit.Label(p, "", 14, FontStyle.Normal, Color.white, 26, TextAnchor.MiddleLeft);
        countText = UiKit.Label(p, "", 15, FontStyle.Normal, UiKit.MutedText, 20, TextAnchor.MiddleLeft);
        // V0.8.3 (6.2) : traduits, ils tiennent sur leur ligne (ils rétrécissent au lieu de déborder).
        foreach (var t in new[] { roomText, countText })
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 9;
            t.resizeTextMaxSize = t.fontSize;
        }
        // V0.6.14 (Note 07 du chapitre 3.1) : le réglage disparaît de ce menu dès que le Bouton Rouge est enclenché, jusqu'à
        // la fin de la partie (UpdatePauseSkin).
        pauseSkinLabel = UiKit.Label(p, "Changer de skin", 15, FontStyle.Bold, UiKit.MutedText, 22, TextAnchor.MiddleLeft).gameObject;
        pauseSkin = UiKit.Selector(p, 40, () => ChangeSkin(-1), () => ChangeSkin(1));
        SquareArrows(pauseSkin, 40);
        PaintSelector(pauseSkin, 13);
        // 34 (avant : 36) : en multijoueur, avec toutes les lignes, "Quitter la partie" reste au-dessus des drapeaux.
        VolumeRows(p, 34, 15, true);
        UiKit.Spacer(p, 4);
        var leaveGo = UiKit.Button(p, "Quitter la partie", HostRed, 38, () => net.LeaveGame());
        UiKit.Paint(leaveGo, HostRed, 17);
        MenuButtonHover.Fast(leaveGo);
        // Le reste de la hauteur (le panneau couvre tout l'écran) : les lignes restent serrées en haut, au-dessus des drapeaux.
        var rest = new GameObject("Reste", typeof(RectTransform), typeof(LayoutElement));
        rest.transform.SetParent(p, false);
        rest.GetComponent<LayoutElement>().flexibleHeight = 1000;

        // À gauche (V0.7.23, Note 03 ; avant : à droite) : "Échap pour reprendre le jeu" (clignote lentement), puis les contrôles, un
        // par ligne. Le centre de l'écran reste transparent : on voit le jeu.
        hintPanel = new GameObject("Gauche", typeof(RectTransform));
        hintPanel.transform.SetParent(root, false);
        UiKit.Place(hintPanel, new Vector2(0f, 1f), new Vector2(16, -16));
        ((RectTransform)hintPanel.transform).sizeDelta = new Vector2(400, 520);

#if UNITY_WEBGL
        // V0.8 (16.1) : dans le navigateur, Échap sert aussi à quitter le plein écran : un bouton "Retour" (traduit) ramène au jeu, à
        // la place du texte "Échap pour reprendre le jeu".
        resumeButton = UiKit.Button(hintPanel.transform, "Retour", JoinBlue, 42, () => OrbitCamera.ResumeGame());
        ((RectTransform)resumeButton.transform).sizeDelta = new Vector2(190, 42);
        UiKit.Place(resumeButton, new Vector2(0f, 1f), new Vector2(0, 0));
        UiKit.Paint(resumeButton, JoinBlue, 25);
#else
        resumeLabel = UiKit.Label(hintPanel.transform, "Échap pour reprendre le jeu", 22, FontStyle.BoldAndItalic, Color.white, 40, TextAnchor.MiddleLeft);
        UiKit.Place(resumeLabel.gameObject, new Vector2(0f, 1f), new Vector2(12, 0));
        resumeLabel.rectTransform.sizeDelta = new Vector2(400, 40);
        resumeLabel.raycastTarget = false;
#endif

        // Lignes remplies selon les touches choisies (RefreshControlsList), sous le bouton "Modifier Contrôles".
        const int lines = 11;
        var list = UiKit.Panel(hintPanel.transform, "Controles", new Vector2(400, 68 + 26 + lines * 25 + 48));
        UiKit.Paint(list, PanelBlack, 19);
        ChalkEdges.Create((RectTransform)list.transform, ((RectTransform)list.transform).sizeDelta, 19);
        controlsPanel = UiKit.Place(list, new Vector2(0f, 1f), new Vector2(0, -52));
        UiKit.Column(list, 34, 3);
        UiKit.Label(list.transform, "Contrôles", 16, FontStyle.Bold, UiKit.MutedText, 24, TextAnchor.MiddleLeft);
        for (int i = 0; i < lines; i++)
        {
            // V0.7.11 (Note 09) : une ligne trop longue (selon la langue) rétrécit pour tenir sur sa ligne, sans déborder sur celle d'en
            // dessous.
            var line = UiKit.Label(list.transform, "", 15, FontStyle.Normal, Color.white, 22, TextAnchor.MiddleLeft);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Truncate;
            line.resizeTextForBestFit = true;
            line.resizeTextMinSize = 9;
            line.resizeTextMaxSize = 15;
            controlLines.Add(line);
        }
        foreach (var g in hintPanel.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        // Le bouton "Retour" (WebGL) reste cliquable.
        if (resumeButton != null) resumeButton.GetComponent<Image>().raycastTarget = true;

        UiKit.Spacer(list.transform, 6);
        var edit = UiKit.Button(list.transform, "Modifier Contrôles", JoinBlue, 38, () => controlsUI.Open());
        UiKit.Paint(edit, JoinBlue, 21);
        MenuButtonHover.Fast(edit);
        MenuButtonHover.AddTo(hintPanel);

        controlsUI = gameObject.AddComponent<ControlsUI>();
        controlsUI.Init();
        Controls.Changed += RefreshControlsList;
        RefreshControlsList();
    }

    // Liste des contrôles du menu pause, avec les touches choisies par le joueur.
    public void RefreshControlsList()
    {
        string L(GameAction a) => Controls.Label(a);
        string move = L(GameAction.Forward) + L(GameAction.Left) + L(GameAction.Back) + L(GameAction.Right);
        if (move.Length != 4) move = L(GameAction.Forward) + " / " + L(GameAction.Left) + " / " + L(GameAction.Back) + " / " + L(GameAction.Right);
        var slots = new[] { L(GameAction.Slot1), L(GameAction.Slot2), L(GameAction.Slot3), L(GameAction.Slot4), L(GameAction.Slot5) };
        // V0.7.31 (O20) : la 6e case, seulement une fois la Sacoche prise.
        bool satchel = GameSession.Instance != null && GameSession.Instance.HasSatchel;
        if (satchel) slots = new[] { slots[0], slots[1], slots[2], slots[3], slots[4], L(GameAction.Slot6) };
        string slotKeys = satchel && string.Join("", slots) == "123456" ? Loc.F("{0} à {1}", "1", "6") : string.Join("", slots) == "12345" ? Loc.F("{0} à {1}", "1", "5") : string.Join(" / ", slots);
        string[] text =
        {
            Loc.F("{0} : se déplacer", move),
            Loc.F("{0} : courir", L(GameAction.Run)),
            Loc.F("{0} : marcher discrètement", L(GameAction.Sneak)),
            Loc.F("{0} : sauter", L(GameAction.Jump)),
            Loc.F("{0} : aboyer", L(GameAction.Bark)),
            Loc.T("Souris : orienter la caméra"),
            // V0.7.11 (Note 09) : plus de "(1re personne au plus près)".
            Loc.T("Molette : zoom"),
            Loc.F("{0} : interagir, ramasser, utiliser l'objet", L(GameAction.Interact) + " / " + Loc.T("Clic gauche")),
            Loc.F("{0} : sélectionner un objet", slotKeys),
            Loc.F("{0} : danser", L(GameAction.Dance1) + " / " + L(GameAction.Dance2) + " / " + L(GameAction.Dance3)),
            Loc.T("Échap : menu pause"),
        };
        for (int i = 0; i < controlLines.Count; i++) controlLines[i].text = i < text.Length ? text[i] : "";
    }
}
