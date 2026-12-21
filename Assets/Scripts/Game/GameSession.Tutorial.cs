using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Le Tutoriel (GDD 18) : joué seul, comme une partie solo qui reste "en attente" (phase Waiting) : ni timer, ni entité, ni zone générée.
// La carte est toujours la même (WorldBuilder.Tutorial) et 14 étapes se suivent ; leur interface est dans UI/TutorialUI.
// Le reste du jeu (Terminal, Rasput, gamelle, Balises, glyphes, niche) sert tel quel, avec quelques exceptions repérées par InTutorial.
public partial class GameSession
{
    public static bool InTutorial { get; private set; }
    // Faim la plus basse possible (50 points perdus au plus) ; à l'étape "Tu as faim", la faim descend au moins jusqu'à cette valeur.
    const int TutorialMinHunger = 50, TutorialHungryAt = 60;
    // Gamelle : vide au départ, remplie à la fin de l'étape 6 (et de quoi faire un repas si elle est vide après l'étape 7).
    const int TutorialCroquettes = 200, TutorialSteps = 14;
    // Étapes 3 et 4 : la première cloche vient au bout d'une demi-seconde, les suivantes chaque seconde.
    const float TutorialFirstBell = 0.5f;
    // Tête de Cloche de la fin : pas de marche (m/s), et distance de la niche où elle s'arrête.
    const float TutorialTeteSpeed = 1.1f, TutorialTeteStop = 2.5f;
    // Après le clic sur la niche : R6 et R7 s'éteignent, puis R8, qui clignote d'abord ; le cœur bat alors de plus en plus fort.
    const float TutorialRowOff = 0.3f, TutorialLastOff = 0.8f, TutorialDreadStart = 0.3f;
    // La musique du Hub s'efface pendant ce temps, dès que R8 est éteinte : il ne reste que le cœur et les pas.
    const float TutorialMusicFade = 1.5f;
    // Apparition de l'interface ; durée de "Bon Chien !" ; durée minimale d'une étape (si elle est déjà réussie en arrivant).
    const float TutorialUiDelay = 1f, TutorialPraise = 2f, TutorialMinStep = 0.75f;
    const float TutorialEndDelay = 1f, TutorialEndFade = 3f, TutorialSoundFade = 1.5f;
    // Numéros des objets à terre : trois monticules, puis la Clé (loin de ceux des zones, à partir de 10000).
    const int TutorialMoundId = 1, TutorialKeyId = 4;

    bool tutorialNext, tutorialButtonOut, tutorialPraising, tutorialFading, tutorialHubEntered;
    TeteDeCloche tutorialTete;
    float tutorialKennelClick;
    int tutorialLampsOut;
    readonly List<Renderer>[] tutorialRooms = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
    readonly bool[] tutorialDark = new bool[3];
    static MaterialPropertyBlock tutorialBlack;
    WorldBuilder.TutorialRefs tutorial;
    IEnumerator tutorialBuild;
    TutorialUI tutorialUI;
    int tutorialStep, tutorialSold, tutorialBought, tutorialMeals, tutorialBarks;
    // Au début de l'étape : ce qui a été fait avant ne compte pas (sauf Os, Balises achetées et boîtier brisé).
    int tutorialMealsBefore, tutorialBarksBefore, tutorialPresses, tutorialJumps, tutorialBells;
    float tutorialHeld, tutorialStepAt, tutorialUiAt, tutorialKennelAt;

    bool TutorialBuilt => tutorial != null && tutorialBuild == null;

    // Appelé par le bouton "Tutoriel" du lobby, juste avant StartAsHost.
    public void PrepareTutorial() => tutorialNext = true;

    void BeginTutorialMode()
    {
        InTutorial = tutorialNext;
        tutorialNext = false;
    }

    // Hôte, monde vidé : aucune zone à générer. Les salles sont construites tout de suite (le personnage y apparaît), le reste pendant
    // l'écran de chargement.
    void StartTutorial()
    {
        zoneCount = 0;
        cash = 0;
        tutorialButtonOut = tutorialPraising = tutorialFading = tutorialHubEntered = false;
        tutorialSold = tutorialBought = tutorialMeals = tutorialBarks = tutorialBells = 0;
        tutorialStep = 0;
        tutorialUiAt = tutorialKennelAt = tutorialKennelClick = -1f;
        tutorialLampsOut = 0;
        tutorial = new WorldBuilder.TutorialRefs();
        tutorialBuild = WorldBuilder.BuildTutorial(worldRoot, tutorial);
        tutorialBuild.MoveNext();
        player.Jumped -= OnTutorialJump;
        player.Jumped += OnTutorialJump;
        hud.LowerToast(true);
    }

