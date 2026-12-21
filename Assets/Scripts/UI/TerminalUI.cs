using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Zone de saisie du Terminal, affichée uniquement chez le joueur qui l'utilise.
// V0.6.10 (légère refonte) : le message d'accueil s'écrit caractère par caractère, puis la liste des objets achetables
// (ID et prix) s'affiche d'un coup ; taper un ID achète l'objet. Plus de /buy, /info, /hello, /step1, /skip round ni /sell.
// Restent les commandes secrètes de l'hôte, insensibles à la casse : /kick, /spawn, /tp, /godmod, /give,
// /timer et /open (V0.6.13).
// Tous les messages, hormis les commandes, sont traduits (Note 03).
public class TerminalUI : MonoBehaviour
{
    // V0.7.30 : le message d'accueil donne le numéro du Hub, en chiffre romain (Terminal X).
    string Welcome => Loc.F("Bienvenue sur le Terminal {0} !\nQue voulez-vous acheter ?", GameRules.Roman(session != null && !GameSession.InTutorial ? session.CurrentHub() : 1));
    static string Quit => "\n" + Loc.T("Faire ECHAP pour quitter.");
    const int MaxLines = 18;
    const float TypeSpeed = 90f; // caractères par seconde

    public static bool IsOpen { get; private set; }

    GameSession session;
    GameObject panel;
    Text output;
    InputField input;
    readonly List<string> lines = new List<string>();
    bool waitingBuy;
    // Texte en cours d'écriture (message d'accueil), nombre de caractères déjà affichés, et ce qui s'affiche d'un coup ensuite.
    string typing = "", afterTyping = "";
    float typed;

    // Largeur : l'écran, centré, s'arrête à GaugeGap des jauges (vie, faim, sérénité, parfum), toujours visibles en bas à gauche.
    const float MaxWidth = 550f, MinWidth = 380f, Height = 470f, GaugeGap = 15f;

    void FitWidth()
    {
        Rect screen = ((RectTransform)panel.transform.parent).rect;
        // Écran peu large (4:3) : il est aussi plus haut, le Terminal passe au-dessus des jauges.
        bool above = (screen.height - Height) * 0.5f >= GameHud.GaugesTop;
        float room = screen.width - 2f * (GameHud.GaugesRight + GaugeGap);
        ((RectTransform)panel.transform).sizeDelta = new Vector2(above ? MaxWidth : Mathf.Clamp(room, MinWidth, MaxWidth), Height);
    }

    public void Init(GameSession owner)
    {
        session = owner;
        var canvas = UiKit.CreateCanvas(transform, "TerminalCanvas", 80);
        panel = UiKit.Panel(canvas.transform, "Terminal", new Vector2(MaxWidth, Height), new Color(0.01f, 0.03f, 0.01f, 0.96f));
        UiKit.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero);
        panel.AddComponent<Outline>().effectColor = new Color(0.2f, 0.9f, 0.3f, 0.6f);

        output = UiKit.Label(panel.transform, "", 18, FontStyle.Normal, new Color(0.45f, 1f, 0.5f), 0, TextAnchor.LowerLeft);
        var ort = output.rectTransform;
        ort.anchorMin = new Vector2(0f, 0f);
        ort.anchorMax = new Vector2(1f, 1f);
        ort.offsetMin = new Vector2(22, 74);
        ort.offsetMax = new Vector2(-22, -18);
        output.verticalOverflow = VerticalWrapMode.Truncate;
        output.supportRichText = false;

        input = UiKit.Field(panel.transform, "", "", 40);
        var irt = (RectTransform)input.transform;
        irt.anchorMin = new Vector2(0f, 0f);
        irt.anchorMax = new Vector2(1f, 0f);
        irt.pivot = new Vector2(0.5f, 0f);
        irt.offsetMin = new Vector2(16, 14);
        irt.offsetMax = new Vector2(-16, 64);
        input.textComponent.color = new Color(0.6f, 1f, 0.6f);
        input.GetComponent<Image>().color = new Color(0.1f, 0.25f, 0.1f, 0.6f);
        input.onEndEdit.AddListener(OnEndEdit);
        input.onValueChanged.AddListener(text => { if (IsOpen && text.Length > 0) GameAudio.Play2D("key", 0.3f, 0.2f); });

