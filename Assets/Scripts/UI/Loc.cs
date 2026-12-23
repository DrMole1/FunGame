using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum Lang { En, Fr, Es, Ru }

// Traduction du jeu : le texte français sert de clé, la table donne l'anglais, l'espagnol et le russe.
// Langue anglaise par défaut, choisie avec les drapeaux du lobby et du menu pause (retenue d'une partie à l'autre).
// Ne sont pas traduits : noms propres (Rasput, Couvre Feu… ; V0.7.30 : les noms des entités le sont, Note 02), skins, titre du jeu, commandes du Terminal, et les
// inscriptions "Neutral Room" et "Acquisition Room" sur les murs.
// Pluriels : formes séparées par '|' (français, anglais, espagnol : 2 formes ; russe : 3 formes).
public static class Loc
{
    const string Key = "lang";
    // Journal (logs) envoyé par l'hôte : modèle français + arguments, traduits chez chaque joueur.
    public const char LineStart = '\u0001', Sep = '\u0002';

    static Lang current = (Lang)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)Lang.En), 0, 3);
    public static Lang Current => current;
    public static event System.Action Changed;
    static readonly List<LocText> bound = new List<LocText>();

    public static void Set(Lang lang)
    {
        if (lang == current) return;
        current = lang;
        PlayerPrefs.SetInt(Key, (int)lang);
        PlayerPrefs.Save();
        bound.RemoveAll(t => t == null);
        foreach (var t in bound) t.Refresh();
        Changed?.Invoke();
    }

    public static string T(string fr)
    {
        if (string.IsNullOrEmpty(fr) || current == Lang.Fr) return fr;
        return table.TryGetValue(fr, out var row) ? row[(int)current] : fr;
    }

    public static string F(string fr, params object[] args) => string.Format(T(fr), args);

    // Forme plurielle selon n, puis mise en forme ({0} vaut en général n).
    public static string N(int n, string fr, params object[] args)
    {
        string[] forms = T(fr).Split('|');
        int i;
        switch (current)
        {
            case Lang.Fr: i = n > 1 ? 1 : 0; break;
            case Lang.Ru:
                int m10 = Mathf.Abs(n) % 10, m100 = Mathf.Abs(n) % 100;
                i = m10 == 1 && m100 != 11 ? 0 : m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14) ? 1 : 2;
                break;
            default: i = n == 1 ? 0 : 1; break;
        }
        return string.Format(forms[Mathf.Min(i, forms.Length - 1)], args);
    }

    public static string Price(int amount) => N(amount, "{0} croquette|{0} croquettes", amount);

    // Texte d'interface fixe : retraduit à chaque changement de langue.
    public static void Bind(Text text, string fr)
    {
        if (text == null) return;
        var lt = text.GetComponent<LocText>();
        if (lt == null)
        {
            lt = text.gameObject.AddComponent<LocText>();
            lt.text = text;
            bound.Add(lt);
        }
        lt.key = fr;
        lt.Refresh();
    }

    // Arguments d'une ligne de journal : "§" + clé à traduire, "¤" + prix, sinon texte tel quel (pseudo, nombre…).
    public static string Tr(string fr) => "§" + fr;
    public static string Pr(int amount) => "¤" + amount;

    // n < 0 : pas de pluriel.
    public static string Encode(string fr, int n, params string[] args) =>
        LineStart + fr + Sep + n + (args.Length > 0 ? Sep + string.Join(Sep.ToString(), args) : "");

    public static string Line(string line)
    {
        int start = line.IndexOf(LineStart);
        if (start < 0) return line;
        string[] p = line.Substring(start + 1).Split(Sep);
        if (p.Length < 2) return line;
        var args = new object[p.Length - 2];
        for (int i = 2; i < p.Length; i++)
        {
            string a = p[i];
            args[i - 2] = a.StartsWith("§") ? T(a.Substring(1))
                : a.StartsWith("¤") && int.TryParse(a.Substring(1), out int price) ? Price(price) : a;
        }
        int.TryParse(p[1], out int n);
        return line.Substring(0, start) + (n >= 0 ? N(n, p[0], args) : F(p[0], args));
    }

    // Lignes R(français, anglais, espagnol, russe), rangées dans l'ordre de l'enum Lang.
    static readonly Dictionary<string, string[]> table = Build(new[]
    {
        // ---------- Lobby et menu pause ----------
        R("Pseudo", "Nickname", "Apodo", "Никнейм"),
        R("Votre pseudo", "Your nickname", "Tu apodo", "Ваш никнейм"),
        R("Partie Solo", "Solo Game", "Partida en solitario", "Одиночная игра"),
        R("Tutoriel", "Tutorial", "Tutorial", "Обучение"),
        R("Héberger une partie", "Host a game", "Crear una partida", "Создать игру"),
        R("Skin", "Skin", "Aspecto", "Скин"),
        R("Rejoindre une partie", "Join a game", "Unirse a una partida", "Присоединиться к игре"),
        R("Code (ex. K7QXPM)", "Code (e.g. K7QXPM)", "Código (ej. K7QXPM)", "Код (напр. K7QXPM)"),
        R("Ecrire un Code", "Enter a Code", "Escribe un Código", "Введите код"),
        R("Rejoindre", "Join", "Unirse", "Войти"),
        R("Quitter", "Quit", "Salir", "Выход"),
        R("Musique", "Music", "Música", "Музыка"),
        R("Effets sonores", "Sound effects", "Efectos sonoros", "Эффекты"),
        R("Luminosité", "Brightness", "Brillo", "Яркость"),
        R("Sensibilité", "Sensitivity", "Sensibilidad", "Чувствит."),
        R("Mouv. caméra", "Camera motion", "Mov. de cámara", "Движ. камеры"),
        R("Grain", "Grain", "Grano", "Зерно"),
        R("Éclairage", "Lighting", "Iluminación", "Освещение"),
        R("Résolution", "Resolution", "Resolución", "Разрешение"),
        R("Particules", "Particles", "Partículas", "Частицы"),
        R("Très Peu", "Very Few", "Muy Pocas", "Очень мало"),
        R("Peu", "Few", "Pocas", "Мало"),
        R("Normal", "Normal", "Normal", "Обычно"),
        R("Maximal", "Maximum", "Máximo", "Максимум"),
        R("Chargement…", "Loading…", "Cargando…", "Загрузка…"),
        R("Impossible de rejoindre. La partie a déjà commencé (seuls ses joueurs peuvent revenir, avec le même pseudo).", "Cannot join. The game has already started (only its players can come back, with the same name).", "No se puede unir. La partida ya ha comenzado (solo sus jugadores pueden volver, con el mismo apodo).", "Невозможно присоединиться. Игра уже началась (вернуться могут только её игроки, с тем же ником)."),
        R("Bas", "Low", "Bajo", "Низкое"),
        R("Standard", "Standard", "Estándar", "Обычное"),
        R("Haut", "High", "Alto", "Высокое"),
        R("Changer de skin", "Change skin", "Cambiar de aspecto", "Сменить скин"),
        R("Quitter la partie", "Leave game", "Abandonar la partida", "Покинуть игру"),
        R("Copier le lien d'invitation", "Copy invite link", "Copiar enlace de invitación", "Копировать ссылку-приглашение"),
        R("Lien copié !", "Link copied!", "¡Enlace copiado!", "Ссылка скопирована!"),
        R("<b>Partie solo</b>", "<b>Solo game</b>", "<b>Partida en solitario</b>", "<b>Одиночная игра</b>"),
        R("Vous hébergez la partie  <b>{0}</b>", "You are hosting game  <b>{0}</b>", "Eres el anfitrión de la partida  <b>{0}</b>", "Вы создали игру  <b>{0}</b>"),
        R("Partie  <b>{0}</b>", "Game  <b>{0}</b>", "Partida  <b>{0}</b>", "Игра  <b>{0}</b>"),
        R("{0} joueur connecté (max {1})|{0} joueurs connectés (max {1})", "{0} player connected (max {1})|{0} players connected (max {1})",
            "{0} jugador conectado (máx. {1})|{0} jugadores conectados (máx. {1})", "{0} игрок в сети (макс. {1})|{0} игрока в сети (макс. {1})|{0} игроков в сети (макс. {1})"),
        R("Invitation reçue : choisissez un pseudo puis cliquez sur Rejoindre.", "Invitation received: choose a nickname, then click Join.",
            "Invitación recibida: elige un apodo y haz clic en Unirse.", "Получено приглашение: выберите никнейм и нажмите «Войти»."),
        R("Échap pour reprendre le jeu", "Esc to resume the game", "Esc para reanudar el juego", "Esc — вернуться в игру"),
        R("Contrôles", "Controls", "Controles", "Управление"),
        R("{0} : se déplacer", "{0}: move", "{0}: moverse", "{0}: движение"),
        R("{0} : courir", "{0}: run", "{0}: correr", "{0}: бег"),
        R("{0} : marcher discrètement", "{0}: sneak", "{0}: caminar con sigilo", "{0}: красться"),
        R("{0} : sauter", "{0}: jump", "{0}: saltar", "{0}: прыжок"),
        R("{0} : aboyer", "{0}: bark", "{0}: ladrar", "{0}: лаять"),
        R("Souris : orienter la caméra", "Mouse: turn the camera", "Ratón: girar la cámara", "Мышь: поворот камеры"),
        R("Molette : zoom", "Wheel: zoom", "Rueda: zoom", "Колесо: зум"),
        R("{0} : interagir, ramasser, utiliser l'objet", "{0}: interact, pick up, use item", "{0}: interactuar, recoger, usar objeto", "{0}: взаимодействие, подбор, предмет"),
        R("{0} : sélectionner un objet", "{0}: select an item", "{0}: seleccionar un objeto", "{0}: выбрать предмет"),
        R("{0} : danser", "{0}: dance", "{0}: bailar", "{0}: танцевать"),
        R("{0} à {1}", "{0} to {1}", "{0} a {1}", "{0}–{1}"),
        // Fenêtre "Modifier Contrôles".
        R("Modifier Contrôles", "Edit Controls", "Editar controles", "Настроить управление"),
        R("Cliquez sur une touche pour la modifier, puis appuyez sur la nouvelle touche (Échap : annuler).",
            "Click a key to change it, then press the new key (Esc: cancel).",
            "Haz clic en una tecla para cambiarla y pulsa la nueva tecla (Esc: cancelar).",
            "Нажмите на клавишу, чтобы изменить её, затем нажмите новую (Esc: отмена)."),
        R("Appuyez sur une touche…", "Press a key…", "Pulsa una tecla…", "Нажмите клавишу…"),
        R("Réinitialiser", "Reset", "Restablecer", "Сбросить"),
        R("Fermer", "Close", "Cerrar", "Закрыть"),
        R("Avancer", "Forward", "Avanzar", "Вперёд"),
        R("Reculer", "Back", "Retroceder", "Назад"),
        R("Gauche", "Left", "Izquierda", "Влево"),
        R("Droite", "Right", "Derecha", "Вправо"),
        R("Courir", "Run", "Correr", "Бег"),
        R("Marcher discrètement", "Sneak", "Caminar con sigilo", "Красться"),
        R("Sauter", "Jump", "Saltar", "Прыжок"),
        R("Aboyer", "Bark", "Ladrar", "Лай"),
        R("Interagir / utiliser l'objet", "Interact / use item", "Interactuar / usar objeto", "Взаимодействие / предмет"),
        R("Objet 1", "Item 1", "Objeto 1", "Предмет 1"),
        R("Objet 2", "Item 2", "Objeto 2", "Предмет 2"),
        R("Objet 3", "Item 3", "Objeto 3", "Предмет 3"),
        R("Objet 4", "Item 4", "Objeto 4", "Предмет 4"),
        R("Objet 5", "Item 5", "Objeto 5", "Предмет 5"),
        R("Objet 6", "Item 6", "Objeto 6", "Предмет 6"),
        R("Danse 1", "Dance 1", "Baile 1", "Танец 1"),
        R("Danse 2", "Dance 2", "Baile 2", "Танец 2"),
        R("Danse 3", "Dance 3", "Baile 3", "Танец 3"),
        // Noms de touches.
        R("Espace", "Space", "Espacio", "Пробел"),
        R("Clic gauche", "Left click", "Clic izquierdo", "ЛКМ"),
        R("Clic droit", "Right click", "Clic derecho", "ПКМ"),
        R("Clic molette", "Middle click", "Clic central", "СКМ"),
        R("Entrée", "Enter", "Intro", "Enter"),
        // V0.8 : la touche Retour arrière (avant : "Retour", désormais le bouton du menu pause).
        R("Shift D", "Right Shift", "Shift der.", "Правый Shift"),
        R("Ctrl D", "Right Ctrl", "Ctrl der.", "Правый Ctrl"),
        R("Échap : menu pause", "Esc: pause menu", "Esc: menú de pausa", "Esc: меню паузы"),

        // ---------- Réseau ----------
        R("Délai de connexion dépassé. Réessayez.", "Connection timed out. Please try again.", "Tiempo de conexión agotado. Inténtalo de nuevo.", "Время подключения истекло. Попробуйте ещё раз."),
        R("Votre onglet était en arrière-plan : la partie était figée pour les autres joueurs. Gardez-le au premier plan.",
            "Your tab was in the background: the game was frozen for the other players. Keep it in the foreground.",
            "Tu pestaña estaba en segundo plano: la partida se quedó congelada para los demás jugadores. Mantenla en primer plano.",
            "Ваша вкладка была в фоне: у других игроков игра зависла. Держите её на переднем плане."),
        R("Création de la partie…", "Creating the game…", "Creando la partida…", "Создание игры…"),
        R("Ce pseudo contient un mot interdit.", "This nickname contains a forbidden word.", "Este apodo contiene una palabra prohibida.", "Этот ник содержит запрещённое слово."),
        R("Message refusé : il contient un mot interdit.", "Message refused: it contains a forbidden word.", "Mensaje rechazado: contiene una palabra prohibida.", "Сообщение отклонено: оно содержит запрещённое слово."),
        R("Entrez le code de la partie à rejoindre.", "Enter the code of the game to join.", "Introduce el código de la partida a la que quieres unirte.", "Введите код игры, к которой хотите присоединиться."),
        R("Connexion à la partie {0}…", "Connecting to game {0}…", "Conectando a la partida {0}…", "Подключение к игре {0}…"),
        R("La connexion avec l'hôte a été perdue.", "The connection to the host was lost.", "Se ha perdido la conexión con el anfitrión.", "Соединение с хостом потеряно."),
        R("L'hôte a quitté la partie.", "The host left the game.", "El anfitrión ha abandonado la partida.", "Хост покинул игру."),
        R("Vous avez été expulsé de la partie par l'hôte.", "You were kicked from the game by the host.", "El anfitrión te ha expulsado de la partida.", "Хост исключил вас из игры."),
        R("Impossible de rejoindre : votre version du jeu ({0}) n'est pas celle de l'hôte ({1}).", "Cannot join: your game version ({0}) is not the host's ({1}).", "No se puede unir: tu versión del juego ({0}) no es la del anfitrión ({1}).", "Невозможно присоединиться: ваша версия игры ({0}) не совпадает с версией хоста ({1})."),
        R("La partie est complète ({0} joueurs maximum).", "The game is full ({0} players max).", "La partida está completa ({0} jugadores como máximo).", "Игра заполнена (максимум игроков: {0})."),
        R("Partie introuvable. Vérifiez le code.", "Game not found. Check the code.", "Partida no encontrada. Comprueba el código.", "Игра не найдена. Проверьте код."),
        R("Rejoindre une partie ne fonctionne que dans la version navigateur.", "Joining a game only works in the browser version.",
            "Unirse a una partida solo funciona en la versión de navegador.", "Присоединиться к игре можно только в браузерной версии."),
        R("Bibliothèque réseau non chargée. Vérifiez votre connexion internet.", "Network library not loaded. Check your internet connection.",
            "Biblioteca de red no cargada. Comprueba tu conexión a internet.", "Сетевая библиотека не загружена. Проверьте подключение к интернету."),
        R("Votre navigateur ne supporte pas WebRTC.", "Your browser does not support WebRTC.", "Tu navegador no es compatible con WebRTC.", "Ваш браузер не поддерживает WebRTC."),
        R("Impossible de joindre le serveur de connexion.", "Unable to reach the connection server.", "No se puede contactar con el servidor de conexión.", "Не удаётся связаться с сервером подключения."),
        R("Erreur réseau ({0}).", "Network error ({0}).", "Error de red ({0}).", "Сетевая ошибка ({0})."),

        // ---------- HUD ----------
        R("Nouvelle partie", "New game", "Nueva partida", "Новая игра"),
        R("Aucun sujet de test en vie. L'expérience peut continuer.", "No test subjects left alive. The experiment can continue.",
            "Ningún sujeto de prueba sigue con vida. El experimento puede continuar.", "Ни одного живого подопытного. Эксперимент может продолжаться."),
        R("Revenir au Lobby", "Back to the Lobby", "Volver al lobby", "Вернуться в лобби"),
        R("MORT", "DEAD", "MUERTO", "МЁРТВ"),
        R("EN VIE", "ALIVE", "VIVO", "ЖИВ"),
        R("PV", "HP", "PV", "ОЗ"),
        R("Sérénité", "Serenity", "Serenidad", "Спокойствие"),
        R("ESPACE", "SPACE", "ESPACIO", "ПРОБЕЛ"),
        R("N", "N", "N", "С"),
        R("E", "E", "E", "В"),
        R("S", "S", "S", "Ю"),
        R("O", "W", "O", "З"),

        // ---------- Post-It et Télévision ----------
        R("Écrivez votre message ({0} caractères max).\nIl ne pourra plus être modifié.", "Write your message ({0} characters max).\nIt cannot be changed afterwards.",
            "Escribe tu mensaje ({0} caracteres máx.).\nNo se podrá modificar.", "Напишите сообщение (не более {0} символов).\nИзменить его будет нельзя."),
        R("Votre message…", "Your message…", "Tu mensaje…", "Ваше сообщение…"),
        R("Entrée : accrocher · Échap : annuler", "Enter: stick · Esc: cancel", "Intro: pegar · Esc: cancelar", "Enter: прикрепить · Esc: отмена"),

        // ---------- Terminal ----------
        R("Bienvenue sur le Terminal {0} !\nQue voulez-vous acheter ?", "Welcome to Terminal {0}!\nWhat would you like to buy?",
            "¡Bienvenido al Terminal {0}!\n¿Qué quieres comprar?", "Добро пожаловать в Терминал {0}!\nЧто вы хотите купить?"),
        R("Faire ECHAP pour quitter.", "Press ESC to exit.", "Pulsa ESC para salir.", "Нажмите ESC, чтобы выйти."),
        R("Commande invalide.", "Invalid command.", "Comando no válido.", "Неверная команда."),
        R("Commande Incorrecte.", "Incorrect command.", "Comando incorrecto.", "Некорректная команда."),
        R("Le sujet {0} a été expulsé de la partie.", "Subject {0} was kicked from the game.", "El sujeto {0} ha sido expulsado de la partida.", "Субъект {0} исключён из игры."),
        R("Aucun autre sujet nommé {0}.", "No other subject named {0}.", "Ningún otro sujeto se llama {0}.", "Нет другого субъекта с именем {0}."),
        R("Votre inventaire est plein ! Impossible d'acheter {0}.", "Your inventory is full! Cannot buy {0}.", "¡Tu inventario está lleno! No puedes comprar {0}.", "Инвентарь полон! Невозможно купить «{0}»."),
        R("Gamelle insuffisante pour acheter {0} ({1}).", "Not enough in the bowl to buy {0} ({1}).", "No hay suficiente en el cuenco para comprar {0} ({1}).", "В миске не хватает на «{0}» ({1})."),
        R("Vous avez acheté le Téléporteur Inversé pour {0} !\nIl est apparu au centre du Hub.",
            "You bought the Reverse Teleporter for {0}!\nIt appeared in the middle of the Hub.",
            "¡Has comprado el Teletransportador Inverso por {0}!\nHa aparecido en el centro del Hub.",
            "Вы купили обратный телепорт за {0}!\nОн появился в центре Хаба."),
        R("Vous avez acheté {0} pour {1} !", "You bought {0} for {1}!", "¡Has comprado {0} por {1}!", "Вы купили «{0}» за {1}!"),
        R("Ce Hub possède déjà un Téléporteur Inversé.", "This Hub already has a Reverse Teleporter.", "Este Hub ya tiene un Teletransportador Inverso.", "В этом Хабе уже есть обратный телепорт."),
        R("Le quota de la manche n'est pas encore atteint.", "The round quota has not been reached yet.", "Todavía no se ha alcanzado la cuota de la ronda.", "Квота раунда ещё не выполнена."),

        // ---------- Commandes de l'hôte ----------
        R("Aucun objet n'a l'ID {0}.", "No item has the ID {0}.", "Ningún objeto tiene el ID {0}.", "Нет предмета с ID {0}."),
        R("Votre inventaire est plein ! Impossible de recevoir {0}.", "Your inventory is full! Cannot receive {0}.", "¡Tu inventario está lleno! No puedes recibir {0}.", "Инвентарь полон! Невозможно получить «{0}»."),
        R("Vous avez reçu : {0}.", "You received: {0}.", "Has recibido: {0}.", "Вы получили: {0}."),
        R("Recharge : {0} s", "Recharging: {0} s", "Recarga: {0} s", "Перезарядка: {0} с"),
        R("Le Téléporteur Inversé est apparu au centre du Hub.", "The Reverse Teleporter appeared in the middle of the Hub.",
            "El Teletransportador Inverso ha aparecido en el centro del Hub.", "Обратный телепорт появился в центре Хаба."),
        R("Aucune Balise du flux de ce Hub : le Téléporteur Inversé n'a nulle part où vous envoyer.",
            "No Beacon in this Hub's flow: the Reverse Teleporter has nowhere to send you.",
            "Ninguna Baliza en el flujo de este Hub: el Teletransportador Inverso no tiene adónde enviarte.",
            "В потоке этого Хаба нет маяков: обратному телепорту некуда вас отправить."),
        R("Impossible pour le moment.", "Not possible right now.", "Imposible por el momento.", "Сейчас это невозможно."),
        R("Un Réveil sonne quelque part dans la Zone {0}...", "A Réveil is ringing somewhere in Zone {0}...", "Un Réveil suena en algún lugar de la Zona {0}...", "Где-то в Зоне {0} звенит Réveil..."),
        R("Les Lasers ne peuvent plus apparaître une fois le terrain généré.", "Lasers can no longer appear once the terrain is generated.",
            "Los Láseres ya no pueden aparecer una vez generado el terreno.", "Лазеры не могут появиться после генерации местности."),
        R("La Reine rôde désormais dans la Zone {0}...", "The Queen now prowls Zone {0}...", "La Reina merodea ahora por la Zona {0}...", "Ферзь теперь бродит по Зоне {0}..."),
        R("La Tour arpente désormais la Zone {0}...", "The Rook now paces Zone {0}...", "La Torre recorre ahora la Zona {0}...", "Ладья теперь расхаживает по Зоне {0}..."),
        R("Des Pions s'installent dans la Zone {0}...", "Pions are settling into Zone {0}...", "Unos Pions se instalan en la Zona {0}...", "В Зоне {0} обосновываются Pions..."),
        R("Un Pion Dominateur s'installe dans la Zone {0}...", "A Pion Dominateur is settling into Zone {0}...", "Un Pion Dominateur se instala en la Zona {0}...", "В Зоне {0} обосновывается Pion Dominateur..."),
        R("Un Pion Hypnotiseur s'installe dans la Zone {0}...", "A Pion Hypnotiseur is settling into Zone {0}...", "Un Pion Hypnotiseur se instala en la Zona {0}...", "В Зоне {0} обосновывается Pion Hypnotiseur..."),
        R("Un Pion Roi des Canards s'installe dans la Zone {0}...", "A Pion Roi des Canards is settling into Zone {0}...", "Un Pion Roi des Canards se instala en la Zona {0}...", "В Зоне {0} обосновывается Pion Roi des Canards..."),
        R("Un Pion Nerveux s'installe dans la Zone {0}...", "A Pion Nerveux is settling into Zone {0}...", "Un Pion Nerveux se instala en la Zona {0}...", "В Зоне {0} обосновывается Pion Nerveux..."),
        R("La Cloche attend dans la Zone {0}...", "La Cloche is waiting in Zone {0}...", "La Cloche espera en la Zona {0}...", "La Cloche ждёт в Зоне {0}..."),
        R("Une Cloche Ailée survole désormais la Zone {0}...", "A Cloche Ailée now flies over Zone {0}...", "Una Cloche Ailée sobrevuela ahora la Zona {0}...", "Cloche Ailée теперь летает над Зоной {0}..."),
        R("Une Cloche à Ressort bondit désormais dans la Zone {0}...", "A Cloche à Ressort now bounces around Zone {0}...", "Una Cloche à Ressort salta ahora por la Zona {0}...", "Cloche à Ressort теперь прыгает по Зоне {0}..."),
        R("Une Cloche d'Alerte arpente désormais la Zone {0}...", "A Cloche d'Alerte now paces Zone {0}...", "Una Cloche d'Alerte recorre ahora la Zona {0}...", "Cloche d'Alerte теперь расхаживает по Зоне {0}..."),
        R("Une Cloche de Combat arpente désormais la Zone {0}...", "A Cloche de Combat now paces Zone {0}...", "Una Cloche de Combat recorre ahora la Zona {0}...", "Cloche de Combat теперь расхаживает по Зоне {0}..."),
        R("Le Fou sourit désormais dans la Zone {0}...", "The Bishop now smiles in Zone {0}...", "El Alfil sonríe ahora en la Zona {0}...", "Слон теперь улыбается в Зоне {0}..."),
        R("Le Roi arpente désormais la Zone {0}...", "The King now paces Zone {0}...", "El Rey recorre ahora la Zona {0}...", "Король теперь расхаживает по Зоне {0}..."),
        R("Le Cavalier galope désormais dans la Zone {0}...", "The Knight now gallops through Zone {0}...", "El Caballo galopa ahora por la Zona {0}...", "Конь теперь скачет по Зоне {0}..."),
        R("Aucune entité n'a l'ID {0}.", "No entity has the ID {0}.", "Ninguna entidad tiene el ID {0}.", "Нет сущности с ID {0}."),
        R("Godmod activé : achats gratuits, invincible, sérénité intacte, jamais immobilisé.", "Godmode on: free purchases, invincible, serenity intact, never immobilized.",
            "Godmode activado: compras gratis, invencible, serenidad intacta, nunca inmovilizado.", "Режим бога включён: бесплатные покупки, неуязвимость, спокойствие не тратится, без обездвиживания."),
        R("Godmod désactivé.", "Godmode off.", "Godmode desactivado.", "Режим бога выключен."),
        R("une fermeture éclair", "a zipper", "una cremallera", "молния"),
        R("Maintenir le clic sur le glyphe", "Hold click on the glyph", "Mantén el clic en el glifo", "Удерживайте клик на глифе"),
        R("Protocole", "Protocol", "Protocolo", "Протокол"),
        R("Protocole :", "Protocol:", "Protocolo:", "Протокол:"),
        // V0.7.9 : chaque ligne finit par l'image de son glyphe (posée par ProtocolBoard).
        R("1) Tu peux rester assis :", "1) You may stay seated:", "1) Puedes quedarte sentado:", "1) Можешь сидеть:"),
        R("2) Tu peux aboyer :", "2) You may bark:", "2) Puedes ladrar:", "2) Можешь лаять:"),
        R("3) Tu peux aller à la niche :", "3) You may go to your kennel:", "3) Puedes ir a la caseta:", "3) Можешь идти в будку:"),
        R("Maintenant, survis.", "Now, survive.", "Ahora, sobrevive.", "А теперь выживи."),
        R("Timer arrêté.", "Timer stopped.", "Temporizador detenido.", "Таймер остановлен."),
        R("Le timer reprend.", "The timer resumes.", "El temporizador continúa.", "Таймер снова идёт."),
        R("La Control Room n'est pas encore construite.", "The Control Room has not been built yet.", "La Control Room aún no está construida.", "Control Room ещё не построена."),
        R("Le mot de passe est déjà saisi.", "The password has already been entered.", "La contraseña ya está introducida.", "Пароль уже введён."),
        R("Le mot de passe s'écrira dès qu'une Cloche Décorative sera posée sur le promontoire.", "The password will be typed as soon as a Decorative Bell is placed on the pedestal.", "La contraseña se escribirá en cuanto se coloque una Campana Decorativa sobre el pedestal.", "Пароль введётся, как только на постамент поставят Декоративный Колокол."),
        R("Saisie automatique du mot de passe.", "Typing the password automatically.", "Introduciendo la contraseña automáticamente.", "Автоматический ввод пароля."),
        R("Portes de la Zone {0} ouvertes.", "Zone {0} doors opened.", "Puertas de la Zona {0} abiertas.", "Двери зоны {0} открыты."),
        R("Téléporté près de {0}.", "Teleported near {0}.", "Teletransportado cerca de {0}.", "Вы телепортировались к {0}."),
        R("Téléporté devant la porte de la Neutral Room de la Zone 1.", "Teleported in front of the Zone 1 Neutral Room door.", "Teletransportado delante de la puerta de la Neutral Room de la Zona 1.", "Вы телепортировались к двери Neutral Room Зоны 1."),
        R("Téléporté dans la Zone {0}.", "Teleported to Zone {0}.", "Teletransportado a la Zona {0}.", "Вы телепортировались в Зону {0}."),
        R("Téléporté dans la Zone {0} ({1}).", "Teleported to Zone {0} ({1}).", "Teletransportado a la Zona {0} ({1}).", "Вы телепортировались в Зону {0} ({1})."),
        R("Téléporté dans le Hub {0}.", "Teleported to Hub {0}.", "Teletransportado al Hub {0}.", "Вы телепортировались в Хаб {0}."),
        R("Baba Yaga vous observe...", "Baba Yaga is watching you...", "Baba Yaga te observa...", "Баба-яга наблюдает за вами..."),
        R("La Tête de Cloche vous traque...", "La Tête de Cloche is hunting you...", "La Tête de Cloche te está cazando...", "La Tête de Cloche охотится на вас..."),

        // ---------- Partie ----------
        R("Quelqu'un est déjà dans ce Canon.", "Someone is already in this Cannon.", "Ya hay alguien en este Cañón.", "В этой пушке уже кто-то есть."),
        R("Un autre joueur peut vous réanimer depuis votre Chenil, dans le Hub.", "Another player can revive you from your Kennel, in the Hub.",
            "Otro jugador puede reanimarte desde tu Caseta, en el Hub.", "Другой игрок может оживить вас у вашей будки в Хабе."),
        R("Vous êtes mort. Vous regardez {0} (clic : changer de joueur).", "You are dead. You are watching {0} (click: switch player).",
            "Estás muerto. Estás viendo a {0} (clic: cambiar de jugador).", "Вы мертвы. Вы наблюдаете: {0} (клик: сменить игрока)."),
        R("Vous êtes mort.", "You are dead.", "Estás muerto.", "Вы мертвы."),
        R("Quota : {0} / {1}", "Quota: {0} / {1}", "Cuota: {0} / {1}", "Квота: {0} / {1}"),
        R("Gamelle : {0}", "Bowl: {0}", "Cuenco: {0}", "Миска: {0}"),
        R("Manche {0}", "Round {0}", "Ronda {0}", "Раунд {0}"),
        R("{0} mort|{0} morts", "{0} death|{0} deaths", "{0} muerte|{0} muertes", "{0} смерть|{0} смерти|{0} смертей"),
        R("{0} croquette|{0} croquettes", "{0} kibble|{0} kibbles", "{0} croqueta|{0} croquetas", "{0} сухарик|{0} сухарика|{0} сухариков"),
        R("Votre vie et votre sérénité sont déjà au maximum.", "Your health and serenity are already full.", "Tu vida y tu serenidad ya están al máximo.", "Здоровье и спокойствие уже на максимуме."),
        R("Miam ! +{0} PV, +{1} de sérénité", "Yum! +{0} HP, +{1} serenity", "¡Ñam! +{0} PV, +{1} de serenidad", "Ням! +{0} ОЗ, +{1} спокойствия"),
        R("Visez le boîtier de verre d'un glyphe pour le briser avec la Clé.", "Aim at a glyph's glass case to break it with the Key.",
            "Apunta a la urna de cristal de un glifo para romperla con la Llave.", "Наведитесь на стеклянный футляр глифа, чтобы разбить его ключом."),
        R("Visez un mur tout proche pour y accrocher le Post-It.", "Aim at a nearby wall to stick the Post-It on it.", "Apunta a una pared cercana para pegar el Post-It.", "Наведитесь на ближайшую стену, чтобы прикрепить Post-It."),
        R("Visez le sol, tout près de vous, pour y poser : {0}.", "Aim at the ground right next to you to place: {0}.",
            "Apunta al suelo, justo a tu lado, para colocar: {0}.", "Наведитесь на землю рядом с собой, чтобы поставить: {0}."),
        R("{0} : à poser hors du Hub.", "{0}: must be placed outside the Hub.", "{0}: debe colocarse fuera del Hub.", "{0}: ставится только вне Хаба."),
        R("{0} : à poser à plus d'1 mètre d'un mur.", "{0}: must be placed more than 1 meter from a wall.", "{0}: debe colocarse a más de 1 metro de una pared.", "{0}: ставится дальше 1 метра от стены."),
        R("Votre inventaire est plein !", "Your inventory is full!", "¡Tu inventario está lleno!", "Инвентарь полон!"),
        R("Seul l'hôte de la partie peut appuyer sur le Bouton Rouge.", "Only the host can press the Red Button.", "Solo el anfitrión puede pulsar el Botón Rojo.", "Только хост может нажать Красную кнопку."),
        R("Aucune manche n'est en cours.", "No round is in progress.", "No hay ninguna ronda en curso.", "Раунд сейчас не идёт."),
        R("Le quota n'a pas été atteint.", "The quota was not reached.", "No se alcanzó la cuota.", "Квота не выполнена."),
        R("En attente de l'hôte pour une nouvelle partie…", "Waiting for the host to start a new game…", "Esperando a que el anfitrión inicie una nueva partida…", "Ожидание новой игры от хоста…"),
        R("Téléporté près du chien.", "Teleported next to the dog.", "Teletransportado junto al perro.", "Телепортирован к собаке."),
        // V0.7.32 (17.7) : écrit au mur, à côté de la Carte Magnétique 2.
        R("Nul souci plus lancinant pour l'homme resté incliné que de trouver au plus vite devant qui rester libre.", "No care more haunting for the man who has stayed bowed than to find, as soon as he can, before whom to remain free.", "Ninguna inquietud más punzante para el hombre que ha permanecido inclinado que hallar cuanto antes ante quién permanecer libre.", "Нет заботы мучительнее для человека, оставшегося склонённым, чем поскорее найти, перед кем остаться свободным."),
        // V0.8.8 (17.6) : "/close" et "/tp close x".
        R("Aucune salle fermée de Blockhaus dans les zones générées.", "No locked Blockhaus room in the generated zones.",
            "Ninguna sala cerrada de Blockhaus en las zonas generadas.", "В созданных зонах нет запертых комнат Блокхауса."),
        R("Salles fermées de Blockhaus : {0}.", "Locked Blockhaus rooms: {0}.", "Salas cerradas de Blockhaus: {0}.", "Запертые комнаты Блокхауса: {0}."),
        R("  {0} : zone {1}", "  {0}: zone {1}", "  {0}: zona {1}", "  {0}: зона {1}"),
        R("Téléporté devant la salle fermée {0}. Retour au Terminal dans 30 secondes.", "Teleported in front of locked room {0}. Back to the Terminal in 30 seconds.",
            "Teletransportado frente a la sala cerrada {0}. Regreso a la Terminal en 30 segundos.", "Телепортирован к запертой комнате {0}. Возврат к Терминалу через 30 секунд."),
        R("Retour devant le Terminal.", "Back in front of the Terminal.", "De vuelta frente a la Terminal.", "Возврат к Терминалу."),
        R("Téléporté près de la Tête de Cloche inanimée.", "Teleported next to the lifeless Bell Head.", "Teletransportado junto a la Cabeza de Campana inerte.", "Телепортирован к безжизненной Колокологоловой."),
        R("Un autre sujet utilise déjà le Terminal", "Another subject is already using the Terminal", "Otro sujeto ya está usando el Terminal", "Терминалом уже пользуется другой субъект"),
        R("{0} vous a réanimé !", "{0} revived you!", "¡{0} te ha reanimado!", "{0} оживил(а) вас!"),
        R("Ce boîtier ne peut pas être brisé.", "This case cannot be broken.", "Esta urna no se puede romper.", "Этот футляр нельзя разбить."),
        // ---------- Journal (écran du chapiteau) ----------
        R("Carte Magnétique 1", "Magnetic Card 1", "Tarjeta Magnética 1", "Магнитная карта 1"),
        R("Carte 1", "Card 1", "Tarjeta 1", "Карта 1"),
        R("Utiliser la Carte Magnétique 1", "Use Magnetic Card 1", "Usar la Tarjeta Magnética 1", "Использовать магнитную карту 1"),
        R("Carte Magnétique 2", "Magnetic Card 2", "Tarjeta Magnética 2", "Магнитная карта 2"),
        R("Cassette", "Cassette", "Casete", "Кассета"),
        // V0.7.27 (17.4, S4).
        R("Liste des Sujets", "Subject List", "Lista de Sujetos", "Список испытуемых"),
        R("Liste", "List", "Lista", "Список"),
        R("Carte 2", "Card 2", "Tarjeta 2", "Карта 2"),
        R("Utiliser la Carte Magnétique 2", "Use Magnetic Card 2", "Usar la Tarjeta Magnética 2", "Использовать магнитную карту 2"),
        R("Pousser la porte", "Push the door", "Empujar la puerta", "Толкнуть дверь"),
        // V0.7.5 : tableau de bord de la Control Room.
        R("Appuyer sur le bouton", "Press the button", "Pulsar el botón", "Нажать кнопку"),
        R("Zone précédente", "Previous zone", "Zona anterior", "Предыдущая зона"),
        R("Zone suivante", "Next zone", "Zona siguiente", "Следующая зона"),
        R("Rasput n'en veut pas.", "Rasput doesn't want it.", "Rasput no lo quiere.", "Распут это не нужно."),
        R("Le Couvre Feu se déclenche.", "The Couvre Feu is triggered.", "El Couvre Feu se activa.", "Couvre Feu начинается."),
        R("Le Couvre Feu se réinitialise. Pour le moment.", "The Couvre Feu resets. For now.", "El Couvre Feu se reinicia. Por ahora.", "Couvre Feu сбрасывается. Пока что."),
        R("Le sujet {0} est connecté.", "Subject {0} has connected.", "El sujeto {0} se ha conectado.", "Субъект {0} подключился."),
        R("Le sujet {0} est déconnecté.", "Subject {0} has disconnected.", "El sujeto {0} se ha desconectado.", "Субъект {0} отключился."),
        R("Le sujet {0} est reconnecté.", "Subject {0} has reconnected.", "El sujeto {0} se ha reconectado.", "Субъект {0} переподключился."),
        // V0.8.1 : commande /dev (rapports d'erreurs des autres joueurs, chez l'hôte).
        R("Rapports d'erreurs affichés.", "Error reports shown.", "Informes de errores visibles.", "Отчёты об ошибках показаны."),
        R("Rapports d'erreurs cachés.", "Error reports hidden.", "Informes de errores ocultos.", "Отчёты об ошибках скрыты."),
        R("Aucun rapport d'erreur.", "No error report.", "Ningún informe de error.", "Нет отчётов об ошибках."),
        R("Le quota de la manche {0} est validé ! Nouveau quota : {1}", "Round {0} quota met! New quota: {1}", "¡Cuota de la ronda {0} validada! Nueva cuota: {1}", "Квота раунда {0} выполнена! Новая квота: {1}"),
        R("Le sujet {0} a vendu {1} pour {2}.", "Subject {0} sold {1} for {2}.", "El sujeto {0} ha vendido {1} por {2}.", "Субъект {0} продал «{1}» за {2}."),
        // V0.7.27 : Os vendus avec le Sac à Os.
        R("Le sujet {0} a vendu {1} Os pour {2}.|Le sujet {0} a vendu {1} Os pour {2}.", "Subject {0} sold {1} bone for {2}.|Subject {0} sold {1} bones for {2}.",
            "El sujeto {0} ha vendido {1} hueso por {2}.|El sujeto {0} ha vendido {1} huesos por {2}.",
            "Субъект {0} продал {1} кость за {2}.|Субъект {0} продал {1} кости за {2}.|Субъект {0} продал {1} костей за {2}."),
        R("Le sujet {0} a acheté {1} pour {2}.", "Subject {0} bought {1} for {2}.", "El sujeto {0} ha comprado {1} por {2}.", "Субъект {0} купил «{1}» за {2}."),
        R("Le sujet {0} a été réanimé par {1}.", "Subject {0} was revived by {1}.", "El sujeto {0} ha sido reanimado por {1}.", "Субъект {0} оживлён. Спаситель: {1}."),
        R("Le sujet {0} est mort par {1}.", "Subject {0} was killed by {1}.", "El sujeto {0} ha muerto por {1}.", "Субъект {0} погиб. Причина: {1}."),
        // V0.7.25 (EE5) : téléphone piégé ; (EE4) papier du Rasput Prototype.
        R("Le joueur {0} est mort de désespoir.", "Player {0} died of despair.", "El jugador {0} ha muerto de desesperación.", "Игрок {0} умер от отчаяния."),
        R("Le joueur {0} est décédé de mort naturelle provoquée.", "Player {0} died of a provoked natural death.",
            "El jugador {0} ha fallecido de muerte natural provocada.", "Игрок {0} скончался естественной смертью, вызванной извне."),
        R("Prototype", "Prototype", "Prototipo", "Прототип"),
        R("Coupe la tête", "Cut off the head", "Corta la cabeza", "Отруби голову"),
        R("Les trois glyphes sont actionnés : la porte de la Zone {0} s'ouvre !", "All three glyphs are activated: the Zone {0} door opens!",
            "Los tres glifos están activados: ¡la puerta de la Zona {0} se abre!", "Все три глифа активированы: дверь Зоны {0} открывается!"),
        R("Tous les glyphes de la Zone {0} sont actionnés : la porte du chapiteau s'ouvre !", "All the glyphs of Zone {0} are activated: the big top's door opens!",
            "Todos los glifos de la Zona {0} están activados: ¡la puerta de la carpa se abre!", "Все глифы Зоны {0} активированы: дверь шапито открывается!"),
        R("Le sujet {0} passe la manche {1} : {2} ajoutée à la gamelle.|Le sujet {0} passe la manche {1} : {2} ajoutées à la gamelle.",
            "Subject {0} skips round {1}: {2} added to the bowl.",
            "El sujeto {0} supera la ronda {1}: {2} añadida al cuenco.|El sujeto {0} supera la ronda {1}: {2} añadidas al cuenco.",
            "Субъект {0} пропускает раунд {1}. В миску добавлено: {2}."),
        // Causes de mort.
        R("le Couvre Feu", "the Couvre Feu", "el Couvre Feu", "Couvre Feu"),
        R("Laser", "a Laser", "un Láser", "лазер"),
        R("Chute", "a fall", "una caída", "падение"),
        // Reine, Tour, Fou, Roi et Cavalier : noms des pièces d'échecs dans chaque langue.
        // V0.7.30 (Note 02) : les noms des entités sont traduits dans le journal (Écran des Logs) et les messages de mort.
        R("La Reine", "the Queen", "la Reina", "Ферзь"),
        R("La Tour", "the Rook", "la Torre", "Ладья"),
        R("Le Pion", "the Pawn", "el Peón", "Пешка"),
        R("La Cloche", "the Bell", "la Campana", "Колокол"),
        R("La Cloche Ailée", "the Winged Bell", "la Campana Alada", "Крылатый Колокол"),
        R("La Cloche à Ressort", "the Spring Bell", "la Campana de Muelle", "Пружинный Колокол"),
        R("La Cloche d'Alerte", "the Alarm Bell", "la Campana de Alerta", "Тревожный Колокол"),
        R("La Cloche de Combat", "the Battle Bell", "la Campana de Combate", "Боевой Колокол"),
        R("Le Fou", "the Bishop", "el Alfil", "Слон"),
        R("Le Roi", "the King", "el Rey", "Король"),
        R("Le Cavalier", "the Knight", "el Caballo", "Конь"),
        R("Le Réveil", "the Alarm Clock", "el Despertador", "Будильник"),
        R("La Tête de Cloche", "the Bell Head", "la Cabeza de Campana", "Колокологоловый"),
        R("Le Pion Dominateur", "the Dominator Pawn", "el Peón Dominador", "Пешка-повелитель"),
        R("Le Pion Nerveux", "the Nervous Pawn", "el Peón Nervioso", "Нервная Пешка"),
        R("Le Pion Hypnotiseur", "the Hypnotist Pawn", "el Peón Hipnotizador", "Пешка-гипнотизёр"),
        R("Le Pion Roi des Canards", "the Duck King Pawn", "el Peón Rey de los Patos", "Пешка — Король уток"),
        R("Jeton Noir", "a Black Token", "una Ficha Negra", "Чёрный Жетон"),

        // ---------- Interactions ----------
        R("Ramasser {0}", "Pick up {0}", "Recoger {0}", "Подобрать: {0}"),
        R("Appuyer sur le Bouton Rouge", "Press the Red Button", "Pulsar el Botón Rojo", "Нажать Красную кнопку"),
        R("Passer à la manche suivante", "Skip to the next round", "Pasar a la siguiente ronda", "Перейти к следующему раунду"),
        R("Utiliser le Terminal", "Use the Terminal", "Usar el Terminal", "Использовать Терминал"),
        R("PV : {0} / {1}", "HP: {0} / {1}", "PV: {0} / {1}", "ОЗ: {0} / {1}"),
        R("Distance : {0} m", "Distance: {0} m", "Distancia: {0} m", "Расстояние: {0} м"),
        R("Réanimer", "Revive", "Reanimar", "Оживить"),
        R("Passer", "Skip", "Saltar", "Пропустить"),
        R("Entrer dans votre Chenil", "Get into your Kennel", "Entrar en tu Caseta", "Залезть в свою будку"),
        R("Toucher le glyphe", "Touch the glyph", "Tocar el glifo", "Коснуться глифа"),
        R("Briser le boîtier", "Break the case", "Romper la urna", "Разбить футляр"),
        R("Retirer le Post-It", "Remove the Post-It", "Quitar el Post-It", "Снять Post-It"),
        R("Creuser", "Dig", "Cavar", "Копать"),
        R("Ouvrir la boîte de Rasput", "Open Rasput's box", "Abrir la caja de Rasput", "Открыть коробку Rasput"),
        R("Vendre", "Sell", "Vender", "Продать"),
        R("Rasput attend un objet", "Rasput is waiting for an item", "Rasput espera un objeto", "Rasput ждёт предмет"),

        // ---------- Objets (nom complet, puis nom court de la case d'inventaire) ----------
        R("Balise", "Beacon", "Baliza", "Маяк"),
        R("Clé", "Key", "Llave", "Ключ"),
        R("Téléporteur", "Teleporter", "Teletransportador", "Телепорт"),
        R("Téléport.", "Teleport.", "Teletr.", "Телепорт"),
        R("Téléporteur Inversé", "Reverse Teleporter", "Teletransportador Inverso", "Обратный телепорт"),
        R("Télép. inv.", "Rev. tele.", "Teletr. inv.", "Обр. телепорт"),
        R("Balise +", "Beacon +", "Baliza +", "Маяк +"),
        R("Canon", "Cannon", "Cañón", "Пушка"),
        R("Canard en Plastique", "Rubber Duck", "Pato de Goma", "Резиновая уточка"),
        R("Canard", "Duck", "Pato", "Уточка"),
        R("Canard en Plastique Coloré", "Colored Rubber Duck", "Pato de Goma de Color", "Цветная резиновая уточка"),
        R("Canard col.", "Col. Duck", "Pato col.", "Цв. уточка"),
        R("Os", "Bone", "Hueso", "Кость"),
        R("Télévision", "Television", "Televisión", "Телевизор"),
        // V0.7.11 : nouveaux objets.
        R("Parfum Odorant", "Fragrant Perfume", "Perfume Oloroso", "Душистый парфюм"),
        R("Parfum", "Perfume", "Perfume", "Парфюм"),
        R("Mégaphone", "Megaphone", "Megáfono", "Мегафон"),
        R("Métronome", "Metronome", "Metrónomo", "Метроном"),
        R("Super Balle", "Super Ball", "Súper Pelota", "Супермяч"),
        R("la Super Balle", "the Super Ball", "la Súper Pelota", "Супермяч"),
        R("le Ravin", "the Ravine", "el Barranco", "Овраг"),
        R("S. Balle", "S. Ball", "S. Pelota", "Супермяч"),
        R("Collier à Laisse", "Leash Collar", "Collar con Correa", "Ошейник с поводком"),
        R("Collier", "Collar", "Collar", "Ошейник"),
        R("Lunettes PEACE", "PEACE Glasses", "Gafas PEACE", "Очки PEACE"),
        R("Lunettes", "Glasses", "Gafas", "Очки"),
        R("Sac à Os", "Bone Bag", "Bolsa de Huesos", "Мешок для костей"),
        R("Notice", "Instructions", "Instrucciones", "Инструкция"),
        R("Journal", "Newspaper", "Periódico", "Газета"),
        // V0.7.31.
        R("Sacoche", "Satchel", "Bandolera", "Сумка"),
        R("Notice 2", "Instructions 2", "Instrucciones 2", "Инструкция 2"),
        R("Clef à Molette", "Wrench", "Llave inglesa", "Гаечный ключ"),
        // V0.8.3 : Notice 3 (V0.8.5 : O22) et sa ligne manuscrite (V0.8.4 : plus de Notice 4 ; V0.8.5 : plus de Statuette).
        // V0.8.3 (6.2, Note 06) : réglage du chat vocal de proximité.
        R("Chat Vocal", "Voice Chat", "Chat de Voz", "Голосовой чат"),
        R("Désactivé", "Disabled", "Desactivado", "Отключено"),
        R("Notice 3", "Instructions 3", "Instrucciones 3", "Инструкция 3"),
        R("Cas d'alerte : restez groupés.", "In case of alert: stay together.", "En caso de alerta: permaneced juntos.", "В случае тревоги: держитесь вместе."),
        // V0.8.2 (17.3) : Écran des manches du Hub 0.
        R("Expérience 114", "Experiment 114", "Experimento 114", "Эксперимент 114"),
        R("Nombre de sujets : {0}", "Number of subjects: {0}", "Número de sujetos: {0}", "Число испытуемых: {0}"),
        R("Durée : indéterminée", "Duration: indefinite", "Duración: indeterminada", "Продолжительность: не определена"),
        R("Objet d'analyse : Appliquer l'expérience à son créateur. Je pense que cela devrait apporter matière à réfléchir.",
            "Subject of analysis: Apply the experiment to its creator. I think this should provide food for thought.",
            "Objeto de análisis: Aplicar el experimento a su creador. Creo que esto debería dar que pensar.",
            "Предмет анализа: применить эксперимент к его создателю. Думаю, это должно дать пищу для размышлений."),
        // V0.8.2 (17.4, S6) : Notice LIV.
        R("Notice LIV", "L.I.V. Instructions", "Instrucciones L.I.V.", "Инструкция L.I.V."),
        // V0.8.6 (17.4, S7) : la Lettre LIV (Bureau SYM), paragraphe par paragraphe (LivLetter).
        R("Lettre LIV", "L.I.V. Letter", "Carta L.I.V.", "Письмо L.I.V."),
        R("Bonjour Sergei,", "Hello Sergei,", "Hola, Sergei:", "Здравствуй, Сергей,"),
        R("Je sais que tu préfères rester seul, ainsi je t'écris cette lettre.",
            "I know you prefer to be left alone, so I am writing you this letter.",
            "Sé que prefieres estar solo, así que te escribo esta carta.",
            "Я знаю, что ты предпочитаешь оставаться один, поэтому пишу тебе это письмо."),
        R("La Direction aimerait savoir pourquoi le budget annuel alloué à ton pôle est quatre fois plus élevé que l'an dernier. Il se raconte que personne n'a donné son accord, mais tu as quand même reçu l'argent.",
            "The Management would like to know why the annual budget allocated to your department is four times higher than last year. Word is that no one approved it, yet you still received the money.",
            "La Dirección quisiera saber por qué el presupuesto anual asignado a tu departamento es cuatro veces mayor que el del año pasado. Se dice que nadie dio su aprobación, pero aun así recibiste el dinero.",
            "Руководство хотело бы знать, почему годовой бюджет, выделенный твоему отделу, в четыре раза больше, чем в прошлом году. Говорят, никто не давал на это согласия, но деньги ты всё равно получил."),
        R("Je ne te reproche pas d'avoir besoin de moyens, je sais que le coût des automates reste élevé.",
            "I don't blame you for needing resources, I know automatons are still expensive.",
            "No te reprocho que necesites medios, sé que el coste de los autómatas sigue siendo elevado.",
            "Я не упрекаю тебя в том, что тебе нужны средства, я знаю, что автоматы по-прежнему стоят дорого."),
        R("Mais la Direction souhaite que tu lui rendes des comptes.", "But the Management wants you to account for it.",
            "Pero la Dirección desea que le rindas cuentas.", "Но Руководство хочет, чтобы ты перед ним отчитался."),
        R("On pourra en parler quand tu auras le temps.", "We can talk about it when you have time.",
            "Podremos hablarlo cuando tengas tiempo.", "Сможем поговорить об этом, когда у тебя будет время."),
        R("Dr. Vosiliev", "Dr. Vosiliev", "Dr. Vosiliev", "Д-р Восильев"),
        R("Clef", "Wrench", "Llave", "Ключ"),
        R("Vous êtes parfumé.", "You are perfumed.", "Estás perfumado.", "Вы надушены."),
        R("Télé", "TV", "Tele", "ТВ"),
        R("Trampoline", "Trampoline", "Trampolín", "Батут"),
        R("Trampo.", "Trampo.", "Trampol.", "Батут"),
        R("Cloche Décorative", "Decorative Bell", "Campana Decorativa", "Декоративный колокол"),
        R("Cloche", "Bell", "Campana", "Колокол"),
        // V0.7.2 : peluches et Boule de Disco (Super Monticules).
        R("Lapin en peluche", "Plush Bunny", "Conejo de peluche", "Плюшевый кролик"),
        R("Lapin", "Bunny", "Conejo", "Кролик"),
        R("Pingouin en peluche", "Plush Penguin", "Pingüino de peluche", "Плюшевый пингвин"),
        R("Pingouin", "Penguin", "Pingüino", "Пингвин"),
        R("Singe en peluche", "Plush Monkey", "Mono de peluche", "Плюшевая обезьянка"),
        R("Singe", "Monkey", "Mono", "Обезьянка"),
        R("Chat en peluche", "Plush Cat", "Gato de peluche", "Плюшевый кот"),
        R("Chat", "Cat", "Gato", "Кот"),
        R("Boule de Disco", "Disco Ball", "Bola de Discoteca", "Диско-шар"),
        R("Disco", "Disco", "Disco", "Диско"),
        R("Visez le sol ou le plafond, tout près de vous, pour y poser : {0}.", "Aim at the floor or the ceiling, close to you, to place: {0}.",
            "Apunta al suelo o al techo, cerca de ti, para colocar: {0}.", "Наведитесь на пол или потолок рядом с собой, чтобы поставить: {0}."),
        // V0.7.2 : Super Monticules, Faim.
        R("Faim", "Hunger", "Hambre", "Голод"),
        R("la Faim", "Hunger", "el Hambre", "голод"),
        R("Se nourrir", "Eat", "Comer", "Поесть"),
        R("La gamelle est vide !", "The bowl is empty!", "¡El cuenco está vacío!", "Миска пуста!"),
        R("Utiliser", "Use", "Usar", "Использовать"),
        // V0.8 : commandes /fps et /pseudo, bouton "Retour" du menu pause (WebGL), Hub 0.
        R("images/s", "FPS", "FPS", "кадр/с"),
        R("Image la plus lente : {0} ms", "Slowest frame: {0} ms", "Fotograma más lento: {0} ms", "Самый медленный кадр: {0} мс"),
        R("Indications de performance affichées.", "Performance info shown.", "Información de rendimiento visible.", "Показатели производительности показаны."),
        R("Indications de performance cachées.", "Performance info hidden.", "Información de rendimiento oculta.", "Показатели производительности скрыты."),
        R("Pseudos affichés.", "Nicknames shown.", "Apodos visibles.", "Ники показаны."),
        R("Pseudos cachés.", "Nicknames hidden.", "Apodos ocultos.", "Ники скрыты."),
        R("Retour", "Back", "Volver", "Назад"),
        R("Retour arrière", "Backspace", "Retroceso", "Backspace"),
        R("Ce n'est pas personnel. Pour gagner la partie, il faut parfois sacrifier ses propres pièces. Aussi utiles soient-elles.",
            "It's nothing personal. To win the game, you sometimes have to sacrifice your own pieces. However useful they may be.",
            "No es nada personal. Para ganar la partida, a veces hay que sacrificar las propias piezas. Por útiles que sean.",
            "Ничего личного. Чтобы выиграть партию, иногда приходится жертвовать собственными фигурами. Какими бы полезными они ни были."),
        // 18 : Tutoriel. *...* : morceaux en jaune ocre, gras et soulignés ; {0} : touche(s) du joueur.
        R("Bon Chien !", "Good Dog!", "¡Buen Perro!", "Хороший пёс!"),
        R("Tu peux te déplacer avec *{0}*. Tu peux modifier les contrôles dans le menu.", "You can move with *{0}*. You can change the controls in the menu.",
            "Puedes moverte con *{0}*. Puedes cambiar los controles en el menú.", "Ты можешь двигаться с помощью *{0}*. Управление можно изменить в меню."),
        R("Tu peux sauter avec *{0}*.", "You can jump with *{0}*.", "Puedes saltar con *{0}*.", "Ты можешь прыгать с помощью *{0}*."),
        R("Tu peux t'accroupir avec *{0}*. Tu peux marcher en étant accroupi.", "You can crouch with *{0}*. You can walk while crouching.",
            "Puedes agacharte con *{0}*. Puedes caminar agachado.", "Ты можешь присесть с помощью *{0}*. В приседе можно ходить."),
        R("Tu peux courir avec *{0}*.", "You can run with *{0}*.", "Puedes correr con *{0}*.", "Ты можешь бегать с помощью *{0}*."),
        R("Creuse les *monticules de terre* et ramasse tes *trouvailles*.", "Dig up the *mounds of dirt* and pick up your *finds*.",
            "Cava en los *montículos de tierra* y recoge tus *hallazgos*.", "Раскопай *кучи земли* и подбери свои *находки*."),
        R("Echange tes trouvailles auprès de *Rasput* contre des *croquettes*.", "Trade your finds with *Rasput* for *kibble*.",
            "Cambia tus hallazgos con *Rasput* por *croquetas*.", "Обменяй свои находки у *Распута* на *сухарики*."),
        R("Achète 3x *Balises* sur le *Terminal*.", "Buy 3x *Beacons* at the *Terminal*.", "Compra 3x *Balizas* en el *Terminal*.", "Купи 3 *маяка* в *Терминале*."),
        R("Tu as *faim*. Mange un peu de croquettes dans la *gamelle*.", "You are *hungry*. Eat some kibble from the *bowl*.",
            "Tienes *hambre*. Come unas croquetas del *cuenco*.", "Ты *голоден*. Поешь немного сухариков из *миски*."),
        R("Active le *Bouton Rouge* pour ouvrir la porte du Chapiteau.", "Press the *Red Button* to open the Big Top door.",
            "Activa el *Botón Rojo* para abrir la puerta de la Carpa.", "Нажми *Красную кнопку*, чтобы открыть дверь шатра."),
        R("Pose des *Balises* pour tracer un *chemin*.", "Place *Beacons* to mark a *path*.", "Coloca *Balizas* para trazar un *camino*.", "Ставь *маяки*, чтобы проложить *путь*."),
        R("Active le *glyphe* et *assis-toi* ! Tu peux t'asseoir en maintenant *{0}*.", "Activate the *glyph* and *sit*! You can sit by holding *{0}*.",
            "¡Activa el *glifo* y *siéntate*! Puedes sentarte manteniendo *{0}*.", "Активируй *глиф* и *сядь*! Чтобы сесть, удерживай *{0}*."),
        R("Active le *glyphe* et *aboie* avec *{0}* ! Aboyer permet aussi d'alerter tes compagnons.", "Activate the *glyph* and *bark* with *{0}*! Barking also alerts your companions.",
            "¡Activa el *glifo* y *ladra* con *{0}*! Ladrar también sirve para alertar a tus compañeros.", "Активируй *глиф* и *лай* с помощью *{0}*! Лай также предупреждает твоих товарищей."),
        R("Certains glyphes sont verrouillés par un *cadenas*. Une *clef* permet de le retirer.", "Some glyphs are locked with a *padlock*. A *key* removes it.",
            "Algunos glifos están cerrados con un *candado*. Una *llave* permite quitarlo.", "Некоторые глифы заперты на *замок*. Его можно снять *ключом*."),
        R("Active le *glyphe* et cours à la *niche* !", "Activate the *glyph* and run to the *kennel*!", "¡Activa el *glifo* y corre a la *caseta*!", "Активируй *глиф* и беги в *будку*!"),
    });

    static string[] R(string fr, string en, string es, string ru) => new[] { en, fr, es, ru };

    static Dictionary<string, string[]> Build(string[][] rows)
    {
        var d = new Dictionary<string, string[]>();
        foreach (var r in rows) d[r[1]] = r;
        return d;
    }
}