    void OnTutorialJump() => tutorialJumps++;

    // Face à la porte de R1.
    void FaceTutorialDoor()
    {
        player.Teleport(tutorial.spawn, 0f);
        OrbitCamera.Face(0f);
    }

    // Une étape de construction par image, pendant le chargement.
    void AdvanceTutorialBuild()
    {
        if (!InTutorial || tutorialBuild == null || tutorialBuild.MoveNext()) return;
        tutorialBuild = null;
        AddHubFixtures(tutorial.hub);
        for (int k = 0; k < tutorial.mounds.Length; k++)
        {
            int id = TutorialMoundId + k;
            moundLoot[id] = (ItemType.Os, tutorial.mounds[k]);
            mounds[id] = Mound.Create(itemsRoot, id, ItemType.Os, tutorial.mounds[k], k * 130f);
        }
        items[TutorialKeyId] = ItemPickup.Create(itemsRoot, TutorialKeyId, ItemType.Cle, tutorial.key);
        // La Tête de Cloche de la fin, déjà prête mais cachée (son modèle est lourd à charger).
        Vector3 toKennel = tutorial.kennel - tutorial.tete;
        tutorialTete = Entity.Create<TeteDeCloche>(tutorial.root, 1, tutorial.tete, Quaternion.LookRotation(new Vector3(toKennel.x, 0f, toKennel.z)).eulerAngles.y, null);
        tutorialTete.gameObject.SetActive(false);
        UpdateDoors(false);
        UpdateScreens();
    }

    // Retour au lobby (fin du Tutoriel ou partie quittée).
    void EndTutorial()
    {
        if (!InTutorial) return;
        InTutorial = false;
        GameAudio.HubHush = 0f;
        tutorialBuild = null;
        player.Jumped -= OnTutorialJump;
        hud.LowerToast(false);
        ScreenFade.Clear();
        WorldBuilder.TutorialEndHub = null;
        if (tutorialUI != null) Destroy(tutorialUI.gameObject);
        tutorialUI = null;
        if (tutorial != null)
        {
            if (tutorial.root != null) Destroy(tutorial.root.gameObject);
            if (tutorial.end != null && tutorial.end.root != null) Destroy(tutorial.end.root.gameObject);
            // Le Hub I n'est dans la liste des Hubs (vidée par DestroyZones) qu'une fois la carte terminée.
            if (tutorial.hub != null && !hubs.Contains(tutorial.hub) && tutorial.hub.root != null) Destroy(tutorial.hub.root.gameObject);
        }
        tutorial = null;
        tutorialTete = null;
    }

    // ================= Glyphes et portes =================

    Glyph TutorialGlyph(int id)
    {
        if (tutorial != null) foreach (var g in tutorial.glyphs) if (g != null && g.Id == id) return g;
        return null;
    }

    void UpdateTutorialGlyphs(bool animate)
    {
        if (tutorial == null) return;
        foreach (var g in tutorial.glyphs) if (g != null) g.SetState(brokenCases.Contains(g.Id), activatedGlyphs.Contains(g.Id), animate);
    }

    bool TutorialActivated(int glyph) => tutorial.glyphs[glyph].Activated;

    void OpenTutorialDoor(WorldBuilder.TutorialDoor door)
    {
        var d = tutorial.doors[(int)door];
        if (d != null && !d.IsOpen) d.SetOpen(true, false);
    }

    // Une Balise posée dans le cercle de R3 (0), R4 (1) ou R5 (2).
    bool TutorialBeaconIn(int circle)
    {
        Vector3 c = tutorial.circles[circle];
        foreach (var b in beacons.Placed)
        {
            if (b == null || b.Kind != DeviceKind.Beacon) continue;
            Vector3 d = b.transform.position - c;
            if (Mathf.Abs(d.y) < 1f && new Vector2(d.x, d.z).magnitude <= WorldBuilder.TutorialCircle + 0.05f) return true;
        }
        return false;
    }