        // V0.6.13 (FX6) : façon vieux moniteur (lignes de balayage, bords bombés, image fantôme du texte).
        var crt = new GameObject("VieuxMoniteur", typeof(RectTransform), typeof(RawImage));
        crt.transform.SetParent(panel.transform, false);
        var crtRt = (RectTransform)crt.transform;
        crtRt.anchorMin = Vector2.zero;
        crtRt.anchorMax = Vector2.one;
        crtRt.offsetMin = crtRt.offsetMax = Vector2.zero;
        crtOverlay = crt.GetComponent<RawImage>();
        crtOverlay.texture = PostFx.CrtTexture();
        crtOverlay.raycastTarget = false;
        crtGhost = output.gameObject.AddComponent<Shadow>();
        crtGhost.effectColor = new Color(0.45f, 1f, 0.5f, 0.22f);
        crtGhost.effectDistance = new Vector2(3f, -2f);
        BuildCloseButton();

        panel.SetActive(false);
    }

    RawImage crtOverlay;
    Shadow crtGhost;

    // V0.8 (16.1) : dans le navigateur, Échap sert aussi à quitter le plein écran : un bouton "X" en haut à droite ferme le Terminal.
    // V0.9.1 (20, Note 02) : dans la version Windows aussi.
    // Même allure que le Terminal : fond vert très sombre, liseré et croix du vert du texte.
    void BuildCloseButton()
    {
        var go = UiKit.Button(panel.transform, "", new Color(0.02f, 0.08f, 0.03f, 0.95f), 34, () =>
        {
            if (!IsOpen) return;
            GameAudio.Play2D("beep", 0.35f);
            Close();
            OrbitCamera.ResumeGame();
        });
        go.name = "Fermer";
        var rt = UiKit.Place(go, new Vector2(1f, 1f), new Vector2(-10f, -10f));
        rt.sizeDelta = new Vector2(34f, 34f);
        go.AddComponent<Outline>().effectColor = new Color(0.2f, 0.9f, 0.3f, 0.6f);
        var cross = go.GetComponentInChildren<Text>();
        cross.text = "X";
        cross.fontSize = 20;
        cross.color = new Color(0.45f, 1f, 0.5f);
        cross.supportRichText = false;
        // Au-dessus du calque de vieux moniteur (dessiné après les autres enfants du panneau).
        go.transform.SetAsLastSibling();
    }

    // V0.8 (17.3) : Terminal du Hub 0. Rien à acheter : seul son message, écrit en noir, sur l'écran habituel du Terminal.
    // Ouvert sans passer par l'hôte (aucun achat possible, rien à réserver).
    // V0.8.2 (Note 03) : le message s'affiche en haut de l'écran, sans "Faire ECHAP pour quitter", et sans zone de saisie : on ne
    // peut rien y écrire.
    const string MuteMessage = "Ce n'est pas personnel. Pour gagner la partie, il faut parfois sacrifier ses propres pièces. Aussi utiles soient-elles.";
    bool mute;
    Color normalText;

    public void OpenMute()
    {
        if (IsOpen) return;
        SetMute(true);
        IsOpen = true;
        waitingBuy = false;
        typing = afterTyping = "";
        lines.Clear();
        output.text = "";
        Type(Loc.T(MuteMessage), "");
        FitWidth();
        panel.SetActive(true);
        OrbitCamera.LockCursor(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void SetMute(bool on)
    {
        if (!mute) normalText = output.color;
        mute = on;
        output.color = on ? Color.black : normalText;
        crtGhost.effectColor = on ? new Color(0f, 0f, 0f, 0.18f) : new Color(0.45f, 1f, 0.5f, 0.22f);
        input.textComponent.color = on ? Color.black : new Color(0.6f, 1f, 0.6f);
        input.gameObject.SetActive(!on);
        output.alignment = on ? TextAnchor.UpperLeft : TextAnchor.LowerLeft;
    }

    public void Open()
    {
        if (IsOpen) return;
        if (mute) SetMute(false);
        IsOpen = true;
        waitingBuy = false;
        typing = afterTyping = "";
        lines.Clear();
        output.text = "";
        Type(Welcome, ItemList());
        FitWidth();
        panel.SetActive(true);
        OrbitCamera.LockCursor(false);
        Focus();
    }

    public void Close(bool notify = true)
    {
        if (!IsOpen) return;
        IsOpen = false;
        panel.SetActive(false);
        input.text = "";
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (notify && !mute) session.ReleaseTerminal();
    }

    void Update()
    {
        if (IsOpen) FitWidth();
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            OrbitCamera.ResumeGame();
            return;
        }
        if (!IsOpen || typing.Length == 0) return;
        int before = Mathf.FloorToInt(typed);
        typed += TypeSpeed * Time.unscaledDeltaTime;
        int shown = Mathf.Min(typing.Length, Mathf.FloorToInt(typed));
        // Un petit clic de temps en temps pendant que le texte s'écrit.
        if (shown / 6 != before / 6) GameAudio.Play2D("key", 0.15f, 0.2f, 1.4f);
        if (shown >= typing.Length) FlushTyping();
        else Show(typing.Substring(0, shown));
    }

    // Écrit 'text' caractère par caractère, puis affiche 'then' d'un coup.
    void Type(string text, string then)
    {
        FlushTyping();
        typing = text;
        afterTyping = then;
        typed = 0f;
    }

    void FlushTyping()
    {
        if (typing.Length == 0) return;
        string done = typing, then = afterTyping;
        typing = afterTyping = "";
        Print(done);
        if (then.Length > 0) Print(then);
    }

    // Objets achetables, avec leur ID et leur prix. Le Téléporteur Inversé n'y est plus une fois présent dans le Hub de ce Terminal.
    string ItemList()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var def in Items.Buyable())
        {
            if (!session.ForSale(def)) continue;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append("  ").Append(def.terminalId).Append(" - ").Append(def.name).Append(" : ").Append(Items.Price(def.buyPrice));
        }
        return sb.ToString();
    }

    void Focus()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(input.gameObject);
        input.ActivateInputField();
    }

    void OnEndEdit(string text)
    {
        if (!IsOpen) return;
        if (!(Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter))) return;
        input.text = "";
        Focus();
        text = text.Trim();
        if (text.Length == 0) return;
        GameAudio.Play2D("beep", 0.35f);
        Print("> " + text);
        Execute(text);
    }

    // Un ID achète l'objet ; une commande (commençant par "/") est une commande secrète de l'hôte.
    void Execute(string text)
    {
        string lower = text.ToLowerInvariant();
        if (!lower.StartsWith("/"))
        {
            // Hub 0 : rien à vendre, le message revient.
            if (mute) return;
            else Buy(lower);
            return;
        }
#if NO_SECRET_COMMANDS
        // V0.9.0 : build public (WebGLBuilder.BuildPublic) : aucune commande secrète, même pour l'hôte.
        Error(Loc.T("Commande Incorrecte.") + Quit);
#else
        // 18 : pas de commande secrète de partie dans le Tutoriel.
        if (GameSession.InTutorial && lower != "/fps" && lower != "/dev") Error(Loc.T("Commande Incorrecte.") + Quit);
        else if (lower.StartsWith("/give ") && session.IsHost)
        {
            string result = session.Give(text.Substring(6).Trim());
            Print((result ?? Loc.T("Commande invalide.")) + Quit);
        }
        else if (lower.StartsWith("/tp ") && session.IsHost)
        {
            string result = session.Teleport(text.Substring(4).Trim());
            if (result == null) Error(Loc.T("Commande invalide.") + Quit);
            else
            {
                GameAudio.Play2D("beep", 0.35f, 0f, 1.3f);
                Close();
                session.Toast(result);
            }
        }
        else if (lower.StartsWith("/kick ") && session.IsHost)
        {
            string target = text.Substring(6).Trim();
            string kicked = session.Kick(target);
            Print(kicked != null ? Loc.F("Le sujet {0} a été expulsé de la partie.", kicked) + Quit
                                 : Loc.F("Aucun autre sujet nommé {0}.", target) + Quit);
        }
        else if (System.Text.RegularExpressions.Regex.IsMatch(lower, @"^/godmod\s+(on|off)$") && session.IsHost)
        {
            Print(session.SetGodmode(lower.EndsWith("on")) + Quit);
        }
        else if (lower == "/timer" && session.IsHost)
        {
            Print(session.ToggleTimer() + Quit);
        }
        else if (lower.StartsWith("/open ") && session.IsHost)
        {
            string result = int.TryParse(text.Substring(6).Trim(), out int zone) ? session.OpenZoneDoors(zone) : null;
            if (result == null) Error(Loc.T("Commande invalide.") + Quit);
            else Print(result + Quit);
        }
        // V0.8.8 (17.6) : salles fermées de Blockhaus (nombre, zones, ID pour "/tp close x").
        else if (lower == "/close" && session.IsHost)
        {
            Print(session.ClosedRoomsReport() + Quit);
        }
        else if (lower == "/pw" && session.IsHost)
        {
            Print(session.AutoPassword() + Quit);
        }
        else if (lower.StartsWith("/spawn ") && session.IsHost)
        {
            string arg = text.Substring(7).Trim();
            if (int.TryParse(arg, out int id)) Print(session.SpawnEntity(id) + Quit);
            else Error(Loc.T("Commande invalide.") + Quit);
        }
        // V0.8 : affichage local, chez le joueur qui tape la commande (pas seulement l'hôte).
        else if (lower == "/fps")
        {
            Print(Loc.T(FpsDisplay.Toggle() ? "Indications de performance affichées." : "Indications de performance cachées.") + Quit);
        }
        // V0.8.1 : rapports d'erreurs des autres joueurs, chez l'hôte, sous les indications de /fps.
        else if (lower == "/dev" && session.IsHost)
        {
            Print(Loc.T(DevDisplay.Toggle() ? "Rapports d'erreurs affichés." : "Rapports d'erreurs cachés.") + Quit);
        }
        else if (System.Text.RegularExpressions.Regex.IsMatch(lower, @"^/pseudo\s+(on|off)$"))
        {
            bool on = lower.EndsWith("on");
            NameTag.SetEnabled(on);
            Print(Loc.T(on ? "Pseudos affichés." : "Pseudos cachés.") + Quit);
        }
        else
        {
            Error(Loc.T("Commande Incorrecte.") + Quit);
        }
#endif
    }

    void Buy(string arg)
    {
        ItemDef def = int.TryParse(arg, out int id) ? Items.ByTerminalId(id) : null;
        if (def == null || def.buyPrice <= 0 || !session.ForSale(def))
        {
            Error(Loc.T("Commande invalide.") + Quit);
            return;
        }
        if (waitingBuy) return;
        if (def.inventory && !session.HasFreeSlot)
        {
            Error(Loc.F("Votre inventaire est plein ! Impossible d'acheter {0}.", def.name) + Quit);
            return;
        }
        if (session.Cash < def.buyPrice && !session.Godmode)
        {
            Error(Loc.F("Gamelle insuffisante pour acheter {0} ({1}).", def.name, Items.Price(def.buyPrice)) + Quit);
            return;
        }
        waitingBuy = true;
        session.Buy(def);
    }

    // Réponse de l'hôte à une demande d'achat.
    public void OnBuyResult(bool ok, ItemDef def, int cash, bool alreadyOwned)
    {
        waitingBuy = false;
        if (!IsOpen || def == null) return;
        if (ok && def.type == ItemType.TeleporteurInverse)
            Print(Loc.F("Vous avez acheté le Téléporteur Inversé pour {0} !\nIl est apparu au centre du Hub.", Items.Price(session.Godmode ? 0 : def.buyPrice)) + Quit);
        else if (ok)
            Print(Loc.F("Vous avez acheté {0} pour {1} !", def.name, Items.Price(session.Godmode ? 0 : def.buyPrice)) + Quit);
        else if (alreadyOwned)
            Print(Loc.T("Ce Hub possède déjà un Téléporteur Inversé.") + Quit);

        else
            Print(Loc.F("Gamelle insuffisante pour acheter {0} ({1}).", def.name, Items.Price(def.buyPrice)) + Quit);
    }

    void Error(string text)
    {
        GameAudio.Play2D("error", 0.35f);
        Print(text);
    }

    // Le texte tronque par le bas : on retire les lignes les plus anciennes jusqu'à ce que tout tienne
    // (retours à la ligne automatiques compris), pour que le message le plus récent reste toujours visible.
    void Print(string text)
    {
        // Un texte encore en cours d'écriture s'affiche d'abord en entier.
        FlushTyping();
        lines.AddRange(text.Split('\n'));
        if (lines.Count > MaxLines) lines.RemoveRange(0, lines.Count - MaxLines);
        output.text = string.Join("\n", lines);
        while (lines.Count > 1 && TextHeight(output.text) > output.rectTransform.rect.height)
        {
            lines.RemoveAt(0);
            output.text = string.Join("\n", lines);
        }
    }

    // Lignes déjà écrites suivies du début du texte en cours d'écriture (sans le retenir).
    void Show(string partial)
    {
        var shown = new List<string>(lines);
        shown.AddRange(partial.Split('\n'));
        if (shown.Count > MaxLines) shown.RemoveRange(0, shown.Count - MaxLines);
        output.text = string.Join("\n", shown);
        while (shown.Count > 1 && TextHeight(output.text) > output.rectTransform.rect.height)
        {
            shown.RemoveAt(0);
            output.text = string.Join("\n", shown);
        }
    }

    float TextHeight(string text)
    {
        TextGenerationSettings settings = output.GetGenerationSettings(new Vector2(output.rectTransform.rect.width, 0f));
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        return output.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / output.pixelsPerUnit;
    }
}