    // L'ordre du glyphe cesse : son et symbole s'effacent peu à peu.
    void FadeTutorialOrder()
    {
        for (int t = 0; t < orders.Length; t++)
        {
            var order = orders[t];
            if (order == null) continue;
            orders[t] = null;
            hud.HideOrder(t);
            if (order.sound != null) StartCoroutine(FadeOutLoop(order.sound));
        }
    }

    IEnumerator FadeOutLoop(AudioSource sound)
    {
        for (float t = 0f; t < TutorialSoundFade && sound != null; t += Time.unscaledDeltaTime)
        {
            GameAudio.SetLoopVolume(sound, 0.85f * GlyphVolume * (1f - t / TutorialSoundFade));
            yield return null;
        }
        if (sound == null) yield break;
        GameAudio.SetLoopVolume(sound, 0f);
        GameAudio.ReleaseLoop(sound);
    }

    // ================= Étapes =================

    static bool TutorialHasBells(int step) => step != 8 && step != 9 && step != 13 && step != 14;

    void UpdateTutorial()
    {
        if (!InTutorial || worldLoading || !TutorialBuilt || !net.InGame) return;
        // Ni vie ni sérénité perdues.
        if (status.Hp < GameRules.MaxHp) status.SetHp(GameRules.MaxHp);
        if (status.Serenity < GameRules.MaxSerenity) status.SetSerenity(GameRules.MaxSerenity);
        UpdateTutorialDoors();
        UpdateTutorialTete();
        if (!tutorialHubEntered && InTutorialHub())
        {
            tutorialHubEntered = true;
            GameAudio.Play2D("ambience_entrance", AmbienceCueVolume);
        }

        if (tutorialUiAt < 0f) tutorialUiAt = Time.time + TutorialUiDelay;
        if (Time.time < tutorialUiAt) return;
        if (tutorialUI == null)
        {
            tutorialUI = TutorialUI.Create(transform);
            StartTutorialStep(1);
        }

        if (tutorialKennelAt >= 0f)
        {
            float since = Time.time - tutorialKennelAt;
            if (since >= TutorialEndDelay + TutorialEndFade) net.LeaveGame();
            else if (since >= TutorialEndDelay && !tutorialFading)
            {
                tutorialFading = true;
                ScreenFade.To(1f, TutorialEndFade);
            }
            return;
        }
        if (tutorialPraising)
        {
            if (Time.time - tutorialStepAt >= TutorialPraise) StartTutorialStep(tutorialStep + 1);
            return;
        }

        bool done = TutorialStepDone(out int bells);
        if (TutorialHasBells(tutorialStep))
        {
            for (int k = 0; k < 3; k++)
            {
                int bit = 1 << k;
                if ((bells & bit) != 0 && (tutorialBells & bit) == 0) tutorialUI.RingBell(k);
                else if ((bells & bit) == 0 && (tutorialBells & bit) != 0) tutorialUI.QuietBell(k);
            }
            tutorialBells = bells;
            done = bells == 7;
        }
        if (done && Time.time - tutorialStepAt >= TutorialMinStep) CompleteTutorialStep();
    }

    void StartTutorialStep(int step)
    {
        tutorialStep = step;
        tutorialPraising = false;
        tutorialStepAt = Time.time;
        tutorialPresses = tutorialJumps = tutorialBells = 0;
        tutorialHeld = 0f;
        tutorialMealsBefore = tutorialMeals;
        tutorialBarksBefore = tutorialBarks;
        if (step == 8 && status.Hunger > TutorialHungryAt) status.SetHunger(TutorialHungryAt);
        tutorialUI.ShowStep(step, TutorialHasBells(step));
    }

    // 'bells' : cloches allumées (bit 0 : gauche). La valeur renvoyée ne sert qu'aux étapes sans cloches.
    bool TutorialStepDone(out int bells)
    {
        int count = 0;
        bells = 0;
        bool free = !PlayerController.InputLocked;
        switch (tutorialStep)
        {
            case 1:
                if (free)
                    foreach (var a in MoveActions) if (Controls.Down(a)) tutorialPresses++;
                count = tutorialPresses;
                break;
            case 2: count = tutorialJumps; break;
            case 3:
                if (player.Sneaking || PlayerController.SeatedOnFloor) tutorialHeld += Time.deltaTime;
                count = Mathf.FloorToInt(tutorialHeld + 1f - TutorialFirstBell);
                break;
            case 4:
                if (player.CurrentAnimState == AnimState.Run) tutorialHeld += Time.deltaTime;
                count = Mathf.FloorToInt(tutorialHeld + 1f - TutorialFirstBell);
                break;
            case 5:
                for (int k = 0; k < tutorial.mounds.Length; k++) if (picked.Contains(TutorialMoundId + k)) count++;
                break;
            case 6: count = tutorialSold; break;
            case 7:
                count = tutorialBought;
                // Trop mangé pour payer les Balises : la gamelle garde le prix de la suivante.
                int price = Items.Get(ItemType.Balise).buyPrice;
                if (count < 3 && cash < price) cash = price;
                break;
            case 8:
                // Gamelle vidée avant ce repas : il reste toujours de quoi manger.
                if (cash <= 0) cash = GameRules.MealHunger;
                return tutorialMeals > tutorialMealsBefore;
            case 9: return openedHubs.Contains(WorldBuilder.TutorialHubIndex);
            case 10:
                for (int k = 0; k < 3; k++) if (TutorialBeaconIn(k)) bells |= 1 << k;
                return bells == 7;
            case 11:
                if (TutorialActivated(0) && PlayerController.SeatedOnFloor) tutorialHeld += Time.deltaTime;
                count = Mathf.FloorToInt(tutorialHeld);
                break;
            case 12:
                // Seuls les aboiements qui suivent l'activation du glyphe comptent.
                if (!TutorialActivated(1)) tutorialBarksBefore = tutorialBarks;
                count = tutorialBarks - tutorialBarksBefore;
                break;
            case 13: return brokenCases.Contains(tutorial.glyphs[2].Id);
            case 14: return InKennel;
        }
        bells = (1 << Mathf.Clamp(count, 0, 3)) - 1;
        return bells == 7;
    }

    static readonly GameAction[] MoveActions = { GameAction.Forward, GameAction.Left, GameAction.Back, GameAction.Right };

    void CompleteTutorialStep()
    {
        tutorialPraising = true;
        tutorialStepAt = Time.time;
        tutorialUI.ShowPraise();
        // Aboiement, et le son du Bouton Skip.
        GameAudio.Play2D("bark", 0.9f);
        GameAudio.KeepInHub(GameAudio.Play2D("fou_poof", 0.8f));
        switch (tutorialStep)
        {
            case 4: OpenTutorialDoor(WorldBuilder.TutorialDoor.R1R2); break;
            case 5: OpenTutorialDoor(WorldBuilder.TutorialDoor.R2Hub); break;
            case 6:
                cash = TutorialCroquettes;
                UpdateScreens();
                break;
            case 7:
                if (cash <= 0) cash = GameRules.MealHunger;
                UpdateScreens();
                break;
            case 8:
                tutorialButtonOut = true;
                if (buttons.Count > 1 && buttons[1] != null) buttons[1].Rise();
                break;
            case 11:
                FadeTutorialOrder();
                OpenTutorialDoor(WorldBuilder.TutorialDoor.R6R7);
                break;
            case 12:
                FadeTutorialOrder();
                OpenTutorialDoor(WorldBuilder.TutorialDoor.R7R8);
                break;
            case TutorialSteps:
                FadeTutorialOrder();
                tutorialKennelAt = Time.time;
                break;
        }
    }

    bool InTutorialHub()
    {
        Vector3 d = player.transform.position - WorldBuilder.HubCenter(WorldBuilder.TutorialHubIndex);
        return new Vector2(d.x, d.z).magnitude < WorldBuilder.HubRadius;
    }

    // Dès que le joueur est dans sa niche, une Tête de Cloche apparaît dans R8 et marche doucement vers le chenil, toutes portes ouvertes. Elle n'est
    // pas simulée (ni coup de cloche, ni attaque) : elle ne fait qu'avancer tout droit jusqu'au fondu au noir.
    void UpdateTutorialTete()
    {
        if (tutorialTete == null || !InKennel) return;
        if (tutorialKennelClick < 0f)
        {
            tutorialKennelClick = Time.time;
            tutorialTete.gameObject.SetActive(true);
            // R8 clignote : allumée et éteinte par à-coups.
            tutorial.rowLamps[2].Gate = () => !tutorialDark[2];
            FindTutorialRooms();
            GameAudio.Play3D("neon", tutorial.rowLamps[2].transform.position, 0.6f, 35f, 0.15f);
        }
        float since = Time.time - tutorialKennelClick;
        if (tutorialLampsOut == 0 && since >= TutorialRowOff) CutTutorialLamps(2);
        if (tutorialLampsOut < 3) DarkenTutorialRoom(2, Mathf.PerlinNoise(Time.time * 14f, 3.7f) < 0.45f);
        if (tutorialLampsOut == 2 && since >= TutorialLastOff) CutTutorialLamps(3);
        GameAudio.HubHush = Mathf.Clamp01((since - TutorialLastOff) / TutorialMusicFade);
        Vector3 at = tutorialTete.transform.position, to = new Vector3(tutorial.kennel.x, at.y, tutorial.kennel.z);
        if (Vector3.Distance(at, to) > TutorialTeteStop) tutorialTete.transform.position = Vector3.MoveTowards(at, to, TutorialTeteSpeed * Time.deltaTime);
        tutorialTete.Present(true, Time.deltaTime);
    }

    // Murs, sols et meubles de R6, R7 et R8 (un mur mitoyen va avec la salle la plus proche de la niche).
    void FindTutorialRooms()
    {
        var tete = tutorialTete.transform;
        for (int k = 0; k < 3; k++)
        {
            tutorialRooms[k].Clear();
            tutorialDark[k] = false;
        }
        foreach (var r in tutorial.root.GetComponentsInChildren<Renderer>())
        {
            // La craie suit déjà les lampes ; la Tête de Cloche reste visible dans le noir.
            if (r.HasPropertyBlock() || r.name.StartsWith("Craie") || r.transform.IsChildOf(tete)) continue;
            for (int k = 2; k >= 0; k--)
            {
                Vector3 d = r.bounds.center - tutorial.rowLamps[k].transform.position;
                if (Mathf.Abs(d.x) > 4.3f || Mathf.Abs(d.z) > 4.5f) continue;
                tutorialRooms[k].Add(r);
                break;
            }
        }
    }

    // Lampes éteintes, la lumière ambiante du Hub, où se trouve le joueur, éclairerait encore ces salles : leurs surfaces noircissent.
    void DarkenTutorialRoom(int k, bool dark)
    {
        if (tutorialDark[k] == dark) return;
        tutorialDark[k] = dark;
        if (tutorialBlack == null)
        {
            tutorialBlack = new MaterialPropertyBlock();
            tutorialBlack.SetColor("_Color", new Color(0.05f, 0.05f, 0.05f));
        }
        foreach (var r in tutorialRooms[k]) if (r != null) r.SetPropertyBlock(dark ? tutorialBlack : null);
    }

    // Éteint les 'count' premières salles parmi R6, R7 et R8, et leurs reflets.
    void CutTutorialLamps(int count)
    {
        for (int k = tutorialLampsOut; k < count; k++)
        {
            tutorial.rowLamps[k].Gate = () => false;
            DarkenTutorialRoom(k, true);
        }
        tutorialLampsOut = count;
        foreach (var probe in tutorial.rowProbes) probe.RenderProbe();
    }

    // Pulsations cardiaques de la fin (UpdateDread) : dès que R8 est éteinte, de plus en plus fortes jusqu'au retour au lobby.
    float TutorialDread()
    {
        if (!InTutorial || tutorialLampsOut < 3) return 0f;
        float length = TutorialEndDelay + TutorialEndFade - TutorialLastOff;
        return Mathf.Lerp(TutorialDreadStart, 1f, (Time.time - tutorialKennelClick - TutorialLastOff) / length);
    }

    // Portes qui s'ouvrent pendant une étape : une Balise dans un cercle, le glyphe "A la niche !" actionné.
    void UpdateTutorialDoors()
    {
        if (TutorialBeaconIn(0)) OpenTutorialDoor(WorldBuilder.TutorialDoor.R3R4);
        if (TutorialBeaconIn(1)) OpenTutorialDoor(WorldBuilder.TutorialDoor.R4R5);
        if (TutorialBeaconIn(2)) OpenTutorialDoor(WorldBuilder.TutorialDoor.R5R6);
        if (TutorialActivated(2)) OpenTutorialDoor(WorldBuilder.TutorialDoor.R8Hub);
    }
}
