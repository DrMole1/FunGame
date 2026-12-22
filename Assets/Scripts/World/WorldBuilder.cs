using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Construit les Hubs (chapiteaux circulaires) et les zones du terrain procédural : le terrain se génère à l'infini vers le
// nord (+Z), en suivant le schéma (V0.7.11) Hub > zone avec Neutral Room > Hub > zone avec Neutral Room... Chaque zone fait
// 170 m x 170 m ; le Hub N est au sud de la zone N, et la porte de la Neutral Room de la zone N - 1 ouvre sur son entrée sud.
// Plus d'Acquisition Room. Une zone dépend uniquement de la graine et de son numéro : tous les clients génèrent la même, et on
// ne la génère qu'au moment où des joueurs s'en approchent.
public static partial class WorldBuilder
{
    public const float Cell = 5f;
    // V0.6.1 : chaque zone fait 170 m de large et de long (34 x 34 cellules de 5 m ; 200 m en V0.6).
    public const int ZoneCells = 34;
    public const float ZoneSize = ZoneCells * Cell;
    // Colonne du Hub (et de la porte de chaque chapiteau) ; le Hub occupe 5 x 5 cellules au sud de chaque zone (V0.7.11).
    public const int HubCol = ZoneCells / 2;
    public const int HubMin = HubCol - 2, HubMax = HubCol + 2;
    const int HubRows = 5;
    public const float WallHeight = 4f;      // hauteur des couloirs (les salles ont leur propre hauteur)
    public const float Wall = 0.3f;
    public const float HubRadius = 12f;
    const float HubWallHeight = 5f;
    // Sommet du toit du chapiteau (cône de 6 m posé sur les murs), au-dessus du sol du Hub.
    public const float ChapiteauTop = HubWallHeight + 6f;
    const float DoorWidth = 2.4f, DoorHeight = 2.8f, SillTop = 0.015f, SillDepth = 0.05f;
    // V0.8.6 : marge sous le haut du mur du chapiteau que la porte ouverte ne dépasse pas.
    const float HubDoorTopMargin = 0.03f;
    // V0.6.14 : sols, plafonds et damier découpés comme les murs (10 m) : un morceau de 25 m était touché par 9 lampes en
    // moyenne, au-delà des lampes calculées précisément par objet ; la lumière changeait d'un coup à chaque jointure.
    // Les sondes de reflet restent par blocs de 25 m (chacune coûte 6 rendus).
    const int ChunkSize = 2, WallChunkSize = 2, ProbeChunkSize = 5;
    // Fondu entre deux sondes de reflet voisines (Unity : 1 m par défaut, transition trop nette sur le damier astiqué).
    const float ProbeBlendDistance = 4f;
    // Jointures des murs : chaque pan s'engage de 1 cm sous son poteau (plus de fins traits là où les hauteurs diffèrent). Les deux
    // faces restent dans le même plan : un poteau en saillie, même de 1 mm, dessine une ligne pointillée le long du mur.
    const float JointOverlap = 0.01f;
    const float WallRun = Cell - Wall + JointOverlap * 2f;
    // Plafond visible un peu sous le haut des murs (collisions inchangées) : une case du damier commence à chaque mètre, et le
    // filtrage de la texture la laisserait déborder en pointillé sur la dernière rangée de pixels d'un mur.
    const float CeilingDrop = 0.02f;
    const float StepHeight = 0.2f, StepDepth = 0.3f;

    // Coin sud-ouest des zones : le centre de la colonne du Hub est en x = 0, le centre du Hub 1 à l'origine.
    public const float OriginX = -(HubCol + 0.5f) * Cell;
    public static float ZoneSouth(int zone) => -HubRows * Cell * 0.5f + (zone - 1) * ZoneSize;
    public static Vector3 ZoneOrigin(int zone) => new Vector3(OriginX, 0f, ZoneSouth(zone));
    // Centre du Hub N (N >= 1) : V0.7.11, un Hub au sud de chaque zone.
    public static Vector3 HubCenter(int hub) => new Vector3(0f, 0f, (hub - 1) * ZoneSize);
    // Zone qui contient le Hub N.
    public static int ZoneOfHub(int hub) => hub;

    // Angles (degrés, 0 = porte au nord) des emplacements du Hub.
    // V0.7.5 (Note 01) : 6 joueurs au plus, 3 Chenils de chaque côté, toujours espacés de 23 degrés.
    public static readonly float[] KennelAngles = { 66.5f, 89.5f, 112.5f, -66.5f, -89.5f, -112.5f };
    const float TerminalAngle = 150f, LogAngle = 180f, QuotaAngle = -28f, CashAngle = 28f, RoundBoardAngle = -142f;
    const float RasputAngle = -41f, BeaconAngle = 14f;

    public class HubRefs
    {
        public int index;                // 1 : Hub de départ
        public Vector3 center;
        public Transform root;
        public HubDoor door;             // porte vers la zone suivante (au nord)
        public Transform buttonAnchor, terminalAnchor, rasputAnchor, skipAnchor;
        public Vector3 beaconPosition;   // Balise principale du Hub, près de la porte
        public float beaconYaw;
        public TextMesh timerText, quotaText, cashText, logText, roundBoardText; // pas d'Écran des Logs hors du Hub 1
        public ReflectionProbe hubProbe;
        public Vector3[] kennelPositions;
        public Quaternion[] kennelRotations;
    }

    // Une zone générée : son bâti, ses emplacements d'objets, sa navigation, sa Neutral Room, sa porte (vers le Hub suivant) et
    // ses trois glyphes (V0.7.11 : toutes les zones).
    public class ZoneRefs
    {
        public int index;
        public GameObject root;
        public Transform structure;  // collisions du bâti (sols, murs, rampes), sans le décor
        public readonly List<Vector3> itemSpots = new List<Vector3>();
        public MazeNav nav;
        public ZoneDoor door;        // porte de la Neutral Room, vers le Hub suivant
        public int doorNumber;       // 1 : porte entre la Zone 1 et le Hub II
        public readonly List<Glyph> neutralGlyphs = new List<Glyph>();
        // V0.7.14 (chapitre 11) : structure posée dans la zone (Echiquier : aucune) ; 'ravineAt' : vrai au-dessus du ravin d'un
        // Blockhaus (y tomber tue) ; 'structureEntry' : devant une entrée de la structure ("/tp chateau", "/tp blockhaus").
        public TerrainKind structureKind;
        public System.Func<Vector3, bool> ravineAt;
        public Vector3? structureEntry;
        public bool secretCorpsePlaced;   // 17.3 : déjà posé (dans un appartement fermé du Blockhaus)
        // V0.7.11 (11.4) : portes à clé des Blockhaus.
        public readonly List<ApartmentDoor> lockedDoors = new List<ApartmentDoor>();
        // V0.8.8 (17.6) : salles fermées des Blockhaus de la zone ("/close", "/tp close x"), avec la place de leur Peluche de Chat.
        public readonly List<ClosedRoom> closedRooms = new List<ClosedRoom>();
        // V0.7.12 (11.4) : contenu obligatoire des appartements fermés : Super Monticules et monticules simples, à chaque manche.
        public readonly List<Vector3> forcedSupers = new List<Vector3>(), forcedMounds = new List<Vector3>();
        // Côté (0 ou 1) d'un point (une entité Cauchemar de chaque côté) ; V0.7.14 : plus utilisé (règle retirée du GDD).
        public System.Func<Vector3, int> sideOf;
        // V0.7.13 : vrai si le point est dehors (cours du Château, ravin du Blockhaus) : la luminosité ambiante y est relevée.
        public System.Func<Vector3, bool> outdoors;
        // Plus bas sol possible de la zone (navigation : les Blockhaus descendent à -20 m, leur ravin à -80 m).
        public float lowestFloor;
        public HubRefs hubZero;      // V0.8 (17.3) : Hub 0, derrière la Salle du Tableau (zone 5 seulement)
        public Rect paintingArea;    // V0.8.3 : emprise au sol (x, z) de la Salle du Tableau (aucun autre Super Monticule n'y va)
        public readonly List<Rect> highAreas = new List<Rect>();   // V0.8.6 : emprises des salles Haute Unique (idem)
        public Vector3 entrance;     // point d'arrivée dans la zone (derrière la porte du Hub ou de la Neutral Room)
        // V0.7.2 (chapitre 10.2) : emplacements possibles des Super Monticules (les étoiles d'abord), choisis à chaque manche.
        public readonly List<Vector3> superSpots = new List<Vector3>();
        public int superPriority;    // les 'superPriority' premiers emplacements sont des étoiles (prioritaires)
        // V0.7.2 (GDD 12) : statues de Pavlov de la zone (son Ambiance_Statue à leur approche).
        public readonly List<Vector3> statues = new List<Vector3>();
        public readonly List<SuspendedBridge> bridges = new List<SuspendedBridge>();   // V0.6.6
        public readonly List<Toboggan> slides = new List<Toboggan>();   // V0.6.6
        // V0.6.13 (chapitre 10.3) : Cloches Décoratives suspendues tout en haut des salles les plus hautes (zones 2+) :
        // position de la base de la Cloche et longueur de la chaîne jusqu'au plafond.
        public readonly List<(Vector3 pos, float chain)> bellSpots = new List<(Vector3, float)>();
        // V0.9.2 : Cloche Décorative suspendue sous la traverse de chaque puits du Château (base, chaîne, orientation du puits).
        public readonly List<(Vector3 pos, float chain, float yaw)> wellBellSpots = new List<(Vector3, float, float)>();
        // V0.7.19 (11.3) : Colliers à Laisse ramassables, au cou des cibles humaines de deux cachots du Château.
        public readonly List<Vector3> collarSpots = new List<Vector3>();
        public readonly HashSet<Vector3> boneSpots = new HashSet<Vector3>();   // V0.7.21 : monticules des cimetières (toujours un Os)
        // V0.7.19 (11.4) : deux Télévisions ramassables posées sur des commodes de chaque Blockhaus (base, orientation).
        public readonly List<(Vector3 pos, float yaw)> tvSpots = new List<(Vector3, float)>();
        // V0.8.9 : Peluches Lapin (O6) posées au sol d'un étage intermédiaire sur deux des Tours et du Donjon du Château (base,
        // orientation).
        public readonly List<(Vector3 pos, float yaw)> rabbitSpots = new List<(Vector3, float)>();
        // V0.7.19 (11.4) : pommeaux de douche interactifs des baignoires du Blockhaus.
        public readonly List<ShowerHead> showers = new List<ShowerHead>();
        // V0.7.25 (chapitre 8, Note 03) : endroits où aucune entité n'apparaît (Tours et Donjons du Château, appartements fermés et
        // cages d'escalier des Blockhaus) ; s'y ajoutent les ponts suspendus et les ravins (SpawnForbidden).
        public System.Func<Vector3, bool> noSpawn;
        internal Maze maze;

        public bool SpawnForbidden(Vector3 p)
        {
            if (noSpawn != null && noSpawn(p)) return true;
            if (ravineAt != null && ravineAt(p)) return true;
            foreach (var b in bridges) if (b != null && b.Covers(p)) return true;
            return false;
        }

        // Zone loin de la caméra : ni dessinée ni animée. Ses collisions restent, pour que les règles du jeu (lignes de vue des
        // Balises, entités...) ne dépendent pas de ce que voit ce joueur.
        public bool VisualsHidden { get; private set; }
        public float lastNeeded;
        Renderer[] hiddenRenderers;
        Behaviour[] hiddenScripts;
        ParticleSystem[] pausedParticles;
        Renderer[] allRenderers;
        Behaviour[] allScripts;
        ParticleSystem[] allParticles;
        // V0.8.6 (performances) : lampes, autres lumières et sondes de reflets de la zone ; celles coupées pendant qu'elle est masquée.
        FlickerLight[] allLamps;
        Light[] allOtherLights, hiddenLights;
        ReflectionProbe[] allProbes, hiddenProbes;

        public void HideVisuals()
        {
            if (VisualsHidden) return;
            VisualsHidden = true;
            // Listes faites une seule fois : parcourir toute la zone à chaque bascule coûterait cher.
            if (allRenderers == null)
            {
                allRenderers = root.GetComponentsInChildren<Renderer>(true);
                var all = new List<Behaviour>(root.GetComponentsInChildren<Eye>(true));
                all.AddRange(root.GetComponentsInChildren<Laser>(true));
                all.AddRange(root.GetComponentsInChildren<SuspendedBridge>(true));
                // V0.8.6 (performances, point 2) : animations purement visuelles du décor, en pause elles aussi.
                if (GameRules.PerfPauseHiddenZones)
                {
                    all.AddRange(root.GetComponentsInChildren<Bobbing>(true));
                    all.AddRange(root.GetComponentsInChildren<SwingingBulb>(true));
                    all.AddRange(root.GetComponentsInChildren<DollEyes>(true));
                    all.AddRange(root.GetComponentsInChildren<ChandelierSwing>(true));
                    all.AddRange(root.GetComponentsInChildren<CandleFlameDance>(true));
                    all.AddRange(root.GetComponentsInChildren<DiscoBall>(true));
                }
                allScripts = all.ToArray();
                allParticles = root.GetComponentsInChildren<ParticleSystem>(true);
                allLamps = root.GetComponentsInChildren<FlickerLight>(true);
                // Lumières qui ne sont pas des lampes du labyrinthe (sans FlickerLight), et sondes de reflets.
                var others = new List<Light>();
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                    if (l.GetComponentInParent<FlickerLight>() == null) others.Add(l);
                allOtherLights = others.ToArray();
                allProbes = root.GetComponentsInChildren<ReflectionProbe>(true);
            }
            // V0.8.6 (performances, point 3) : toutes ses lumières éteintes, même près de la caméra.
            if (GameRules.PerfHiddenZoneLights)
            {
                foreach (var lamp in allLamps) if (lamp != null) lamp.Park(true);
                hiddenLights = System.Array.FindAll(allOtherLights, l => l != null && l.enabled);
                foreach (var l in hiddenLights) l.enabled = false;
            }
            // V0.8.6 (performances, point 4) : aucune capture de reflet dans une zone masquée (elle n'y montrerait rien).
            if (GameRules.PerfProbeSlicing)
            {
                hiddenProbes = System.Array.FindAll(allProbes, p => p != null && p.enabled);
                foreach (var p in hiddenProbes) p.enabled = false;
            }
            hiddenRenderers = System.Array.FindAll(allRenderers, r => r != null && r.enabled);
            hiddenScripts = System.Array.FindAll(allScripts, s => s != null && s.enabled);
            pausedParticles = System.Array.FindAll(allParticles, p => p != null && p.isPlaying);
            foreach (var r in hiddenRenderers) r.enabled = false;
            foreach (var s in hiddenScripts) s.enabled = false;
            foreach (var p in pausedParticles) p.Pause(false);
        }

        public void ShowVisuals()
        {
            if (!VisualsHidden) return;
            VisualsHidden = false;
            foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
            foreach (var s in hiddenScripts) if (s != null) s.enabled = true;
            foreach (var p in pausedParticles) if (p != null) p.Play(false);
            if (allLamps != null)
            {
                foreach (var lamp in allLamps) if (lamp != null) lamp.Park(false);
                if (GameRules.PerfHiddenZoneLights && Application.isPlaying) WorldStreamer.RelightNear(allLamps);
            }
            if (hiddenLights != null) foreach (var l in hiddenLights) if (l != null) l.enabled = true;
            if (hiddenProbes != null) foreach (var p in hiddenProbes) if (p != null) p.enabled = true;
            hiddenLights = null;
            hiddenProbes = null;
            hiddenRenderers = null;
            hiddenScripts = null;
            pausedParticles = null;
        }
    }

    // Génération d'une zone, avancée par petits morceaux (GameSession lui donne quelques millisecondes à chaque image).
    public class ZoneBuild
    {
        public ZoneRefs Refs;
        public IEnumerator Steps;
        // Choix de cette génération : notés (hôte) ou repris de l'hôte (WorldBuilder.Decisions).
        public Decisions Decisions;
        // Décor posé : il ne reste que l'éclairage et la fusion du décor, une à deux secondes derrière l'écran de chargement.
        public bool Finishing;
    }

    // Zone (1, 2, 3...) qui contient le point, 0 en dehors (au sud du Hub 1 ou hors des murs).
    public static int ZoneAt(Vector3 p)
    {
        if (p.x < OriginX || p.x > OriginX + ZoneSize || p.z < ZoneSouth(1)) return 0;
        return Mathf.FloorToInt((p.z - ZoneSouth(1)) / ZoneSize) + 1;
    }

    // Hub (1, 2, 3...) qui contient le point, 0 ailleurs.
    public static int HubAt(Vector3 p)
    {
        // 18 : Hub II du Tutoriel, hors de l'alignement des autres.
        if (TutorialEndHub.HasValue)
        {
            Vector3 e = p - TutorialEndHub.Value;
            if (new Vector2(e.x, e.z).sqrMagnitude < HubRadius * HubRadius && e.y < HubWallHeight + 6f) return GameRules.DeadEndHub;
        }
        int hub = Mathf.RoundToInt(p.z / ZoneSize) + 1;
        if (hub < 1) return 0;
        Vector3 d = p - HubCenter(hub);
        return new Vector2(d.x, d.z).sqrMagnitude < HubRadius * HubRadius && d.y < HubWallHeight + 6f ? hub : 0;
    }

    public static bool IsInHub(Vector3 p) => HubAt(p) > 0;

    static Vector3 Polar(float angleDeg, float radius, float y)
    {
        float a = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
    }

    // Rotation dont l'avant (+Z) pointe vers le centre du Hub.
    static Quaternion FacingCenter(float angleDeg) => Quaternion.Euler(0f, angleDeg + 180f, 0f);

    // ================= Hub =================

    // Hub N : les Hubs 2 et suivants sont identiques au Hub 1, sans l'Écran des Logs, avec en plus une entrée au sud
    // (derrière la porte de la Neutral Room de la zone précédente).
    // V0.8 (17.3) : index 0 = Hub 0, posé en 'at' et tourné de 'yaw' (son sud, où s'ouvre le tunnel caché, vers la Salle du Tableau).
    // 'variant' (18, Tutoriel) : son Hub I (pas de balles, de Chenils, d'Écran des Manches ni de Compteur de Temps ; Terminal, Rasput et
    // Balise aux places du plan) et son Hub II, vide, posé en 'at' et tourné de 'yaw'.
    public enum HubVariant { Normal, TutorialStart, TutorialEnd }

    public static HubRefs BuildHub(Transform parent, int index = 1, Vector3 at = default, float yaw = 0f, HubVariant variant = HubVariant.Normal)
    {
        bool zero = index == 0;
        bool tutorial = variant != HubVariant.Normal, empty = variant == HubVariant.TutorialEnd;
        var refs = new HubRefs { index = index, center = zero || empty ? at : HubCenter(index) };
        var root = new GameObject(index == 1 ? "Hub" : zero ? "Hub 0" : "Hub " + GameRules.Roman(index)).transform;
        root.SetParent(parent, false);
        root.localPosition = refs.center;
        if (zero || empty) root.localRotation = Quaternion.Euler(0f, yaw, 0f);
        refs.root = root;
        bool entrance = index > 1;
        // V0.7.30 : le Hub VII, au bout de la Zone 6, est un cul-de-sac : le mur fait tout le tour au nord (ni passage ni porte).
        // V0.8 : le Hub 0 non plus n'a pas de porte de sortie.
        bool deadEnd = index == GameRules.DeadEndHub || zero;

        Color red = new Color(0.72f, 0.08f, 0.1f), cream = new Color(0.95f, 0.9f, 0.78f);
        // Toile vernie : brillante comme le damier du labyrinthe, avec des aspérités.
        Material redMat = GameArt.Lit("HubRed", red, GameArt.Canvas(), 0.85f);
        Material creamMat = GameArt.Lit("HubCream", cream, GameArt.Canvas(), 0.85f);
        Material gold = GameArt.Lit("HubGold", new Color(0.85f, 0.65f, 0.2f), null, 0.6f);

        // Sol (terre gravillonnée, matériau créé par GameSetup) et collision.
        var floor = new MeshBuilder();
        floor.Disc(Vector3.zero, HubRadius + 0.3f, 48, 0.25f);
        Material floorMat = Resources.Load<Material>("Materials/HubFloor");
        if (floorMat == null) floorMat = GameArt.Lit("HubFloor", new Color(0.62f, 0.42f, 0.26f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.15f);
        GameArt.MeshObject("Floor", root, floor.Build("HubFloor"), floorMat);
        var floorCol = new GameObject("FloorCollider").AddComponent<BoxCollider>();
        floorCol.transform.SetParent(root, false);
        floorCol.center = new Vector3(0f, -0.5f, 0f);
        floorCol.size = new Vector3(Cell * 5f, 1f, Cell * 5f);

        // Piste centrale.
        AddRing(root, "PisteRouge", 3.5f, 0.01f, redMat);
        AddRing(root, "PisteCreme", 3.1f, 0.015f, creamMat);

        // Mur circulaire à rayures, ouvert au nord pour la porte.
        const int segments = 32;
        float segLen = 2f * Mathf.PI * (HubRadius + 0.15f) / segments + 0.08f;
        // V0.6.14 (15.3) : au Hub 1, le pan du mur derrière l'Écran des Logs (au sud) laisse place à la bouche du tunnel.
        bool tunnel = index == 1 || zero;
        for (int i = deadEnd ? 0 : 1; i < segments; i++)
        {
            if ((entrance || tunnel) && i == segments / 2) continue;
            float angle = i * 360f / segments;
            var seg = GameArt.Prim(PrimitiveType.Cube, root, Polar(angle, HubRadius + 0.15f, HubWallHeight * 0.5f),
                new Vector3(segLen, HubWallHeight, 0.3f), i % 2 == 0 ? redMat : creamMat, true);
            seg.name = "HubWall";
            seg.transform.localRotation = FacingCenter(angle);
        }
        // Guirlande de cirque dorée en haut et en bas (sauf au sol devant les portes), un morceau par pan de mur.
        var garlands = new GameObject("Guirlandes").transform;
        garlands.SetParent(root, false);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * 360f / segments;
            for (int k = 0; k < 2; k++)
            {
                // La guirlande du bas fait tout le tour, devant la bouche du tunnel comme ailleurs (elle le masque).
                if (k == 0 && (i == 0 && !deadEnd || entrance && i == segments / 2)) continue;
                AddGarland(garlands, angle, k == 0, segLen, gold);
            }
        }

        // V0.7 : rideaux rouges sur tringles derrière les Chenils, et gamelle de cirque sous le Rendu de Gamelle.
        // V0.8.2 (Note 06) : pas de gamelle dans le Hub 0 (son Terminal prend sa place).
        if (!empty) HubDecor.Build(root, gold, redMat, !zero);

        // Toit du chapiteau.
        var roof = new MeshBuilder();
        roof.InnerCone(new Vector3(0f, HubWallHeight, 0f), HubRadius + 0.6f, 6f, segments, 16f);
        var roofObject = GameArt.MeshObject("Roof", root, roof.Build("HubRoof"), GameArt.Lit("HubRoof", Color.white, GameArt.CanvasStripes(red, cream), 0.8f));
        // V0.7.4 (Note 01) : la toile arrête le personnage (Trampoline) et rapproche la caméra : on ne voit plus le labyrinthe
        // par-dessus le toit.
        roofObject.AddComponent<MeshCollider>().sharedMesh = roofObject.GetComponent<MeshFilter>().sharedMesh;
        var roofCol = new GameObject("RoofCollider").AddComponent<BoxCollider>();
        roofCol.transform.SetParent(root, false);
        roofCol.center = new Vector3(0f, HubWallHeight + 6.5f, 0f);
        roofCol.size = new Vector3(Cell * 5f, 1f, Cell * 5f);
        // V0.7.12 (Note 05) : vue de l'extérieur, la toile est opaque (on ne voit plus l'intérieur du chapiteau).
        var outerRoof = new MeshBuilder();
        outerRoof.InnerCone(new Vector3(0f, HubWallHeight - 0.02f, 0f), HubRadius + 0.66f, 6.08f, segments, 16f, true);
        GameArt.MeshObject("RoofOutside", root, outerRoof.Build("HubRoofOutside"), GameArt.Lit("HubRoof", Color.white, GameArt.CanvasStripes(red, cream), 0.8f));
        // V0.7.12 (Note 06) : le Pompon (et la boule dorée du sommet, à laquelle il pend) n'est que dans le Hub 1.
        if (index == 1) GameArt.Prim(PrimitiveType.Sphere, root, new Vector3(0f, HubWallHeight + 5.6f, 0f), Vector3.one * 0.6f, gold);

        // Passage vers le labyrinthe et porte.
        // Montants et linteau s'arrêtent à la face du mur du dédale (axe à HubRadius + 0,5) : entrer dans son épaisseur
        // superposerait leurs faces à celles de l'ouverture (scintillement des textures).
        float zIn = HubRadius - 0.4f, zOut = HubRadius + 0.5f - Wall * 0.5f;
        float lintelIn = HubRadius - 0.15f, lintelZ = (lintelIn + zOut) * 0.5f, lintelDepth = zOut - lintelIn;
        float side = DoorWidth * 0.5f + 0.1f;
        float sillIn = HubRadius + 0.22f, sillOut = HubRadius + 0.5f + Wall * 0.5f;
        Vector3 sillCenter = new Vector3(0f, SillTop - SillDepth * 0.5f, (sillIn + sillOut) * 0.5f);
        Vector3 sillSize = new Vector3(DoorWidth, SillDepth, sillOut - sillIn);
        Transform arch = null;
        if (!deadEnd)
        {
            foreach (float sx in new[] { -side, side })
                GameArt.Prim(PrimitiveType.Cube, root, new Vector3(sx, DoorHeight * 0.5f, (zIn + zOut) * 0.5f), new Vector3(0.2f, DoorHeight, zOut - zIn), redMat, true);
            GameArt.Prim(PrimitiveType.Cube, root, new Vector3(0f, (DoorHeight + HubWallHeight) * 0.5f, lintelZ),
                new Vector3(DoorWidth + 0.6f, HubWallHeight - DoorHeight, lintelDepth), creamMat, true);
            // Seuil : couvre l'écart entre le sol rond du chapiteau et celui du dédale, à peine au-dessus d'eux, derrière la porte.
            GameArt.Prim(PrimitiveType.Cube, root, sillCenter, sillSize, gold);
            // Entrée du chapiteau (modèle Meshy) : arche de cirque à colonnes, rideaux de velours, panneau à ampoules où
            // s'affiche le Compteur de Temps. Sans le modèle : simple liseré doré au-dessus de la porte.
            arch = BuildEntrance(root);
            if (arch == null)
                GameArt.Prim(PrimitiveType.Cube, root, new Vector3(0f, DoorHeight + 0.1f, HubRadius - 0.2f), new Vector3(DoorWidth + 0.6f, 0.2f, 0.12f), gold);

            var door = BuildHubDoor(root, new Vector3(0f, DoorHeight * 0.5f, HubRadius + 0.15f), new Vector3(DoorWidth + 0.1f, DoorHeight, 0.12f));
            refs.door = door.AddComponent<HubDoor>();
            // V0.8.6 : ouverte, elle ne dépasse jamais du haut du mur du chapiteau (elle se tasse dans le linteau).
            refs.door.Init(DoorHeight - 0.05f, DoorHeight, HubWallHeight - HubDoorTopMargin);
            // Note 06 du chapitre 16 (V0.7) : encadrement noir dans le plan de la porte coulissante, au creux du passage.
            DoorFrame.Inset(root, new Vector3(0f, 0f, HubRadius + 0.15f), DoorWidth * 0.5f, DoorHeight, 0.18f, 0.2f);
        }

        // Hubs 2 et suivants : passage au sud, fermé par la porte de la Neutral Room de la zone précédente.
        if (entrance)
        {
            foreach (float sx in new[] { -side, side })
                GameArt.Prim(PrimitiveType.Cube, root, new Vector3(sx, DoorHeight * 0.5f, -(zIn + zOut) * 0.5f), new Vector3(0.2f, DoorHeight, zOut - zIn), redMat, true);
            GameArt.Prim(PrimitiveType.Cube, root, new Vector3(0f, (DoorHeight + HubWallHeight) * 0.5f, -lintelZ),
                new Vector3(DoorWidth + 0.6f, HubWallHeight - DoorHeight, lintelDepth), creamMat, true);
            GameArt.Prim(PrimitiveType.Cube, root, new Vector3(0f, DoorHeight + 0.1f, -(HubRadius - 0.2f)), new Vector3(DoorWidth + 0.6f, 0.2f, 0.12f), gold);
            GameArt.Prim(PrimitiveType.Cube, root, new Vector3(0f, sillCenter.y, -sillCenter.z), sillSize, gold);
        }

        // Éclairage chaud du chapiteau.
        // V0.7.7 (Note 02) : elles n'éclairent pas le sol du Tunnel Caché (derrière le mur, au Hub 1).
        // V0.7.21 (Note 17) : toujours calculées au pixel ("importantes") : chaque pan de la toile (parcelle rouge ou crème, un objet
        // chacun) les reçoit toutes, quel que soit le nombre de lampes alentour ; l'éclat de lumière n'est plus coupé à la limite
        // entre deux parcelles (avant, un pan pouvait la recevoir au pixel et son voisin en approximation).
        for (int i = 0; i < 4; i++)
        {
            var hubLamp = AddLight(root, Polar(45f + i * 90f, 6.5f, 4.3f), new Color(1f, 0.85f, 0.65f), 1.1f, 13f);
            hubLamp.cullingMask = ~(1 << ControlWing.TunnelFloorLayer);
            hubLamp.renderMode = LightRenderMode.ForcePixel;
        }
        var hubTop = AddLight(root, new Vector3(0f, 6f, 0f), new Color(1f, 0.9f, 0.75f), 1.2f, 12f);
        hubTop.cullingMask = ~(1 << ControlWing.TunnelFloorLayer);
        hubTop.renderMode = LightRenderMode.ForcePixel;

        // Sonde de réflexion : la toile vernie reflète les lampes et le chapiteau.
        var probe = new GameObject("Reflets_Hub").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(root, false);
        probe.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        probe.size = new Vector3(HubRadius * 2f + 1f, HubWallHeight + 7f, HubRadius * 2f + 1f);
        probe.center = new Vector3(0f, (HubWallHeight + 7f) * 0.5f - 2.5f, 0f);
        probe.boxProjection = true;
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.resolution = 128;
        probe.hdr = false;
        probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Color.black;
        probe.cullingMask = ~((1 << 2) | (1 << 5));
        probe.farClipPlane = 30f;
        refs.hubProbe = probe;

        // 18 (Tutoriel) : le Hub II est vide.
        if (empty) return refs;

        // Écrans.
        if (!tutorial) refs.timerText = Screen(root, "Compteur de Temps", 0f, HubRadius - 0.75f, 4.05f, new Vector2(3.2f, 1.1f), 0.075f);
        // Dans le panneau à ampoules de l'entrée.
        if (arch != null && refs.timerText != null)
        {
            Transform timer = refs.timerText.transform.parent;
            timer.localPosition = new Vector3(0f, 3.92f, EntranceZ - 0.45f);
            timer.localScale = Vector3.one * 0.68f;
        }
        refs.quotaText = Screen(root, "Rendu de Quota", QuotaAngle, HubRadius - 0.45f, 2.5f, new Vector2(3.6f, 1.1f), 0.042f);
        // V0.4.6 : Bouton Skip sous le Rendu de Quota (affiché une fois le quota atteint), face au centre.
        refs.skipAnchor = new GameObject("SkipAnchor").transform;
        refs.skipAnchor.SetParent(root, false);
        refs.skipAnchor.localPosition = Polar(QuotaAngle, HubRadius - 0.5f, 1.45f);
        refs.skipAnchor.localRotation = FacingCenter(QuotaAngle);
        // V0.8.2 (Note 06) : ni Rendu de Gamelle (l'écran des croquettes) ni gamelle dans le Hub 0.
        if (!zero) refs.cashText = Screen(root, "Rendu de Gamelle", CashAngle, HubRadius - 0.45f, 2.5f, new Vector2(3.6f, 1.1f), 0.042f);
        // V0.6 : l'Écran des Logs n'existe que dans le Hub 1 (V0.7.2 : plus de portrait d'Ivan Pavlov derrière) ; au sud des autres Hubs, l'entrée.
        if (index == 1)
        {
            refs.logText = Screen(root, "Ecran de Logs", LogAngle, HubRadius - 0.9f, 2.6f, new Vector2(8f, 3.6f), 0.027f, TextAnchor.MiddleLeft);
            // V0.6.14 (15.3) : le tunnel de la Control Room, caché derrière l'Écran des Logs.
            ControlWing.Build(root);
            // V0.7.5 (15.3) : le Pompon, suspendu sous le sommet du chapiteau.
            Pompon.Create(root, ChapiteauTop);
        }
        if (refs.timerText != null) refs.timerText.color = new Color(1f, 0.35f, 0.3f);
        // V0.8.3 (Note 02) : plus de Tableau des manches dans le Hub 0.
        if (!zero && !tutorial)
        {
            refs.roundBoardText = Screen(root, "Tableau de Manche", RoundBoardAngle, HubRadius - 0.45f, 2.7f, new Vector2(4.4f, 2.8f), 0.026f);
            refs.roundBoardText.color = new Color(1f, 0.9f, 0.6f);
        }

        // Terminal.
        refs.terminalAnchor = new GameObject("TerminalAnchor").transform;
        refs.terminalAnchor.SetParent(root, false);
        refs.terminalAnchor.localPosition = Polar(TerminalAngle, HubRadius - 1.8f, 0f);
        refs.terminalAnchor.localRotation = FacingCenter(TerminalAngle);
        // V0.8.2 (Note 06) : dans le Hub 0, le Terminal est à la place de la gamelle, tourné vers le centre du Hub.
        if (zero)
        {
            refs.terminalAnchor.localPosition = Polar(HubDecor.BowlAngle, HubDecor.BowlRadius, 0f);
            refs.terminalAnchor.localRotation = FacingCenter(HubDecor.BowlAngle);
        }
        // 18 (Tutoriel) : Terminal à l'est, Rasput à l'ouest (plus bas), Balise dans l'axe de la porte du chapiteau.
        if (tutorial)
        {
            refs.terminalAnchor.localPosition = Polar(90f, HubRadius - 1.8f, 0f);
            refs.terminalAnchor.localRotation = FacingCenter(90f);
        }

        // Balise du Hub, à côté du passage vers le labyrinthe (vision directe par la porte).
        refs.beaconPosition = refs.center + Polar(BeaconAngle, 8.6f, 0f);
        refs.beaconYaw = BeaconAngle + 180f;
        if (tutorial)
        {
            refs.beaconPosition = refs.center + Polar(0f, 7.5f, 0f);
            refs.beaconYaw = 180f;
        }

        // Bouton Rouge au centre.
        refs.buttonAnchor = new GameObject("ButtonAnchor").transform;
        refs.buttonAnchor.SetParent(root, false);

        // Emplacements des Chenils.
        refs.kennelPositions = new Vector3[KennelAngles.Length];
        refs.kennelRotations = new Quaternion[KennelAngles.Length];
        for (int i = 0; i < KennelAngles.Length; i++)
        {
            refs.kennelPositions[i] = refs.center + Polar(KennelAngles[i], HubRadius - 1.6f, 0f);
            refs.kennelRotations[i] = FacingCenter(KennelAngles[i]);
        }

        // Rasput (entre le Rendu de Quota et les chenils, sans masquer d'écran) et ballons de cirque.
        refs.rasputAnchor = new GameObject("RasputAnchor").transform;
        refs.rasputAnchor.SetParent(root, false);
        refs.rasputAnchor.localPosition = Polar(RasputAngle, 9.2f, 0f);
        refs.rasputAnchor.localRotation = FacingCenter(RasputAngle);
        if (tutorial)
        {
            refs.rasputAnchor.localPosition = Polar(-90f, 9.2f, 0f);
            refs.rasputAnchor.localRotation = FacingCenter(-90f);
            return refs;
        }
        // Note 06 du chapitre 4 (V0.6.9) : les joueurs peuvent les pousser.
        // V0.8.2 (Note 09) : ceux du Hub 0 aussi, comme dans les autres Hubs (numéros -2 et -1).
        var ball1 = GameArt.Prim(PrimitiveType.Sphere, root, Polar(-24f, 10.8f, 0.45f), Vector3.one * 0.9f, gold);
        var ball2 = GameArt.Prim(PrimitiveType.Sphere, root, Polar(-33f, 10.7f, 0.35f), Vector3.one * 0.7f, redMat);
        HubBall.Attach(ball1, (index - 1) * 2, root);
        HubBall.Attach(ball2, (index - 1) * 2 + 1, root);

        return refs;
    }

    // Disque de la piste centrale : assez de côtés pour que son contour paraisse parfaitement rond, texture à l'échelle du disque.
    const int RingSegments = 128;

    static void AddRing(Transform root, string name, float radius, float y, Material mat)
    {
        var ring = new MeshBuilder();
        ring.Disc(new Vector3(0f, y, 0f), radius, RingSegments, 0.5f / radius);
        GameArt.MeshObject(name, root, ring.Build(name), mat);
    }

    // Morceau de guirlande (modèle Meshy : deux festons arrondis sous une barre, décor tourné vers son +Z), adossé au mur,
    // posé au sol ou sous le toit. Sans le modèle : simple liseré doré.
    const float GarlandHeight = 0.44f, GarlandGround = 0.02f, GarlandEmbed = 0.005f;

    static void AddGarland(Transform parent, float angle, bool ground, float length, Material gold)
    {
        var garland = GameArt.SpawnModel("Decor/GuirlandeChapiteau", parent, GarlandHeight);
        if (garland == null)
        {
            var trim = GameArt.Prim(PrimitiveType.Cube, parent, Polar(angle, HubRadius - 0.02f, ground ? 0.1f : HubWallHeight - 0.1f), new Vector3(length, 0.2f, 0.1f), gold);
            trim.transform.localRotation = FacingCenter(angle);
            return;
        }
        float depth = GameArt.LocalBounds(garland.transform).size.z;
        // Au sol, la pièce est retournée (barre en bas, festons vers le haut) : son origine, à sa base, passe au sommet.
        float y = ground ? GarlandGround + GarlandHeight : HubWallHeight - GarlandHeight - GarlandGround;
        garland.transform.localPosition = Polar(angle, HubRadius - depth * 0.5f + GarlandEmbed, y);
        garland.transform.localRotation = FacingCenter(angle) * (ground ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity);
        foreach (var r in garland.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = gold;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // Porte coulissante du chapiteau (modèle Meshy : bandes rouges et crème, arabesques dorées, empreintes ensanglantées),
    // ajustée aux dimensions du passage. Sans le modèle : simple panneau sombre.
    static GameObject BuildHubDoor(Transform root, Vector3 center, Vector3 size)
    {
        var door = new GameObject("HubDoor");
        door.transform.SetParent(root, false);
        door.transform.localPosition = center;
        door.AddComponent<BoxCollider>().size = size;
        // V0.8.6 : le visuel pend à un support posé au bas de la porte (HubDoor.PivotName) : HubDoor le tasse vers le bas quand la
        // porte ouverte dépasserait du haut du mur.
        var pivot = new GameObject(HubDoor.PivotName).transform;
        pivot.SetParent(door.transform, false);
        pivot.localPosition = new Vector3(0f, -size.y * 0.5f, 0f);
        var model = GameArt.SpawnModel("PorteChapiteau", pivot, size.y);
        if (model == null)
        {
            GameArt.Prim(PrimitiveType.Cube, pivot, new Vector3(0f, size.y * 0.5f, 0f), size, GameArt.Lit("Door", new Color(0.25f, 0.05f, 0.06f), null, 0.5f));
            return door;
        }
        Bounds b = GameArt.LocalBounds(model.transform);
        model.transform.localScale = new Vector3(size.x / b.size.x, 1f, size.z / b.size.z);
        model.transform.localPosition = Vector3.zero;
        return door;
    }

    // Arche de l'entrée : 5,4 m de haut, élargie de 15 % pour que le passage entre les rideaux dégage toute la porte.
    const float EntranceHeight = 5.4f, EntranceStretch = 1.15f, EntranceZ = HubRadius - 0.45f;

    static Transform BuildEntrance(Transform root)
    {
        var arch = GameArt.SpawnModel("EntreeChapiteau", root, EntranceHeight);
        if (arch == null) return null;
        arch.name = "EntreeChapiteau";
        // Le modèle regarde vers -Z : retourné face au centre du chapiteau.
        arch.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        arch.transform.localScale = new Vector3(EntranceStretch, 1f, 1f);
        arch.transform.localPosition = new Vector3(0f, 0f, EntranceZ);
        // Les colonnes arrêtent les joueurs (le modèle n'a pas de collision).
        Bounds b = GameArt.LocalBounds(arch.transform);
        float x = b.extents.x * EntranceStretch - 0.35f;
        foreach (float sx in new[] { -x, x })
        {
            var col = new GameObject("ColonneEntree").AddComponent<BoxCollider>();
            col.transform.SetParent(root, false);
            col.transform.localPosition = new Vector3(sx, 1.6f, EntranceZ);
            col.size = new Vector3(0.6f, 3.2f, 0.6f);
        }
        return arch.transform;
    }

    const float ScreenCorner = 0.25f, ScreenBorder = 0.1f;
    const int ScreenCornerSegments = 10;

    static void ScreenPlate(Transform parent, string name, Vector3 position, Vector2 size, float depth, float corner, Material mat)
    {
        var plate = new MeshBuilder();
        plate.RoundedPlate(size, depth, corner, ScreenCornerSegments);
        GameArt.MeshObject(name, parent, plate.Build(name), mat).transform.localPosition = position;
    }

    static TextMesh Screen(Transform root, string name, float angle, float radius, float y, Vector2 size, float charSize,
        TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        // Le texte se lit quand on le regarde selon son axe +Z : l'avant pointe vers le mur.
        return ScreenAt(root, name, Polar(angle, radius, y), Quaternion.Euler(0f, angle, 0f), size, charSize, anchor);
    }

    // Écran des Hubs (cadre, fond, texte façon vieux moniteur) posé où l'on veut (V0.7.5 : aussi l'écran de la Control Room).
    public static TextMesh ScreenAt(Transform root, string name, Vector3 localPos, Quaternion localRot, Vector2 size, float charSize,
        TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name).transform;
        go.SetParent(root, false);
        go.localPosition = localPos;
        go.localRotation = localRot;

        // Coins arrondis, ceux du cadre concentriques à ceux de l'écran.
        ScreenPlate(go, "Cadre", new Vector3(0f, 0f, 0.06f), new Vector2(size.x + ScreenBorder * 2f, size.y + ScreenBorder * 2f), 0.08f, ScreenCorner + ScreenBorder,
            GameArt.Lit("ScreenFrame", new Color(0.1f, 0.1f, 0.1f), null, 0.6f));
        ScreenPlate(go, "Fond", new Vector3(0f, 0f, 0.01f), size, 0.02f, ScreenCorner, GameArt.Unlit("ScreenBg", new Color(0.02f, 0.03f, 0.04f)));

        Vector3 textPos = anchor == TextAnchor.MiddleLeft ? new Vector3(-size.x * 0.5f + 0.15f, 0f, -0.01f) : new Vector3(0f, 0f, -0.01f);
        var tm = GameArt.CreateText(go, "Text", textPos, charSize, Color.white, anchor,
            anchor == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center);
        // V0.6.13 (FX6) : façon vieux moniteur.
        go.gameObject.AddComponent<CrtScreen>().Init(tm, size, ScreenCorner);
        return tm;
    }

    static Light AddLight(Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        return l;
    }

    // ================= Labyrinthe =================

    internal enum RoomStyle { Columns, Spheres, Chaotic, Blocks, Pit, Template }

    internal class Room
    {
        public RectInt rect;
        public float floor, ceil; // hauteur du plancher et du plafond (absolues)
        public float pitDepth;    // style Pit : profondeur maximale sous le niveau du Hub
        public RoomStyle style;
        public bool chess;
        public bool plain;        // Neutral Room : sans décor
        public bool gallery;       // chapitre 10.3 : plateformes fines le long des murs (salle très haute)
        public float statueHeight; // chapitre 10.3 : hauteur de la statue de Pavlov dressée au centre (0 : aucune)
        public bool statueFilled, statueDog; // V0.6.8 : salle gardant son décor ; statue à tête de chien
        // V0.7.22 (11.2) : salle unique de l'Échiquier (Zone 2 et suivantes) : numéro de son schéma (-1 : aucune), quarts de tour.
        public int unique = -1, uniqueTurns;
        public readonly List<Bounds> occupied = new List<Bounds>();   // volumes des escaliers et plateformes de galerie (les fenêtres les évitent)
        public readonly List<Vector2Int> cells = new List<Vector2Int>();
        public readonly List<GalleryCorner> corners = new List<GalleryCorner>();   // plateformes de coin de sa galerie

        // Style Pit (salle à profondeurs, chapitre 9.1) : grille fine de 0,5 m sur toute la salle.
        public float[,] levels;     // hauteur du sol de chaque case (0 : pourtour au niveau du Hub)
        public bool[,] stairCell;   // case occupée par un escalier
        public readonly List<Stair> stairs = new List<Stair>();
        public readonly List<(List<Vector2Int> cells, float level)> depths = new List<(List<Vector2Int>, float)>();
        // Arêtes sans paroi : le haut de chaque escalier, qui donne sur le niveau supérieur.
        public readonly HashSet<(Vector2Int, Vector2Int)> openEdges = new HashSet<(Vector2Int, Vector2Int)>();
        // Passerelles (larges, praticables par les entités) et poutres (étroites) qui enjambent les fosses au niveau du Hub.
        public readonly List<(RectInt cells, bool beam)> bridges = new List<(RectInt, bool)>();
        public bool[,] bridgeCell;
    }

    // Plateforme de coin d'une galerie : coin de la salle, directions le long des deux murs, niveau, portée.
    internal class GalleryCorner { public Vector3 point, u, v; public float level, reach; public bool used; public List<Vector2> outline; }

    // Escalier d'une profondeur : bande de cases de la grille fine, descendue dans le sens 'dir' (0 = +X, 1 = -X, 2 = +Z, 3 = -Z).
    internal class Stair
    {
        public RectInt strip;
        public int dir, steps;
        public float top, bottom;
    }

    // Une zone du labyrinthe : grille de 34 x 34 cellules de 5 m. Coordonnées (i, j) : i le long de X, j le long de Z
    // (vers le nord, la zone suivante). V0.7.11 : le Hub au sud (5 x 5 cellules), la Neutral Room et sa porte au nord, dans la
    // colonne du Hub (elle ouvre sur l'entrée sud du Hub suivant).
    internal class Maze
    {
        public readonly int zone, N;
        public readonly List<Rect> blocks = new List<Rect>();  // chapitre 10.3 : emprises (X, Z) des plateformes pleines et de leurs escaliers
        public readonly List<Star> stars = new List<Star>();   // chapitre 10.3 : emplacements prioritaires des Super Monticules (V0.7.2)
        // 15.3 (V0.7) : sommets des plateformes atteignables par un escalier (dessus, orientation, plus petit côté), pour le
        // cadavre de la Zone 3. Les plateformes des salles chaotiques (à atteindre en sautant) n'en font pas partie.
        public readonly List<(Vector3 top, float yaw, float size)> perches = new List<(Vector3, float, float)>();
        // Liaisons entre salles : trémies (cellule, sens de l'escalier), ouvertures dans les murs (arête est ou nord d'une cellule).
        public readonly List<RoomLink> links = new List<RoomLink>();
        public readonly Dictionary<Vector2Int, int> shafts = new Dictionary<Vector2Int, int>();
        public readonly Dictionary<(int, int, bool), (float low, float high)> wallHoles = new Dictionary<(int, int, bool), (float, float)>();
        public readonly List<Rect> airLines = new List<Rect>();  // emprises au sol des tubes aériens
        public readonly List<Rect> stairPlateaus = new List<Rect>();  // sommets des cellules à escaliers, où un monticule peut se poser
        public readonly List<Rect> deckBlocks = new List<Rect>();  // paliers et escaliers des liaisons aériennes
        public readonly Vector3 origin;   // coin (x et z minimaux) de la cellule (0, 0)
        public readonly bool hub;
        public readonly Vector2Int start; // cellule d'arrivée (derrière la porte du Hub ou de la Neutral Room précédente)
        public int doorCol = -1;          // colonne de la porte de la Neutral Room (mur nord)
        public RectInt neutralRoom;
        // V0.8 (17.3) : Salle du Tableau (zone 5 seulement ; largeur nulle ailleurs) et son côté (vrai : à l'ouest de la zone).
        public RectInt paintingRoom;
        public bool paintingWest;
        // V0.8.3 : emplacement du tableau (mur nord du schéma, sinon ouest), quarts de tour du schéma, entrées (cellule, sens),
        // emplacements des deux Super Monticules tirés (parmi 4).
        public bool paintingSlotNorth;
        public int paintingRot;
        public readonly List<(int, int, int)> paintingDoors = new List<(int, int, int)>();
        public (int, int) paintingSupers;
        // V0.8.6 (11.2) : salles Haute Unique de la zone, nombre de salles de plus de 25 m visé (-1 : rien d'imposé), arêtes de leurs
        // entrées (clés d'EdgeKey : elles peuvent porter une arche).
        public readonly List<HighRoom> highRooms = new List<HighRoom>();
        public int tallTarget = -1;
        public readonly HashSet<(int, int, bool)> highDoorEdges = new HashSet<(int, int, bool)>();
        public readonly bool[,] fixedCell; // Neutral Room : hors du labyrinthe tiré au hasard
        public readonly HashSet<Vector2Int> keepClear = new HashSet<Vector2Int>(); // cellules sans décor ni piège
        public readonly HashSet<Vector2Int> archCells = new HashSet<Vector2Int>(); // couloirs au bout desquels se dresse une arche
        public readonly HashSet<(int, int, bool)> archWalls = new HashSet<(int, int, bool)>(); // V0.7.21 : arêtes garnies d'une arche (clé d'EdgeKey)
        public readonly Dictionary<Vector2Int, Vector3> bevels = new Dictionary<Vector2Int, Vector3>(); // couloirs à biseau : décalage de la lampe
        public readonly bool[,] eastWall, northWall; // mur entre (i, j) et (i + 1, j) / entre (i, j) et (i, j + 1)
        // V0.7.11 (chapitre 11) : cellules "vides" des Châteaux et des Blockhaus (cours, remparts, Tours, ravin, cages d'escalier) :
        // ni sol, ni plafond, ni murs générés ici (leur environnement les construit), sauf le mur qui les sépare du reste, à la
        // hauteur de l'autre côté. 'voidCeil' : hauteur du dessus de ces cellules (plafond de la zone).
        public bool[,] voidCell;
        // Ravins sans fin : cellules de ravin ouvertes au bord est ou ouest de la zone ; cellules du Château dont l'enceinte n'est pas dessinée.
        public readonly HashSet<Vector2Int> openEdge = new HashSet<Vector2Int>(), bareEdge = new HashSet<Vector2Int>();
        // V0.8.9 : Tours et Donjon du Château (centre, rayon extérieur) : les câbles des glyphes en font le tour par l'extérieur.
        public readonly List<(Vector3 center, float radius)> cableObstacles = new List<(Vector3, float)>();
        // V0.8.9 : cellules des cimetières du Château (sol de gravier 1 m sous le Hub), connues avant que le Château soit bâti.
        public readonly HashSet<Vector2Int> cemetery = new HashSet<Vector2Int>();
        public float voidCeil = WallHeight;
        // V0.7.11 : arêtes ouvertes à garnir d'une porte (Blockhaus : entre un couloir et un appartement), clé (i, j, nord ?).
        public readonly HashSet<(int, int, bool)> doorEdges = new HashSet<(int, int, bool)>();
        // V0.7.12 (chapitre 11) : arches. archChance >= 0 : chance d'une arche sur toute ouverture entre deux espaces différents (salle,
        // couloir, cour), salles de plain-pied comprises (Château : 1) ; archDoorways : arche autour des portes vers les cellules vides
        // (cours du Château) ; archEdges : portes (doorEdges) garnies d'une arche au lieu d'un battant (Blockhaus, 40 %).
        public float archChance = -1f;
        // V0.7.12 : épaisseur de la collision des plafonds, posée sur eux (Château : 0,3 m, le dessus des toits où l'on marche) ;
        // sans collision de plafond (Blockhaus, sauf le dernier étage : le sol de l'étage du dessus en tient lieu ; avant, la collision
        // de 1 m dépassait dans l'étage du dessus et formait un sol invisible, Note 19).
        public float ceilingSlab = 1f;
        // Hauteur des couloirs (Château, V0.7.12 : 8 m comme les salles les plus basses, pour que leurs toits se rejoignent).
        public float corridorCeil = WallHeight;
        public bool noCeilingColliders;
        public bool archDoorways;
        public readonly HashSet<(int, int, bool)> archEdges = new HashSet<(int, int, bool)>();
        public bool Void(int i, int j) => voidCell != null && InGrid(i, j) && voidCell[i, j];
        // Chance qu'un couloir ait un renfoncement en biseau (Échiquier : 15 % ; Château et Blockhaus : 30 %, V0.7.11).
        public float bevelChance = GameRules.BevelChance;
        // V0.7.14 (chapitre 11) : cellules de la structure (Château ou Blockhaus) posée dans la zone d'Échiquier, et leurs réglages
        // propres (les autres cellules gardent ceux de l'Échiquier) : hauteur des couloirs, biseaux, murs en briques noires et
        // blanches (Château), plafonds gris (béton), pas de collision de plafond (étages du Blockhaus, sauf le dernier).
        public bool[,] structure;
        public TerrainKind structureKind;
        public float structureCorridorCeil = WallHeight;
        public float structureBevelChance = 0.3f;
        public float structureCeilingSlab = -1f;   // Château : 0,3 m (le dessus des toits, où l'on marche)
        public float CeilingSlab(int i, int j) => structureCeilingSlab > 0f && InStructure(i, j) ? structureCeilingSlab : ceilingSlab;
        public bool brickWalls, greyCeilings, structureNoCeilingColliders;
        // V0.7.16 : cellules de la douve du Château : elles font partie de la structure, mais les murs qui la bordent côté Échiquier
        // (et au bord de la zone) restent en damier, sans briques.
        public bool[,] moatCell;
        public bool Moat(int i, int j) => moatCell != null && InGrid(i, j) && moatCell[i, j];
        bool BrickCell(int i, int j) => brickWalls && InStructure(i, j) && !Moat(i, j);
        // Poteau à l'angle (i, j) de la grille : en briques s'il touche une cellule du Château (hors douve).
        public bool BrickPost(int i, int j) => BrickCell(i - 1, j - 1) || BrickCell(i, j - 1) || BrickCell(i - 1, j) || BrickCell(i, j);
        public bool BrickWallOf(int i, int j) => BrickCell(i, j);
        public bool InStructure(int i, int j) => structure != null && InGrid(i, j) && structure[i, j];
        public TerrainKind TerrainAt(int i, int j) => InStructure(i, j) ? structureKind : TerrainKind.Echiquier;
        public float CorridorCeil(int i, int j) => InStructure(i, j) ? structureCorridorCeil : corridorCeil;
        public bool NoCeilingCollider(int i, int j) => noCeilingColliders || structureNoCeilingColliders && InStructure(i, j);
        // Blockhaus : les murs vers les cellules vides montent jusqu'en haut de l'étage ('voidCeil'), et certaines cellules vides
        // (au-dessus d'un appartement de double hauteur) n'ont aucun mur.
        public bool voidWallFull;
        // V0.8.9 (Blockhaus) : les poteaux débordent des pans de mur de ce gonflement (de chaque côté), plus fort aux étages bas.
        // Les pans s'engagent de 1 cm sous les poteaux (JointOverlap) et le poteau d'une salle à double hauteur monte dans l'étage
        // du dessus, où un autre poteau occupe le même coin : leurs faces, dans le même plan mais dans des objets différents
        // (éclairés chacun par ses lampes), scintillaient en bandes verticales quand la caméra bougeait. Le poteau le plus gonflé
        // l'emporte, sans que ses quelques millimètres de saillie se voient.
        public float postInflate;
        public bool[,] silentVoid;
        public bool Silent(int i, int j) => silentVoid != null && InGrid(i, j) && silentVoid[i, j];
        public readonly int[,] room;                 // -1 = couloir
        public readonly List<Room> rooms = new List<Room>();
        // V0.7.22 (8.11) : Jetons Noirs déjà posés dans la zone (leur numéro : zone x 10 000 + rang).
        public int jetonCount;
        // Hauteur du mur nord de chaque colonne (la zone suivante complète au-dessus si son plafond est plus haut).
        public float[] northHeights;
        public float[] southHeights;                 // mur nord de la zone précédente (null pour la Zone 1)

        public Maze(int zone, int n, Vector3 origin, bool hub, Vector2Int start)
        {
            this.zone = zone;
            N = n;
            this.origin = origin;
            this.hub = hub;
            this.start = start;
            eastWall = new bool[n, n];
            northWall = new bool[n, n];
            room = new int[n, n];
            fixedCell = new bool[n, n];
            // V0.7.14 : murs pleins et aucune salle tant que le labyrinthe n'est pas tiré (la structure est tirée avant l'Échiquier).
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    eastWall[i, j] = northWall[i, j] = true;
                    room[i, j] = -1;
                }
        }

        public bool InGrid(int i, int j) => i >= 0 && j >= 0 && i < N && j < N;
        public bool Reserved(int i, int j) => hub && i >= HubMin && i <= HubMax && j >= 0 && j < HubRows;
        public bool Fixed(int i, int j) => InGrid(i, j) && fixedCell[i, j];
        public Vector3 Center(int i, int j) => origin + new Vector3((i + 0.5f) * Cell, 0f, (j + 0.5f) * Cell);

        public bool CellAt(Vector3 p, out int i, out int j)
        {
            i = Mathf.FloorToInt((p.x - origin.x) / Cell);
            j = Mathf.FloorToInt((p.z - origin.z) / Cell);
            return InGrid(i, j);
        }

        public bool HasWallHole(int i, int j, int dir)
        {
            switch (dir)
            {
                case 0: return wallHoles.ContainsKey((i, j, false));
                case 1: return wallHoles.ContainsKey((i - 1, j, false));
                case 2: return wallHoles.ContainsKey((i, j, true));
                default: return wallHoles.ContainsKey((i, j - 1, true));
            }
        }

        public Room RoomAt(int i, int j) => InGrid(i, j) && room[i, j] >= 0 ? rooms[room[i, j]] : null;
        public float Floor(int i, int j) => RoomAt(i, j)?.floor ?? 0f;
        public bool IsPit(int i, int j) => RoomAt(i, j)?.style == RoomStyle.Pit;
        // Cellule sans sol d'un seul tenant (fosse, ou trémie d'une liaison souterraine).
        public bool NoPlainFloor(int i, int j) => IsPit(i, j) || shafts.ContainsKey(new Vector2Int(i, j)) || Void(i, j);

        // Hauteur du plafond ; hors de la grille, celle des couloirs.
        public float Ceil(int i, int j)
        {
            if (!InGrid(i, j)) return WallHeight;
            if (Void(i, j)) return voidCeil;
            return Reserved(i, j) ? WallHeight : RoomAt(i, j)?.ceil ?? CorridorCeil(i, j);
        }
    }

    // Paramètres de génération d'une zone (chapitre 9 du GDD).
    class ZoneStyle
    {
        public int maxRooms, minRoomSize, maxRoomSize;
        // Part des cellules occupées par des salles (0 : seulement 'maxRooms' salles, espacées d'une cellule de couloir).
        // Avec une part visée, les salles peuvent se toucher.
        public float roomCoverage;
        public float pitChance, minPitDepth, maxPitDepth;
        public float maxLayerDepth;     // profondeur d'une couche (plusieurs couches si la zone est assez profonde)
        public float bridgeChance;      // chance qu'une fosse soit enjambée par une passerelle ou une poutre
        public float maxHeight;         // plafond le plus haut, au-dessus du niveau du Hub
        public float[] floors;          // plancher des salles (au-dessus du niveau du Hub)
        public float[] ceilings;        // hauteur sous plafond des salles
        public float[] chaoticCeilings; // salles chaotiques (plateformes)
        public float[] pitCeilings;     // hauteur au-dessus du pourtour des salles à profondeurs
        public bool fixedRooms;         // V0.7.11 : salles de plain-pied seulement (Château, Blockhaus), plafonds pris dans 'ceilings'
        // V0.7.18 : salles de forme imposée posées avant les autres (Château : salles sur schéma). 'bigShapes' : formes candidates
        // dans l'ordre d'essai ([colonne, ligne] en cellules, la ligne 0 au nord) ; 'bigCount' d'entre elles sont posées, chacune
        // tournée au hasard (une forme qui ne trouve pas sa place est sautée) ; 'bigPlaced' : (salle, indice de la forme, quarts de tour).
        public List<bool[,]> bigShapes;
        public int[] bigGroups;   // groupe de chaque forme (une seule forme par groupe : un schéma à sa taille normale ou resserré)
        public int bigCount;
        // V0.7.22 (11.2) : salles de forme imposée de plain-pied, de cette hauteur (salles uniques de l'Échiquier).
        public bool bigPlain;
        public float bigCeil;
        public readonly List<(Room room, int shape, int turns)> bigPlaced = new List<(Room, int, int)>();
    }

    // V0.7.18 : forme (en cellules, [colonne, ligne], la ligne 0 au nord) tournée de 'turns' quarts de tour : (c, r) -> (H - 1 - r, c).
    internal static bool[,] TurnMask(bool[,] mask, int turns)
    {
        for (int k = 0; k < (turns & 3); k++)
        {
            int w = mask.GetLength(0), h = mask.GetLength(1);
            var t = new bool[h, w];
            for (int c = 0; c < w; c++)
                for (int r = 0; r < h; r++)
                    t[h - 1 - r, c] = mask[c, r];
            mask = t;
        }
        return mask;
    }

    internal static bool SameMask(bool[,] a, bool[,] b)
    {
        if (a.GetLength(0) != b.GetLength(0) || a.GetLength(1) != b.GetLength(1)) return false;
        for (int c = 0; c < a.GetLength(0); c++)
            for (int r = 0; r < a.GetLength(1); r++)
                if (a[c, r] != b[c, r]) return false;
        return true;
    }

    // V0.6 : chaque salle a sa propre profondeur et sa propre hauteur, tirées au hasard ; la profondeur maximale vaut
    // nZone x 4 et la hauteur maximale nZone x 10, sans excéder 35 m (par rapport au niveau du Hub). Environ 25 % de couloirs pour 75 % de salles.
    static ZoneStyle StyleFor(int zone)
    {
        float maxHeight = GameRules.MaxRoomHeight(zone), maxDepth = 4f * zone;
        float H(float k) => Mathf.Max(4f, Mathf.Round(4f + (maxHeight - 4f) * k));
        bool first = zone == 1;
        return new ZoneStyle
        {
            maxRooms = 400, minRoomSize = 2, maxRoomSize = first ? 4 : 5, roomCoverage = 0.75f,
            pitChance = first ? 0.2f : 0.3f, minPitDepth = 1.5f, maxPitDepth = maxDepth, maxLayerDepth = first ? 3f : 4f,
            bridgeChance = first ? 0f : 0.6f, maxHeight = maxHeight,
            floors = first ? new[] { 0f, 0f, 0.8f, 1.6f } : new[] { 0f, 0f, 0.8f, 1.6f, 2.4f },
            ceilings = new[] { H(0f), H(0.15f), H(0.3f), H(0.5f) },
            chaoticCeilings = new[] { H(0.5f), H(0.75f), H(1f) },
            pitCeilings = new[] { H(0.1f) + 1f, H(0.25f), H(0.4f) },
        };
    }

    // Arche : part de la largeur prise par l'ouverture, hauteur relative du haut de l'ouverture, épaisseur.
    const float ArchHoleWidth = 0.5f, ArchHoleTop = 0.82f, ArchDepth = 0.45f;

    static Vector3[] archVerticesCache;
    static int[] archTrianglesCache;

    // Modèle de l'arche sans sa barre basse : V0.7.13 (Note 19) autour des portes ; V0.7.14 (Note 03) aussi pour les arches entre salles
    // et couloirs, qui gardaient une légère marche au sol.
    // V0.7.22 (Note 07) : l'arche n'est plus le modèle Meshy (Resources/Art/Decor/Arche) : ses triangles très étirés (un quart du
    // maillage) et ses jonctions en T laissaient voir des traits clairs sur toutes les arches des portes. Elle est construite ici, sans
    // aucune jonction en T, avec la même forme : ouverture de la moitié de la largeur, droite jusqu'à 48,7 % de la hauteur puis en
    // demi-ellipse jusqu'à 82 % ; mur de ±0,35 d'épaisseur ; bandeau de ±0,5 autour de l'ouverture (repère du modèle : x de -0,5 à 0,5,
    // y de 0 à 1, z de -0,5 à 0,5).
    const float ArchSpring = 0.487f, ArchBand = 0.05f, ArchWallFace = 0.35f, ArchBandFace = 0.5f;
    const int ArchArcSteps = 24;

    static bool ArchMesh(out Vector3[] vertices, out int[] triangles)
    {
        if (archVerticesCache == null) BuildArchMesh(out archVerticesCache, out archTrianglesCache);
        vertices = archVerticesCache;
        triangles = archTrianglesCache;
        return true;
    }

    static void BuildArchMesh(out Vector3[] vertices, out int[] triangles)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        // Triangle tourné vers 'outward' (sommets propres à chaque triangle : WorldMesh les sépare de toute façon).
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { Vector3 x = b; b = c; c = x; }
            t.Add(v.Count); v.Add(a);
            t.Add(v.Count); v.Add(b);
            t.Add(v.Count); v.Add(c);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(a, b, c, outward);
            Tri(a, c, d, outward);
        }
        float half = ArchHoleWidth * 0.5f, rise = ArchHoleTop - ArchSpring;
        // Contour de l'ouverture élargi de 'o' : du pied gauche au pied droit, en passant par la demi-ellipse.
        List<Vector2> Contour(float o)
        {
            var pts = new List<Vector2> { new Vector2(-(half + o), 0f) };
            for (int k = 0; k <= ArchArcSteps; k++)
            {
                float a = Mathf.PI * (1f - k / (float)ArchArcSteps);
                pts.Add(new Vector2((half + o) * Mathf.Cos(a), ArchSpring + (rise + o) * Mathf.Sin(a)));
            }
            pts.Add(new Vector2(half + o, 0f));
            return pts;
        }
        var hole = Contour(0f);
        var band = Contour(ArchBand);
        Vector3 P(Vector2 p, float z) => new Vector3(p.x, p.y, z);
        // Normale (dans le plan de l'arche) qui s'éloigne de l'ouverture, au milieu du segment a-b.
        Vector3 Away(Vector2 a, Vector2 b)
        {
            Vector2 mid = (a + b) * 0.5f;
            if (mid.y <= ArchSpring + 1e-4f) return new Vector3(Mathf.Sign(mid.x), 0f, 0f);
            Vector2 d = new Vector2(mid.x / (half + ArchBand), (mid.y - ArchSpring) / (rise + ArchBand));
            return new Vector3(d.x, d.y, 0f).normalized;
        }
        float edge = band[1].x;   // -(half + bande)
        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 n = new Vector3(0f, 0f, side);
            float wall = ArchWallFace * side, face = ArchBandFace * side;
            // Mur : les deux piliers (coupés à la naissance de l'arc, comme le bandeau), puis une colonne par segment de l'arc.
            Quad(new Vector3(-0.5f, 0f, wall), new Vector3(edge, 0f, wall), new Vector3(edge, ArchSpring, wall), new Vector3(-0.5f, ArchSpring, wall), n);
            Quad(new Vector3(-0.5f, ArchSpring, wall), new Vector3(edge, ArchSpring, wall), new Vector3(edge, 1f, wall), new Vector3(-0.5f, 1f, wall), n);
            Quad(new Vector3(-edge, 0f, wall), new Vector3(0.5f, 0f, wall), new Vector3(0.5f, ArchSpring, wall), new Vector3(-edge, ArchSpring, wall), n);
            Quad(new Vector3(-edge, ArchSpring, wall), new Vector3(0.5f, ArchSpring, wall), new Vector3(0.5f, 1f, wall), new Vector3(-edge, 1f, wall), n);
            for (int k = 1; k < band.Count - 2; k++)
                Quad(P(band[k], wall), P(band[k + 1], wall), new Vector3(band[k + 1].x, 1f, wall), new Vector3(band[k].x, 1f, wall), n);
            // Bandeau : sa face, puis son flanc extérieur jusqu'au mur.
            for (int k = 0; k < hole.Count - 1; k++)
            {
                Quad(P(hole[k], face), P(hole[k + 1], face), P(band[k + 1], face), P(band[k], face), n);
                Quad(P(band[k], wall), P(band[k + 1], wall), P(band[k + 1], face), P(band[k], face), Away(band[k], band[k + 1]));
            }
        }
        // Intrados (dessous de l'arc et côtés de l'ouverture), sur toute l'épaisseur du bandeau.
        for (int k = 0; k < hole.Count - 1; k++)
            Quad(P(hole[k], -ArchBandFace), P(hole[k + 1], -ArchBandFace), P(hole[k + 1], ArchBandFace), P(hole[k], ArchBandFace), -Away(hole[k], hole[k + 1]));
        // Dessus et flancs du mur (découpés comme ses faces : aucune jonction en T sur les arêtes).
        var xs = new List<float> { -0.5f };
        for (int k = 1; k < band.Count - 1; k++) xs.Add(band[k].x);
        xs.Add(0.5f);
        for (int k = 0; k < xs.Count - 1; k++)
            Quad(new Vector3(xs[k], 1f, -ArchWallFace), new Vector3(xs[k + 1], 1f, -ArchWallFace), new Vector3(xs[k + 1], 1f, ArchWallFace), new Vector3(xs[k], 1f, ArchWallFace), Vector3.up);
        foreach (float sx in new[] { -0.5f, 0.5f })
        {
            Vector3 n = new Vector3(Mathf.Sign(sx), 0f, 0f);
            Quad(new Vector3(sx, 0f, -ArchWallFace), new Vector3(sx, ArchSpring, -ArchWallFace), new Vector3(sx, ArchSpring, ArchWallFace), new Vector3(sx, 0f, ArchWallFace), n);
            Quad(new Vector3(sx, ArchSpring, -ArchWallFace), new Vector3(sx, 1f, -ArchWallFace), new Vector3(sx, 1f, ArchWallFace), new Vector3(sx, ArchSpring, ArchWallFace), n);
        }
        vertices = v.ToArray();
        triangles = t.ToArray();
    }

    // V0.7.12 : arche (même modèle) autour d'une porte de 'holeWidth' x 'holeHeight' : son ouverture épouse celle de la porte, ses
    // piliers et son sommet débordent du mur de chaque côté ('depth' un peu plus épais que lui). Visuelle seulement (le mur collisionne).
    static void DoorArch(MeshBuilder mb, Vector3 floorCenter, Quaternion rot, float holeWidth, float holeHeight, float depth)
    {
        if (!ArchMesh(out _, out _)) return;
        mb.WorldMesh(archVerticesCache, archTrianglesCache,
            Matrix4x4.TRS(floorCenter, rot, new Vector3(holeWidth / ArchHoleWidth, holeHeight / ArchHoleTop, depth)), 0.5f);
    }

    // V0.7.11 (7.9, Parfum Odorant) : plus court chemin, de cellule en cellule (5 m), entre deux points d'une même zone, selon les
    // murs du terrain. Calculé chez chaque joueur (la navigation fine des entités n'existe que chez l'hôte). null si les deux points
    // ne sont pas dans la même zone ou si aucun chemin n'existe.
    public static List<Vector3> CellPath(ZoneRefs z, Vector3 a, Vector3 b)
    {
        Maze m = z?.maze;
        if (m == null || !m.CellAt(a, out int ai, out int aj) || !m.CellAt(b, out int bi, out int bj)) return null;
        var from = new Vector2Int(ai, aj);
        var goal = new Vector2Int(bi, bj);
        var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        bool found = from == goal;
        while (queue.Count > 0 && !found)
        {
            Vector2Int c = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                var n = new Vector2Int(c.x + DI[d], c.y + DJ[d]);
                if (!m.InGrid(n.x, n.y) || prev.ContainsKey(n)) continue;
                bool open = !HasWall(m, c.x, c.y, d) || m.HasWallHole(c.x, c.y, d) || m.Reserved(c.x, c.y) && m.Reserved(n.x, n.y);
                if (!open) continue;
                prev[n] = c;
                if (n == goal) { found = true; break; }
                queue.Enqueue(n);
            }
        }
        if (!found) return null;
        var path = new List<Vector3> { b };
        for (Vector2Int c = prev[goal]; c != from; c = prev[c]) path.Add(m.Center(c.x, c.y));
        path.Add(a);
        path.Reverse();
        return path;
    }

    // Profondeurs (chapitre 9.1) : grille fine de 0,5 m, pourtour praticable de 1,5 m le long des murs de la salle,
    // escaliers un peu plus raides que ceux des salles surélevées.
    const float Sub = 0.5f;
    const int SubPerCell = 10;
    const int DepthMargin = 3;
    const float DepthStepHeight = 0.25f;

    // Mur sur le côté 'dir' (0 = +X, 1 = -X, 2 = +Z, 3 = -Z) de la cellule.
    static bool HasWall(Maze m, int i, int j, int dir)
    {
        switch (dir)
        {
            case 0: return i == m.N - 1 || m.eastWall[i, j];
            case 1: return i == 0 || m.eastWall[i - 1, j];
            case 2: return j == m.N - 1 || m.northWall[i, j];
            default: return j == 0 || m.northWall[i, j - 1];
        }
    }

    static void SetWall(Maze m, int i, int j, int dir, bool value)
    {
        switch (dir)
        {
            case 0: if (i < m.N - 1) m.eastWall[i, j] = value; break;
            case 1: if (i > 0) m.eastWall[i - 1, j] = value; break;
            case 2: if (j < m.N - 1) m.northWall[i, j] = value; break;
            default: if (j > 0) m.northWall[i, j - 1] = value; break;
        }
    }

    static readonly int[] DI = { 1, -1, 0, 0 }, DJ = { 0, 0, 1, -1 };

    static T Pick<T>(System.Random rnd, params T[] values) => values[rnd.Next(values.Length)];

    // V0.7.14 : 'area' (si donnée) limite le tirage à une partie de la grille (la structure, ou l'Échiquier autour d'elle) : le reste
    // de la grille (murs, salles) n'est pas touché, et chaque salle tient tout entière dans 'area'.
    static void Generate(Maze m, System.Random rnd, ZoneStyle style, System.Func<int, int, bool> area = null)
    {
        int n = m.N;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (area != null && !area(i, j)) continue;
                m.eastWall[i, j] = m.northWall[i, j] = true;
                m.room[i, j] = -1;
            }

        // Labyrinthe parfait (exploration en profondeur) à partir de l'entrée de la zone ; la Neutral Room
        // n'en fait pas partie (elles s'y ouvrent ensuite). V0.7.11 : les cellules vides (Château, Blockhaus) non plus ; chaque
        // région de cellules qu'elles séparent a son propre labyrinthe (relié aux autres par les cours, les remparts...).
        bool Usable(int i, int j) => m.InGrid(i, j) && !m.Reserved(i, j) && !m.Fixed(i, j) && !m.Void(i, j) && (area == null || area(i, j));
        var visited = new bool[n, n];
        var stack = new Stack<Vector2Int>();
        var dirs = new List<int>(4);
        void Carve(Vector2Int seedCell)
        {
            stack.Push(seedCell);
            visited[seedCell.x, seedCell.y] = true;
            while (stack.Count > 0)
            {
                Vector2Int c = stack.Peek();
                dirs.Clear();
                for (int d = 0; d < 4; d++)
                {
                    int ni = c.x + DI[d], nj = c.y + DJ[d];
                    if (Usable(ni, nj) && !visited[ni, nj]) dirs.Add(d);
                }
                if (dirs.Count == 0) { stack.Pop(); continue; }
                int dir = dirs[rnd.Next(dirs.Count)];
                SetWall(m, c.x, c.y, dir, false);
                visited[c.x + DI[dir], c.y + DJ[dir]] = true;
                stack.Push(new Vector2Int(c.x + DI[dir], c.y + DJ[dir]));
            }
        }
        if (Usable(m.start.x, m.start.y)) Carve(m.start);
        if (m.voidCell != null || area != null)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (Usable(i, j) && !visited[i, j]) Carve(new Vector2Int(i, j));

        // Quelques boucles pour éviter un labyrinthe trop linéaire.
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (!Usable(i, j)) continue;
                if (i < n - 1 && Usable(i + 1, j) && rnd.NextDouble() < 0.12) m.eastWall[i, j] = false;
                if (j < n - 1 && Usable(i, j + 1) && rnd.NextDouble() < 0.12) m.northWall[i, j] = false;
            }

        // Salles : blocs de cellules ouverts, chacun avec sa hauteur de plancher et de plafond.
        bool coverage = style.roomCoverage > 0f;
        int free = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (Usable(i, j)) free++;
        int target = coverage ? RoundSteps(free * style.roomCoverage) : int.MaxValue, covered = 0;
        int attempts = coverage ? 12000 : 700;
        int bigNext = 0;
        // Place d'une salle de w x h cellules en (i0, j0) ; 'mask' : forme imposée (null : rectangle), la ligne 0 au nord.
        bool Fits(int i0, int j0, int w, int h, bool[,] mask)
        {
            for (int i = i0 - 1; i <= i0 + w; i++)
                for (int j = j0 - 1; j <= j0 + h; j++)
                {
                    var cell = new Vector2Int(i, j);
                    bool inside = i >= i0 && i < i0 + w && j >= j0 && j < j0 + h && (mask == null || mask[i - i0, h - 1 - (j - j0)]);
                    // Une cellule d'écart avec le Hub et les portes ; avec les autres salles aussi, sauf si elles peuvent se toucher.
                    if (m.InGrid(i, j) && (m.Reserved(i, j) || m.Fixed(i, j) || m.Void(i, j) && inside || cell == m.start || m.keepClear.Contains(cell)
                        || inside && area != null && !area(i, j) || (m.room[i, j] >= 0 && (inside || !coverage)))) return false;
                }
            return true;
        }
        // Une cellule de la forme, ou une de ses voisines (coins compris), appartient-elle à une salle de forme imposée déjà posée ?
        bool TouchesUnique(int i0, int j0, int w, int h, bool[,] mask)
        {
            for (int a = 0; a < w; a++)
                for (int b = 0; b < h; b++)
                {
                    if (!mask[a, h - 1 - b]) continue;
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            int ni = i0 + a + di, nj = j0 + b + dj;
                            if (!m.InGrid(ni, nj) || m.room[ni, nj] < 0) continue;
                            Room other = m.rooms[m.room[ni, nj]];
                            if (style.bigPlaced.Exists(p => p.room == other)) return true;
                        }
                }
            return false;
        }
        for (int attempt = 0; attempt < attempts && m.rooms.Count < style.maxRooms && covered < target; attempt++)
        {
            int w, h, i0, j0;
            // V0.7.18 : d'abord les salles de forme imposée, à une place tirée parmi toutes celles où elles tiennent (dans l'une de
            // leurs quatre orientations) ; une forme qui ne tient nulle part est sautée.
            bool big = style.bigShapes != null && bigNext < style.bigShapes.Count && style.bigPlaced.Count < style.bigCount;
            bool[,] mask = null;
            int turns = 0;
            if (big && style.bigGroups != null && style.bigPlaced.Exists(b => style.bigGroups[b.shape] == style.bigGroups[bigNext]))
            {
                attempt--;
                bigNext++;
                continue;
            }
            if (big)
            {
                attempt--;
                // Parmi les places possibles, celles où la salle s'appuie le plus sur ce qui l'entoure (bord de la zone, vide, autre
                // salle) : les salles se serrent et laissent la place aux suivantes.
                var places = new List<(int i, int j, int turns)>();
                int bestContact = -1;
                for (int k = 0; k < 4; k++)
                {
                    var turned = TurnMask(style.bigShapes[bigNext], k);
                    int tw = turned.GetLength(0), th = turned.GetLength(1);
                    for (int i = 0; i + tw <= n; i++)
                        for (int j = 0; j + th <= n; j++)
                        {
                            if (!Fits(i, j, tw, th, turned)) continue;
                            // V0.7.24 : deux salles uniques de l'Échiquier ne sont jamais adjacentes (ni par un côté, ni par un coin).
                            if (style.bigPlain && TouchesUnique(i, j, tw, th, turned)) continue;
                            int contact = 0;
                            for (int a = 0; a < tw; a++)
                                for (int b = 0; b < th; b++)
                                {
                                    if (!turned[a, th - 1 - b]) continue;
                                    for (int d = 0; d < 4; d++)
                                    {
                                        int ni = i + a + DI[d], nj = j + b + DJ[d], na = a + DI[d], nb = b + DJ[d];
                                        if (na >= 0 && na < tw && nb >= 0 && nb < th && turned[na, th - 1 - nb]) continue;
                                        if (!m.InGrid(ni, nj) || area != null && !area(ni, nj) || m.Void(ni, nj) || m.room[ni, nj] >= 0) contact++;
                                    }
                                }
                            if (contact > bestContact) { bestContact = contact; places.Clear(); }
                            if (contact == bestContact) places.Add((i, j, k));
                        }
                }
                if (places.Count == 0) { bigNext++; continue; }
                var pick = places[rnd.Next(places.Count)];
                turns = pick.turns;
                mask = TurnMask(style.bigShapes[bigNext], turns);
                w = mask.GetLength(0);
                h = mask.GetLength(1);
                i0 = pick.i;
                j0 = pick.j;
            }
            else
            {
                if (coverage)
                {
                    // Tailles variées ; une fois la place devenue rare, de petites salles bouchent les trous.
                    int min = attempt < attempts / 2 ? style.minRoomSize : 1;
                    w = rnd.Next(min, style.maxRoomSize + 1);
                    h = rnd.Next(min, style.maxRoomSize + 1);
                    if (w * h < 2) continue;
                }
                else if (style.maxRoomSize <= 4)
                {
                    if (rnd.NextDouble() < 0.15) { w = 4; h = 3; }
                    else { w = rnd.NextDouble() < 0.4 ? 3 : 2; h = 2; }
                }
                else
                {
                    w = rnd.Next(style.minRoomSize, style.maxRoomSize + 1);
                    h = rnd.Next(style.minRoomSize, Mathf.Min(w + 1, style.maxRoomSize) + 1);
                }
                if (rnd.NextDouble() < 0.5) { int t = w; w = h; h = t; }
                i0 = rnd.Next(0, n - w + 1);
                j0 = rnd.Next(0, n - h + 1);
                if (!Fits(i0, j0, w, h, null)) continue;
            }
            // Cellule de la salle (forme imposée : la ligne 0 du masque est au nord).
            bool InShape(int i, int j) => i >= i0 && i < i0 + w && j >= j0 && j < j0 + h && (mask == null || mask[i - i0, h - 1 - (j - j0)]);

            var room = new Room { rect = new RectInt(i0, j0, w, h) };
            // Salle à profondeurs : pourtour au niveau du Hub, fosses de formes variées et escaliers pour y descendre.
            if (big && style.bigPlain)
            {
                // V0.7.22 (11.2) : salle unique de l'Échiquier : de plain-pied, 8 m de haut, sans autre décor que ses pièces d'échecs.
                room.style = RoomStyle.Columns;
                room.floor = 0f;
                room.ceil = Mathf.Min(style.maxHeight, style.bigCeil);
            }
            else if (style.fixedRooms)
            {
                // V0.7.11 : Château et Blockhaus : salles de plain-pied, hauteurs de l'environnement.
                room.style = RoomStyle.Columns;
                room.floor = 0f;
                room.ceil = Pick(rnd, style.ceilings);
            }
            else if (w >= 2 && h >= 2 && rnd.NextDouble() < style.pitChance && GenerateDepths(room, style, rnd))
            {
                room.style = RoomStyle.Pit;
                room.floor = 0f;
                room.ceil = Pick(rnd, style.pitCeilings);
            }
            else if (m.zone >= 2 && w >= 3 && h >= 3 && rnd.NextDouble() < TemplateChance)
            {
                // Chapitre 10.3 (V0.6.3) : grande salle à plateformes, escaliers et passerelles.
                room.style = RoomStyle.Template;
                room.floor = 0f;
                room.ceil = Mathf.Min(style.maxHeight, Mathf.Max(TemplateMinCeil, Pick(rnd, style.ceilings)));
            }
            else
            {
                room.style = (RoomStyle)rnd.Next(4);
                // V0.8.9 (19, Note 08) : plus de salles chaotiques (plateformes) dans l'Échiquier : à la place, une salle à colonnes, à
                // sphères ou à blocs (décors existants).
                if (room.style == RoomStyle.Chaotic) room.style = Pick(rnd, RoomStyle.Columns, RoomStyle.Spheres, RoomStyle.Blocks);
                // Les salles chaotiques restent de plain-pied : leurs plateformes font le relief.
                room.floor = room.style == RoomStyle.Chaotic ? 0f : Pick(rnd, style.floors);
                room.ceil = Mathf.Min(style.maxHeight, room.floor + Pick(rnd, room.style == RoomStyle.Chaotic ? style.chaoticCeilings : style.ceilings));
                room.chess = rnd.NextDouble() < 0.2;
            }
            int index = m.rooms.Count;
            m.rooms.Add(room);
            if (big) { style.bigPlaced.Add((room, bigNext, turns)); bigNext++; }
            for (int i = i0; i < i0 + w; i++)
                for (int j = j0; j < j0 + h; j++)
                {
                    if (!InShape(i, j)) continue;
                    covered++;
                    m.room[i, j] = index;
                    room.cells.Add(new Vector2Int(i, j));
                    if (InShape(i + 1, j)) m.eastWall[i, j] = false;
                    if (InShape(i, j + 1)) m.northWall[i, j] = false;
                }
        }
    }

    // V0.8.5 (11.1) : le nombre de salles de plus de 25 m de haut est tenu dans les bornes de la zone (GameRules.TallRoomCount ; la salle
    // du Tableau, 26 m, compte). Au-delà, des salles hautes tirées au hasard sont abaissées à 25 m au plus ; en deçà, des salles de
    // l'Échiquier sont rehaussées, d'abord les salles chaotiques (dont les plateformes font le relief), puis les salles à plateformes,
    // puis les autres (jamais une salle à profondeurs, une salle unique ou une salle de structure ; les plus petites en dernier).
    // Seuls les plafonds changent : tout le reste (fosses, ponts, galeries, fenêtres) est construit ensuite d'après eux.
    // V0.8.6 (11.2) : seules comptent les salles de l'Échiquier hors structure ; le nombre visé est tiré avec les salles Haute Unique
    // (PlanHighRooms, qui en sont 40 %) : les autres salles de l'Échiquier complètent, la Salle du Tableau comprise.
    static void LimitTallRooms(Maze m, ZoneStyle style, System.Random rnd)
    {
        var (min, max) = GameRules.TallRoomCount(m.zone);
        if (min < 0 && m.tallTarget < 0) return;
        float tall = GameRules.TallRoomHeight;
        bool Echiquier(Room r) => !r.plain && r.unique < 0 && r.cells.Count > 0 && !m.InStructure(r.cells[0].x, r.cells[0].y);
        var high = new List<Room>();
        var low = new List<Room>();
        foreach (var r in m.rooms)
        {
            if (!Echiquier(r)) continue;
            if (r.ceil > tall) high.Add(r);
            else if (r.style != RoomStyle.Pit) low.Add(r);
        }
        int fixedTall = m.highRooms.Count;
        if (m.paintingRoom.width > 0 && GameRules.PaintingRoomHeight > tall) fixedTall++;
        int want = (m.tallTarget >= 0 ? m.tallTarget : Mathf.Clamp(high.Count + fixedTall, min, max)) - fixedTall;
        if (want < 0) want = 0;

        float Lowered(Room r)
        {
            float best = -1f;
            if (r.style == RoomStyle.Chaotic)
                foreach (float c in style.chaoticCeilings) if (c <= tall && c > best) best = c;
            return best > 0f ? best : RoundSteps(Rand(rnd, Mathf.Max(r.floor + 12f, 16f), tall));
        }
        float Raised(Room r)
        {
            if (r.style == RoomStyle.Chaotic)
            {
                var options = new List<float>();
                foreach (float c in style.chaoticCeilings) if (c > tall) options.Add(c);
                if (options.Count > 0) return options[rnd.Next(options.Count)];
            }
            return Mathf.Min(style.maxHeight, RoundSteps(Rand(rnd, tall + 1f, style.maxHeight)));
        }

        while (high.Count > want)
        {
            int k = rnd.Next(high.Count);
            high[k].ceil = Lowered(high[k]);
            high.RemoveAt(k);
        }
        if (high.Count < want && style.maxHeight > tall)
        {
            int Rank(Room r) => (r.style == RoomStyle.Chaotic ? 0 : r.style == RoomStyle.Template ? 1 : 2) * 2 + (r.cells.Count >= 4 ? 0 : 1);
            // Mélange, puis tri stable par rang : au hasard parmi les salles de même rang.
            for (int i = low.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = low[i]; low[i] = low[j]; low[j] = t; }
            var ordered = new List<Room>(low);
            ordered.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a) - Rank(b) : low.IndexOf(a) - low.IndexOf(b));
            for (int i = 0; i < ordered.Count && high.Count < want; i++)
            {
                ordered[i].ceil = Raised(ordered[i]);
                high.Add(ordered[i]);
            }
        }
    }

    // ---------- Profondeurs (chapitre 9.1) ----------

    // Creuse les profondeurs d'une salle : une fosse en rectangle, en L, deux fosses séparées par une passerelle, ou une
    // grande fosse à deux escaliers. Chaque fosse a au moins un escalier (les entités y descendent) ; si la zone est assez
    // profonde, une fosse peut en contenir une autre, plus bas, avec son propre escalier. Retourne false si rien n'a tenu.
    static bool GenerateDepths(Room room, ZoneStyle style, System.Random rnd)
    {
        int w = room.rect.width * SubPerCell, h = room.rect.height * SubPerCell;
        room.levels = new float[w, h];
        room.stairCell = new bool[w, h];
        var inner = new RectInt(DepthMargin, DepthMargin, w - 2 * DepthMargin, h - 2 * DepthMargin);

        var shapes = new List<(List<Vector2Int> cells, int stairs)>();
        switch (rnd.Next(4))
        {
            case 0:
                shapes.Add((CellsOf(RandomSubRect(inner, 0.55f, 1f, rnd), default), 1));
                break;
            case 1:
            {
                RectInt r = RandomSubRect(inner, 0.8f, 1f, rnd);
                int cw = RoundSteps(r.width * Rand(rnd, 0.35f, 0.55f)), chh = RoundSteps(r.height * Rand(rnd, 0.35f, 0.55f));
                var cut = new RectInt(rnd.Next(2) == 0 ? r.xMin : r.xMax - cw, rnd.Next(2) == 0 ? r.yMin : r.yMax - chh, cw, chh);
                shapes.Add((CellsOf(r, cut), 1));
                break;
            }
            case 2:
            {
                // Passerelle de 1,5 à 2,5 m entre les deux fosses, reliée au pourtour.
                bool alongX = inner.width >= inner.height;
                int length = alongX ? inner.width : inner.height, gap = 3 + rnd.Next(3);
                int first = (length - gap) / 2 + rnd.Next(-2, 3);
                int second = length - gap - first;
                if (first < 8 || second < 8) goto case 0;
                RectInt a = alongX ? new RectInt(inner.xMin, inner.yMin, first, inner.height) : new RectInt(inner.xMin, inner.yMin, inner.width, first);
                RectInt b = alongX ? new RectInt(inner.xMin + first + gap, inner.yMin, second, inner.height) : new RectInt(inner.xMin, inner.yMin + first + gap, inner.width, second);
                shapes.Add((CellsOf(RandomSubRect(a, 0.75f, 1f, rnd), default), 1));
                shapes.Add((CellsOf(RandomSubRect(b, 0.75f, 1f, rnd), default), 1));
                break;
            }
            default:
                shapes.Add((CellsOf(RandomSubRect(inner, 0.85f, 1f, rnd), default), 2));
                break;
        }

        bool any = false;
        room.bridgeCell = new bool[w, h];
        foreach (var (cells, stairs) in shapes)
        {
            if (cells.Count == 0 || !Dig(room, cells, 0f, style, rnd, stairs, 0)) continue;
            any = true;
            if (rnd.NextDouble() < style.bridgeChance) PlaceBridge(room, new HashSet<Vector2Int>(cells), rnd);
        }
        if (!any)
        {
            room.levels = null;
            room.stairCell = null;
            return false;
        }
        float lowest = 0f;
        foreach (var (_, level) in room.depths) lowest = Mathf.Min(lowest, level);
        room.pitDepth = -lowest;
        return true;
    }

    // Sous-rectangle au hasard de 'r' (chaque côté entre 'min' et 'max' fois celui de 'r').
    static RectInt RandomSubRect(RectInt r, float min, float max, System.Random rnd)
    {
        int w = Mathf.Clamp(RoundSteps(r.width * Rand(rnd, min, max)), 1, r.width);
        int h = Mathf.Clamp(RoundSteps(r.height * Rand(rnd, min, max)), 1, r.height);
        return new RectInt(r.xMin + rnd.Next(r.width - w + 1), r.yMin + rnd.Next(r.height - h + 1), w, h);
    }

    // Cases de 'r', moins celles de 'cut'.
    static List<Vector2Int> CellsOf(RectInt r, RectInt cut)
    {
        var cells = new List<Vector2Int>();
        for (int x = r.xMin; x < r.xMax; x++)
            for (int z = r.yMin; z < r.yMax; z++)
                if (!cut.Contains(new Vector2Int(x, z))) cells.Add(new Vector2Int(x, z));
        return cells;
    }

    // Creuse les cases 'cells' (toutes au niveau 'parent') d'une couche, avec 'stairs' escaliers ; moins profond si
    // l'escalier ne tient pas. Puis, s'il reste de la profondeur, une couche plus bas au milieu de celle-ci.
    static bool Dig(Room room, List<Vector2Int> cells, float parent, ZoneStyle style, System.Random rnd, int stairs, int layer)
    {
        float available = style.maxPitDepth + parent;
        if (available < style.minPitDepth - 0.01f) return false;
        float wanted = Rand(rnd, style.minPitDepth, Mathf.Min(style.maxLayerDepth, available));
        var region = new HashSet<Vector2Int>(cells);
        for (float depth = RoundSteps(wanted / DepthStepHeight) * DepthStepHeight; depth >= style.minPitDepth - 0.01f; depth -= 0.5f)
        {
            float level = parent - depth;
            foreach (var c in cells) room.levels[c.x, c.y] = level;
            int placed = 0;
            for (int s = 0; s < stairs; s++) if (PlaceStair(room, region, parent, level, rnd)) placed++;
            if (placed == 0)
            {
                foreach (var c in cells) room.levels[c.x, c.y] = parent;
                continue;
            }
            room.depths.Add((cells, level));
            if (layer < 2 && rnd.NextDouble() < 0.7) DigInside(room, region, level, style, rnd, layer + 1);
            return true;
        }
        return false;
    }

    // Couche plus profonde : un rectangle au milieu de 'region', à 1,5 m de ses bords et loin de ses escaliers.
    static void DigInside(Room room, HashSet<Vector2Int> region, float level, ZoneStyle style, System.Random rnd, int layer)
    {
        if (style.maxPitDepth + level < style.minPitDepth - 0.01f) return;
        var core = new HashSet<Vector2Int>();
        int xMin = int.MaxValue, xMax = int.MinValue, zMin = int.MaxValue, zMax = int.MinValue;
        foreach (var c in region)
        {
            bool ok = true;
            for (int dx = -DepthMargin; dx <= DepthMargin && ok; dx++)
                for (int dz = -DepthMargin; dz <= DepthMargin && ok; dz++)
                {
                    var q = new Vector2Int(c.x + dx, c.y + dz);
                    if (!region.Contains(q) || room.stairCell[q.x, q.y]) ok = false;
                }
            if (!ok) continue;
            core.Add(c);
            xMin = Mathf.Min(xMin, c.x); xMax = Mathf.Max(xMax, c.x);
            zMin = Mathf.Min(zMin, c.y); zMax = Mathf.Max(zMax, c.y);
        }
        if (core.Count < 36) return;
        var bounds = new RectInt(xMin, zMin, xMax - xMin + 1, zMax - zMin + 1);
        for (int attempt = 0; attempt < 30; attempt++)
        {
            RectInt r = RandomSubRect(bounds, 0.5f, 1f, rnd);
            if (r.width < 6 || r.height < 6) continue;
            var cells = CellsOf(r, default);
            if (cells.TrueForAll(core.Contains))
            {
                Dig(room, cells, level, style, rnd, 1, layer);
                return;
            }
        }
    }

    // Escalier dans 'region' (au niveau 'bottom'), collé à son bord : le haut donne sur le niveau 'top', un palier
    // de 1 m au pied.
    static bool PlaceStair(Room room, HashSet<Vector2Int> region, float top, float bottom, System.Random rnd)
    {
        int steps = RoundSteps((top - bottom) / DepthStepHeight);
        int length = CeilSteps(steps * StepDepth / Sub);
        int width = 3 + rnd.Next(2);
        int w = room.levels.GetLength(0), h = room.levels.GetLength(1);
        var list = new List<Vector2Int>(region);
        for (int attempt = 0; attempt < 400; attempt++)
        {
            int dir = rnd.Next(4);
            var fwd = new Vector2Int(DI[dir], DJ[dir]);
            var side = new Vector2Int(Mathf.Abs(DJ[dir]), Mathf.Abs(DI[dir]));
            Vector2Int start = list[rnd.Next(list.Count)];
            bool ok = true;
            for (int a = 0; a < length + 2 && ok; a++)
                for (int b = 0; b < width && ok; b++)
                {
                    var c = start + fwd * a + side * b;
                    if (!region.Contains(c) || room.stairCell[c.x, c.y]) ok = false;
                }
            for (int b = 0; b < width && ok; b++)
            {
                var c = start - fwd + side * b;
                if (c.x < 0 || c.y < 0 || c.x >= w || c.y >= h || region.Contains(c) || room.stairCell[c.x, c.y]
                    || Mathf.Abs(room.levels[c.x, c.y] - top) > 0.01f) ok = false;
            }
            if (!ok) continue;

            Vector2Int far = start + fwd * (length - 1) + side * (width - 1);
            var strip = new RectInt(Mathf.Min(start.x, far.x), Mathf.Min(start.y, far.y), Mathf.Abs(far.x - start.x) + 1, Mathf.Abs(far.y - start.y) + 1);
            for (int x = strip.xMin; x < strip.xMax; x++)
                for (int z = strip.yMin; z < strip.yMax; z++)
                    room.stairCell[x, z] = true;
            for (int b = 0; b < width; b++) room.openEdges.Add(EdgeKey(start + side * b, start - fwd + side * b));
            room.stairs.Add(new Stair { strip = strip, dir = dir, steps = steps, top = top, bottom = bottom });
            return true;
        }
        return false;
    }

    // Passerelle (1 à 1,5 m de large) ou poutre (35 cm) d'un bord à l'autre d'une fosse, au niveau du Hub, sur une ligne
    // droite qui ne croise aucun escalier et qui s'appuie de chaque côté sur le pourtour.
    static void PlaceBridge(Room room, HashSet<Vector2Int> region, System.Random rnd)
    {
        int w = room.levels.GetLength(0), h = room.levels.GetLength(1);
        bool beam = rnd.NextDouble() < 0.4;
        int width = beam ? 1 : 2 + rnd.Next(2);
        bool Rim(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < w && c.y < h && !region.Contains(c) && !room.stairCell[c.x, c.y]
            && Mathf.Abs(room.levels[c.x, c.y]) < 0.01f;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            bool alongX = rnd.Next(2) == 0;
            var fwd = alongX ? Vector2Int.right : Vector2Int.up;
            var side = alongX ? Vector2Int.up : Vector2Int.right;
            Vector2Int start = new List<Vector2Int>(region)[rnd.Next(region.Count)];
            // Recule jusqu'au bord de la fosse, puis avance jusqu'à l'autre bord.
            while (region.Contains(start - fwd)) start -= fwd;
            int length = 0;
            while (region.Contains(start + fwd * length)) length++;
            if (length < 8) continue;
            bool ok = true;
            for (int b = 0; b < width && ok; b++)
            {
                if (!Rim(start - fwd + side * b) || !Rim(start + fwd * length + side * b)) ok = false;
                for (int a = 0; a < length && ok; a++)
                {
                    var c = start + fwd * a + side * b;
                    if (!region.Contains(c) || room.stairCell[c.x, c.y]) ok = false;
                }
            }
            if (!ok) continue;
            var far = start + fwd * (length - 1) + side * (width - 1);
            var cells = new RectInt(start.x, start.y, far.x - start.x + 1, far.y - start.y + 1);
            for (int x = cells.xMin; x < cells.xMax; x++)
                for (int z = cells.yMin; z < cells.yMax; z++)
                    room.bridgeCell[x, z] = true;
            room.bridges.Add((cells, beam));
            return;
        }
    }

    static (Vector2Int, Vector2Int) EdgeKey(Vector2Int a, Vector2Int b) =>
        a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);

    // Grille de la zone, avant le tirage du labyrinthe : cellule d'arrivée (devant la porte du Hub) et salle du fond (la Neutral
    // Room, au nord, dans la colonne du Hub : sa porte ouvre sur l'entrée sud du Hub suivant).
    static Maze CreateMaze(int seed, int zone)
    {
        int n = ZoneCells;
        var start = new Vector2Int(HubCol, HubRows);
        var m = new Maze(zone, n, ZoneOrigin(zone), true, start);
        m.keepClear.Add(start);
        m.doorCol = HubCol;
        RectInt end = m.neutralRoom = new RectInt(m.doorCol - 1, n - 3, 3, 3);
        for (int i = end.xMin; i < end.xMax; i++)
            for (int j = end.yMin; j < end.yMax; j++)
            {
                m.fixedCell[i, j] = true;
                m.keepClear.Add(new Vector2Int(i, j));
            }
        return m;
    }

    // Après le labyrinthe : salle du fond de plain-pied, fermée sauf ses ouvertures vers le labyrinthe (au sud et sur ses
    // deux côtés, schémas du chapitre 9). Sa porte est dans le mur nord.
    static void StampFixedRooms(Maze m)
    {
        RectInt end = m.neutralRoom;
        AddFixedRoom(m, end, 6f);
        SetWall(m, m.doorCol, end.yMin, 3, false);
        SetWall(m, end.xMin, end.yMin + 1, 1, false);
        SetWall(m, end.xMax - 1, end.yMin + 1, 0, false);
        StampPaintingRoom(m);
        StampHighRooms(m);
    }

    static void AddFixedRoom(Maze m, RectInt rect, float ceil)
    {
        var room = new Room { rect = rect, style = RoomStyle.Columns, floor = 0f, ceil = ceil, plain = true };
        int index = m.rooms.Count;
        m.rooms.Add(room);
        for (int i = rect.xMin; i < rect.xMax; i++)
            for (int j = rect.yMin; j < rect.yMax; j++)
            {
                m.room[i, j] = index;
                room.cells.Add(new Vector2Int(i, j));
                if (i < rect.xMax - 1) m.eastWall[i, j] = false;
                if (j < rect.yMax - 1) m.northWall[i, j] = false;
            }
    }

    class Chunk
    {
        public MeshBuilder floor = new MeshBuilder(), ceiling = new MeshBuilder();
        public MeshBuilder checker = new MeshBuilder();
        public MeshBuilder grey = new MeshBuilder();   // V0.7.14 : plafonds gris (béton) des structures
    }

    // Génère et construit la zone 'zone' (1, 2, 3...). 'previous' : la zone précédente, déjà construite (sauf pour la
    // Zone 1), dont le mur nord sert de mur sud à celle-ci.
    public static ZoneRefs BuildZone(Transform parent, int seed, int zone, ZoneRefs previous)
    {
        ZoneBuild build = StartZoneBuild(parent, seed, zone, previous);
        while (build.Steps.MoveNext()) { }
        return build.Refs;
    }

    // 'hostChoices' : les choix de l'hôte pour cette zone (null : les siens, notés).
    public static ZoneBuild StartZoneBuild(Transform parent, int seed, int zone, ZoneRefs previous, string hostChoices = null)
    {
        var build = new ZoneBuild { Decisions = hostChoices != null ? new Decisions(hostChoices) : new Decisions() };
        build.Steps = WithDecisions(build, BuildZoneSteps(build, parent, seed, zone, previous));
        return build;
    }

    // Tout le tirage est fait d'après la graine, dans un ordre fixe : le découpage en étapes ne change rien au résultat.
    static IEnumerator BuildZoneSteps(ZoneBuild build, Transform parent, int seed, int zone, ZoneRefs previous)
    {
        // V0.7.14 (chapitre 11) : chaque zone est un Échiquier ; certaines contiennent une structure (Château ou Blockhaus), tirée
        // d'abord, sur les parcelles de son gabarit ; l'Échiquier occupe le reste de la zone.
        TerrainKind kind = Terrains.StructureOf(seed, zone);
        zoneEyes = new List<(Transform, Vector3, Vector3, float)>();
        var rnd = new System.Random(seed * 31 + zone * 7919);
        Maze m = CreateMaze(seed, zone);
        if (previous != null) m.southHeights = previous.maze.northHeights;
        PlanPaintingRoom(m, seed, zone, kind);
        ChateauPlan castle = kind == TerrainKind.Chateau ? PlanChateau(m, seed, zone) : null;
        BlockhausPlan block = kind == TerrainKind.Blockhaus ? PlanBlockhaus(m, seed, zone) : null;
        PlanHighRooms(m, seed, zone);
        ZoneStyle style = StyleFor(zone);
        var uniqueRnd = new System.Random(seed * 37 + zone * 1009);
        PlanUniqueRooms(style, kind, zone, uniqueRnd);
        Generate(m, rnd, style, kind == TerrainKind.Echiquier ? null : (System.Func<int, int, bool>)((i, j) => !m.InStructure(i, j)));
        AssignUniqueRooms(style, uniqueRnd);
        LimitTallRooms(m, style, new System.Random(seed * 103 + zone * 563));
        yield return null;
        StampFixedRooms(m);
        if (castle != null) FinishChateauPlan(m, castle);
        if (block != null) FinishBlockhausPlan(m, block);
        ChooseStatueRoom(m, new System.Random(seed * 83 + zone * 457));
        ChooseLinks(m, new System.Random(seed * 89 + zone * 281));
        yield return null;

        var refs = new ZoneRefs { index = zone, maze = m, root = new GameObject("Zone " + zone), structureKind = kind };
        build.Refs = refs;
        Transform root = refs.root.transform;
        root.SetParent(parent, false);
        var colliders = new GameObject("Colliders");
        colliders.transform.SetParent(root, false);
        refs.structure = colliders.transform;
        refs.entrance = m.Center(m.start.x, m.start.y);

        var geometry = BuildGeometry(m, root, colliders, new System.Random(seed * 97 + zone * 173));
        while (geometry.MoveNext()) yield return null;
        var glyphRnd = new System.Random(seed * 59 + zone * 613);
        BuildNeutralRoom(m, root, refs, glyphRnd);
        ListRoomNeons(m);
        chalkColumns.Clear();
        BuildPaintingRoom(m, root, refs);
        BuildHighRooms(m, root, refs);
        yield return null;
        var templates = BuildTemplates(m, root, colliders.transform, refs.neutralGlyphs, refs, new System.Random(seed * 71 + zone * 733));
        while (templates.MoveNext()) yield return null;
        // Après les glyphes : biseaux des couloirs, rambardes des plateformes et fenêtres (V0.6.8).
        BuildBevels(m, root, refs, new System.Random(seed * 53 + zone * 929));
        BuildRails(m, root, new System.Random(seed * 61 + zone * 557));
        BuildWindows(m, root, new System.Random(seed * 47 + zone * 691));
        yield return null;
        // Traits de craie dans les angles de l'Échiquier (WorldBuilder.Chalk) : cherchés ici, avant la structure et le décor.
        var chalk = new ChalkWork();
        if (GameRules.ChalkLines)
        {
            var find = FindChalkLines(m, root, previous, chalk);
            build.Decisions.section = ChalkLog;
            while (find.MoveNext()) yield return null;
            build.Decisions.section = MainLog;
        }

        // V0.7.14 : la structure (après l'Échiquier, dont elle complète les murs).
        float structureTop = 0f, structureBottom = 0f;
        if (castle != null)
        {
            var steps = BuildChateauSteps(m, castle, refs, root, colliders.transform, zone);
            while (steps.MoveNext()) yield return null;
            structureTop = TowerHeight * KeepGrowth + 2f;
            structureBottom = -RavineReach;
        }
        if (block != null)
        {
            var steps = BuildBlockhausSteps(m, block, refs, root, colliders.transform, seed, zone);
            while (steps.MoveNext()) yield return null;
            structureTop = BlockhausTop + 2f;
            structureBottom = -RavineReach;
        }

        // Les collisions doivent être à jour pour poser le décor sur les sols (dalles, escaliers, fosses, plateformes).
        Physics.SyncTransforms();
        floorEyes = new List<Vector3>();
        statueLog = refs.statues;
        var decor = Decorate(m, root, colliders.transform, rnd, refs.itemSpots);
        while (decor.MoveNext()) yield return null;
        build.Finishing = true;
        statueLog = null;
        if (castle != null)
        {
            FurnishCastle(m, root, castle, refs);
            // V0.7.21 : les monticules des cimetières sont posés au pied des croix et des pierres tombales (DressCastle).
            var halls = new HashSet<Vector2Int>(castle.halls);
            halls.ExceptWith(castle.yards);
            CourtyardSpots(m, refs, halls, castle.rnd);
        }
        MarkIntangibleSpheres(root);
        RegisterGhostSpheres(root);
        // V0.7.20 : éclairage lissé : les grandes pièces de la structure redécoupées en blocs de 10 m (WorldBuilder.Lighting).
        if (castle != null || block != null)
        {
            yield return null;
            var large = SplitLargeMeshes(root, block != null ? StoreyHeight : 0f, block != null ? StoreyLevels[0] : 0f);
            while (large.MoveNext()) yield return null;
        }
        // V0.7.23 (Note 08) : les lampes d'un étage du Blockhaus n'éclairent que cet étage (WorldBuilder.Lighting).
        if (block != null) SeparateStoreyLights(root, m, block);
        // V0.7.27 (passe éclairage) : les pans des Châteaux et des Blockhaus (de cette zone et des voisines) encore touchés par trop de
        // lampes sont recoupés (WorldBuilder.Lighting) ; dans le Blockhaus, les nouveaux morceaux retrouvent ensuite le calque de leur
        // étage (le centre d'un grand pan pouvait tomber dans une cage d'escalier ou un appartement de double hauteur : tout le pan
        // restait éclairé par les lampes des trois étages).
        var crowded = SplitCrowdedMeshes(root, seed);
        while (crowded.MoveNext()) yield return null;
        if (block != null) SeparateStoreyLights(root, m, block);
        yield return null;
        // V0.7.22 : aucun mur, sol ou plafond n'est touché par plus de lampes que le rendu n'en calcule au pixel (WorldBuilder.Lighting).
        // Chez un joueur : les mêmes lampes que chez l'hôte, sans refaire le tri.
        build.Decisions.section = LampLog;
        bool sameLamps = CopyLamps(root);
        var thin = sameLamps ? null : ThinLights(root);
        while (thin != null && thin.MoveNext()) yield return null;
        // V0.8.10 (performances) : 15 % de lampes du décor en moins (WorldBuilder.Lighting).
        var share = sameLamps ? null : ThinLightShare(root);
        while (share != null && share.MoveNext()) yield return null;
        if (!sameLamps) NoteLamps(root);
        build.Decisions.section = MainLog;
        yield return null;
        // V0.7.19 (Note 12) : aucun monticule dans un ravin ni sur un pont, même en partie.
        refs.itemSpots.RemoveAll(p => OverRavineOrBridge(refs, p, MoundWidth * 0.5f + 0.3f));
        var supers = FindSuperMoundSpots(m, refs, new System.Random(seed * 67 + zone * 389));
        while (supers.MoveNext()) yield return null;
        refs.lowestFloor = Mathf.Min(-14f, structureBottom);
        refs.nav = new MazeNav();
        refs.nav.AddZone(m.origin, m.N, Cell, (i, j) => !m.Reserved(i, j), (i, j) => m.InStructure(i, j) ? Mathf.Max(structureTop, m.Ceil(i, j)) : m.Ceil(i, j), refs.lowestFloor);
        refs.nav.Prepare(colliders.transform, refs.door != null ? refs.door.Blocker : null);
        AddReflectionProbes(m, root);
        // 17.3 : le cadavre de Tête de Cloche et la Carte Magnétique 1. V0.8.8 (19, Note 03) : dans une salle fermée du premier
        // Blockhaus (posé avec lui) ; à défaut seulement, à l'endroit le plus haut de cette zone atteignable par un joueur.
        if (zone == Terrains.SecretCorpseZone(seed) && !refs.secretCorpsePlaced) PlaceSecretCorpse(m, root);
        // V0.7.14 : au nord, l'enceinte du Château monte jusqu'à son plafond ; le ravin du Blockhaus jusqu'au sien.
        for (int i = 0; i < m.N; i++)
        {
            if (!m.InStructure(i, m.N - 1)) continue;
            if (castle != null) m.northHeights[i] = Mathf.Max(m.northHeights[i], ChateauHeight);
            if (block != null) m.northHeights[i] = Mathf.Max(m.northHeights[i], block.ravine.Contains(new Vector2Int(i, m.N - 1)) ? RavineReach : BlockhausTop);
        }
        // V0.8.6 (performances, point 1) : petit décor immobile fusionné par blocs de 10 m (pas le Hub 0, ni les monticules).
        var merged = MergeStaticDecor(root, refs.hubZero != null ? refs.hubZero.root : null);
        while (merged.MoveNext()) yield return null;
        // V0.8.8 (performances, point 5) : petit décor plus dessiné au-delà de 50 m de la caméra.
        WorldStreamer.RegisterFarDecor(root, refs.hubZero != null ? refs.hubZero.root : null);
        // Traits de craie autour des cubes gris et des colonnes (WorldBuilder.ChalkDecor).
        // (Au pied d'un cube penché, le nombre de points à vérifier dépend du dernier chiffre : l'hôte donne les traits eux-mêmes.)
        build.Decisions.section = DecorChalkLog;
        if (!CopyChalk(chalk.segments))
        {
            int lattice = chalk.segments.Count;
            var around = FindDecorChalk(m, chalk);
            while (around.MoveNext()) yield return null;
            NoteChalk(chalk.segments, lattice);
        }
        chalkColumns.Clear();
        build.Decisions.section = TileLog;
        // V0.9.2 (3.7, effet 2) : traits des carreaux du damier, visibles sous 50 de sérénité (WorldBuilder.ChalkTiles).
        var tiles = AddTileScribbles(m, refs, chalk.segments);
        while (tiles.MoveNext()) yield return null;
        var drawn = BuildChalkLines(m, root, previous, chalk.segments);
        while (drawn.MoveNext()) yield return null;
        build.Decisions.section = EyeLog;
        ReleaseZoneEyes();
    }

    static IEnumerator BuildGeometry(Maze m, Transform root, GameObject colliders, System.Random archRnd)
    {
        int n = m.N;
        int chunks = (n + ChunkSize - 1) / ChunkSize;
        var chunkData = new Chunk[chunks, chunks];
        for (int x = 0; x < chunks; x++)
            for (int y = 0; y < chunks; y++)
                chunkData[x, y] = new Chunk();
        Chunk ChunkOf(int i, int j) => chunkData[Mathf.Clamp(i, 0, n - 1) / ChunkSize, Mathf.Clamp(j, 0, n - 1) / ChunkSize];
        // Murs découpés plus finement que les sols : chaque morceau reçoit assez peu de lampes pour qu'elles soient toutes
        // calculées précisément, sans rupture de lumière d'un morceau à l'autre.
        int wallChunks = (n + WallChunkSize - 1) / WallChunkSize;
        var wallData = new MeshBuilder[wallChunks, wallChunks];
        // V0.7.14 (11.3) : murs en briques noires et blanches dans le Château.
        var brickData = new MeshBuilder[wallChunks, wallChunks];
        MeshBuilder WallsOf(int i, int j)
        {
            int ci = Mathf.Clamp(i, 0, n - 1), cj = Mathf.Clamp(j, 0, n - 1);
            var data = m.BrickWallOf(ci, cj) ? brickData : wallData;
            return data[ci / WallChunkSize, cj / WallChunkSize] ??= new MeshBuilder();
        }
        // V0.7.16 : poteau d'angle en briques seulement s'il touche le Château (avant : d'après la seule cellule au nord-est de l'angle,
        // d'où des poteaux en briques dans les murs en damier de l'Échiquier le long de la douve).
        MeshBuilder PostWalls(int px, int py)
        {
            int ci = Mathf.Clamp(px, 0, n - 1), cj = Mathf.Clamp(py, 0, n - 1);
            var data = m.BrickPost(px, py) ? brickData : wallData;
            return data[ci / WallChunkSize, cj / WallChunkSize] ??= new MeshBuilder();
        }
        // V0.9.2 : chaque face d'un poteau va dans le même objet que le mur qu'elle prolonge (avant : tout le poteau dans le bloc de la
        // cellule au nord-est de l'angle). Une face touche deux murs (un de chaque côté) : chacune de ses moitiés va avec le sien.
        // Sinon, à la limite de deux blocs, la face du poteau, éclairée comme un autre objet et engagée de 1 cm dans le mur
        // (JointOverlap), dessinait une bande verticale bordée de deux traits clairs sur le mur. Matière : celle du poteau (BrickPost).
        Vector2Int EdgeCell(int ai, int aj, int bi, int bj)
        {
            bool aIn = m.InGrid(ai, aj), bIn = m.InGrid(bi, bj);
            if (!aIn || !bIn) return aIn ? new Vector2Int(ai, aj) : new Vector2Int(bi, bj);
            return !(m.Void(ai, aj) && !m.Void(bi, bj)) ? new Vector2Int(ai, aj) : new Vector2Int(bi, bj);
        }
        void PostBox(int px, int py, Vector3 center, Vector3 size, int faces)
        {
            var data = m.BrickPost(px, py) ? brickData : wallData;
            MeshBuilder Part(Vector2Int cell)
            {
                int ci = Mathf.Clamp(cell.x, 0, n - 1), cj = Mathf.Clamp(cell.y, 0, n - 1);
                return data[ci / WallChunkSize, cj / WallChunkSize] ??= new MeshBuilder();
            }
            const int sidesX = 0b0000_0011, sidesZ = 0b0011_0000;
            int ry0 = Mathf.Clamp(py - 1, 0, n - 1), ry1 = Mathf.Clamp(py, 0, n - 1), cx0 = Mathf.Clamp(px - 1, 0, n - 1), cx1 = Mathf.Clamp(px, 0, n - 1);
            if ((faces & sidesX) != 0)
            {
                // Faces est et ouest : moitié sud avec le mur de l'arête verticale au sud du poteau, moitié nord avec celui du nord.
                var half = new Vector3(size.x, size.y, size.z * 0.5f);
                Part(EdgeCell(px - 1, ry0, px, ry0)).Box(center + Vector3.back * (size.z * 0.25f), half, 0.5f, faces & sidesX);
                Part(EdgeCell(px - 1, ry1, px, ry1)).Box(center + Vector3.forward * (size.z * 0.25f), half, 0.5f, faces & sidesX);
            }
            if ((faces & sidesZ) != 0)
            {
                // Faces nord et sud : moitié ouest avec le mur de l'arête horizontale à l'ouest, moitié est avec celui de l'est.
                var half = new Vector3(size.x * 0.5f, size.y, size.z);
                Part(EdgeCell(cx0, py - 1, cx0, py)).Box(center + Vector3.left * (size.x * 0.25f), half, 0.5f, faces & sidesZ);
                Part(EdgeCell(cx1, py - 1, cx1, py)).Box(center + Vector3.right * (size.x * 0.25f), half, 0.5f, faces & sidesZ);
            }
            if ((faces & ~(sidesX | sidesZ)) != 0) PostWalls(px, py).Box(center, size, 0.5f, faces & ~(sidesX | sidesZ));
        }
        // Mur entre deux cellules : celui de la cellule pleine (une cellule vide n'a pas de murs à elle).
        MeshBuilder EdgeWalls(int ai, int aj, int bi, int bj) =>
            m.InGrid(ai, aj) && !(m.Void(ai, aj) && m.InGrid(bi, bj) && !m.Void(bi, bj)) ? WallsOf(ai, aj) : WallsOf(bi, bj);
        // V0.7.14 : à côté d'une cellule vide, le mur monte jusqu'en haut de l'étage seulement du côté de la structure (Blockhaus).
        float VoidWallHeight(int oi, int oj) => m.voidWallFull && (m.structure == null || m.InStructure(oi, oj)) ? m.voidCeil : m.Ceil(oi, oj);

        void AddCollider(Vector3 center, Vector3 size)
        {
            var bc = colliders.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        float x0 = m.origin.x, z0 = m.origin.z;

        // Sols et plafonds (les fosses ont leur propre sol).
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (j == 0) yield return null;
                if (m.Reserved(i, j) || m.Void(i, j)) continue;
                Vector3 c = m.Center(i, j);
                float e = Cell * 0.5f;
                Chunk ch = ChunkOf(i, j);
                if (!m.NoPlainFloor(i, j))
                    ch.floor.WorldQuad(c + new Vector3(-e, 0, -e), c + new Vector3(e, 0, -e), c + new Vector3(e, 0, e), c + new Vector3(-e, 0, e), Vector3.up, 0.5f);
                Vector3 top = c + Vector3.up * (m.Ceil(i, j) - CeilingDrop);
                (m.greyCeilings && m.InStructure(i, j) ? ch.grey : ch.ceiling).WorldQuad(top + new Vector3(-e, 0, -e), top + new Vector3(e, 0, -e), top + new Vector3(e, 0, e), top + new Vector3(-e, 0, e), Vector3.down, 0.25f);
            }
        // Sol : une collision par suite de cellules sans fosse sur chaque rangée.
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n;)
            {
                if (m.NoPlainFloor(i, j)) { i++; continue; }
                int start = i;
                while (i < n && !m.NoPlainFloor(i, j)) i++;
                float a = x0 + start * Cell, b = x0 + i * Cell;
                AddCollider(new Vector3((a + b) * 0.5f, -0.5f, m.Center(0, j).z), new Vector3(b - a, 1f, Cell));
            }
        // Cellules à trémie : quatre bandes de sol autour de l'ouverture.
        foreach (var kv in m.shafts)
        {
            Vector3 c = m.Center(kv.Key.x, kv.Key.y);
            Rect hole = ShaftRect(m, kv.Key, kv.Value);
            float e = Cell * 0.5f;
            var strips = new[]
            {
                Rect.MinMaxRect(c.x - e, c.z - e, c.x + e, hole.yMin), Rect.MinMaxRect(c.x - e, hole.yMax, c.x + e, c.z + e),
                Rect.MinMaxRect(c.x - e, hole.yMin, hole.xMin, hole.yMax), Rect.MinMaxRect(hole.xMax, hole.yMin, c.x + e, hole.yMax),
            };
            foreach (Rect r in strips)
            {
                ChunkOf(kv.Key.x, kv.Key.y).floor.WorldQuad(new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax), new Vector3(r.xMin, 0f, r.yMax), Vector3.up, 0.5f);
                AddCollider(new Vector3(r.center.x, -0.5f, r.center.y), new Vector3(r.width, 1f, r.height));
            }
        }
        yield return null;
        // Plafonds : une collision par suite de cellules de même hauteur sur chaque rangée (rien au-dessus du Hub).
        for (int j = 0; j < n && !m.noCeilingColliders; j++)
            for (int i = 0; i < n;)
            {
                if (m.Reserved(i, j) || m.Void(i, j) || m.NoCeilingCollider(i, j)) { i++; continue; }
                float ceil = m.Ceil(i, j), slab = m.CeilingSlab(i, j);
                int start = i;
                while (i < n && !m.Reserved(i, j) && !m.Void(i, j) && !m.NoCeilingCollider(i, j) && Mathf.Approximately(m.Ceil(i, j), ceil)
                    && Mathf.Approximately(m.CeilingSlab(i, j), slab)) i++;
                float a = x0 + start * Cell, b = x0 + i * Cell;
                AddCollider(new Vector3((a + b) * 0.5f, ceil + slab * 0.5f, m.Center(0, j).z), new Vector3(b - a, slab, Cell));
            }

        // Ouverture dans un mur (porte) : deux piliers et un linteau.
        void Doorway(MeshBuilder mb, Vector3 edge, bool alongX, float h, float width, float height, float tex, bool arch = false)
        {
            if (arch) DoorArch(mb, edge, alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f), width, height, Wall + 0.2f);
            float side = (Cell - Wall - width) * 0.5f;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 Size(float length, float hh) => alongX ? new Vector3(length, hh, Wall) : new Vector3(Wall, hh, length);
            foreach (float s in new[] { -1f, 1f })
            {
                var center = edge + axis * (s * (width * 0.5f + side * 0.5f)) + Vector3.up * (h * 0.5f);
                // Le pan s'engage sous le poteau (voir JointOverlap).
                mb.Box(center + axis * (s * JointOverlap * 0.5f), Size(side + JointOverlap, h), tex, 0b0011_0011);
                AddCollider(center, Size(side, h));
            }
            var header = edge + Vector3.up * ((height + h) * 0.5f);
            mb.Box(header, Size(width, h - height), tex, alongX ? 0b0011_1000 : 0b0000_1011);
            AddCollider(header, Size(width, h - height));
        }

        // Dessous d'un linteau, posé à la hauteur du plafond bas : seule la moitié côté plafond haut est dessinée. L'autre moitié se
        // superposerait au plafond bas, qui s'étend jusqu'au milieu du mur, et scintillerait avec lui.
        void LintelUnderside(MeshBuilder mb, Vector3 center, bool alongX, float length, float highSide, float tex)
        {
            Vector3 across = alongX ? Vector3.forward : Vector3.right;
            Vector3 size = alongX ? new Vector3(length, 0f, Wall * 0.5f) : new Vector3(Wall * 0.5f, 0f, length);
            mb.Box(center + across * (highSide * Wall * 0.25f), size, tex, 0b0000_1000);
        }

        // Rebord du plafond bas sous un linteau : ferme les quelques centimètres entre ce plafond et le dessous du linteau.
        void CeilingEdge(int lowI, int lowJ, float x, float z, bool alongX, float low, float highSide)
        {
            // V0.7.22 : entre les poteaux seulement (sur toute la cellule, le rebord se superposait au bout des murs perpendiculaires).
            float run = Cell - Wall - 0.02f;
            Vector3 size = alongX ? new Vector3(run, CeilingDrop, 0f) : new Vector3(0f, CeilingDrop, run);
            int face = alongX ? (highSide > 0f ? 0b0001_0000 : 0b0010_0000) : (highSide > 0f ? 0b0000_0001 : 0b0000_0010);
            ChunkOf(lowI, lowJ).ceiling.Box(new Vector3(x, low - CeilingDrop * 0.5f, z), size, 0.25f, face);
        }

        // Linteau d'une arête ouverte, percé pour laisser passer un tube aérien.
        void PiercedLintel(MeshBuilder mb, float x, float z, bool alongX, float low, float h, (float low, float high) hole, float highSide, float tex)
        {
            const int noUnderside = 0b0011_0111;
            // Longueur visible limitée à celle d'un pan de mur (au-delà, elle se confondrait avec le pan voisin) ; collisions complètes.
            float side = (WallRun - AerialHoleWidth) * 0.5f, solidSide = (Cell + Wall - AerialHoleWidth) * 0.5f;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 Size(float length, float height) => alongX ? new Vector3(length, height, Wall) : new Vector3(Wall, height, length);
            void Visible(Vector3 center, float length, float height)
            {
                float bottom = center.y - height * 0.5f;
                if (bottom > low + 0.001f)
                {
                    mb.Box(center, Size(length, height), tex);
                    return;
                }
                mb.Box(center, Size(length, height), tex, noUnderside);
                LintelUnderside(mb, new Vector3(center.x, bottom, center.z), alongX, length, highSide, tex);
            }
            void Piece(Vector3 center, float length, float height)
            {
                if (height <= 0.001f) return;
                Visible(center, length, height);
                AddCollider(center, Size(length, height));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 mid = new Vector3(x, (low + h) * 0.5f, z);
                Visible(mid + axis * (s * (AerialHoleWidth * 0.5f + side * 0.5f)), side, h - low);
                AddCollider(mid + axis * (s * (AerialHoleWidth * 0.5f + solidSide * 0.5f)), Size(solidSide, h - low));
            }
            float y0 = Mathf.Clamp(hole.low, low, h), y1 = Mathf.Clamp(hole.high, low, h);
            Piece(new Vector3(x, (low + y0) * 0.5f, z), AerialHoleWidth, y0 - low);
            Piece(new Vector3(x, (y1 + h) * 0.5f, z), AerialHoleWidth, h - y1);
        }

        // Murs : un segment par arête, entre deux poteaux, aussi haut que le plus haut des deux côtés.
        // Entre une salle haute et un couloir ouvert, un linteau ferme le haut de l'ouverture.
        var posts = new HashSet<Vector2Int>();
        // Extrémités des linteaux, avec le bas du plus bas d'entre eux : là où aucun mur n'arrive, un poteau suspendu ferme la jonction.
        var lintelEnds = new Dictionary<Vector2Int, float>();
        void NoteLintelEnd(Vector2Int p, float low) => lintelEnds[p] = lintelEnds.TryGetValue(p, out float known) ? Mathf.Min(known, low) : low;
        for (int i = -1; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (j == 0) yield return null;
                // Arête verticale (le long de Z) à droite de la cellule (i, j) ; les bords est et ouest sont des murs pleins.
                bool leftIn = i >= 0, rightIn = i + 1 < n;
                bool boundary = !leftIn || !rightIn;
                // V0.7.14 : rien au bord de la zone pour une cellule vide sans murs (étages du Blockhaus, hors de la structure).
                if (boundary && (m.Silent(leftIn ? i : i + 1, j) || m.openEdge.Contains(new Vector2Int(leftIn ? i : i + 1, j)))) continue;
                bool wall;
                if (boundary) wall = true;
                else if (m.Reserved(i, j) && m.Reserved(i + 1, j)) wall = false;
                else wall = m.eastWall[i, j] || m.Reserved(i, j) || m.Reserved(i + 1, j);
                float h = Mathf.Max(m.Ceil(i, j), m.Ceil(i + 1, j));
                float x = x0 + (i + 1) * Cell;
                float z = z0 + j * Cell + Cell * 0.5f;
                MeshBuilder mb = boundary ? WallsOf(leftIn ? i : i + 1, j) : EdgeWalls(i, j, i + 1, j);
                const float tex = 0.5f;
                // V0.7.11 : à côté d'une cellule vide, un mur à la hauteur de l'autre côté, percé d'une porte si l'arête est ouverte.
                if (!boundary && (m.Void(i, j) || m.Void(i + 1, j)))
                {
                    if (m.Void(i, j) && m.Void(i + 1, j) || m.Silent(i, j) || m.Silent(i + 1, j)) continue;
                    h = m.Void(i, j) ? VoidWallHeight(i + 1, j) : VoidWallHeight(i, j);
                    wall = true;
                    if (!m.eastWall[i, j] && !m.wallHoles.ContainsKey((i, j, false)))
                    {
                        Doorway(mb, new Vector3(x, 0f, z), false, h, DoorWidth, DoorHeight, tex, m.archDoorways);
                        posts.Add(new Vector2Int(i + 1, j)); posts.Add(new Vector2Int(i + 1, j + 1));
                        continue;
                    }
                }
                // V0.7.11 (Blockhaus) : arête ouverte garnie d'une porte.
                else if (!boundary && !wall && m.doorEdges.Contains((i, j, false)))
                {
                    Doorway(mb, new Vector3(x, 0f, z), false, h, DoorWidth, DoorHeight, tex, m.archEdges.Contains((i, j, false)));
                    posts.Add(new Vector2Int(i + 1, j)); posts.Add(new Vector2Int(i + 1, j + 1));
                    continue;
                }
                if (wall && m.wallHoles.TryGetValue((i, j, false), out var eastHole))
                {
                    // Liaison aérienne : ouverture dans le mur, avec son allège en dessous.
                    Doorway(mb, new Vector3(x, 0f, z), false, h, AerialHoleWidth, eastHole.high, tex);
                    // (V0.7.13 : une ouverture jusqu'au sol n'a pas d'allège.)
                    if (eastHole.low > 0.01f)
                    {
                        var sill = new Vector3(x, eastHole.low * 0.5f, z);
                        mb.Box(sill, new Vector3(Wall, eastHole.low, AerialHoleWidth), tex);
                        AddCollider(sill, new Vector3(Wall, eastHole.low, AerialHoleWidth));
                    }
                    posts.Add(new Vector2Int(i + 1, j)); posts.Add(new Vector2Int(i + 1, j + 1));
                    continue;
                }
                if (!wall)
                {
                    float low = Mathf.Min(m.Ceil(i, j), m.Ceil(i + 1, j));
                    if (h - low < 0.01f) continue;
                    float highSide = m.Ceil(i + 1, j) > m.Ceil(i, j) ? 1f : -1f;
                    NoteLintelEnd(new Vector2Int(i + 1, j), low); NoteLintelEnd(new Vector2Int(i + 1, j + 1), low);
                    CeilingEdge(highSide > 0f ? i : i + 1, j, x, z, false, low, highSide);
                    if (m.wallHoles.TryGetValue((i, j, false), out var eastLintelHole))
                    {
                        PiercedLintel(mb, x, z, false, low, h, eastLintelHole, highSide, tex);
                        continue;
                    }
                    var lintel = new Vector3(x, (low + h) * 0.5f, z);
                    mb.Box(lintel, new Vector3(Wall, h - low, WallRun), tex, 0b0000_0011);
                    LintelUnderside(mb, new Vector3(x, low, z), false, WallRun, highSide, tex);
                    AddCollider(lintel, new Vector3(Wall, h - low, Cell + Wall));
                    continue;
                }
                mb.Box(new Vector3(x, h * 0.5f, z), new Vector3(Wall, h, WallRun), tex, 0b0000_0011);
                AddCollider(new Vector3(x, h * 0.5f, z), new Vector3(Wall, h, Cell + Wall));
                posts.Add(new Vector2Int(i + 1, j)); posts.Add(new Vector2Int(i + 1, j + 1));
            }
        m.northHeights = new float[n];
        for (int i = 0; i < n; i++)
            for (int j = -1; j < n; j++)
            {
                if (j == -1) yield return null;
                // Arête horizontale (le long de X) au-dessus de la cellule (i, j).
                bool lowIn = j >= 0, highIn = j + 1 < n;
                if ((!lowIn || !highIn) && m.Silent(i, lowIn ? j : j + 1)) continue;
                float h = Mathf.Max(m.Ceil(i, j), m.Ceil(i, j + 1));
                float x = x0 + i * Cell + Cell * 0.5f;
                float z = z0 + (j + 1) * Cell;
                MeshBuilder mb = !lowIn || !highIn ? WallsOf(i, lowIn ? j : j + 1) : EdgeWalls(i, j, i, j + 1);
                const float tex = 0.5f;
                if (!lowIn && m.southHeights != null)
                {
                    // Mur sud : déjà construit par la zone précédente ; on le prolonge vers le haut si le plafond d'ici est
                    // plus haut que lui.
                    float built = m.southHeights[i];
                    if (h - built < 0.01f) continue;
                    // Posé sur le mur de la zone précédente : rien à dessiner dessous.
                    var lintel = new Vector3(x, (built + h) * 0.5f, z);
                    mb.Box(lintel, new Vector3(Cell + Wall, h - built, Wall), tex, 0b0011_0000);
                    AddCollider(lintel, new Vector3(Cell + Wall, h - built, Wall));
                    continue;
                }
                bool wall;
                if (!lowIn || !highIn) wall = true;
                else if (m.Reserved(i, j) && m.Reserved(i, j + 1)) wall = false;
                else wall = m.northWall[i, j] || m.Reserved(i, j) || m.Reserved(i, j + 1);
                if (!highIn) m.northHeights[i] = h;
                // V0.7.11 : à côté d'une cellule vide, un mur à la hauteur de l'autre côté, percé d'une porte si l'arête est ouverte.
                if (lowIn && highIn && (m.Void(i, j) || m.Void(i, j + 1)))
                {
                    if (m.Void(i, j) && m.Void(i, j + 1) || m.Silent(i, j) || m.Silent(i, j + 1)) continue;
                    h = m.Void(i, j) ? VoidWallHeight(i, j + 1) : VoidWallHeight(i, j);
                    wall = true;
                    if (!m.northWall[i, j] && !m.wallHoles.ContainsKey((i, j, true)))
                    {
                        Doorway(mb, new Vector3(x, 0f, z), true, h, DoorWidth, DoorHeight, tex, m.archDoorways);
                        posts.Add(new Vector2Int(i, j + 1)); posts.Add(new Vector2Int(i + 1, j + 1));
                        continue;
                    }
                }
                else if (lowIn && highIn && !wall && m.doorEdges.Contains((i, j, true)))
                {
                    Doorway(mb, new Vector3(x, 0f, z), true, h, DoorWidth, DoorHeight, tex, m.archEdges.Contains((i, j, true)));
                    posts.Add(new Vector2Int(i, j + 1)); posts.Add(new Vector2Int(i + 1, j + 1));
                    continue;
                }


                if (!wall)
                {
                    float low = Mathf.Min(m.Ceil(i, j), m.Ceil(i, j + 1));
                    if (h - low < 0.01f) continue;
                    float highSide = m.Ceil(i, j + 1) > m.Ceil(i, j) ? 1f : -1f;
                    NoteLintelEnd(new Vector2Int(i, j + 1), low); NoteLintelEnd(new Vector2Int(i + 1, j + 1), low);
                    CeilingEdge(i, highSide > 0f ? j : j + 1, x, z, true, low, highSide);
                    if (m.wallHoles.TryGetValue((i, j, true), out var northLintelHole))
                    {
                        PiercedLintel(mb, x, z, true, low, h, northLintelHole, highSide, tex);
                        continue;
                    }
                    var lintel = new Vector3(x, (low + h) * 0.5f, z);
                    mb.Box(lintel, new Vector3(WallRun, h - low, Wall), tex, 0b0011_0000);
                    LintelUnderside(mb, new Vector3(x, low, z), true, WallRun, highSide, tex);
                    AddCollider(lintel, new Vector3(Cell + Wall, h - low, Wall));
                    continue;
                }
                if (m.wallHoles.TryGetValue((i, j, true), out var northHole))
                {
                    // Liaison aérienne : ouverture dans le mur, avec son allège en dessous.
                    Doorway(mb, new Vector3(x, 0f, z), true, h, AerialHoleWidth, northHole.high, tex);
                    // (V0.7.13 : une ouverture jusqu'au sol n'a pas d'allège.)
                    if (northHole.low > 0.01f)
                    {
                        var sill = new Vector3(x, northHole.low * 0.5f, z);
                        mb.Box(sill, new Vector3(AerialHoleWidth, northHole.low, Wall), tex);
                        AddCollider(sill, new Vector3(AerialHoleWidth, northHole.low, Wall));
                    }
                }
                else if (m.hub && i == HubCol && j == HubRows - 1)
                    Doorway(mb, new Vector3(x, 0f, z), true, h, DoorWidth, DoorHeight, tex); // porte du Hub
                else if (!highIn && i == m.doorCol)
                    Doorway(mb, new Vector3(x, 0f, z), true, h, DoorWidth, DoorHeight, tex); // porte de la Neutral Room (Hub suivant)
                else if (!lowIn && m.zone == 1 && i == HubCol)
                {
                    // V0.6.14 : passage du tunnel de la Control Room (surélevé : un muret en dessous).
                    Doorway(mb, new Vector3(x, 0f, z), true, h, 3.05f, Mathf.Min(ControlWing.Elevation + 2.55f, h - 0.1f), tex);
                    var sill = new Vector3(x, ControlWing.Elevation * 0.5f, z);
                    mb.Box(sill, new Vector3(3.05f, ControlWing.Elevation, Wall), tex);
                    AddCollider(sill, new Vector3(3.05f, ControlWing.Elevation, Wall));
                }
                else
                {
                    mb.Box(new Vector3(x, h * 0.5f, z), new Vector3(WallRun, h, Wall), tex, 0b0011_0000);
                    AddCollider(new Vector3(x, h * 0.5f, z), new Vector3(Cell + Wall, h, Wall));
                }
                posts.Add(new Vector2Int(i, j + 1)); posts.Add(new Vector2Int(i + 1, j + 1));
            }
        foreach (var p in posts)
        {
            // Les poteaux du mur sud sont ceux de la zone précédente.
            if (p.y == 0 && m.southHeights != null) continue;
            // V0.7.11 : une cellule vide ne compte pour la hauteur du poteau qu'au bord de la zone (le mur d'enceinte y monte jusqu'en haut).
            bool edge = p.x == 0 || p.y == 0 || p.x == n || p.y == n;
            float PostCeil(int a, int b) => m.Silent(a, b) || m.Void(a, b) && !edge ? 0f : m.Ceil(a, b);
            float h = Mathf.Max(Mathf.Max(PostCeil(p.x - 1, p.y - 1), PostCeil(p.x, p.y - 1)), Mathf.Max(PostCeil(p.x - 1, p.y), PostCeil(p.x, p.y)));
            if (h <= 0.01f) continue;
            // V0.7.15 : là où les murs voisins d'une cellule vide montent jusqu'à 'voidCeil' (halls du Château), le poteau aussi.
            if (m.voidWallFull)
            {
                bool nearVoid = false, nearSolid = false;
                for (int a = p.x - 1; a <= p.x; a++)
                    for (int b = p.y - 1; b <= p.y; b++)
                    {
                        if (m.Void(a, b) && !m.Silent(a, b)) nearVoid = true;
                        else if (m.InGrid(a, b) && !m.Void(a, b) && m.InStructure(a, b)) nearSolid = true;
                    }
                if (nearVoid && nearSolid) h = Mathf.Max(h, m.voidCeil);
            }
            var c = new Vector3(x0 + p.x * Cell, h * 0.5f, z0 + p.y * Cell);
            float postSize = Wall + m.postInflate * 2f;
            PostBox(p.x, p.y, c, new Vector3(postSize, h, postSize), 0b0011_0011);
        }
        foreach (var end in lintelEnds)
        {
            Vector2Int p = end.Key;
            if (posts.Contains(p) || p.y == 0 && m.southHeights != null) continue;
            float low = end.Value;
            float h = Mathf.Max(Mathf.Max(m.Ceil(p.x - 1, p.y - 1), m.Ceil(p.x, p.y - 1)), Mathf.Max(m.Ceil(p.x - 1, p.y), m.Ceil(p.x, p.y)));
            Vector3 c = new Vector3(x0 + p.x * Cell, 0f, z0 + p.y * Cell);
            MeshBuilder mb = PostWalls(p.x, p.y);
            PostBox(p.x, p.y, c + Vector3.up * ((low + h) * 0.5f), new Vector3(Wall + m.postInflate * 2f, h - low, Wall + m.postInflate * 2f), 0b0011_0011);
            // Dessous : seulement sous les quarts qu'aucun plafond bas ne recouvre déjà (voir LintelUnderside).
            for (int sx = 0; sx < 2; sx++)
                for (int sz = 0; sz < 2; sz++)
                    if (m.Ceil(p.x - 1 + sx, p.y - 1 + sz) > low + 0.01f)
                        mb.Box(c + new Vector3((sx - 0.5f) * Wall * 0.5f, low, (sz - 0.5f) * Wall * 0.5f), new Vector3(Wall * 0.5f, 0f, Wall * 0.5f), 0.5f, 0b0000_1000);
        }

        foreach (Room room in m.rooms)
        {
            yield return null;
            if (room.style == RoomStyle.Pit)
            {
                BuildDepths(m, room, ChunkOf(room.rect.xMin, room.rect.yMin), colliders.transform, AddCollider);
                continue;
            }
            // Salles surélevées : dalle au niveau du plancher et escalier à chaque entrée, depuis le sol du voisin
            // (couloir ou salle plus basse ; une salle voisine plus haute construit elle-même l'escalier).
            if (room.floor <= 0f) continue;
            foreach (var cell in room.cells)
            {
                Chunk ch = ChunkOf(cell.x, cell.y);
                var flights = new List<StairFlight>();
                for (int d = 0; d < 4; d++)
                {
                    int ni = cell.x + DI[d], nj = cell.y + DJ[d];
                    if (HasWall(m, cell.x, cell.y, d) || m.RoomAt(ni, nj) == room) continue;
                    float below = m.Floor(ni, nj);
                    if (below >= room.floor - 0.01f) continue;
                    flights.Add(new StairFlight { dir = d, steps = RoundSteps((room.floor - below) / StepHeight), from = below });
                }
                if (flights.Count > 0)
                {
                    AddCellStairs(m, ch.floor, colliders.transform, cell, room.floor, flights, AddCollider);
                    continue;
                }
                var slab = m.Center(cell.x, cell.y) + Vector3.up * (room.floor * 0.5f);
                var size = new Vector3(Cell, room.floor, Cell);
                ch.floor.Box(slab, size, 0.5f, 0b0011_0111);
                AddCollider(slab, size);
            }
        }

        // Arches (GDD 10.3, V0.6.6) : une ouverture sur quatre entre une salle et un couloir. Le modèle prend place dans le bloc de
        // murs (même damier, aucun objet de plus à dessiner) ; ses piliers sont dans le bâti, les entités passent par l'ouverture.
        // V0.7.14 (Note 03) : le modèle sans sa barre basse (plus de relief au sol sous l'arche).
        if (ArchMesh(out Vector3[] archVertices, out int[] archTriangles))
        {
            void TryArch(int i, int j, bool north)
            {
                int ni = north ? i : i + 1, nj = north ? j + 1 : j;
                // V0.8.6 (11.2) : les entrées des salles Haute Unique peuvent porter une arche.
                bool highDoor = m.highDoorEdges.Contains((i, j, north));
                if (!m.InGrid(i, j) || !m.InGrid(ni, nj) || m.Reserved(i, j) || m.Reserved(ni, nj) || !highDoor && (m.Fixed(i, j) || m.Fixed(ni, nj))) return;
                if (north ? m.northWall[i, j] : m.eastWall[i, j]) return;
                Room a = m.RoomAt(i, j), b = m.RoomAt(ni, nj);
                if (highDoor)
                {
                    Room other = m.Fixed(i, j) ? b : a;
                    if (other != null && (other.plain || other.floor > 0f) || m.NoPlainFloor(i, j) || m.NoPlainFloor(ni, nj) || m.HasWallHole(i, j, north ? 2 : 0)) return;
                    if (archRnd.NextDouble() >= GameRules.ArchChance) return;
                }
                else if (m.archChance >= 0f && m.InStructure(i, j) && m.InStructure(ni, nj))
                {
                    // V0.7.12 (Château) : toute ouverture entre deux espaces différents (salle, autre salle, couloir).
                    if (m.Void(i, j) || m.Void(ni, nj) || a == b || m.HasWallHole(i, j, north ? 2 : 0) || m.doorEdges.Contains((i, j, north))) return;
                    if ((a != null && a.floor > 0f) || (b != null && b.floor > 0f) || m.NoPlainFloor(i, j) || m.NoPlainFloor(ni, nj)) return;
                    if (archRnd.NextDouble() >= m.archChance) return;
                }
                else
                {
                    if ((a == null) == (b == null)) return;
                    Room plainRoom = a ?? b;
                    if (plainRoom.plain || plainRoom.floor > 0f || m.NoPlainFloor(i, j) || m.NoPlainFloor(ni, nj) || m.HasWallHole(i, j, north ? 2 : 0)) return;
                    if (archRnd.NextDouble() >= GameRules.ArchChance) return;
                }
                float height = Mathf.Min(m.Ceil(i, j), m.Ceil(ni, nj));
                Vector3 center = (m.Center(i, j) + m.Center(ni, nj)) * 0.5f;
                Quaternion turn = north ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                WallsOf(i, j).WorldMesh(archVertices, archTriangles, Matrix4x4.TRS(center, turn, new Vector3(Cell, height, ArchDepth)), 0.5f);
                float pillar = Cell * (1f - ArchHoleWidth) * 0.5f, offset = Cell * 0.5f - pillar * 0.5f;
                foreach (float s in new[] { -1f, 1f })
                    AddCollider(center + turn * Vector3.right * (s * offset) + Vector3.up * (height * 0.5f), north ? new Vector3(pillar, height, ArchDepth) : new Vector3(ArchDepth, height, pillar));
                float top = height * ArchHoleTop;
                AddCollider(center + Vector3.up * ((top + height) * 0.5f), north ? new Vector3(Cell, height - top, ArchDepth) : new Vector3(ArchDepth, height - top, Cell));
                if (a == null || b == null) m.archCells.Add(a == null ? new Vector2Int(i, j) : new Vector2Int(ni, nj));
                m.archWalls.Add((i, j, north));
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    TryArch(i, j, false);
                    TryArch(i, j, true);
                }
            yield return null;
        }

        // Meshes par bloc de cellules (l'éclairage par objet reste local).
        for (int x = 0; x < chunks; x++)
            for (int y = 0; y < chunks; y++)
            {
                yield return null;
                Chunk ch = chunkData[x, y];
                string name = "Z" + m.zone + "_Bloc_" + x + "_" + y;
                if (!ch.floor.IsEmpty) GameArt.MeshObject(name + "_Sol", root, ch.floor.Build(name), GameArt.CheckerFloor);
                if (!ch.ceiling.IsEmpty) GameArt.MeshObject(name + "_Plafond", root, ch.ceiling.Build(name), GameArt.DarkConcrete);
                if (!ch.grey.IsEmpty) GameArt.MeshObject(name + "_PlafondGris", root, ch.grey.Build(name), GreyCeiling);
                if (!ch.checker.IsEmpty) GameArt.MeshObject(name + "_Damier", root, ch.checker.Build(name), GameArt.CheckerWall);
            }
        for (int x = 0; x < wallChunks; x++)
            for (int y = 0; y < wallChunks; y++)
                if (wallData[x, y] != null && !wallData[x, y].IsEmpty)
                {
                    if (y % 4 == 0) yield return null;
                    string name = "Z" + m.zone + "_Murs_" + x + "_" + y;
                    GameArt.MeshObject(name, root, wallData[x, y].Build(name), GameArt.CheckerWall);
                }
        for (int x = 0; x < wallChunks; x++)
            for (int y = 0; y < wallChunks; y++)
                if (brickData[x, y] != null && !brickData[x, y].IsEmpty)
                {
                    if (y % 4 == 0) yield return null;
                    string name = "Z" + m.zone + "_Briques_" + x + "_" + y;
                    GameArt.MeshObject(name, root, brickData[x, y].Build(name), GameArt.BrickWall);
                }
    }

    // Coin (x et z minimaux) de la grille fine d'une salle.
    static Vector3 DepthOrigin(Maze m, Room room) => m.origin + new Vector3(room.rect.xMin * Cell, 0f, room.rect.yMin * Cell);

    // Position (au sol) d'une case de la grille fine d'une salle.
    static Vector3 SubCenter(Maze m, Room room, Vector2Int c) =>
        DepthOrigin(m, room) + new Vector3((c.x + 0.5f) * Sub, room.levels[c.x, c.y], (c.y + 0.5f) * Sub);

    // Rambardes d'un escalier de fosse, juste à l'extérieur de sa bande de marches.
    static void AddDepthStairRails(MeshBuilder mb, Transform props, Vector3 o, Stair s)
    {
        Vector3 fwd = new Vector3(DI[s.dir], 0f, DJ[s.dir]);
        Vector3 min = o + new Vector3(s.strip.xMin * Sub, 0f, s.strip.yMin * Sub), max = o + new Vector3(s.strip.xMax * Sub, 0f, s.strip.yMax * Sub);
        float width = s.dir < 2 ? max.z - min.z : max.x - min.x, stripLength = s.dir < 2 ? max.x - min.x : max.z - min.z;
        Vector3 topEdge = (min + max) * 0.5f - fwd * (stripLength * 0.5f);
        if (width < GameRules.RailStairMaxWidth) AddStairRails(mb, props, topEdge + Vector3.up * s.top, topEdge + fwd * (s.steps * StepDepth) + Vector3.up * s.bottom, width);
    }

    // Salle à profondeurs : sols de chaque niveau (rectangles fusionnés), parois infestées entre deux niveaux et escaliers.
    static void BuildDepths(Maze m, Room room, Chunk ch, Transform colliders, System.Action<Vector3, Vector3> addCollider)
    {
        float[,] lv = room.levels;
        int w = lv.GetLength(0), h = lv.GetLength(1);
        Vector3 o = DepthOrigin(m, room);
        bool Same(float a, float b) => Mathf.Abs(a - b) < 0.01f;

        // Sols : rectangles de cases au même niveau (les escaliers reposent sur le sol du bas).
        var done = new bool[w, h];
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                if (done[x, z]) continue;
                float level = lv[x, z];
                int x1 = x;
                while (x1 + 1 < w && !done[x1 + 1, z] && Same(lv[x1 + 1, z], level)) x1++;
                int z1 = z;
                while (z1 + 1 < h)
                {
                    bool row = true;
                    for (int k = x; k <= x1 && row; k++) if (done[k, z1 + 1] || !Same(lv[k, z1 + 1], level)) row = false;
                    if (!row) break;
                    z1++;
                }
                for (int a = x; a <= x1; a++)
                    for (int b = z; b <= z1; b++)
                        done[a, b] = true;
                float ax = o.x + x * Sub, bx = o.x + (x1 + 1) * Sub, az = o.z + z * Sub, bz = o.z + (z1 + 1) * Sub;
                ch.floor.WorldQuad(new Vector3(ax, level, az), new Vector3(bx, level, az), new Vector3(bx, level, bz), new Vector3(ax, level, bz), Vector3.up, 0.5f);
                addCollider(new Vector3((ax + bx) * 0.5f, level - 0.25f, (az + bz) * 0.5f), new Vector3(bx - ax, 0.5f, bz - az));
            }

        // Paroi entre deux cases voisines de niveaux différents (sauf en haut d'un escalier) ; 'aLow' : 'a' est en bas.
        bool WallBetween(Vector2Int a, Vector2Int b, out float low, out float high, out bool aLow)
        {
            float la = lv[a.x, a.y], lb = lv[b.x, b.y];
            low = Mathf.Min(la, lb);
            high = Mathf.Max(la, lb);
            aLow = la < lb;
            return !Same(la, lb) && !room.openEdges.Contains(EdgeKey(a, b));
        }
        // Parois le long de X (entre x et x + 1) puis le long de Z, fusionnées en bandes ; face tournée vers le bas,
        // collision du côté haut.
        for (int axis = 0; axis < 2; axis++)
        {
            int lines = axis == 0 ? w - 1 : h - 1, length = axis == 0 ? h : w;
            for (int line = 0; line < lines; line++)
                for (int t = 0; t < length;)
                {
                    Vector2Int A(int k) => axis == 0 ? new Vector2Int(line, k) : new Vector2Int(k, line);
                    Vector2Int B(int k) => axis == 0 ? new Vector2Int(line + 1, k) : new Vector2Int(k, line + 1);
                    if (!WallBetween(A(t), B(t), out float low, out float high, out bool aLow)) { t++; continue; }
                    int t1 = t + 1;
                    while (t1 < length && WallBetween(A(t1), B(t1), out float l2, out float h2, out bool a2) && Same(l2, low) && Same(h2, high) && a2 == aLow) t1++;
                    float edge = (axis == 0 ? o.x : o.z) + (line + 1) * Sub;
                    float s0 = (axis == 0 ? o.z : o.x) + t * Sub, s1 = (axis == 0 ? o.z : o.x) + t1 * Sub;
                    Vector3 P(float along, float y) => axis == 0 ? new Vector3(edge, y, along) : new Vector3(along, y, edge);
                    Vector3 toLow = (axis == 0 ? Vector3.right : Vector3.forward) * (aLow ? -1f : 1f);
                    ch.checker.WorldQuad(P(s0, low), P(s1, low), P(s1, high), P(s0, high), toLow, 0.5f);
                    Vector3 center = P((s0 + s1) * 0.5f, (low + high) * 0.5f) - toLow * 0.15f;
                    addCollider(center, axis == 0 ? new Vector3(0.3f, high - low, s1 - s0) : new Vector3(s1 - s0, high - low, 0.3f));
                    t = t1;
                }
        }

        foreach (var s in room.stairs) AddDepthStairs(ch.floor, colliders, o, s);

        // Passerelles : dalles de 30 cm au niveau du Hub, d'un bord à l'autre (les poutres sont posées avec le décor).
        foreach (var (cells, beam) in room.bridges)
        {
            if (beam) continue;
            var center = new Vector3(o.x + cells.center.x * Sub, -0.15f, o.z + cells.center.y * Sub);
            var size = new Vector3(cells.width * Sub, 0.3f, cells.height * Sub);
            ch.floor.Box(center, size, 0.5f);
            addCollider(center, size);
        }
    }

    // Escalier d'une profondeur : marches du haut de la bande (niveau 'top') vers le fond. Comme pour AddStairs,
    // la collision est une rampe pleine.
    static void AddDepthStairs(MeshBuilder mb, Transform colliders, Vector3 o, Stair s)
    {
        Vector3 fwd = new Vector3(DI[s.dir], 0f, DJ[s.dir]);
        Vector3 min = o + new Vector3(s.strip.xMin * Sub, 0f, s.strip.yMin * Sub), max = o + new Vector3(s.strip.xMax * Sub, 0f, s.strip.yMax * Sub);
        Vector3 center = (min + max) * 0.5f;
        float width = s.dir < 2 ? max.z - min.z : max.x - min.x;
        float stripLength = s.dir < 2 ? max.x - min.x : max.z - min.z;
        Vector3 topEdge = center - fwd * (stripLength * 0.5f);
        float rise = (s.top - s.bottom) / s.steps, length = s.steps * StepDepth;
        for (int k = 1; k <= s.steps; k++)
        {
            float surface = s.bottom + k * rise;
            Vector3 c = topEdge + fwd * (length - (k - 0.5f) * StepDepth) + Vector3.up * ((s.bottom + surface) * 0.5f);
            Vector3 size = s.dir < 2 ? new Vector3(StepDepth, surface - s.bottom, width) : new Vector3(width, surface - s.bottom, StepDepth);
            mb.Box(c, size, 0.5f, 0b0011_0111);
        }

        AddRamp(colliders, topEdge + fwd * length + Vector3.up * s.bottom, topEdge + Vector3.up * s.top, width, SunkRamp);
    }

    // Zones impaires (V0.6.5) : Neutral Room au nord, sa porte massive dans le mur du fond (à moitié dans chaque zone), et trois
    // glyphes impairs différents, à des emplacements tirés au hasard dans la zone et reliés à la porte par un câble.
    // V0.7.9 : seuls certains sont sous boîtier de verre (1 en Zone 1, tous à partir de la Zone 3).
    static void BuildNeutralRoom(Maze m, Transform root, ZoneRefs refs, System.Random rnd)
    {
        cableSpans.Clear();
        Vector3 edge = m.Center(m.doorCol, m.N - 1) + Vector3.forward * (Cell * 0.5f);
        refs.doorNumber = m.zone;
        // V0.7.11 : aux dimensions du passage du chapiteau suivant, sur lequel elle ouvre.
        refs.door = ZoneDoor.Create(root, edge, Quaternion.LookRotation(Vector3.back), DoorWidth, DoorHeight);

        var props = new GameObject("Glyphes").transform;
        props.SetParent(root, false);
        // Enseigne non traductible au-dessus de la porte, lue depuis l'entrée.
        NeonSign(props, "EnseigneNeutralRoom", "Neutral Room", edge + new Vector3(0f, 5.1f, -Wall * 0.5f), NeutralSignWidth);

        // Dans les couloirs (rien ne les y masque), loin du Hub et de la Neutral Room, à au moins 40 m les uns des autres.
        // V0.7.11 : au Château et dans les Blockhaus, seulement là où un câble peut rejoindre la porte (du côté de la Neutral Room).
        int[,] doorRoutes = m.voidCell != null ? CableRoutes(m, new Vector2Int(m.doorCol, m.N - 1)) : null;
        var cells = new List<Vector2Int>();
        for (int i = 0; i < m.N; i++)
            for (int j = 0; j < m.N; j++)
                if (m.RoomAt(i, j) == null && !m.Reserved(i, j) && !m.Fixed(i, j) && !m.Void(i, j) && !m.keepClear.Contains(new Vector2Int(i, j)) && m.Ceil(i, j) >= 3f
                    && (doorRoutes == null || doorRoutes[i, j] >= 0) && !m.bevels.ContainsKey(new Vector2Int(i, j))) cells.Add(new Vector2Int(i, j));
        Vector3 nrCenter = m.Center(m.doorCol, m.N - 2);
        var placed = new List<Vector3>();
        var spots = new List<(Vector2Int cell, Vector3 toWall)>();
        // V0.7.11 : si le côté de la Neutral Room est petit (Château, Blockhaus), moins d'écart (non précisé dans le GDD), puis les
        // salles aussi (pas seulement les couloirs).
        float[] spacings = m.voidCell != null ? new[] { 55f, GameRules.GlyphSpacing, 30f, 20f, 12f } : new[] { 55f, GameRules.GlyphSpacing };
        for (int pass = 0; pass < 2 && spots.Count < GameRules.GlyphTypes; pass++)
        {
            if (pass == 1)
            {
                if (m.voidCell == null) break;
                for (int i = 0; i < m.N; i++)
                    for (int j = 0; j < m.N; j++)
                        if (m.RoomAt(i, j) != null && !m.Reserved(i, j) && !m.Fixed(i, j) && !m.Void(i, j) && !m.keepClear.Contains(new Vector2Int(i, j))
                            && (doorRoutes == null || doorRoutes[i, j] >= 0)) cells.Add(new Vector2Int(i, j));
            }
            if (cells.Count == 0) continue;
        foreach (float spacing in spacings)
            for (int attempt = 0; attempt < 4000 && spots.Count < GameRules.GlyphTypes; attempt++)
            {
                Vector2Int c = cells[rnd.Next(cells.Count)];
                int dir = rnd.Next(4);
                if (!HasWall(m, c.x, c.y, dir) || m.Void(c.x + DI[dir], c.y + DJ[dir]) && m.voidWallFull) continue;
                Vector3 center = m.Center(c.x, c.y);
                Vector3 toWall = new Vector3(DI[dir], 0f, DJ[dir]);
                if (Flat(center - nrCenter) < 25f || InBlocks(m, center + toWall * 2f, 0.5f) || Say(placed.Exists(q => Flat(q - center) < spacing))) continue;
                placed.Add(center);
                spots.Add((c, toWall));
                m.keepClear.Add(c);
            }
        }

        Physics.SyncTransforms();
        var towardDoor = CableRoutes(m, new Vector2Int(m.doorCol, m.N - 1));
        var boxed = BoxedGlyphTypes(m.zone, rnd);
        for (int t = 0; t < spots.Count; t++)
        {
            var (cell, toWall) = spots[t];
            Vector3 p = m.Center(cell.x, cell.y) + toWall * (Cell * 0.5f - Wall * 0.5f - 0.04f) + Vector3.up * GlyphHeight;
            Glyph glyph = Glyph.Create(props, GameRules.NeutralGlyphId(m.zone, t), t, true, boxed.Contains(t), m.zone, p, -toWall, Glyph.Size);
            refs.neutralGlyphs.Add(glyph);
            glyph.SetCable(BuildCable(m, props, refs.structure, cell, p, toWall, towardDoor, edge, (t - (GameRules.GlyphTypes - 1) * 0.5f) * CableSpread));
        }
    }

    // V0.7.9 (9.3) : types des glyphes de la zone enfermés dans un boîtier de verre, tirés au hasard (même graine chez tous).
    static HashSet<int> BoxedGlyphTypes(int zone, System.Random rnd)
    {
        var types = new List<int>();
        for (int t = 0; t < GameRules.GlyphTypes; t++) types.Add(t);
        for (int k = types.Count - 1; k > 0; k--) { int r = rnd.Next(k + 1); (types[k], types[r]) = (types[r], types[k]); }
        return new HashSet<int>(types.GetRange(0, GameRules.BoxedGlyphs(zone)));
    }

    // ---------- Câbles entre les glyphes et la porte de la Neutral Room (V0.6.5) ----------

    const float CableWidth = 0.05f, CableSpread = 0.14f, CableFrontOfDoor = 0.12f, CableProbeHeight = 3.2f;
    // Devant la porte, le câble s'enfonce peu à peu dans le sol en s'affinant, et y disparaît au pied du seuil : sa dernière longueur,
    // tracée plus finement, finit sous le sol et la coupure ne se voit pas.
    const float CableSinkLength = 1.2f, CableSinkStep = 0.2f, CableSinkDepth = 0.015f, CableEndWidth = 0.1f;
    static readonly RaycastHit[] cableHits = new RaycastHit[32];

    // Sens à suivre depuis chaque cellule pour rejoindre la cellule de la porte (largeur d'abord, le même chez tous les joueurs).
    static int[,] CableRoutes(Maze m, Vector2Int goal)
    {
        var next = new int[m.N, m.N];
        for (int i = 0; i < m.N; i++)
            for (int j = 0; j < m.N; j++) next[i, j] = -1;
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(goal);
        next[goal.x, goal.y] = 4;
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int ni = c.x + DI[d], nj = c.y + DJ[d];
                if (!m.InGrid(ni, nj) || m.Reserved(ni, nj) || next[ni, nj] >= 0 || HasWall(m, c.x, c.y, d)) continue;
                next[ni, nj] = d ^ 1;   // sens inverse : 0 <-> 1, 2 <-> 3
                queue.Enqueue(new Vector2Int(ni, nj));
            }
        }
        return next;
    }

    // Plus haut sol du bâti sous ce point (ni plateformes ni décor).
    static float CableFloor(Vector3 p, Transform structure, float fallback)
    {
        return Say(CableFloorHere(p, structure, fallback));
    }

    static float CableFloorHere(Vector3 p, Transform structure, float fallback)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, CableProbeHeight, p.z), Vector3.down, cableHits, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int k = 0; k < n; k++)
            if (cableHits[k].transform.IsChildOf(structure)) best = Mathf.Max(best, CableSurface(cableHits[k]));
        return best > float.MinValue ? best : fallback;
    }

    static bool InCemetery(Maze m, Vector3 p) => m.CellAt(p, out int i, out int j) && m.cemetery.Contains(new Vector2Int(i, j));

    // V0.8.9 : sol sous un point du câble. Les câbles sont tracés avant que le Château soit bâti : dans un cimetière, le sol est
    // celui du plan (le gravier, 1 m sous le Hub, ou les marches du petit escalier qui y descend depuis une porte).
    static float CableGround(Maze m, Vector3 p, Transform structure)
    {
        if (!m.CellAt(p, out int i, out int j) || !m.cemetery.Contains(new Vector2Int(i, j))) return CableFloor(p, structure, 0f);
        float ground = -CemeteryDepth, run = StairRun(CemeteryDepth);
        int steps = Mathf.Max(1, CeilSteps(CemeteryDepth / KitStepRise));
        float rise = CemeteryDepth / steps, y = ground;
        Vector3 center = m.Center(i, j);
        for (int d = 0; d < 4; d++)
        {
            int ni = i + DI[d], nj = j + DJ[d];
            // Escalier : sous une porte vers une cellule qui n'est pas un cimetière (BuildCemeteryShell).
            if (!m.InGrid(ni, nj) || m.cemetery.Contains(new Vector2Int(ni, nj)) || HasWall(m, i, j, d)) continue;
            Vector3 n = new Vector3(DI[d], 0f, DJ[d]), side = new Vector3(DJ[d], 0f, DI[d]);
            float fromEdge = Cell * 0.5f - Vector3.Dot(p - center, n), across = Mathf.Abs(Vector3.Dot(p - center, side));
            if (fromEdge < 0f || fromEdge >= run || across > DoorWidth * 0.5f) continue;
            // (en pente, sur le nez des marches)
            y = Mathf.Max(y, ground + Mathf.Min((run - fromEdge) / KitStepRun + 1f, steps) * rise);
        }
        return y;
    }

    // V0.8.9 : écart entre un câble et le pied d'une Tour (ou du Donjon) qu'il contourne ; pas des points de l'arc.
    const float CableTowerClear = 0.6f, CableArcStep = 0.5f;

    // Le tracé 'line' (à plat) qui passe dans le cercle ('center', 'radius') en fait le tour par l'extérieur : de son entrée à sa
    // sortie, il suit un arc du cercle, le plus court qui reste dans des cellules vides (le cimetière), sinon le plus court. Un
    // tracé qui commence ou finit dans le cercle n'est pas modifié.
    static List<Vector3> CableAround(Maze m, List<Vector3> line, Vector3 center, float radius)
    {
        center.y = 0f;
        bool Inside(Vector3 p) => Flat(p - center) < radius;
        if (line.Count < 2 || Inside(line[0]) || Inside(line[line.Count - 1])) return line;
        // Entrée : premier segment qui coupe le cercle ; sortie : dernier.
        int first = -1, last = -1;
        float tIn = 0f, tOut = 1f;
        for (int i = 0; i < line.Count - 1; i++)
        {
            if (!SegmentCircle(line[i], line[i + 1], center, radius, out float t0, out float t1)) continue;
            if (first < 0) { first = i; tIn = t0; }
            last = i;
            tOut = t1;
        }
        if (first < 0) return line;
        Vector3 enter = Vector3.Lerp(line[first], line[first + 1], tIn), exit = Vector3.Lerp(line[last], line[last + 1], tOut);
        float a0 = Mathf.Atan2(enter.x - center.x, enter.z - center.z) * Mathf.Rad2Deg;
        float a1 = Mathf.Atan2(exit.x - center.x, exit.z - center.z) * Mathf.Rad2Deg;
        float shortTurn = Mathf.DeltaAngle(a0, a1), longTurn = shortTurn - Mathf.Sign(shortTurn == 0f ? 1f : shortTurn) * 360f;
        List<Vector3> Arc(float turn)
        {
            var arc = new List<Vector3>();
            int n = Mathf.Max(2, CeilSteps(Mathf.Abs(turn) * Mathf.Deg2Rad * radius / CableArcStep));
            for (int k = 0; k <= n; k++)
                arc.Add(center + Quaternion.Euler(0f, a0 + turn * k / n, 0f) * Vector3.forward * radius);
            return arc;
        }
        bool InYard(List<Vector3> arc) => arc.TrueForAll(p => m.CellAt(p, out int ci, out int cj) && m.Void(ci, cj));
        var chosen = Arc(shortTurn);
        if (!InYard(chosen))
        {
            var other = Arc(longTurn);
            if (InYard(other)) chosen = other;
        }
        var result = new List<Vector3>();
        for (int i = 0; i <= first; i++) result.Add(line[i]);
        result.AddRange(chosen);
        for (int i = last + 1; i < line.Count; i++) result.Add(line[i]);
        return result;
    }

    // Segment (à plat) a-b et cercle : paramètres (0 à 1) où il y entre et en sort, s'il le coupe.
    static bool SegmentCircle(Vector3 a, Vector3 b, Vector3 center, float radius, out float tIn, out float tOut)
    {
        Vector2 d = new Vector2(b.x - a.x, b.z - a.z), f = new Vector2(a.x - center.x, a.z - center.z);
        float A = Vector2.Dot(d, d), B = 2f * Vector2.Dot(f, d), C = Vector2.Dot(f, f) - radius * radius;
        tIn = 0f; tOut = 1f;
        float disc = B * B - 4f * A * C;
        if (A < 1e-6f || disc <= 0f) return false;
        float sq = Mathf.Sqrt(disc);
        float t0 = (-B - sq) / (2f * A), t1 = (-B + sq) / (2f * A);
        if (t1 < 0f || t0 > 1f) return false;
        tIn = Mathf.Clamp01(t0);
        tOut = Mathf.Clamp01(t1);
        return true;
    }

    // Hauteur du centre d'un glyphe (V0.7.9 : plus d'ordre écrit en dessous, tous à la même hauteur).
    const float GlyphHeight = 1.7f;

    // ---------- Super Monticules (chapitre 10.2, V0.7.2) ----------

    // Emprise d'un Super Monticule : 40 % plus gros qu'un monticule (modèle de 1,53 m de large), plus 0,4 m de marge où il ne
    // doit y avoir ni vide, ni escalier, ni obstacle, ni mur, ni œil (les monticules sont écartés à chaque manche, GameSession).
    public const float MoundWidth = 1.53f;
    public const float SuperMoundWidth = MoundWidth * GameRules.SuperMoundScale;
    public static float SuperMoundReach => SuperMoundWidth * 0.5f + GameRules.SuperMoundClearance;
    const float SuperSpacing = 6f;
    const int MaxSuperSpots = 48;
    // Yeux posés au sol pendant la décoration de la zone en cours (construits plus tard, hors de la physique).
    static List<Vector3> floorEyes;

    // Emplacements possibles, gardés pour toute la partie : les étoiles des plateformes (prioritaires), puis les emplacements
    // de monticules, chacun vérifié (sol plat et continu sur toute l'emprise, rien au-dessus).
    static IEnumerator FindSuperMoundSpots(Maze m, ZoneRefs refs, System.Random rnd)
    {
        Physics.SyncTransforms();
        var stars = new List<Vector3>();
        foreach (Star star in m.stars) stars.Add(star.pos);
        Shuffle(stars, rnd);
        var others = new List<Vector3>(refs.itemSpots);
        Shuffle(others, rnd);
        int checks = 0;
        foreach (bool priority in new[] { true, false })
            foreach (Vector3 p in priority ? stars : others)
            {
                if (refs.superSpots.Count >= MaxSuperSpots) break;
                if (++checks % SpotChecksPerStep == 0) yield return null;
                if (Say(refs.superSpots.Exists(q => Flat(q - p) < SuperSpacing))) continue;
                // V0.8.3 : la Salle du Tableau a ses deux Super Monticules à elle (forcedSupers).
                if (refs.paintingArea.width > 0f && refs.paintingArea.Contains(new Vector2(p.x, p.z))) continue;
                // V0.8.6 : les salles Haute Unique aussi (leurs Super Monticules sont sur leurs croix).
                if (refs.highAreas.Exists(a => a.Contains(new Vector2(p.x, p.z)))) continue;
                if (!SuperMoundFits(p) || OverRavineOrBridge(refs, p, SuperMoundReach)) continue;
                refs.superSpots.Add(p);
                if (priority) refs.superPriority++;
            }
        floorEyes = null;
    }

    // V0.7.19 (Note 12) : un point de l'emprise (disque de rayon 'radius' autour de 'p') est au-dessus d'un ravin, ou le sol sous
    // elle est le tablier d'un pont suspendu.
    static bool OverRavineOrBridge(ZoneRefs refs, Vector3 p, float radius)
    {
        if (Known(100015, out bool said))
            return said;
        learning++;
        said = OverRavineOrBridgeHere(refs, p, radius);
        learning--;
        return Say(said, 100015);
    }

    static bool OverRavineOrBridgeHere(ZoneRefs refs, Vector3 p, float radius)
    {
        for (int k = 0; k <= 8; k++)
        {
            Vector3 q = k == 0 ? p : p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * radius;
            if (refs.ravineAt != null && refs.ravineAt(q)) return true;
            if (Physics.Raycast(q + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && (SuspendedBridge.IsDeck(hit.collider) || hit.collider.GetComponentInParent<SuspendedBridge>() != null)) return true;
        }
        return false;
    }

    static bool SuperMoundFits(Vector3 p)
    {
        if (Known(100016, out bool said))
            return said;
        learning++;
        said = SuperMoundFitsHere(p);
        learning--;
        return Say(said, 100016);
    }

    static bool SuperMoundFitsHere(Vector3 p)
    {
        float reach = SuperMoundReach;
        // Sol : plat, au même niveau, sous toute l'emprise (ni vide, ni marche, ni rampe).
        for (int ring = 0; ring <= 2; ring++)
        {
            float r = reach * ring / 2f;
            int steps = ring == 0 ? 1 : 12;
            for (int k = 0; k < steps; k++)
            {
                float a = k * Mathf.PI * 2f / steps;
                Vector3 probe = p + new Vector3(Mathf.Cos(a) * r, 1.2f, Mathf.Sin(a) * r);
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                if (Mathf.Abs(hit.point.y - p.y) > 0.06f || hit.normal.y < 0.97f || hit.collider.name == "Rampe") return false;
            }
        }
        // Rien au-dessus (mur, obstacle, décor) jusqu'à 2 m.
        if (Physics.CheckBox(p + Vector3.up * 1.1f, new Vector3(reach, 1f, reach), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;
        if (floorEyes != null && Say(floorEyes.Exists(e => Flat(e - p) < reach + 0.8f && Mathf.Abs(e.y - p.y) < 1f))) return false;
        if (NearBulkyDecor(p, SuperMoundWidth * 0.5f)) return false;
        return true;
    }

    // Enseignes en lettres de néon blanc (mots 3D générés par Meshy, police soviétique, préparés par "FunGame/Préparer les
    // enseignes néon") : 1,3 fois la largeur des anciens textes (2,65 m et 3,32 m).
    const float NeutralSignWidth = 2.65f * 1.3f;

    // Centrée en 'center', collée au mur nord dont la face est en center.z, tournée vers le sud. Sans le maillage, un texte.
    static void NeonSign(Transform parent, string mesh, string text, Vector3 center, float width)
    {
        var shape = Resources.Load<Mesh>("Art/Decor/" + mesh);
        if (shape == null)
        {
            GameArt.CreateText(parent, text, center + Vector3.back * 0.03f, 0.06f * 1.3f, new Color(0.85f, 0.85f, 0.82f)).text = text;
            return;
        }
        float scale = width / Mathf.Max(0.01f, shape.bounds.size.x);
        var go = GameArt.MeshObject(text, parent, shape, GameArt.Emissive("NeonBlanc", new Color(0.95f, 0.97f, 1f), new Color(0.55f, 0.56f, 0.6f)));
        go.transform.localScale = Vector3.one * scale;
        go.transform.localPosition = new Vector3(center.x, center.y - scale * 0.5f, center.z - shape.bounds.max.z * scale - 0.01f);
        var r = go.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        // Halo blanc du néon sur le mur et la salle.
        AddLight(parent, new Vector3(center.x, center.y, center.z - 0.8f), new Color(0.9f, 0.93f, 1f), 1.2f, 7f);
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    // Escalier montant depuis le côté 'dir' de la cellule (sol du voisin, à la hauteur 'from') vers le plancher de la salle.
    // Les marches sont visuelles ; la collision est une rampe pleine (le personnage monte sans buter sur les marches).
    // Volée d'un côté ouvert d'une cellule surélevée : 'steps' marches depuis le niveau 'from' jusqu'au sol de la salle.
    struct StairFlight { public int dir, steps; public float from; }

    // Escaliers d'une cellule surélevée, en couches empilées : chaque couche recule d'une marche sur chaque côté ouvert. Deux volées
    // qui se rencontrent en un coin forment ainsi des marches continues, qui tournent à angle droit, au lieu de se traverser.
    // Le long d'un côté sans mur, l'escalier va jusqu'au bord de la cellule : il rejoint celui de la cellule voisine.
    static void AddCellStairs(Maze m, MeshBuilder mb, Transform colliders, Vector2Int cell, float floor, List<StairFlight> flights, System.Action<Vector3, Vector3> addCollider)
    {
        Vector3 c = m.Center(cell.x, cell.y);
        var reach = new float[4];
        for (int d = 0; d < 4; d++) reach[d] = Cell * 0.5f - (HasWall(m, cell.x, cell.y, d) ? Wall * 0.5f : 0f);
        float xMin = c.x - reach[1], xMax = c.x + reach[0], zMin = c.z - reach[3], zMax = c.z + reach[2];

        int top = 0;
        float low = floor;
        foreach (StairFlight f in flights)
        {
            top = Mathf.Max(top, f.steps);
            low = Mathf.Min(low, f.from);
        }
        float rise = (floor - low) / top;
        for (int layer = 1; layer <= top; layer++)
        {
            float x0 = xMin, x1 = xMax, z0 = zMin, z1 = zMax;
            foreach (StairFlight f in flights)
            {
                // Numéro de la marche de cette volée à cette hauteur (une volée plus courte commence plus haut).
                float inset = Mathf.Max(0, layer - (top - f.steps) - 1) * StepDepth;
                switch (f.dir)
                {
                    case 0: x1 -= inset; break;
                    case 1: x0 += inset; break;
                    case 2: z1 -= inset; break;
                    default: z0 += inset; break;
                }
            }
            if (x1 - x0 < 0.02f || z1 - z0 < 0.02f) break;
            float bottom = low + (layer - 1) * rise, height = rise;
            mb.Box(new Vector3((x0 + x1) * 0.5f, bottom + height * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, height, z1 - z0), 0.5f, 0b0011_0111);
        }

        // Plateau (là où toutes les volées sont terminées) ; si deux volées opposées se rejoignent, il se réduit à une ligne.
        float Depth(int dir)
        {
            foreach (StairFlight f in flights) if (f.dir == dir) return f.steps * StepDepth;
            return 0f;
        }
        float plateauX0 = xMin + Depth(1), plateauX1 = xMax - Depth(0), plateauZ0 = zMin + Depth(3), plateauZ1 = zMax - Depth(2);
        if (plateauX0 > plateauX1) plateauX0 = plateauX1 = (plateauX0 + plateauX1) * 0.5f;
        if (plateauZ0 > plateauZ1) plateauZ0 = plateauZ1 = (plateauZ0 + plateauZ1) * 0.5f;
        if (plateauX1 - plateauX0 > 0.05f && plateauZ1 - plateauZ0 > 0.05f)
        {
            addCollider(new Vector3((plateauX0 + plateauX1) * 0.5f, floor * 0.5f, (plateauZ0 + plateauZ1) * 0.5f), new Vector3(plateauX1 - plateauX0, floor, plateauZ1 - plateauZ0));
            // Un monticule peut s'y poser, s'il reste à l'écart des marches.
            float px0 = plateauX0 + (Depth(1) > 0f ? MoundClearance : 0f), px1 = plateauX1 - (Depth(0) > 0f ? MoundClearance : 0f);
            float pz0 = plateauZ0 + (Depth(3) > 0f ? MoundClearance : 0f), pz1 = plateauZ1 - (Depth(2) > 0f ? MoundClearance : 0f);
            if (px0 < px1 && pz0 < pz1) m.stairPlateaus.Add(Rect.MinMaxRect(px0, pz0, px1, pz1));
        }

        // Collision : la pente de chaque volée, la plus basse l'emporte (l'ensemble reste convexe, d'un seul tenant).
        float HeightAt(float x, float z)
        {
            float h = floor;
            foreach (StairFlight f in flights)
            {
                float distance = f.dir == 0 ? xMax - x : f.dir == 1 ? x - xMin : f.dir == 2 ? zMax - z : z - zMin;
                h = Mathf.Min(h, f.from + distance * StepHeight / StepDepth);
            }
            return h;
        }
        var points = new HashSet<Vector3>();
        var xs = new[] { xMin, plateauX0, plateauX1, xMax };
        var zs = new[] { zMin, plateauZ0, plateauZ1, zMax };
        foreach (float x in xs)
            foreach (float z in zs)
                points.Add(new Vector3(x, HeightAt(x, z), z));
        foreach (float x in new[] { xMin, xMax })
            foreach (float z in new[] { zMin, zMax })
                points.Add(new Vector3(x, low, z));
        var vertices = new List<Vector3>(points);
        var triangles = new List<int>();
        for (int k = 1; k + 1 < vertices.Count; k++) triangles.AddRange(new[] { 0, k, k + 1 });
        var mesh = new Mesh { name = SunkCellRamp, vertices = vertices.ToArray(), triangles = triangles.ToArray() };
        mesh.RecalculateBounds();
        var ramp = new GameObject("Rampe");
        ramp.transform.SetParent(colliders, false);
        var collider = ramp.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
    }

    // Collision d'un escalier : coin plein (prisme convexe) du pied 'foot' (au sol du bas) au haut 'head' (au niveau du
    // haut), large de 'width'. Plein jusqu'au sol du bas : on ne peut ni passer sous les marches ni y entrer par le côté.
    static void AddRamp(Transform colliders, Vector3 foot, Vector3 head, float width, string meshName = "Rampe")
    {
        Vector3 along = head - foot;
        along.y = 0f;
        Vector3 side = Vector3.Cross(Vector3.up, along.normalized) * (width * 0.5f);
        Vector3 footTop = foot + Vector3.up * 0.05f, headBase = new Vector3(head.x, foot.y, head.z);
        var vertices = new[]
        {
            foot - side, foot + side, footTop - side, footTop + side,
            headBase - side, headBase + side, head - side, head + side,
        };
        var mesh = new Mesh { name = meshName, vertices = vertices };
        mesh.triangles = new[]
        {
            0, 1, 3, 0, 3, 2,   // pied
            4, 6, 7, 4, 7, 5,   // dos, sous le haut
            0, 4, 5, 0, 5, 1,   // dessous
            2, 3, 7, 2, 7, 6,   // pente
            0, 2, 6, 0, 6, 4,   // côtés
            1, 5, 7, 1, 7, 3,
        };
        mesh.RecalculateBounds();
        var ramp = new GameObject("Rampe");
        ramp.transform.SetParent(colliders, false);
        var collider = ramp.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
    }

    // Sondes de réflexion (une par bloc), rendues une seule fois une fois le décor posé :
    // le damier astiqué y reflète les murs, les lampes et les yeux.
    static void AddReflectionProbes(Maze m, Transform root)
    {
        int chunks = (m.N + ProbeChunkSize - 1) / ProbeChunkSize;
        for (int x = 0; x < chunks; x++)
            for (int y = 0; y < chunks; y++)
            {
                float low = 0f, high = WallHeight;
                for (int i = x * ProbeChunkSize; i < Mathf.Min(m.N, x * ProbeChunkSize + ProbeChunkSize); i++)
                    for (int j = y * ProbeChunkSize; j < Mathf.Min(m.N, y * ProbeChunkSize + ProbeChunkSize); j++)
                    {
                        Room r = m.RoomAt(i, j);
                        if (r != null && r.style == RoomStyle.Pit) low = Mathf.Min(low, -r.pitDepth);
                        high = Mathf.Max(high, m.Ceil(i, j));
                    }
                high = Mathf.Min(high, 16f);
                Vector3 min = m.Center(x * ProbeChunkSize, y * ProbeChunkSize) - new Vector3(Cell, 0f, Cell) * 0.5f + Vector3.up * low;
                Vector3 max = m.Center(Mathf.Min(x * ProbeChunkSize + ProbeChunkSize - 1, m.N - 1), Mathf.Min(y * ProbeChunkSize + ProbeChunkSize - 1, m.N - 1))
                    + new Vector3(Cell, 0f, Cell) * 0.5f + Vector3.up * high;
                var probe = new GameObject("Reflets_Z" + m.zone + "_" + x + "_" + y).AddComponent<ReflectionProbe>();
                probe.transform.SetParent(root, false);
                probe.transform.localPosition = new Vector3((min.x + max.x) * 0.5f, 1.5f, (min.z + max.z) * 0.5f);
                probe.size = max - min + Vector3.one * 0.2f;
                probe.center = new Vector3(0f, (min.y + max.y) * 0.5f - 1.5f, 0f);
                probe.boxProjection = true;
                probe.blendDistance = ProbeBlendDistance;
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 64;
                probe.hdr = false;
                probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = Color.black;
                probe.cullingMask = ~((1 << 2) | (1 << 5)); // sans les joueurs ni l'UI
                probe.farClipPlane = 30f;
                WorldStreamer.EnqueueProbe(probe);
            }
    }

    // ================= Entités et décor =================

    static readonly string[] ChessPieces = { "Pawn", "Rook", "Knight", "Bishop", "Queen", "King" };

    static IEnumerator Decorate(Maze m, Transform root, Transform structure, System.Random rnd, List<Vector3> spots)
    {
        var props = new GameObject("Decor_Z" + m.zone).transform;
        props.SetParent(root, false);
        // V0.7.22 (11.2) : salles où poser les 40 pièces d'échecs de la zone (Zone 2 et suivantes), et pièces posées au sol (aucun
        // monticule dessus).
        var chessRooms = new List<(Room room, float minX, float maxX, float minZ, float maxZ, Vector3 center, float statueReach)>();
        // V0.8.9 : salles de l'Échiquier (Zone 2 et suivantes) dont le plafond reçoit des pièces d'échecs décoratives.
        var ceilingRooms = new List<(Room room, float minX, float maxX, float minZ, float maxZ, Vector3 center, float statueReach)>();
        var pieceSpots = new List<Vector3>();
        placedColumns.Clear();
        greyBlocks.Clear();
        giantPieces.Clear();
        heldEyes = new List<(Transform, Vector3, Vector3, float)>();
        // Néons de l'Échiquier choisis d'avance : le décor se tient à distance (WorldBuilder.Neon).
        var corridorNeons = PlanNeons(m, new System.Random(rnd.Next()));
        // Faisceaux des Lasers posés : aucun monticule à leur portée de déclenchement (filtré à la fin).
        var lasers = new List<(Vector3 a, Vector3 b)>();

        // Hauteur du sol (dalle, marche, passerelle ou fond de fosse) sous un point, sans compter le décor.
        float FloorAt(Vector3 p, float from) => Say(FloorAtHere(p, from));
        float FloorAtHere(Vector3 p, float from)
        {
            float best = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(new Vector3(p.x, from, p.z), Vector3.down, from + 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.transform.IsChildOf(structure) && hit.point.y > best) best = hit.point.y;
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        // Aucun œil ni décoration posés sur des marches (les plateaux, en haut des escaliers, restent permis).
        bool OnSteps(Vector3 p, float ceil)
        {
            Vector2 flat = new Vector2(p.x, p.z);
            return !m.stairPlateaus.Exists(r => r.Contains(flat)) && OnStairs(new Vector3(p.x, FloorAt(p, ceil - 0.1f), p.z));
        }

        for (int i = 0; i < m.N; i++)
            for (int j = 0; j < m.N; j++)
            {
                if (j == 0) yield return null;
                // V0.7.14 : le Blockhaus a son propre décor (DecorateStorey).
                if (m.Reserved(i, j) || m.Void(i, j) || m.TerrainAt(i, j) == TerrainKind.Blockhaus) continue;
                Vector3 c = m.Center(i, j);
                Room room = m.RoomAt(i, j);
                float floor = m.Floor(i, j), ceil = m.Ceil(i, j);

                bool nearDoor = Mathf.Abs(i - m.start.x) + Mathf.Abs(j - m.start.y) <= 1;
                bool clear = m.keepClear.Contains(new Vector2Int(i, j));
                // Couloir à biseau : rien sur ses murs ni contre eux (le pan les recouvre), sa lampe décalée sur le plafond resté libre.
                bool beveled = m.bevels.TryGetValue(new Vector2Int(i, j), out Vector3 lampShift);
                if (!nearDoor && !clear)
                {
                    Vector3 p = c + new Vector3(Rand(rnd, -1.2f, 1.2f), 0f, Rand(rnd, -1.2f, 1.2f));
                    spots.Add(new Vector3(p.x, FloorAt(p, ceil - 0.1f), p.z));
                }
                if (room != null && !clear)
                {
                    Vector3 p = c + new Vector3(Rand(rnd, -1.8f, 1.8f), 0f, Rand(rnd, -1.8f, 1.8f));
                    spots.Add(new Vector3(p.x, FloorAt(p, ceil - 0.1f), p.z));
                }
                if (clear) continue;
                // V0.7.22 (11.2) : salle unique : aucun autre décor que ses pièces d'échecs.
                if (room != null && room.unique >= 0) continue;

                // Lasers dans les couloirs droits (murs parallèles de part et d'autre).
                if (room == null && !nearDoor && !beveled && rnd.NextDouble() < 0.45)
                {
                    bool alongZ = HasWall(m, i, j, 0) && HasWall(m, i, j, 1) && !HasWall(m, i, j, 2) && !HasWall(m, i, j, 3);
                    bool alongX = HasWall(m, i, j, 2) && HasWall(m, i, j, 3) && !HasWall(m, i, j, 0) && !HasWall(m, i, j, 1);
                    if (alongZ || alongX) lasers.Add(AddLaser(props, c, alongZ, rnd));
                }

                // Caisses contre les murs des couloirs.
                if (room == null && !nearDoor && !beveled && rnd.NextDouble() < 0.14)
                {
                    int dir = rnd.Next(4);
                    if (HasWall(m, i, j, dir)) AddCrate(props, c, dir, rnd);
                }

                // Éclairage : salles, et quelques néons dans les couloirs.
                // (V0.9.2 : les néons des couloirs ne sont posés que dans l'Échiquier : ils respirent, FlickerLight.Breathe.)
                if (corridorNeons.Contains(new Vector2Int(i, j))) AddLamp(props, c + lampShift + Vector3.up * ceil, 6.5f, 1.1f, rnd).Breathe();
                else if (room == null && m.TerrainAt(i, j) == TerrainKind.Chateau && rnd.NextDouble() < CorridorLampChance)
                    AddChandelier(props, c + lampShift + Vector3.up * ceil, 6.5f, 1.1f, rnd, headroom: ceil - floor);

                // Yeux dans les murs, le sol et le plafond.
                if (rnd.NextDouble() < 0.28)
                {
                    int dir = rnd.Next(4);
                    if (HasWall(m, i, j, dir) && !m.HasWallHole(i, j, dir) && !beveled)
                    {
                        Vector3 n = -new Vector3(DI[dir], 0, DJ[dir]);
                        Vector3 along = new Vector3(DJ[dir], 0, DI[dir]);
                        Vector3 p = c - n * (Cell * 0.5f - Wall * 0.5f) + along * Rand(rnd, -1.6f, 1.6f) + Vector3.up * Rand(rnd, floor + 1f, ceil - 0.8f);
                        // Pas d'œil dans les fenêtres en relief des très hautes salles.
                        if (room == null || room.ceil - room.floor <= GameRules.WindowRoomHeight || p.y < GameRules.WindowMinLevel) AddEye(props, p, n, Rand(rnd, 0.5f, 1.1f));
                    }
                }
                if (!beveled && rnd.NextDouble() < 0.06) AddEye(props, c + new Vector3(Rand(rnd, -1.5f, 1.5f), ceil, Rand(rnd, -1.5f, 1.5f)), Vector3.down, Rand(rnd, 0.7f, 1.3f));
                if (rnd.NextDouble() < 0.04)
                {
                    Vector3 p = c + new Vector3(Rand(rnd, -1.5f, 1.5f), 0f, Rand(rnd, -1.5f, 1.5f));
                    if (!OnSteps(p, ceil)) AddEye(props, new Vector3(p.x, FloorAt(p, ceil - 0.1f) - 0.15f, p.z), Vector3.up, Rand(rnd, 0.6f, 1f));
                }

                // Chapitre 11.1 (V0.7.11, avant : zones 1 à 3) : dans la zone 1, des têtes de chiens (d'après les skins), sans yeux,
                // déchirées et rapiécées, sortent des murs ou gisent au sol. (Note 06 du chapitre 14 : plus de membres humains.)
                if (m.zone == 1 && rnd.NextDouble() < (room != null ? 0.06 : 0.02))
                {
                    int dir = rnd.Next(4);
                    float size = Rand(rnd, 0.7f, 1.5f);
                    if (rnd.NextDouble() < 0.6 && HasWall(m, i, j, dir) && !beveled)
                    {
                        Vector3 n = -new Vector3(DI[dir], 0, DJ[dir]);
                        Vector3 along = new Vector3(DJ[dir], 0, DI[dir]);
                        Vector3 p = c - n * (Cell * 0.5f - Wall * 0.5f) + along * Rand(rnd, -1.2f, 1.2f)
                            + Vector3.up * Rand(rnd, floor + 1.2f, Mathf.Max(floor + 1.3f, Mathf.Min(ceil - 1f, floor + 3f)));
                        if (!NearNeon(p, p, size * 0.5f)) DogHeads.Spawn(props, p, n, size, rnd, false);
                    }
                    else
                    {
                        Vector3 p = c + new Vector3(Rand(rnd, -1.2f, 1.2f), 0f, Rand(rnd, -1.2f, 1.2f));
                        // Ni dans une trémie, ni sur un escalier ou un palier de liaison.
                        if (!InBlocks(m, p, 1f) && !OnSteps(p, ceil)) DogHeads.Spawn(props, new Vector3(p.x, FloorAt(p, ceil - 0.1f), p.z), Vector3.up, size, rnd, true);
                    }
                }
            }

        foreach (Room room in m.rooms)
        {
            if (room.cells.Count == 0) continue;
            TerrainKind roomTerrain = m.TerrainAt(room.cells[0].x, room.cells[0].y);
            if (roomTerrain == TerrainKind.Blockhaus) continue;
            yield return null;
            Vector3 center = RoomLampCenter(m, room);
            float height = Mathf.Min(16f, room.ceil - room.floor + room.pitDepth);
            if (room.unique >= 0)
            {
                BuildUniqueRoom(m, room, props, rnd, pieceSpots);
                continue;
            }
            // V0.7.11 (11.3) : au Château, des lustres à la place des néons. V0.7.18 : dans les grandes salles (salles sur schéma,
            // jusqu'à 30 m), un lustre toutes les trois cellules.
            if (roomTerrain == TerrainKind.Chateau)
            {
                var lamps = new List<Vector3>();
                if (room.cells.Count > 16)
                    foreach (var c in room.cells)
                        if ((c.x - room.rect.xMin) % 3 == 1 && (c.y - room.rect.yMin) % 3 == 1) lamps.Add(m.Center(c.x, c.y));
                if (lamps.Count < 2) { lamps.Clear(); lamps.Add(center); }
                // V0.7.21 (11.3) : dans les grandes salles, des lustres plus grands, qui balancent légèrement une fois sur deux (sans
                // bruit). V0.7.22 : plus de 8 m de haut, murs de plus de 9 m de long et de large, lustres 3,5 fois plus grands.
                bool grand = room.ceil - room.floor > GrandHallHeight && room.rect.width * Cell > GrandHallSide && room.rect.height * Cell > GrandHallSide;
                foreach (var p in lamps)
                    AddChandelier(props, new Vector3(p.x, room.ceil, p.z), 9f + (height - 4f) * 1.5f, 1.4f + (height - 4f) * 0.15f, rnd,
                        grand ? GrandChandelierScale : SmallChandelierScale, grand && rnd.NextDouble() < 0.5, room.ceil - room.floor);
            }
            else
            {
                var lamp = AddLamp(props, new Vector3(center.x, room.ceil, center.z), 9f + (height - 4f) * 1.5f, 1.4f + (height - 4f) * 0.15f, rnd);
                // V0.9.2 : les néons des salles de l'Échiquier respirent (FlickerLight.Breathe).
                if (roomTerrain == TerrainKind.Echiquier) lamp.Breathe();
            }
            // Neutral Room : vide (rien ne doit gêner le passage ni masquer les glyphes).
            if (room.plain) continue;

            // Intérieur de la salle (marge pour les murs et les escaliers).
            float minX = m.Center(room.rect.xMin, 0).x - Cell * 0.5f + 1.2f, maxX = m.Center(room.rect.xMax - 1, 0).x + Cell * 0.5f - 1.2f;
            float minZ = m.Center(0, room.rect.yMin).z - Cell * 0.5f + 1.2f, maxZ = m.Center(0, room.rect.yMax - 1).z + Cell * 0.5f - 1.2f;
            if (room.floor > 0f)
            {
                float stairs = RoundSteps(room.floor / StepHeight) * StepDepth;
                minX += stairs; maxX -= stairs; minZ += stairs; maxZ -= stairs;
            }
            Vector3 RandomInside(float y) => new Vector3(Rand(rnd, minX, maxX), y, Rand(rnd, minZ, maxZ));

            // V0.6.8 : une statue sur deux se dresse dans une salle vide, l'autre au milieu du décor de la salle.
            float statueReach = room.statueHeight * StatueFootprint * 0.5f + 1.5f;
            bool NearStatue(Vector3 p) => room.statueHeight > 0f && Flat(p - center) < statueReach;
            if (room.statueHeight > 0f) AddStatue(props, center, room.statueHeight, spots, room.statueDog);
            if (room.statueHeight <= 0f || room.statueFilled) switch (room.style)
            {
                case RoomStyle.Template:
                    // Les éléments de la Zone 1 restent présents, sur le pourtour libre.
                    for (int k = 0; k < 2 + room.cells.Count / 3; k++)
                    {
                        for (int attempt = 0; attempt < NeonAttempts; attempt++)
                        {
                            Vector3 p = RandomInside(room.floor);
                            if (InBlocks(m, p, 1.5f) || m.airLines.Exists(r => r.Contains(new Vector2(p.x, p.z)))) break;
                            if (rnd.NextDouble() < 0.5 ? AddColumn(props, p, Rand(rnd, 0.35f, 0.6f), room.ceil - room.floor, rnd)
                                : AddBigSphere(props, p, Rand(rnd, 0.6f, 1.2f), room.floor, room.ceil, rnd)) break;
                        }
                    }
                    break;
                case RoomStyle.Columns:
                    for (int k = 0; k < room.cells.Count; k++)
                    {
                        for (int attempt = 0; attempt < NeonAttempts; attempt++)
                        {
                            Vector3 p = RandomInside(room.floor);
                            // Une colonne monte jusqu'au plafond : elle couperait un tube aérien.
                            if (m.airLines.Exists(r => r.Contains(new Vector2(p.x, p.z))) || NearStatue(p)) break;
                            if (AddColumn(props, p, Rand(rnd, 0.35f, 0.6f), room.ceil - room.floor, rnd)) break;
                        }
                    }
                    break;
                case RoomStyle.Spheres:
                    for (int k = 0; k < 2 + room.cells.Count / 2; k++)
                    {
                        for (int attempt = 0; attempt < NeonAttempts; attempt++)
                        {
                            Vector3 p = RandomInside(room.floor);
                            float radius = Rand(rnd, 0.6f, Mathf.Min(1.8f, (room.ceil - room.floor) * 0.25f));
                            if (m.airLines.Exists(r => r.Contains(new Vector2(p.x, p.z))) || NearStatue(p)) break;
                            if (AddBigSphere(props, p, radius, room.floor, room.ceil, rnd)) break;
                        }
                    }
                    break;
                case RoomStyle.Chaotic:
                    AddPlatforms(props, m, room, minX, maxX, minZ, maxZ, rnd, spots);
                    break;
                case RoomStyle.Pit:
                    AddDepthDecor(props, m, room, rnd, spots);
                    break;
                default:
                    foreach (var c in room.cells)
                    {
                        Vector3 p = m.Center(c.x, c.y) + new Vector3(Rand(rnd, -1.3f, 1.3f), room.floor, Rand(rnd, -1.3f, 1.3f));
                        if (OnSteps(p, room.ceil) || NearStatue(p)) continue;
                        if (rnd.NextDouble() >= 0.6) AddEye(props, p + Vector3.down * 0.2f, Vector3.up, Rand(rnd, 0.9f, 1.4f));
                        else if (!m.airLines.Exists(r => r.Contains(new Vector2(p.x, p.z))))
                            for (int attempt = 0; attempt < NeonAttempts && !AddBlock(props, p, room.floor, room.ceil, rnd); attempt++) { }
                    }
                    break;
            }

            if (m.zone >= 2 && roomTerrain == TerrainKind.Echiquier)
                ceilingRooms.Add((room, minX, maxX, minZ, maxZ, center, room.statueHeight > 0f ? statueReach : 0f));

            // Pièces d'échecs, rares. V0.7.21 (11.2) : à partir de la Zone 2, cinq fois plus, posées sur le sol réel de la salle
            // (au fond d'une profondeur ou sur une plateforme en hauteur), 10 % plus grosses (+50 à +150 % de volume), 10 % à
            // l'envers, collées au plafond ; jamais devant une porte ou un couloir, près d'un escalier, sur un pont, près d'un toboggan
            // ni dans un tunnel.
            if (room.chess)
            {
                // V0.7.22 : à partir de la Zone 2, les 40 pièces de la zone sont réparties après coup entre ces salles.
                if (m.zone >= 2) chessRooms.Add((room, minX, maxX, minZ, maxZ, center, room.statueHeight > 0f ? statueReach : 0f));
                else
                {
                    int count = 1 + rnd.Next(3);
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 p = RandomInside(room.floor);
                        if (NearStatue(p) || NearNeon(p, p + Vector3.up * 1.8f, 0.7f)) continue;
                        AddChessPiece(props, Pick(rnd, ChessPieces), p, rnd);
                        pieceSpots.Add(p);
                    }
                }
            }

            // Rambardes des escaliers de fosse (chapitre 10.3, V0.6.8).
            if (room.style == RoomStyle.Pit)
            {
                MeshBuilder rails = null;
                foreach (Stair s in room.stairs)
                {
                    if (!Railed(room, rnd)) continue;
                    AddDepthStairRails(rails ??= new MeshBuilder(), props, DepthOrigin(m, room), s);
                }
                if (rails != null) GameArt.MeshObject("Rambardes", props, rails.Build("Rambardes"), GameArt.CheckerWall);
            }

            for (int e = 0; e < 2; e++)
            {
                Vector2Int c = room.cells[rnd.Next(room.cells.Count)];
                AddEye(props, m.Center(c.x, c.y) + new Vector3(Rand(rnd, -1f, 1f), room.ceil, Rand(rnd, -1f, 1f)), Vector3.down, Rand(rnd, 0.8f, 1.5f));
            }
        }

        // V0.7.22 (11.2) : 40 pièces d'échecs par zone (hors salles uniques), réparties entre les salles d'échecs. 10 % plus grosses,
        // 10 % au plafond ; les tours, fous et dames noirs sont des Jetons Noirs (8.11) : au sol, à leur taille, au centre d'une case.
        // V0.7.23 (11.2) : 25 seulement si la zone contient une structure (Château ou Blockhaus).
        if (m.zone >= 2 && chessRooms.Count > 0)
        {
            yield return null;
            Physics.SyncTransforms();
            int placed = 0;
            // Tirage à part, refait après chaque pièce posée (hors Jetons Noirs).
            var giantRnd = new System.Random(rnd.Next());
            bool giant = IsGiant(m, giantRnd);
            int wanted = m.structure != null ? GameRules.ChessPiecesWithStructure : GameRules.ChessPiecesPerZone;
            for (int attempt = 0; attempt < wanted * 15 && placed < wanted; attempt++)
            {
                var cr = chessRooms[rnd.Next(chessRooms.Count)];
                Vector3 p = new Vector3(Rand(rnd, cr.minX, cr.maxX), cr.room.floor, Rand(rnd, cr.minZ, cr.maxZ));
                if (cr.statueReach > 0f && Flat(p - cr.center) < cr.statueReach) continue;
                string model = Pick(rnd, ChessPieces);
                bool white = rnd.NextDouble() < 0.5;
                bool jeton = !white && JetonModel(model);
                float scale = 1f;
                bool hanging = false;
                if (jeton) p = SnapToSquare(p);
                else
                {
                    scale = rnd.NextDouble() < ChessBigChance ? Mathf.Pow(Rand(rnd, 1.5f, 2.5f), 1f / 3f) : 1f;
                    hanging = rnd.NextDouble() < ChessCeilingChance;
                }
                if (giant && !jeton)
                {
                    giant = false;
                    if (TryGiantPiece(m, props, chessRooms, model, white, hanging, giantRnd, spots))
                    {
                        placed++;
                        giant = IsGiant(m, giantRnd);
                        continue;
                    }
                }
                if (!ChessSpot(m, cr.room, p, scale, hanging, out Vector3 at)) continue;
                var piece = AddChessPiece(props, model, at, rnd, scale, hanging, white);
                if (piece == null) continue;
                if (jeton) MakeJeton(m, piece, model);
                else giant = IsGiant(m, giantRnd);
                if (!hanging) pieceSpots.Add(at);
                placed++;
                Physics.SyncTransforms();
            }
        }
        // V0.8.9 : pièces d'échecs décoratives collées au plafond des salles de l'Échiquier (Zone 2 et suivantes), à l'envers : une
        // par tranche de 4 cellules de la salle (1 à 4), là où l'on passe dessous sans se cogner (ChessSpot).
        if (ceilingRooms.Count > 0)
        {
            yield return null;
            Physics.SyncTransforms();
            var ceilRnd = new System.Random(rnd.Next());
            // Pièces géantes à poser : un tirage par pièce ; une salle trop basse les laisse à la suivante.
            var giantRnd = new System.Random(ceilRnd.Next());
            int giants = 0;
            foreach (var cr in ceilingRooms)
            {
                bool tried = false;
                int wanted = Mathf.Clamp(cr.room.cells.Count / CeilingPieceCells, 1, CeilingPiecesMax), placed = 0;
                for (int attempt = 0; attempt < wanted * 10 && placed < wanted; attempt++)
                {
                    Vector3 p = new Vector3(Rand(ceilRnd, cr.minX, cr.maxX), cr.room.floor, Rand(ceilRnd, cr.minZ, cr.maxZ));
                    if (cr.statueReach > 0f && Flat(p - cr.center) < cr.statueReach) continue;
                    string model = Pick(ceilRnd, ChessPieces);
                    float scale = ceilRnd.NextDouble() < ChessBigChance ? Mathf.Pow(Rand(ceilRnd, 1.5f, 2.5f), 1f / 3f) : 1f;
                    if (giants > 0 && !tried)
                    {
                        tried = true;
                        var here = new List<(Room, float, float, float, float, Vector3, float)> { cr };
                        if (TryGiantPiece(m, props, here, model, ceilRnd.NextDouble() < 0.5, true, giantRnd, spots))
                        {
                            placed++;
                            giants--;
                            if (IsGiant(m, giantRnd)) giants++;
                            continue;
                        }
                    }
                    if (!ChessSpot(m, cr.room, p, scale, true, out Vector3 at)) continue;
                    if (AddChessPiece(props, model, at, ceilRnd, scale, true) == null) continue;
                    placed++;
                    if (IsGiant(m, giantRnd)) giants++;
                    Physics.SyncTransforms();
                }
            }
        }

        neonSpots.Clear();
        ReleaseEyes();

        // Aucun monticule sous une pièce d'échecs.
        spots.RemoveAll(s => pieceSpots.Exists(q => Flat(s - q) < 1.1f && Mathf.Abs(s.y - q.y) < 1.5f));

        // Chapitre 10.3 : rien dans les plateformes pleines ni leurs escaliers ; une étoile reçoit aussi un monticule par défaut.
        spots.RemoveAll(s => InBlocks(m, s, 0.7f));
        foreach (Star star in m.stars) if (!star.used) spots.Add(star.pos);

        // Pas de monticule près d'un Laser : creuser ne doit jamais l'allumer.
        spots.RemoveAll(s => lasers.Exists(l => Laser.DistancePointSegment(s, l.a, l.b) <= GameRules.LaserTriggerDistance));
        // Ni sur un escalier, ni sous une plateforme (décor tout juste posé : on synchronise la physique avant de sonder).
        Physics.SyncTransforms();
        yield return null;
        // De la fin vers le début : l'ordre des emplacements restants ne change pas.
        for (int k = spots.Count - 1; k >= 0; k--)
        {
            if (k % SpotChecksPerStep == 0) yield return null;
            Vector2 flat = new Vector2(spots[k].x, spots[k].z);
            if (OnStairs(spots[k]) && !m.stairPlateaus.Exists(r => r.Contains(flat)) || UnderPlatform(spots[k]) || OverVoid(spots[k])
                || NearBulkyDecor(spots[k], MoundWidth * 0.5f)) spots.RemoveAt(k);
        }
    }

    // V0.8 (Note 02) : aucun monticule ni Super Monticule à côté d'un cube gris (Bloc), d'une colonne ou d'un escalier ; une colonne
    // ou un cube gris (même suspendu au plafond) n'est jamais au-dessus. 'halfWidth' : demi-largeur du monticule.
    const float BulkyGap = 0.5f;

    static bool NearBulkyDecor(Vector3 spot, float halfWidth)
    {
        if (Known(100017, out bool said))
            return said;
        learning++;
        said = NearBulkyDecorHere(spot, halfWidth);
        learning--;
        return Say(said, 100017);
    }

    static bool NearBulkyDecorHere(Vector3 spot, float halfWidth)
    {
        float r = halfWidth + BulkyGap;
        // Cubes gris et colonnes : sur toute la hauteur (un cube suspendu au plafond compte).
        foreach (var c in Physics.OverlapBox(spot + Vector3.up * 24.5f, new Vector3(r, 25f, r), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c.name == "Bloc" || c.transform.parent != null && c.transform.parent.name == "Colonne") return true;
        // Escaliers : à hauteur du monticule seulement (pas ceux d'un étage au-dessus).
        foreach (var c in Physics.OverlapBox(spot + Vector3.up * 1.2f, new Vector3(r, 1.4f, r), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            string n = c.name;
            if (n == "Rampe" || n.StartsWith("Escalier") || n.StartsWith("Palier") || n.StartsWith("Marche")) return true;
        }
        return false;
    }

    const int SpotChecksPerStep = 64;

    // Emprise d'un monticule (1,1 x 0,9 m) : un peu plus large, pour qu'il ne déborde pas sur l'obstacle.
    const float MoundClearance = 0.6f;

    // V0.7.6 (Note 02) : un bord du monticule (1,53 m de large) surplomberait un vide (bord d'une plateforme, d'une fosse) :
    // le sol doit être là, au même niveau, tout autour de l'emprise.
    static bool OverVoid(Vector3 spot)
    {
        if (Known(100018, out bool said))
            return said;
        learning++;
        said = OverVoidHere(spot);
        learning--;
        return Say(said, 100018);
    }

    static bool OverVoidHere(Vector3 spot)
    {
        float r = MoundWidth * 0.5f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            Vector3 probe = spot + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.point.y < spot.y - 0.2f) return true;
        }
        return false;
    }

    // Escalier sous ou à côté du monticule : sa collision (rampe) touche l'emprise.
    static bool OnStairs(Vector3 spot)
    {
        if (Known(100019, out bool said))
            return said;
        learning++;
        said = OnStairsHere(spot);
        learning--;
        return Say(said, 100019);
    }

    static bool OnStairsHere(Vector3 spot)
    {
        foreach (var c in Physics.OverlapSphere(spot + Vector3.up * 0.3f, MoundClearance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c.name == "Rampe") return true;
        return false;
    }

    // Plateforme au-dessus du monticule, quelle que soit sa hauteur. La sphère part juste au-dessus du sol : la plateforme
    // qui porte un monticule (objet au sommet) n'est pas comptée.
    static bool UnderPlatform(Vector3 spot)
    {
        if (Known(100020, out bool said))
            return said;
        learning++;
        said = UnderPlatformHere(spot);
        learning--;
        return Say(said, 100020);
    }

    static bool UnderPlatformHere(Vector3 spot)
    {
        foreach (var hit in Physics.SphereCastAll(spot + Vector3.up * (MoundClearance + 0.05f), MoundClearance, Vector3.up, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider.name == "Plateforme") return true;
        return false;
    }

    // Caisse contre le mur 'dir' d'une cellule de couloir, assez basse pour y sauter.
    static void AddCrate(Transform parent, Vector3 cellCenter, int dir, System.Random rnd)
    {
        Vector3 n = new Vector3(DI[dir], 0f, DJ[dir]);
        Vector3 along = new Vector3(DJ[dir], 0f, DI[dir]);
        var size = new Vector3(Rand(rnd, 0.9f, 1.3f), Rand(rnd, 0.65f, 0.8f), Rand(rnd, 0.9f, 1.3f));
        Vector3 p = cellCenter + n * (Cell * 0.5f - Wall * 0.5f - 0.7f) + along * Rand(rnd, -1.4f, 1.4f) + Vector3.up * (size.y * 0.5f);
        if (NearNeon(p, p + Vector3.up * (size.y * 0.5f), size.x * 0.7f)) return;
        var crate = GameArt.Prim(PrimitiveType.Cube, parent, p, size, GameArt.Lit("Crate", new Color(0.32f, 0.27f, 0.22f), GameArt.Noise("wood", 128, 0.7f, 0.25f, 3), 0.1f), true);
        crate.name = "Caisse";
        crate.transform.localRotation = Quaternion.Euler(0f, Rand(rnd, -12f, 12f), 0f);
    }

    // Profondeurs : un objet au fond de chacune, et quelques obstacles (blocs, colonnes, plateformes sur pilier) là où
    // il reste assez de place autour pour circuler, loin des escaliers.
    static void AddDepthDecor(Transform parent, Maze m, Room room, System.Random rnd, List<Vector3> spots)
    {
        int w = room.levels.GetLength(0), h = room.levels.GetLength(1);
        bool Roomy(Vector2Int c, float level)
        {
            for (int dx = -3; dx <= 3; dx++)
                for (int dz = -3; dz <= 3; dz++)
                {
                    int x = c.x + dx, z = c.y + dz;
                    if (x < 0 || z < 0 || x >= w || z >= h || room.stairCell[x, z] || room.bridgeCell[x, z] || Mathf.Abs(room.levels[x, z] - level) > 0.01f) return false;
                }
            return true;
        }

        // Poutres au damier noir et blanc (décor : les entités ne s'y engagent pas) ; un objet au milieu d'une passerelle ou d'une
        // poutre sur deux, à aller chercher au-dessus du vide.
        Vector3 o = DepthOrigin(m, room);
        var beams = new MeshBuilder();
        foreach (var (cells, beam) in room.bridges)
        {
            var center = new Vector3(o.x + cells.center.x * Sub, 0f, o.z + cells.center.y * Sub);
            if (beam)
            {
                var size = cells.width > cells.height ? new Vector3(cells.width * Sub, 0.4f, 0.35f) : new Vector3(0.35f, 0.4f, cells.height * Sub);
                Vector3 middle = center + Vector3.down * 0.2f;
                beams.Box(middle, size, 0.5f);
                var solid = new GameObject("Poutre");
                solid.transform.SetParent(parent, false);
                var box = solid.AddComponent<BoxCollider>();
                box.center = middle;
                box.size = size;
            }
            if (rnd.NextDouble() < 0.5) spots.Add(center);
        }
        if (!beams.IsEmpty) GameArt.MeshObject("Poutres", parent, beams.Build("Poutres"), GameArt.CheckerFloor);
        foreach (var (cells, level) in room.depths)
        {
            var floor = cells.FindAll(c => Mathf.Abs(room.levels[c.x, c.y] - level) < 0.01f && !room.stairCell[c.x, c.y]);
            if (floor.Count == 0) continue;
            spots.Add(SubCenter(m, room, floor[rnd.Next(floor.Count)]));

            var roomy = floor.FindAll(c => Roomy(c, level));
            int count = Mathf.Min(roomy.Count / 30, 1 + rnd.Next(3));
            for (int k = 0; k < count; k++)
            {
                Vector3 p = SubCenter(m, room, roomy[rnd.Next(roomy.Count)]);
                double kind = rnd.NextDouble();
                if (kind < 0.4) for (int attempt = 0; attempt < NeonAttempts && !AddBlock(parent, p, level, room.ceil, rnd); attempt++) { }
                else if (kind < 0.7 && !m.airLines.Exists(r => r.Contains(new Vector2(p.x, p.z)))) AddColumn(parent, p, Rand(rnd, 0.3f, 0.5f), room.ceil - level, rnd);
                else
                {
                    // Plateforme sur pilier, à portée de saut depuis le fond, avec un objet dessus.
                    float top = level + Rand(rnd, 0.6f, 0.8f);
                    var size = new Vector3(Rand(rnd, 1.2f, 1.8f), 0.25f, Rand(rnd, 1.2f, 1.8f));
                    var plat = GameArt.Prim(PrimitiveType.Cube, parent, new Vector3(p.x, top - size.y * 0.5f, p.z), size, GameArt.CheckerWall, true);
                    plat.name = "Plateforme";
                    plat.transform.localRotation = Quaternion.Euler(0f, Rand(rnd, -35f, 35f), 0f);
                    float hgt = top - size.y - level;
                    AddPillar(parent, new Vector3(p.x, level, p.z), hgt);
                    spots.Add(new Vector3(p.x, top, p.z));
                }
            }
        }
    }


    // Renvoie les extrémités du faisceau.
    static (Vector3 a, Vector3 b) AddLaser(Transform parent, Vector3 cellCenter, bool corridorAlongZ, System.Random rnd)
    {
        var go = new GameObject("Laser");
        go.transform.SetParent(parent, false);
        float inner = Cell * 0.5f - Wall * 0.5f;
        Vector3 across = corridorAlongZ ? Vector3.right : Vector3.forward;
        Vector3 offset = (corridorAlongZ ? Vector3.forward : Vector3.right) * Rand(rnd, -1.5f, 1.5f);
        float y = rnd.NextDouble() < 0.6 ? Rand(rnd, 0.25f, 0.45f) : Rand(rnd, 0.9f, 1.4f);
        Vector3 a = cellCenter + offset - across * inner + Vector3.up * y;
        Vector3 b = cellCenter + offset + across * inner + Vector3.up * y;

        Material metal = GameArt.Metal;
        Material tip = GameArt.Unlit("LaserTip", new Color(1f, 0.1f, 0.05f));
        var sparks = new ParticleSystem[2];
        int i = 0;
        foreach (var (p, dir) in new[] { (a, across), (b, -across) })
        {
            var emitter = GameArt.Prim(PrimitiveType.Cylinder, go.transform, p + dir * 0.06f, new Vector3(0.18f, 0.06f, 0.18f), metal);
            emitter.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            var t = GameArt.Prim(PrimitiveType.Sphere, go.transform, p + dir * 0.13f, Vector3.one * 0.07f, tip);
            t.name = "Embout";
            sparks[i++] = AddSparks(go.transform, p + dir * 0.15f, dir, rnd);
        }

        // Faisceau : cylindre (axe Y, 2 m de haut) entouré d'un halo plus large et diffus.
        float length = Vector3.Distance(a, b) - 0.2f;
        var beam = GameArt.Prim(PrimitiveType.Cylinder, go.transform, (a + b) * 0.5f, Vector3.one, GameArt.LaserBeam("LaserBeam", 2.2f, 2.5f));
        beam.name = "Faisceau";
        beam.transform.localRotation = Quaternion.FromToRotation(Vector3.up, across);
        beam.transform.localScale = new Vector3(0.035f, length * 0.5f, 0.035f);
        beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var glow = GameArt.Prim(PrimitiveType.Cylinder, beam.transform, Vector3.zero, new Vector3(3.2f, 1f, 3.2f), GameArt.LaserBeam("LaserGlow", 0.7f, 1.2f));
        glow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.AddComponent<Laser>().Init(a, b, beam, sparks);
        return (a, b);
    }

    // Gerbe d'étincelles d'un embout ('dir' : vers le faisceau). Ne s'active que quand le laser s'allume.
    static ParticleSystem AddSparks(Transform parent, Vector3 pos, Vector3 dir, System.Random rnd)
    {
        var go = new GameObject("Etincelles");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.LookRotation(dir);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.35f, 0.08f));
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        main.flipRotation = 0f;

        // Crépitement irrégulier : un filet continu plus des petites salves.
        var emission = ps.emission;
        emission.rateOverTime = 14f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.1f, 3, 7, 3, 0.25f + (float)rnd.NextDouble() * 0.2f),
        });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 55f;
        shape.radius = 0.02f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.25f, 0.05f), 0.6f), new GradientColorKey(new Color(0.6f, 0.05f, 0f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        // Rebond sur le sol et les murs.
        var collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.quality = ParticleSystemCollisionQuality.Low;
        collision.bounce = 0.35f;
        collision.dampen = 0.4f;
        collision.lifetimeLoss = 0.3f;
        collision.radiusScale = 0.5f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 1.5f;
        renderer.sharedMaterial = GameArt.Spark;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    // Labyrinthe plus sombre, plus terrifiant : néons affaiblis et de portée réduite.
    const float LampDim = 0.55f, LampReach = 0.8f;

    // Néon fixé au plafond ('ceilingPos' : point du plafond).
    static FlickerLight AddLamp(Transform parent, Vector3 ceilingPos, float range, float intensity, System.Random rnd)
    {
        intensity *= LampDim;
        range *= LampReach;
        var go = new GameObject("Lampe");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = ceilingPos + Vector3.down * 0.05f;
        var bulb = GameArt.Prim(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.9f, 0.05f, 0.25f), GameArt.Unlit("Neon", new Color(1f, 1f, 0.97f)));
        var glows = NeonGlows(go.transform, Quaternion.identity, 0.9f, 0.25f, 0.05f - CeilingDrop, true, GameArt.NeonGlow);
        var l = AddLight(go.transform, Vector3.down * 0.4f, new Color(0.85f, 0.87f, 0.9f), intensity, range);
        var lamp = go.AddComponent<FlickerLight>();
        lamp.Init(l, bulb.GetComponent<Renderer>(), rnd.NextDouble() < 0.45, glows);
        return lamp;
    }

    // Très nombreux et purement visuels : construits sur les images suivantes, pour ne pas figer le jeu à la création d'une zone.
    static void AddEye(Transform parent, Vector3 pos, Vector3 normal, float size)
    {
        if (NearNeon(pos, pos, size * EyeReach)) return;
        if (heldEyes != null) heldEyes.Add((parent, pos, normal, size));
        else QueueEye(parent, pos, normal, size);
    }

    // Aucun œil dans un cube de béton gris (Bloc) : les yeux d'une zone attendent que tous ses cubes soient posés (heldEyes, null en
    // dehors de Decorate), et ceux qui en touchent un ne sont pas construits.
    static List<(Transform parent, Vector3 pos, Vector3 normal, float size)> heldEyes;
    static readonly List<Transform> greyBlocks = new List<Transform>();

    static void ReleaseEyes()
    {
        var eyes = heldEyes;
        heldEyes = null;
        foreach (var e in eyes)
            if (e.parent != null && !InGreyBlock(e.parent.TransformPoint(e.pos), e.size * EyeReach)) QueueEye(e.parent, e.pos, e.normal, e.size);
    }

    // Une sphère (monde) touche-t-elle un cube gris, même penché ?
    static bool InGreyBlock(Vector3 center, float radius)
    {
        if (Known(100021, out bool said))
            return said;
        learning++;
        said = InGreyBlockHere(center, radius);
        learning--;
        return Say(said, 100021);
    }

    static bool InGreyBlockHere(Vector3 center, float radius)
    {
        foreach (Transform b in greyBlocks)
        {
            if (b == null) continue;
            Vector3 p = b.InverseTransformPoint(center);
            var nearest = new Vector3(Mathf.Clamp(p.x, -0.5f, 0.5f), Mathf.Clamp(p.y, -0.5f, 0.5f), Mathf.Clamp(p.z, -0.5f, 0.5f));
            if ((b.TransformPoint(nearest) - center).sqrMagnitude < radius * radius) return true;
        }
        return false;
    }

    static void QueueEye(Transform parent, Vector3 pos, Vector3 normal, float size)
    {
        if (floorEyes != null && normal.y > 0.5f && parent != null) floorEyes.Add(parent.TransformPoint(pos));
        if (zoneEyes != null)
        {
            zoneEyes.Add((parent, pos, normal, size));
            return;
        }
        WorldStreamer.Enqueue(() =>
        {
            if (parent == null) return;
            // V0.8.9 : dernier garde-fou : un œil de mur ou de sol sans surface derrière lui (ouverture, fosse, rampe en contrebas)
            // n'est pas construit, pour qu'aucun ne flotte dans le vide. (Les plafonds n'ont pas toujours de collision : pas de test.)
            if (!EyeHasSurface(parent, pos, normal)) return;
            BuildEye(parent, pos, normal, size);
        });
    }

    static void BuildEye(Transform parent, Vector3 pos, Vector3 normal, float size)
    {
        var go = new GameObject("Oeil");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.LookRotation(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up);
        go.transform.localScale = Vector3.one * size;

        // Un mur n'a que 30 cm d'épaisseur : rien ne s'enfonce de plus de 16 cm (œil de 1,1 m).
        Mesh sphere = GameArt.EyeShell;
        // Orbite sombre et paupières veinées autour du globe.
        var socket = GameArt.MeshObject("Orbite", go.transform, sphere, GameArt.Lit("EyeSocket", new Color(0.12f, 0.12f, 0.12f), GameArt.Noise("concrete", 128, 0.75f, 0.2f, 11), 0.1f));
        socket.transform.localScale = new Vector3(1.35f, 1.15f, 0.55f);
        socket.transform.localPosition = Vector3.back * 0.05f;

        var ball = new GameObject("Globe").transform;
        ball.SetParent(go.transform, false);
        ball.localPosition = Vector3.forward * 0.05f;
        // Le blanc (uni) ne tourne pas avec le regard : son dos aplati reste dans le mur.
        var white = GameArt.MeshObject("Blanc", go.transform, sphere, GameArt.Lit("EyeWhite", Color.white, GameArt.EyeSclera(), 0.85f));
        white.transform.localPosition = ball.localPosition;
        var iris = GameArt.MeshObject("Iris", ball, GameArt.TinySphere, GameArt.Lit("EyeIris", new Color(0.45f, 0.47f, 0.45f), GameArt.Noise("iris", 64, 0.6f, 0.4f, 21), 0.9f));
        // (Un peu en avant : en glissant sur le blanc, qui ne tourne pas, ils n'en laissent percer aucun sommet.)
        iris.transform.localPosition = new Vector3(0f, 0f, 0.435f);
        iris.transform.localScale = new Vector3(0.46f, 0.46f, 0.22f);
        // V0.9.2 (3.7, effet 5) : la pupille grandit et se déforme quand le joueur manque de sérénité (shader SlimePupil).
        var pupil = GameArt.MeshObject("Pupille", ball, GameArt.PupilMesh, GameArt.SlimePupil);
        pupil.transform.localPosition = new Vector3(0f, 0f, 0.505f);
        pupil.transform.localScale = new Vector3(0.24f, 0.24f, 0.1f);

        var lid = GameArt.MeshObject("Paupiere", go.transform, sphere, GameArt.Lit("EyeLid", new Color(0.2f, 0.19f, 0.19f), null, 0.1f));
        lid.transform.localPosition = ball.localPosition;
        lid.SetActive(false);

        go.AddComponent<Eye>().Init(ball, lid.transform);
        AddMiasma(go.transform, size);
    }

    // V0.9.2 (3.7, effet 4) : miasme noir autour de l'œil, visible sous 50 de sérénité (shader Miasma, SerenityFx). Il ne déborde pas
    // de la paroi : sa taille s'arrête là où la surface manque autour de l'œil (bord d'un mur, ouverture, angle).
    const float MiasmaMinScale = 0.35f;

    static void AddMiasma(Transform eye, float size)
    {
        Material material = GameArt.Miasma;
        if (material == null) return;
        Vector3 center = eye.position, normal = eye.forward, up = eye.up, right = eye.right;
        float reach = GameArt.MiasmaReach * size, allowed = reach;
        // (Les plafonds n'ont pas toujours de collision : un œil au plafond garde un petit miasme.)
        if (normal.y < -0.5f) allowed = reach * MiasmaMinScale;
        else
            for (int k = 0; k < 8; k++)
            {
                float angle = k * Mathf.PI * 0.25f;
                Vector3 dir = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                for (float f = 0.4f; f <= 1.001f; f += 0.2f)
                {
                    Vector3 p = center + dir * (reach * f) + normal * 0.25f;
                    bool surface = Physics.Raycast(p, -normal, out RaycastHit hit, 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && Vector3.Dot(hit.normal, normal) > 0.9f;
                    if (surface) continue;
                    allowed = Mathf.Min(allowed, reach * (f - 0.2f));
                    break;
                }
            }
        float scale = allowed / reach;
        if (scale < MiasmaMinScale) return;
        int variant = Mathf.Abs(Mathf.RoundToInt(center.x * 7.3f + center.z * 3.1f + center.y * 5.7f)) % GameArt.MiasmaVariants;
        var go = GameArt.MeshObject("Miasme", eye, GameArt.MiasmaMesh(variant), material);
        go.transform.localScale = Vector3.one * scale;
        var r = go.GetComponent<MeshRenderer>();
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        SerenityFx.RegisterMiasma(r);
    }

    // Pièce d'échecs (modèle Meshy) de la taille d'un joueur, en noir ou blanc astiqué.
    // V0.7.21 (11.2) : à partir de la Zone 2, 10 % plus grosses, 10 % au plafond. V0.7.22 : 40 pièces par zone (avant : cinq fois plus
    // qu'en Zone 1), hors salles uniques ; ni les Jetons Noirs ni les salles uniques ne sont concernés par ces 10 %.
    const double ChessBigChance = 0.1, ChessCeilingChance = 0.1;
    // V0.8.9 : pièces au plafond des salles de l'Échiquier : une par tranche de 'CeilingPieceCells' cellules, au plus 'CeilingPiecesMax'.
    const int CeilingPieceCells = 4, CeilingPiecesMax = 4;

    // Emplacement d'une pièce d'échecs autour de 'p' (x, z) : sur le sol réel de la salle (fond d'une profondeur, dessus d'une
    // plateforme), ou contre le plafond au-dessus ('hanging', la base de la pièce en 'at'). Refusé près d'une ouverture de la salle,
    // d'un escalier, d'un pont, d'un toboggan ou d'un tunnel, ou si la pièce toucherait un autre décor.
    static bool ChessSpot(Maze m, Room room, Vector3 p, float scale, bool hanging, out Vector3 at)
    {
        at = default;
        if (Known(100022, out bool said))
        {
            if (said) at = Say(at, 100022);
            return said;
        }
        learning++;
        said = ChessSpotHere(m, room, p, scale, hanging, out at);
        learning--;
        said = Say(said, 100022);
        if (said) at = Say(at, 100022);
        return said;
    }

    static bool ChessSpotHere(Maze m, Room room, Vector3 p, float scale, bool hanging, out Vector3 at)
    {
        at = p;
        float height = 1.8f * scale, radius = 0.4f * scale;
        var cell = new Vector2Int(Mathf.FloorToInt((p.x - m.origin.x) / Cell), Mathf.FloorToInt((p.z - m.origin.z) / Cell));
        if (m.RoomAt(cell.x, cell.y) != room || m.keepClear.Contains(cell) || NearOpening(m, room, cell, p)) return false;
        Vector2 flat = new Vector2(p.x, p.z);
        if (InBlocks(m, p, 1.5f) || m.airLines.Exists(r => r.Contains(flat)) || m.deckBlocks.Exists(r => r.Contains(flat))) return false;
        foreach (var kv in m.shafts) if (ShaftRect(m, kv.Key, kv.Value).Contains(flat)) return false;
        // Profondeurs : loin des escaliers et des passerelles (grille fine de la salle).
        if (room.levels != null && room.stairCell != null && room.bridgeCell != null)
        {
            Vector3 o = DepthOrigin(m, room);
            int fx = Mathf.FloorToInt((p.x - o.x) / Sub), fz = Mathf.FloorToInt((p.z - o.z) / Sub), reach = Mathf.CeilToInt((2f + radius) / Sub);
            for (int dx = -reach; dx <= reach; dx++)
                for (int dz = -reach; dz <= reach; dz++)
                {
                    int x = fx + dx, z = fz + dz;
                    if (x < 0 || z < 0 || x >= room.stairCell.GetLength(0) || z >= room.stairCell.GetLength(1)) continue;
                    if (room.stairCell[x, z] || room.bridgeCell[x, z]) return false;
                }
        }
        // Sol réel sous le point (la surface la plus haute sous le plafond de la salle).
        float top = room.ceil - 0.1f;
        if (!Physics.Raycast(new Vector3(p.x, top, p.z), Vector3.down, out RaycastHit floorHit, top - room.floor + room.pitDepth + 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        if (floorHit.normal.y < 0.95f || ChessForbidden(floorHit.collider)) return false;
        float floorY = floorHit.point.y;
        if (hanging)
        {
            if (!Physics.Raycast(new Vector3(p.x, floorY + 0.2f, p.z), Vector3.up, out RaycastHit ceilHit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (ceilHit.normal.y > -0.95f || ChessForbidden(ceilHit.collider)) return false;
            // Assez haut pour passer dessous (2,2 m sous la pièce).
            if (ceilHit.point.y - height - floorY < 2.2f) return false;
            at = new Vector3(p.x, ceilHit.point.y, p.z);
            Vector3 c = at + Vector3.down * (height * 0.5f);
            if (Physics.CheckCapsule(c + Vector3.up * (height * 0.5f - radius - 0.05f), c - Vector3.up * (height * 0.5f - radius), radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        }
        else
        {
            if (top - floorY < height + 0.3f) return false;
            at = new Vector3(p.x, floorY, p.z);
            if (Physics.CheckCapsule(at + Vector3.up * (radius + 0.05f), at + Vector3.up * (height - radius), radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
        }
        if (NearNeon(hanging ? at + Vector3.down * height : at, hanging ? at : at + Vector3.up * height, 0.7f * scale)) return false;
        if (NearGiant(at, ChessRadius * scale, hanging ? at.y - height : at.y, hanging ? at.y : at.y + height)) return false;
        // Rien de ce qu'on doit laisser libre aux alentours (escaliers, ponts, toboggans, tunnels).
        foreach (var col in Physics.OverlapSphere(new Vector3(p.x, floorY + 1f, p.z), 2.5f + radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            if (ChessForbidden(col)) return false;
        if (hanging)
            foreach (var col in Physics.OverlapSphere(at + Vector3.down * (height * 0.5f), 2.5f + radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                if (ChessForbidden(col)) return false;
        return true;
    }

    // V0.7.22 (8.11) : un Jeton Noir ne passe ni sur un escalier, ni sur un pont, un toboggan ou dans un tunnel.
    public static bool JetonForbidden(Collider col) => ChessForbidden(col);

    // Collision d'un escalier, d'un pont (suspendu ou de fosse), d'un toboggan ou d'un tunnel.
    static bool ChessForbidden(Collider col)
    {
        for (Transform t = col.transform; t != null; t = t.parent)
        {
            string n = t.name;
            if (n == "Rampe" || n.StartsWith("Toboggan") || n.StartsWith("PontSuspendu") || n.StartsWith("Passerelle") || n.StartsWith("Poutre")
                || n.StartsWith("Tunnel") || n.StartsWith("Tube") || n.StartsWith("Escalier") || n.StartsWith("Palier")) return true;
        }
        return false;
    }

    // V0.7.21 (11.2) : 'scale' grossit la pièce ; 'hanging' : à l'envers, sa base collée au plafond en 'pos'.
    // V0.7.22 : 'white' impose la couleur (salles uniques, Jetons Noirs) ; null : au hasard.
    static GameObject AddChessPiece(Transform parent, string model, Vector3 pos, System.Random rnd, float scale = 1f, bool hanging = false, bool? white = null)
    {
        var holder = GameArt.SpawnModel("Decor/" + model, parent, 1.8f);
        if (holder == null) return null;
        holder.name = "Echecs_" + model;
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(hanging ? 180f : 0f, Rand(rnd, 0f, 360f), 0f);
        holder.transform.localScale *= scale;
        bool isWhite = white ?? rnd.NextDouble() < 0.5;
        Material mat = isWhite ? GameArt.Lit("ChessWhite", new Color(0.9f, 0.9f, 0.88f), null, 0.85f)
                             : GameArt.Lit("ChessBlack", new Color(0.04f, 0.04f, 0.045f), null, 0.85f);
        foreach (var r in holder.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int k = 0; k < mats.Length; k++) mats[k] = mat;
            r.sharedMaterials = mats;
        }
        var col = holder.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.height = 1.8f;
        col.radius = 0.32f;
        return holder;
    }

    // Colonne noir et blanc du sol au plafond.
    // V0.7.22 : colonnes déjà posées dans la zone en cours de décor (centre, rayon des bagues) : deux colonnes ne se chevauchent plus
    // (leurs bagues noires et blanches, au même niveau, scintillaient l'une dans l'autre).
    static readonly List<(Vector3 pos, float radius, float height)> placedColumns = new List<(Vector3, float, float)>();
    const float ColumnRing = 1.3f, ColumnGap = 0.15f;

    // Faux : refusée, trop près d'un néon ou d'un câble.
    static bool AddColumn(Transform parent, Vector3 pos, float radius, float height, System.Random rnd)
    {
        if (NearNeon(pos, pos + Vector3.up * height, radius * ColumnRing) || NearCable(pos, radius * ColumnRing, pos.y, pos.y + height)) return false;
        foreach (var (p, r, h) in placedColumns)
            if (p.y < pos.y + height && pos.y < p.y + h && Flat(p - pos) < (r + radius) * ColumnRing + ColumnGap) return true;
        placedColumns.Add((pos, radius, height));
        var go = new GameObject("Colonne");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        chalkColumns.Add((go.transform, radius, height));
        bool dark = rnd.NextDouble() < 0.5;
        Material shaft = dark ? GameArt.Lit("ColumnBlack", new Color(0.05f, 0.05f, 0.05f), null, 0.85f) : GameArt.Lit("ColumnWhite", new Color(0.88f, 0.88f, 0.86f), null, 0.8f);
        Material ring = dark ? GameArt.Lit("ColumnWhite", new Color(0.88f, 0.88f, 0.86f), null, 0.8f) : GameArt.Lit("ColumnBlack", new Color(0.05f, 0.05f, 0.05f), null, 0.85f);
        // V0.7.25 (passe glitchs) : le fût s'arrête 1 cm dans chaque anneau (avant : ses bouts et ceux des anneaux, dans le même plan,
        // scintillaient vus de dessous, au bord d'une fosse).
        GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(radius * 2f, height * 0.5f - 0.01f, radius * 2f), shaft, true);
        GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.15f, 0f), new Vector3(radius * 2.6f, 0.15f, radius * 2.6f), ring);
        GameArt.Prim(PrimitiveType.Cylinder, go.transform, new Vector3(0f, height - 0.15f, 0f), new Vector3(radius * 2.6f, 0.15f, radius * 2.6f), ring);
        return true;
    }

    // Note 05 de la Direction Artistique (V0.4.7) : une sphère du terrain sans collision reçoit une matière fantomatique,
    // légèrement transparente (noire ou blanche selon sa teinte), pour qu'on devine qu'on peut la traverser. Les petites sphères
    // (embouts des Lasers) et les objets interactifs gardent la leur.
    static void MarkIntangibleSpheres(Transform root)
    {
        Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh != sphere || mf.transform.lossyScale.x < 0.3f || mf.GetComponentInParent<Interactable>() != null) continue;
            var col = mf.GetComponent<Collider>();
            if (col != null && col.enabled && !col.isTrigger) continue;
            var r = mf.GetComponent<Renderer>();
            if (r == null) continue;
            bool dark = r.sharedMaterial == null || r.sharedMaterial.color.grayscale < 0.5f;
            r.sharedMaterial = GameArt.Translucent(dark);
        }
    }

    // Les sphères fantomatiques de la zone, reconnues à leur matière : les traverser en arrache une volute de fumée (GhostSpheres).
    // Avant la fusion du décor, qui coupe leur affichage.
    static void RegisterGhostSpheres(Transform root)
    {
        Material black = GameArt.Translucent(true), white = GameArt.Translucent(false);
        GhostSpheres ghosts = null;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material mat = r.sharedMaterial;
            if (mat != black && mat != white) continue;
            if (ghosts == null) ghosts = root.gameObject.AddComponent<GhostSpheres>();
            ghosts.Add(r.transform, mat);
        }
    }

    // Grande sphère posée (à moitié enfoncée dans le sol) ou suspendue au plafond : fantomatique, noire ou blanche, sans
    // collision (on la traverse, et les Balises se voient à travers).
    // Faux : refusée, trop près d'un néon.
    static bool AddBigSphere(Transform parent, Vector3 pos, float radius, float floor, float ceil, System.Random rnd)
    {
        Material mat = GameArt.Translucent(rnd.NextDouble() < 0.5);
        bool hanging = ceil - floor > 5f && rnd.NextDouble() < 0.5;
        float y = hanging ? Rand(rnd, floor + 2.6f + radius, ceil - radius - 0.3f) : floor + radius * Rand(rnd, 0.3f, 0.9f);
        var middle = new Vector3(pos.x, y, pos.z);
        if (NearNeon(middle, middle, radius) || hanging && NearNeon(middle, new Vector3(pos.x, ceil, pos.z), 0.02f)) return false;
        var sphere = GameArt.Prim(PrimitiveType.Sphere, parent, middle, Vector3.one * radius * 2f, mat);
        sphere.name = "Sphere";
        if (hanging)
        {
            float cable = ceil - (y + radius);
            GameArt.Prim(PrimitiveType.Cylinder, parent, new Vector3(pos.x, y + radius + cable * 0.5f, pos.z), new Vector3(0.04f, cable * 0.5f, 0.04f), GameArt.Metal);
        }
        return true;
    }

    // Plus haut terrain atteignable par un escalier : sommets des plateformes des architectures évolutives et planchers des
    // salles surélevées (une cellule dégagée de tout décor). À égalité, la plateforme l'emporte.
    static void PlaceSecretCorpse(Maze m, Transform root)
    {
        Physics.SyncTransforms();
        bool found = false;
        (Vector3 top, float yaw, float size) best = default;
        foreach (var perch in m.perches)
            if (!found || perch.top.y > best.top.y) { best = perch; found = true; }
        foreach (Room room in m.rooms)
        {
            if (room.plain || room.style == RoomStyle.Template || room.style == RoomStyle.Chaotic || room.style == RoomStyle.Pit) continue;
            if (room.floor <= 0.5f || found && room.floor <= best.top.y) continue;
            foreach (Vector2Int c in room.cells)
            {
                if (m.Reserved(c.x, c.y)) continue;
                Vector3 top = m.Center(c.x, c.y);
                top.y = room.floor;
                // Le corps (environ 2,5 x 1 m) doit tenir sans toucher un décor, un escalier ou une trémie.
                if (Say(Physics.CheckBox(top + Vector3.up * 1f, new Vector3(0.7f, 0.9f, 1.5f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                    continue;
                if (!Say(Physics.Raycast(top + Vector3.up * 0.5f, Vector3.down, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                    continue;
                best = (top, 0f, 2f);
                found = true;
                break;
            }
        }
        if (found) SecretCorpse.Build(root, best.top, best.yaw, best.size);
    }

    // Salle chaotique : plateformes en escalier, de travers, à atteindre en sautant. L'objet le plus haut est au sommet.
    static void AddPlatforms(Transform parent, Maze m, Room room, float minX, float maxX, float minZ, float maxZ, System.Random rnd, List<Vector3> spots)
    {
        Material mat = GameArt.CheckerWall;
        Material pillar = GameArt.Concrete;
        int count = 4 + rnd.Next(3) + room.cells.Count / 3;
        if (room.gallery)
        {
            minX += GalleryChaoticInset; maxX -= GalleryChaoticInset;
            minZ += GalleryChaoticInset; maxZ -= GalleryChaoticInset;
        }
        Vector3 p = new Vector3(Rand(rnd, minX, maxX), room.floor, Rand(rnd, minZ, maxZ));
        float top = room.floor;
        float lastYaw = 0f, lastSize = 1.3f;
        // Note 01 du chapitre 10.3 : dans les très hautes salles, plus de petites plateformes volantes au-dessus de 5 m.
        float maxTop = room.ceil > TallRoom ? ThinPlatformLevel : room.ceil - 2.4f;
        for (int k = 0; k < count; k++)
        {
            float previous = top;
            top = Mathf.Min(top + Rand(rnd, 0.6f, 0.85f), maxTop);
            // V0.7.22 : la hauteur maximale atteinte, les plateformes suivantes se posaient toutes au même niveau, les unes dans les autres
            // (leurs dessus se confondaient et scintillaient) : la série s'arrête là.
            if (k > 0 && top - previous < 0.3f) break;
            var size = new Vector3(Rand(rnd, 1.3f, 2f), 0.25f, Rand(rnd, 1.3f, 2f));
            var plat = GameArt.Prim(PrimitiveType.Cube, parent, new Vector3(p.x, top - size.y * 0.5f, p.z), size, mat, true);
            plat.name = "Plateforme";
            plat.transform.localRotation = Quaternion.Euler(0f, Rand(rnd, -35f, 35f), 0f);
            lastYaw = plat.transform.localEulerAngles.y;
            lastSize = Mathf.Min(size.x, size.z);
            // Certaines reposent sur un pilier, les autres flottent.
            if (rnd.NextDouble() < 0.5)
            {
                float hgt = top - size.y - room.floor;
                if (hgt > 0.1f) AddPillar(parent, new Vector3(p.x, room.floor, p.z), hgt);
            }

            // Prochaine plateforme : un saut plus loin, en restant dans la salle.
            float angle = Rand(rnd, 0f, Mathf.PI * 2f);
            float dist = Rand(rnd, 1.9f, 2.5f);
            Vector3 next = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * dist;
            if (next.x < minX || next.x > maxX) next.x = p.x - (next.x - p.x);
            if (next.z < minZ || next.z > maxZ) next.z = p.z - (next.z - p.z);
            next.x = Mathf.Clamp(next.x, minX, maxX);
            next.z = Mathf.Clamp(next.z, minZ, maxZ);
            if (k < count - 1) p = next;
        }
        // Objet à ramasser au sommet (accès difficile).
        spots.Add(new Vector3(p.x, top, p.z));
        // V0.7.11 (17.3) : le sommet, atteint en sautant, compte parmi les endroits où peut gésir le cadavre de la Zone 3.
        m.perches.Add((new Vector3(p.x, top, p.z), lastYaw, lastSize));
        // Quelques blocs renversés au sol.
        for (int k = 0, attempt = 0; k < 2 && attempt < 2 * NeonAttempts; attempt++)
        {
            var size = new Vector3(Rand(rnd, 0.8f, 1.6f), Rand(rnd, 0.6f, 1.4f), Rand(rnd, 0.8f, 1.6f));
            var at = new Vector3(Rand(rnd, minX, maxX), room.floor + size.y * 0.4f, Rand(rnd, minZ, maxZ));
            float around = size.magnitude * 0.5f;
            if (NearNeon(at, at, around) || NearCable(at, around, at.y - around, at.y + around)) continue;
            k++;
            var block = GameArt.Prim(PrimitiveType.Cube, parent, at, size, pillar, true);
            block.name = "Bloc";
            block.transform.localRotation = Quaternion.Euler(Rand(rnd, -25f, 25f), Rand(rnd, 0f, 360f), Rand(rnd, -25f, 25f));
            greyBlocks.Add(block.transform);
        }
    }

    // ================= Architectures évolutives (chapitre 10.3, V0.6.3) =================
    // Interprétation des quatre schémas du GDD. Plateformes pleines jusqu'au sol, chacune avec son escalier : elles font partie
    // du bâti, les créatures y montent (la grille des entités ne connaît qu'un sol par point). Les passerelles, qui
    // passent au-dessus du sol, restent du décor solide, réservés aux joueurs. Un pourtour de 3 m reste libre : aucune entrée
    // de la salle n'est jamais bouchée.

    const float TemplateChance = 0.5f, TemplateMinCeil = 6f, TemplateMargin = 3f, LevelLow = 1.6f, LevelHigh = 3f;
    const float StairWidth = 2.4f, StarRadius = 3.2f;
    const float BridgeWidth = 1.6f, BridgeDepth = 0.6f;
    const int PrismSides = 24;
    const float StatueChance = 0.5f, StatueMinHeight = 4f, StatueMaxHeight = 16f, StatueHeadroom = 2.1f, StatueFootprint = 0.36f, StatueAisle = 5f;

    internal class Star { public Vector3 pos; public Room room; public bool used; }

    struct TemplatePlatform { public float u, v, a, b, level; public bool round, star; }

    static TemplatePlatform P(float u, float v, float a, float b, float level, bool round = false, bool star = false) =>
        new TemplatePlatform { u = u, v = v, a = a, b = b, level = level, round = round, star = star };

    static readonly TemplatePlatform[][] Templates =
    {
        new[] { P(0.2f, 0.78f, 0.18f, 0.18f, LevelHigh, true, true), P(0.82f, 0.8f, 0.14f, 0.16f, LevelHigh), P(0.5f, 0.22f, 0.22f, 0.16f, LevelLow) },
        new[] { P(0.24f, 0.76f, 0.2f, 0.2f, LevelHigh), P(0.76f, 0.76f, 0.14f, 0.14f, LevelHigh, true, true), P(0.76f, 0.24f, 0.16f, 0.18f, LevelHigh) },
        new[] { P(0.2f, 0.24f, 0.16f, 0.2f, LevelHigh, true), P(0.56f, 0.76f, 0.2f, 0.16f, LevelHigh), P(0.86f, 0.26f, 0.12f, 0.12f, LevelHigh, true, true) },
        new[] { P(0.28f, 0.28f, 0.16f, 0.16f, LevelLow), P(0.72f, 0.28f, 0.16f, 0.16f, LevelHigh, true), P(0.28f, 0.72f, 0.16f, 0.16f, LevelHigh), P(0.72f, 0.72f, 0.16f, 0.16f, LevelLow, true, true) },
    };

    // Plateformes reliées par une passerelle (plus d'îlots ronds flottants : chaque plateforme a son escalier).
    static readonly (int a, int b)[][] TemplateLinks =
    {
        new (int a, int b)[0],
        new[] { (0, 1), (1, 2) },
        new[] { (1, 2) },
        new[] { (1, 2) },
    };

    class BuiltPlatform { public Vector3 center; public float reach, level; }

    static bool InBlocks(Maze m, Vector3 p, float padding)
    {
        if (Known(100023, out bool said))
            return said;
        learning++;
        said = InBlocksHere(m, p, padding);
        learning--;
        return Say(said, 100023);
    }

    static bool InBlocksHere(Maze m, Vector3 p, float padding)
    {
        foreach (Rect r in m.blocks)
            if (p.x > r.xMin - padding && p.x < r.xMax + padding && p.z > r.yMin - padding && p.z < r.yMax + padding) return true;
        return false;
    }

    static IEnumerator BuildTemplates(Maze m, Transform root, Transform colliders, List<Glyph> glyphs, ZoneRefs refs, System.Random rnd)
    {
        var props = new GameObject("Architectures").transform;
        props.SetParent(root, false);
        BuildLinks(m, props, rnd);
        // Les galeries sondent le sol au pied de leur premier escalier.
        Physics.SyncTransforms();
        foreach (Room room in m.rooms)
        {
            yield return null;
            if (CanHoldGallery(m, room, glyphs)) BuildGallery(m, room, props, rnd);
            if (room.style == RoomStyle.Template) BuildTemplateRoom(m, room, props, colliders, rnd);
        }
        yield return null;
        BuildHighFeatures(m, props, refs, rnd);
        FindBellSpots(m, refs, new System.Random(m.zone * 7919 + m.rooms.Count));
    }

    // ================= Ponts suspendus et toboggans (chapitre 10.3, V0.6.6) =================
    // Les deux partent des plateformes de coin des galeries. Une salle ne reçoit que l'un des deux.

    const float BridgeMinLevel = 6f, BridgeClearance = 4.2f, BridgeInset = 2.5f, BridgeMinLength = 6f, BridgeLineHalf = 1.3f;
    const float SlideMinDrop = 7f, SlideSpiralRadius = 1.7f, SlideSpiralPitch = 2.8f, SlideExitLength = 1.2f, SlideFloorClearance = 0.08f;

    static void Shuffle<T>(List<T> list, System.Random rnd)
    {
        for (int k = list.Count - 1; k > 0; k--)
        {
            int other = rnd.Next(k + 1);
            (list[k], list[other]) = (list[other], list[k]);
        }
    }

    // V0.6.13 : dès la Zone 2, des Cloches Décoratives pendent tout en haut des salles dont les plafonds sont les plus hauts (2 en
    // Zone 2, 3 en Zone 3, 4 ensuite). Chacune pend au-dessus de la plus haute plateforme de galerie de sa salle, assez bas pour
    // qu'un joueur debout sur la plateforme la récupère (salles à galerie en priorité) ; à défaut, au milieu d'une salle haute,
    // à portée de main depuis le sol.
    const float BellAbovePlatform = 1.75f, BellMinChain = 0.3f;

    static void FindBellSpots(Maze m, ZoneRefs refs, System.Random rnd)
    {
        int wanted = GameRules.HangingBellsInZone(m.zone);
        if (wanted <= 0) return;
        var rooms = m.rooms.FindAll(r => !r.plain && r.style != RoomStyle.Pit && r.statueHeight <= 0f);
        // Les plus hautes d'abord ; à hauteur égale, ordre tiré au hasard (graine de la zone).
        var order = new Dictionary<Room, double>();
        foreach (Room r in rooms) order[r] = rnd.NextDouble();
        // Les salles à galerie d'abord (on monte jusqu'à la Cloche par leurs plateformes), puis les autres.
        rooms.Sort((a, b) => (a.corners.Count > 0) != (b.corners.Count > 0) ? (a.corners.Count > 0 ? -1 : 1)
            : a.ceil != b.ceil ? b.ceil.CompareTo(a.ceil) : order[a].CompareTo(order[b]));
        foreach (Room room in rooms)
        {
            if (refs.bellSpots.Count >= wanted) break;
            Vector3 pos;
            if (room.corners.Count > 0)
            {
                GalleryCorner top = room.corners[0];
                foreach (GalleryCorner c in room.corners) if (c.level > top.level) top = c;
                pos = top.point + (top.u + top.v).normalized * top.reach * 0.45f + Vector3.up * (top.level + BellAbovePlatform);
            }
            else
            {
                Rect area = InnerRect(m, room);
                pos = new Vector3(area.center.x, room.floor + BellAbovePlatform + 0.6f, area.center.y);
                // Le néon de la salle est au milieu de son plafond : la chaîne pend à plus de 2 m de lui.
                if (!BellBesideNeon(m, room, area, ref pos)) continue;
            }
            float chain = room.ceil - CeilingDrop - (pos.y + GameRules.BellHeight);
            if (chain < BellMinChain || NearGiant(pos, 0.5f, pos.y, room.ceil)) continue;
            refs.bellSpots.Add((pos, chain));
        }
    }

    static void BuildHighFeatures(Maze m, Transform props, ZoneRefs refs, System.Random rnd)
    {
        var rooms = m.rooms.FindAll(r => r.gallery && r.corners.Count > 0);
        Shuffle(rooms, rnd);
        var taken = new HashSet<Room>();

        // Les plus hautes salles d'abord (le GDD les veut de plus de 21 m ; la Zone 2 ne dépasse pas 20 m : ses plus hautes).
        var byHeight = new List<Room>(rooms);
        byHeight.Sort((a, b) => Mathf.Abs(a.ceil - b.ceil) > 0.01f ? b.ceil.CompareTo(a.ceil) : rooms.IndexOf(a) - rooms.IndexOf(b));
        var mb = new MeshBuilder();
        int bridges = GameRules.BridgesInZone(m.zone);
        foreach (Room room in byHeight)
        {
            if (refs.bridges.Count >= bridges) break;
            if (TryBuildBridge(m, room, props, mb, refs)) taken.Add(room);
        }
        if (!mb.IsEmpty) GameArt.MeshObject("Architecture", props, mb.Build("Galerie"), GameArt.CheckerFloor);

        int slides = GameRules.SlidesInZone(m.zone);
        // Si les salles dégagées ne suffisent pas, celles à plateformes basses, en contournant ces plateformes.
        foreach (bool withTemplates in new[] { false, true })
            foreach (Room room in rooms)
            {
                if (refs.slides.Count >= slides) break;
                if (taken.Contains(room) || room.style == RoomStyle.Chaotic || room.style == RoomStyle.Template && !withTemplates) continue;
                var corners = new List<GalleryCorner>(room.corners);
                Shuffle(corners, rnd);
                foreach (GalleryCorner corner in corners)
                    if (!corner.used && corner.level - room.floor >= SlideMinDrop && TryBuildSlide(m, room, corner, props, refs, rnd))
                    {
                        taken.Add(room);
                        break;
                    }
            }
    }

    // Une plateforme existante et une nouvelle, au même niveau, dans le coin opposé de la salle.
    static bool TryBuildBridge(Maze m, Room room, Transform props, MeshBuilder mb, ZoneRefs refs)
    {
        Rect area = InnerRect(m, room);
        var corners = new List<GalleryCorner>(room.corners);
        // (Au centimètre, puis dans l'ordre des coins : même ordre chez tous les joueurs.)
        corners.Sort((a, b) => Mathf.Abs(a.level - b.level) > 0.01f ? b.level.CompareTo(a.level) : room.corners.IndexOf(a) - room.corners.IndexOf(b));
        foreach (GalleryCorner corner in corners)
        {
            if (corner.used || corner.level - room.floor < BridgeMinLevel) continue;
            var opposite = new Vector3(area.xMin + area.xMax - corner.point.x, 0f, area.yMin + area.yMax - corner.point.z);
            if (Say(room.corners.Exists(c => Flat(c.point - opposite) < 0.1f && Mathf.Abs(c.level - corner.level) < BridgeClearance))) continue;
            Vector3 u = -corner.u, v = -corner.v;
            int OutwardOf(Vector3 inward) => Mathf.Abs(inward.x) > 0.5f ? (inward.x > 0f ? 1 : 0) : (inward.z > 0f ? 3 : 2);
            if (!WallBehind(m, room, opposite, u, OutwardOf(v), 0f, 2.8f, corner.level) && !WallBehind(m, room, opposite, v, OutwardOf(u), 0f, 2.8f, corner.level)) continue;
            Vector3 diagonal = (corner.u + corner.v).normalized;
            Vector3 a = corner.point + diagonal * BridgeInset + Vector3.up * (corner.level - 0.02f);
            Vector3 b = opposite - diagonal * BridgeInset + Vector3.up * (corner.level - 0.02f);
            if (Flat(b - a) < BridgeMinLength) continue;

            AddCornerPlatform(mb, props, opposite, u, v, CornerOutline(false, 0, out float reach), corner.level);
            room.occupied.Add(Occupied(opposite, opposite + (u + v) * reach, corner.level - ThinPlatformDepth, corner.level + 3f));
            corner.used = true;
            room.corners.Add(new GalleryCorner { point = opposite, u = u, v = v, level = corner.level, reach = reach, used = true });
            for (float d = 0f; d <= Flat(b - a); d += BridgeLineHalf)
            {
                Vector3 p = a + (b - a).normalized * d;
                m.airLines.Add(Rect.MinMaxRect(p.x - BridgeLineHalf, p.z - BridgeLineHalf, p.x + BridgeLineHalf, p.z + BridgeLineHalf));
            }
            refs.bridges.Add(SuspendedBridge.Create(props, m.zone * 100 + 60 + refs.bridges.Count, a, b));
            return true;
        }
        return false;
    }

    static bool TryBuildSlide(Maze m, Room room, GalleryCorner corner, Transform props, ZoneRefs refs, System.Random rnd)
    {
        Rect area = InnerRect(m, room);
        float inset = Toboggan.Radius + 0.3f;
        Rect allowed = Rect.MinMaxRect(area.xMin + inset, area.yMin + inset, area.xMax - inset, area.yMax - inset);
        Vector3 diagonal = (corner.u + corner.v).normalized;
        Vector3 entry = corner.point + diagonal * Mathf.Min(1.6f, corner.reach * 0.55f) + Vector3.up * (corner.level + 0.9f);
        // V0.8.6 : l'axe du tube arrive assez haut pour que le tuyau (rayon extérieur Toboggan.Radius) reste au-dessus du sol,
        // y compris au coude entre la descente et la sortie horizontale.
        float bottom = room.floor + Toboggan.Radius + SlideFloorClearance;
        Vector3 side = Vector3.Cross(Vector3.up, diagonal) * (rnd.NextDouble() < 0.5 ? 1f : -1f);
        bool spiralFirst = rnd.NextDouble() < 0.5;
        foreach (bool spiral in new[] { spiralFirst, !spiralFirst })
        {
            List<Vector3> path = spiral ? SpiralPath(corner, entry, bottom, side) : CurvedPath(area, entry, bottom, diagonal, side);
            if (path == null) continue;
            Vector3 last = path[path.Count - 1], before = path[path.Count - 2];
            Vector3 forward = new Vector3(last.x - before.x, 0f, last.z - before.z).normalized;
            Vector3 exit = last + forward * 1.3f;
            exit.y = room.floor + 0.95f;
            bool free = allowed.Contains(new Vector2(exit.x, exit.z)) && !InBlocks(m, exit, 0.6f);
            for (int k = 0; k < path.Count && free; k++)
            {
                Vector2 p = new Vector2(path[k].x, path[k].z);
                if (!area.Contains(p)) free = false;
                else if (Flat(path[k] - corner.point) > 5f && (!allowed.Contains(p) || m.airLines.Exists(r => r.Contains(p)))) free = false;
                else if (path[k].y < room.floor + LevelHigh + 1.5f && InBlocks(m, path[k], Toboggan.Radius)) free = false;
            }
            if (!free) continue;

            corner.used = true;
            for (int k = 0; k < path.Count; k += 2)
            {
                float h = Toboggan.Radius + 0.3f;
                var r = Rect.MinMaxRect(path[k].x - h, path[k].z - h, path[k].x + h, path[k].z + h);
                m.airLines.Add(r);
                m.blocks.Add(r);
            }
            m.blocks.Add(Rect.MinMaxRect(exit.x - 1f, exit.z - 1f, exit.x + 1f, exit.z + 1f));
            var slide = new Toboggan(path, exit);
            slide.Build(props, GameArt.CheckerWall);
            refs.slides.Add(slide);
            return true;
        }
        return false;
    }

    // Colimaçon serré, autour d'un axe assez loin des murs pour ne pas toucher les escaliers de la galerie.
    static List<Vector3> SpiralPath(GalleryCorner corner, Vector3 entry, float bottom, Vector3 side)
    {
        float axisDistance = Mathf.Max(corner.reach, GalleryWidth) + SlideSpiralRadius + Toboggan.Radius + 0.4f;
        Vector3 axis = corner.point + (corner.u + corner.v) * axisDistance;
        axis.y = 0f;
        Vector3 toEntry = new Vector3(entry.x - axis.x, 0f, entry.z - axis.z).normalized;
        float start = Mathf.Atan2(toEntry.z, toEntry.x);
        float top = entry.y - 0.8f, drop = top - bottom;
        if (drop < SlideMinDrop * 0.6f) return null;
        int turns = Mathf.Max(1, RoundSteps(drop / SlideSpiralPitch));
        float sign = Vector3.Dot(side, new Vector3(-toEntry.z, 0f, toEntry.x)) >= 0f ? 1f : -1f;
        var path = new List<Vector3> { entry, entry + (corner.u + corner.v).normalized * 0.8f + Vector3.down * 0.15f };
        int steps = turns * 20;
        for (int k = 0; k <= steps; k++)
        {
            float t = k / (float)steps, a = start + sign * t * turns * Mathf.PI * 2f;
            path.Add(axis + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * SlideSpiralRadius + Vector3.up * Mathf.Lerp(top, bottom, t));
        }
        Vector3 end = path[path.Count - 1], tangent = (end - path[path.Count - 2]);
        tangent.y = 0f;
        path.Add(end + tangent.normalized * SlideExitLength);
        return path;
    }

    // Légèrement courbé : une seule courbe, du haut de la plateforme au sol de la salle.
    static List<Vector3> CurvedPath(Rect area, Vector3 entry, float bottom, Vector3 diagonal, Vector3 side)
    {
        float span = new Vector2(area.width, area.height).magnitude * 0.55f;
        Vector3 end = entry + diagonal * span + side * (span * 0.2f);
        end.y = bottom;
        Vector3 c1 = entry + diagonal * (span * 0.35f) + side * (span * 0.25f);
        Vector3 c2 = end - diagonal * (span * 0.3f) + side * (span * 0.1f) + Vector3.up * ((entry.y - bottom) * 0.12f);
        var path = new List<Vector3>();
        const int samples = 40;
        for (int k = 0; k <= samples; k++)
        {
            float t = k / (float)samples, s = 1f - t;
            path.Add(s * s * s * entry + 3f * s * s * t * c1 + 3f * s * t * t * c2 + t * t * t * end);
        }
        Vector3 tangent = end - path[samples - 1];
        tangent.y = 0f;
        path.Add(end + tangent.normalized * SlideExitLength);
        return path;
    }

    static void BuildTemplateRoom(Maze m, Room room, Transform props, Transform colliders, System.Random rnd)
    {
        float wallX0 = m.Center(room.rect.xMin, 0).x - Cell * 0.5f, wallX1 = m.Center(room.rect.xMax - 1, 0).x + Cell * 0.5f;
        float wallZ0 = m.Center(0, room.rect.yMin).z - Cell * 0.5f, wallZ1 = m.Center(0, room.rect.yMax - 1).z + Cell * 0.5f;
        float x0 = wallX0 + TemplateMargin, x1 = wallX1 - TemplateMargin, z0 = wallZ0 + TemplateMargin, z1 = wallZ1 - TemplateMargin;
        float width = x1 - x0, depth = z1 - z0;
        Rect stairLimit = Rect.MinMaxRect(wallX0 + 1.5f, wallZ0 + 1.5f, wallX1 - 1.5f, wallZ1 - 1.5f);
        Vector3 middle = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);

        int index = rnd.Next(Templates.Length);
        bool flipU = rnd.NextDouble() < 0.5, flipV = rnd.NextDouble() < 0.5, swap = room.rect.height > room.rect.width;
        var layout = Templates[index];
        var built = new BuiltPlatform[layout.Length];
        // Trémies, paliers et escaliers des liaisons sont déjà réservés.
        var taken = m.blocks.ConvertAll(r => Rect.MinMaxRect(r.xMin - 1.2f, r.yMin - 1.2f, r.xMax + 1.2f, r.yMax + 1.2f));
        var mb = new MeshBuilder();

        for (int n = 0; n < layout.Length; n++)
        {
            TemplatePlatform p = layout[n];
            float u = flipU ? 1f - p.u : p.u, v = flipV ? 1f - p.v : p.v, a = p.a, b = p.b;
            if (swap) { (u, v) = (v, u); (a, b) = (b, a); }
            float halfX = a * width, halfZ = b * depth;
            bool star = false;
            if (p.round)
            {
                float radius = Mathf.Max(1.4f, Mathf.Min(halfX, halfZ));
                star = p.star && StarRadius * 2f <= Mathf.Min(width, depth) * 0.6f;
                if (star) radius = StarRadius;
                halfX = halfZ = radius;
            }
            float cx = Mathf.Clamp(x0 + u * width, x0 + halfX, Mathf.Max(x0 + halfX, x1 - halfX));
            float cz = Mathf.Clamp(z0 + v * depth, z0 + halfZ, Mathf.Max(z0 + halfZ, z1 - halfZ));
            var center = new Vector3(cx, 0f, cz);
            Rect footprint = Rect.MinMaxRect(cx - halfX, cz - halfZ, cx + halfX, cz + halfZ);
            Rect padded = Rect.MinMaxRect(footprint.xMin - 1f, footprint.yMin - 1f, footprint.xMax + 1f, footprint.yMax + 1f);
            if (Say(taken.Exists(r => r.Overlaps(padded)))) continue;

            // Escalier du côté qui regarde le plus le centre de la salle et où il tient.
            int steps = RoundSteps(p.level / StepHeight);
            float length = steps * StepDepth;
            Vector3 toMiddle = middle - center;
            var dirs = new List<int> { 0, 1, 2, 3 };
            var facing = new float[4];
            for (int d = 0; d < 4; d++) facing[d] = Say(toMiddle.x * DI[d] + toMiddle.z * DJ[d]);
            dirs.Sort((d, e) => facing[d] != facing[e] ? facing[e].CompareTo(facing[d]) : d - e);
            Vector3 head = Vector3.zero, outward = Vector3.zero;
            Rect stair = default;
            bool found = false;
            foreach (int d in dirs)
            {
                Vector3 o = new Vector3(DI[d], 0f, DJ[d]);
                float half = StairWidth * 0.5f;
                // Sur un disque, l'escalier mord dans le bord : ses angles ne restent pas dans le vide.
                float edge = p.round ? Mathf.Sqrt(halfX * halfX - half * half) - 0.05f : (d < 2 ? halfX : halfZ) - 0.02f;
                Vector3 h = center + o * edge, f = h + o * length;
                Vector3 side = new Vector3(o.z, 0f, o.x) * half;
                Vector3 c0 = h - side, c1 = f + side;
                Rect r = Rect.MinMaxRect(Mathf.Min(c0.x, c1.x), Mathf.Min(c0.z, c1.z), Mathf.Max(c0.x, c1.x), Mathf.Max(c0.z, c1.z));
                if (Say(r.xMin < stairLimit.xMin || r.xMax > stairLimit.xMax || r.yMin < stairLimit.yMin || r.yMax > stairLimit.yMax
                    || taken.Exists(q => q.Overlaps(r)))) continue;
                head = h; outward = o; stair = r; found = true;
                break;
            }
            if (!found) continue;

            taken.Add(padded);
            taken.Add(stair);
            m.blocks.Add(footprint);
            m.blocks.Add(stair);
            if (p.round)
            {
                AddPrism(mb, center, halfX, p.level, 0f);
                AddPrismCollider(colliders, center, halfX, p.level, 0f);
            }
            else
            {
                var boxCenter = new Vector3(cx, p.level * 0.5f, cz);
                var boxSize = new Vector3(halfX * 2f, p.level, halfZ * 2f);
                mb.Box(boxCenter, boxSize, 0.5f, 0b0011_0111);
                var solid = new GameObject("Plateforme");
                solid.transform.SetParent(colliders, false);
                var box = solid.AddComponent<BoxCollider>();
                box.center = boxCenter;
                box.size = boxSize;
            }
            AddRoomStairs(mb, colliders, head, outward, steps, p.level);
            if (Railed(room, rnd)) AddStairRails(mb, props, head + Vector3.up * p.level, head + outward * (steps * StepDepth), StairWidth);
            built[n] = new BuiltPlatform { center = center, reach = Mathf.Max(halfX, halfZ), level = p.level };
            m.perches.Add((new Vector3(center.x, p.level, center.z), 0f, Mathf.Min(halfX, halfZ) * 2f));
            if (star) m.stars.Add(new Star { pos = new Vector3(cx, p.level, cz), room = room });
        }

        foreach (var (ia, ib) in TemplateLinks[index])
        {
            BuiltPlatform a = built[ia], c = built[ib];
            if (a == null || c == null || !Mathf.Approximately(a.level, c.level)) continue;
            Vector3 along = c.center - a.center;
            float distance = along.magnitude;
            along /= distance;
            AddBridge(props, a, c, along, distance);
        }

        if (!mb.IsEmpty) GameArt.MeshObject("Architecture", props, mb.Build("Architecture"), GameArt.CheckerFloor);
    }

    // Passerelle fine au ras des deux plateformes ; ses extrémités disparaissent dans leur masse.
    static void AddBridge(Transform props, BuiltPlatform a, BuiltPlatform c, Vector3 along, float distance)
    {
        // Un peu sous le sommet des plateformes : ses extrémités, noyées dedans, ne se confondent pas avec lui.
        Vector3 mid = (a.center + c.center) * 0.5f + Vector3.up * (a.level - BridgeDepth * 0.5f - 0.04f);
        var bridge = GameArt.Prim(PrimitiveType.Cube, props, mid, new Vector3(BridgeWidth, BridgeDepth, distance), GameArt.CheckerWall, true);
        bridge.name = "Plateforme";
        bridge.transform.localRotation = Quaternion.LookRotation(along);
    }

    static void AddPrism(MeshBuilder mb, Vector3 center, float radius, float top, float bottom)
    {
        const float texScale = 0.5f;
        mb.Disc(new Vector3(center.x, top, center.z), radius, PrismSides, texScale);
        for (int i = 0; i < PrismSides; i++)
        {
            float a0 = i * Mathf.PI * 2f / PrismSides, a1 = (i + 1) * Mathf.PI * 2f / PrismSides;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            Vector3 b0 = center + d0 * radius + Vector3.up * (bottom - center.y), b1 = center + d1 * radius + Vector3.up * (bottom - center.y);
            Vector3 t0 = b0 + Vector3.up * (top - bottom), t1 = b1 + Vector3.up * (top - bottom);
            float u0 = a0 * radius * texScale, u1 = a1 * radius * texScale;
            mb.Quad(b0, b1, t1, t0, (d0 + d1).normalized, new Vector2(u0, bottom * texScale), new Vector2(u1, bottom * texScale), new Vector2(u1, top * texScale), new Vector2(u0, top * texScale));
        }
    }

    // Disque plein : prisme convexe, au sommet parfaitement plat (la capsule d'un cylindre Unity serait bombée).
    static void AddPrismCollider(Transform parent, Vector3 center, float radius, float top, float bottom)
    {
        var outline = new List<Vector3>(PrismSides);
        for (int i = 0; i < PrismSides; i++)
        {
            float a = i * Mathf.PI * 2f / PrismSides;
            outline.Add(center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius);
        }
        AddOutlineCollider(parent, outline, top, bottom);
    }

    // Prisme convexe de contour 'outline' (points dans l'ordre du tour).
    static void AddOutlineCollider(Transform parent, List<Vector3> outline, float top, float bottom)
    {
        int sides = outline.Count;
        var vertices = new Vector3[sides * 2];
        var triangles = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            vertices[i] = new Vector3(outline[i].x, top, outline[i].z);
            vertices[i + sides] = new Vector3(outline[i].x, bottom, outline[i].z);
            int next = (i + 1) % sides;
            triangles.AddRange(new[] { i, i + sides, next + sides, i, next + sides, next });
            if (i > 0 && next != 0)
            {
                triangles.AddRange(new[] { 0, i, next });
                triangles.AddRange(new[] { sides, next + sides, i + sides });
            }
        }
        var mesh = new Mesh { name = "Plateforme", vertices = vertices, triangles = triangles.ToArray() };
        mesh.RecalculateBounds();
        var go = new GameObject("Plateforme");
        go.transform.SetParent(parent, false);
        var collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
    }

    // Escalier du sol au sommet d'une plateforme : 'head' au bord du sommet, descente vers 'outward'.
    static void AddRoomStairs(MeshBuilder mb, Transform colliders, Vector3 head, Vector3 outward, int steps, float top)
    {
        float rise = top / steps;
        for (int k = 0; k < steps; k++)
        {
            // Le sommet de la plateforme tient lieu de marche haute : une marche à sa hauteur se confondrait avec lui.
            float h = top - (k + 1) * rise;
            if (h < 0.01f) continue;
            Vector3 center = head + outward * ((k + 0.5f) * StepDepth) + Vector3.up * (h * 0.5f);
            Vector3 size = Mathf.Abs(outward.x) > 0.5f ? new Vector3(StepDepth, h, StairWidth) : new Vector3(StairWidth, h, StepDepth);
            mb.Box(center, size, 0.5f, 0b0011_0111);
        }
        AddRamp(colliders, head + outward * (steps * StepDepth), head + Vector3.up * top, StairWidth);
    }

    // ================= Très hautes salles (Note 01 du chapitre 10.3, V0.6.4) =================
    // Galerie qui monte le long des murs : plateformes fines de 1 m d'épaisseur calées dans les coins (rectangulaires, arrondies
    // ou polygonales), reliées par un escalier suspendu suivi d'un pont. Le premier escalier part du sol, contre un mur plein.
    // On passe dessous partout. Comme les passerelles, elle reste réservée aux joueurs.

    const float TallRoom = 11f, VeryTallRoom = 21f, ThinPlatformLevel = 5f, ThinPlatformDepth = 1f;
    const float GalleryRise = 0.25f, GalleryWidth = 1.6f, GalleryTopRoom = 5f, GalleryTopVeryTall = 10f;
    // Bas de l'escalier (sous 2,5 m, on ne passe pas dessous) et hauteur au-delà de laquelle une ouverture voisine n'est plus couverte.
    const float GalleryLowRun = 3f, GalleryMaxGap = 3f, GalleryColumnGap = 0.7f;
    const float GalleryMinBridge = 0.6f, GalleryClearance = 3.8f, GalleryChaoticInset = 2.6f, GalleryRampDepth = 0.2f, GalleryTreadDepth = 0.5f, GalleryBridgeInset = 0.04f;
    // Première montée : 15 marches (plateforme à 3,75 m), 18 dans les salles à plateformes pour passer au-dessus d'elles (3 m de haut).
    const float GalleryApproach = 1.2f;
    const int GalleryFirstSteps = 15, GalleryFirstStepsTemplate = 18, GalleryMaxSteps = 16, GalleryMinSteps = 2, RoundCornerSides = 8;

    static bool CanHoldGallery(Maze m, Room room, List<Glyph> glyphs)
    {
        // Une salle d'une seule cellule de large n'a pas la place pour deux plateformes de coin face à face.
        if (room.ceil <= TallRoom || room.plain || room.style == RoomStyle.Pit || room.statueHeight > 0f || Mathf.Min(room.rect.width, room.rect.height) < 2) return false;
        foreach (RoomLink link in m.links)
            if (m.RoomAt(link.a.x, link.a.y) == room || m.RoomAt(link.b.x, link.b.y) == room) return false;
        Rect area = InnerRect(m, room);
        if (glyphs.Exists(g => area.Contains(new Vector2(g.transform.position.x, g.transform.position.z)))) return false;
        return !m.airLines.Exists(r => r.Overlaps(area));
    }

    static Rect InnerRect(Maze m, Room room) => Rect.MinMaxRect(
        m.Center(room.rect.xMin, 0).x - Cell * 0.5f + Wall * 0.5f, m.Center(0, room.rect.yMin).z - Cell * 0.5f + Wall * 0.5f,
        m.Center(room.rect.xMax - 1, 0).x + Cell * 0.5f - Wall * 0.5f, m.Center(0, room.rect.yMax - 1).z + Cell * 0.5f - Wall * 0.5f);

    // Contour d'une plateforme de coin (u et v : distances aux deux murs) ; 'reach' : où un escalier arrive de plain-pied.
    static List<Vector2> CornerOutline(bool large, int shape, out float reach)
    {
        var outline = new List<Vector2> { Vector2.zero };
        if (shape == 0)
        {
            float s = large ? 3.4f : 2.8f;   // 11,6 m² ou 7,8 m²
            outline.Add(new Vector2(s, 0f)); outline.Add(new Vector2(s, s)); outline.Add(new Vector2(0f, s));
            reach = s;
        }
        else if (shape == 1)
        {
            float r = large ? 3.8f : 3f;     // quart de disque de 11,3 m² ou 7,1 m²
            for (int i = 0; i <= RoundCornerSides; i++)
            {
                float a = i * Mathf.PI * 0.5f / RoundCornerSides;
                outline.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            reach = Mathf.Sqrt(r * r - GalleryWidth * GalleryWidth);
        }
        else
        {
            float s = large ? 3.4f : 2.8f, cut = large ? 1.4f : 1.2f;   // 10,6 m² ou 7,1 m²
            outline.Add(new Vector2(s, 0f)); outline.Add(new Vector2(s, s - cut)); outline.Add(new Vector2(s - cut, s)); outline.Add(new Vector2(0f, s));
            reach = s;
        }
        return outline;
    }

    static void AddCornerPlatform(MeshBuilder mb, Transform props, Vector3 corner, Vector3 u, Vector3 v, List<Vector2> outline, float top)
    {
        const float texScale = 0.5f;
        float bottom = top - ThinPlatformDepth;
        var points = outline.ConvertAll(p => corner + u * p.x + v * p.y);
        Vector3 At(Vector3 p, float y) => new Vector3(p.x, y, p.z);
        Vector3 middle = Vector3.zero;
        foreach (Vector3 p in points) middle += p / points.Count;
        for (int i = 1; i + 1 < points.Count; i++)
        {
            mb.WorldQuad(At(points[0], top), At(points[i], top), At(points[i + 1], top), At(points[i + 1], top), Vector3.up, texScale);
            mb.WorldQuad(At(points[0], bottom), At(points[i], bottom), At(points[i + 1], bottom), At(points[i + 1], bottom), Vector3.down, texScale);
        }
        // Toutes les tranches, y compris les deux bords le long des murs : à cette hauteur, le mur peut ne plus exister.
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 a = points[i], b = points[(i + 1) % points.Count], d = (b - a).normalized;
            Vector3 n = new Vector3(d.z, 0f, -d.x);
            if (Vector3.Dot(n, a - middle) < 0f) n = -n;
            mb.WorldQuad(At(a, bottom), At(b, bottom), At(b, top), At(a, top), n, texScale);
        }
        AddOutlineCollider(props, points, top, bottom);
    }

    // Rampe invisible d'un escalier suspendu : une dalle inclinée sous les pieds, qui laisse le passage en dessous.
    static void AddFlyingRamp(Transform props, Vector3 foot, Vector3 head, float width)
    {
        Vector3 slope = head - foot;
        var go = new GameObject("Rampe");
        go.transform.SetParent(props, false);
        go.transform.rotation = Quaternion.LookRotation(slope);
        go.transform.position = (foot + head) * 0.5f - go.transform.up * (GalleryRampDepth * 0.5f);
        go.AddComponent<BoxCollider>().size = new Vector3(width, GalleryRampDepth, slope.magnitude);
    }

    // Le mur 'outward' de la salle, de 'from' à 'to' le long de 'dir' (distances depuis 'origin') : mur plein, ou ouverture dont
    // le linteau commence au plus 'maxGap' au-dessus de la hauteur 'y'. Sans hauteur (y négatif) : seul un mur plein convient.
    static bool WallBehind(Maze m, Room room, Vector3 origin, Vector3 dir, int outward, float from, float to, float y)
    {
        float start = Vector3.Dot(origin, dir);
        foreach (Vector2Int c in room.cells)
        {
            int ni = c.x + DI[outward], nj = c.y + DJ[outward];
            if (m.RoomAt(ni, nj) == room) continue;
            float along = Vector3.Dot(m.Center(c.x, c.y), dir) - start;
            if (along + Cell * 0.5f <= from + 0.05f || along - Cell * 0.5f >= to - 0.05f || HasWall(m, c.x, c.y, outward)) continue;
            if (y < 0f || m.Ceil(ni, nj) > y + GalleryMaxGap) return false;
        }
        return true;
    }

    // Sol plat sous le bas de l'escalier et devant lui, côté salle : pas d'escalier d'entrée ni de marche à cet endroit.
    static bool GalleryFootFlat(Vector3 foot, Vector3 dir, Vector3 inward, float floor)
    {
        if (Known(100024, out bool said))
            return said;
        learning++;
        said = GalleryFootFlatHere(foot, dir, inward, floor);
        learning--;
        return Say(said, 100024);
    }

    static bool GalleryFootFlatHere(Vector3 foot, Vector3 dir, Vector3 inward, float floor)
    {
        foreach (float along in new[] { -GalleryApproach, 0f, 1.5f, GalleryLowRun })
            foreach (float across in new[] { 0.2f, 0.8f, 1.4f, 2.4f })
            {
                Vector3 p = foot + dir * along + inward * across;
                if (!Physics.Raycast(new Vector3(p.x, floor + 1.5f, p.z), Vector3.down, out RaycastHit hit, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - floor) > 0.05f) return false;
            }
        return true;
    }

    static void BuildGallery(Maze m, Room room, Transform props, System.Random rnd)
    {
        bool veryTall = room.ceil > VeryTallRoom;
        // V0.6.5 : seule la moitié des salles de plus de 21 m a les plateformes les plus grandes.
        bool large = veryTall && rnd.NextDouble() < GameRules.LargePlatformChance;
        float top = room.ceil - (veryTall ? GalleryTopVeryTall : GalleryTopRoom);
        int firstSteps = room.style == RoomStyle.Template ? GalleryFirstStepsTemplate : GalleryFirstSteps;
        float firstLevel = room.floor + firstSteps * GalleryRise;
        if (top < firstLevel) return;
        Rect area = InnerRect(m, room);
        var corners = new[] { new Vector3(area.xMin, 0f, area.yMin), new Vector3(area.xMax, 0f, area.yMin), new Vector3(area.xMax, 0f, area.yMax), new Vector3(area.xMin, 0f, area.yMax) };
        Vector3 roomMiddle = new Vector3(area.center.x, 0f, area.center.y);
        Vector3 Inward(Vector3 point, Vector3 dir)
        {
            var n = new Vector3(dir.z, 0f, dir.x);
            return Vector3.Dot(roomMiddle - point, n) > 0f ? n : -n;
        }
        int Outward(Vector3 n) => Mathf.Abs(n.x) > 0.5f ? (n.x > 0f ? 1 : 0) : (n.z > 0f ? 3 : 2);
        // Une plateforme de coin est juxtaposée à un mur : au moins un de ses deux côtés en a un à cette hauteur.
        bool Supported(Vector3 a, Vector3 b, float reach, float y, int order)
        {
            Vector3 dir = (b - a).normalized, after = corners[(System.Array.IndexOf(corners, b) + order + 4) % 4] - b;
            return WallBehind(m, room, b, -dir, Outward(Inward(b, dir)), 0f, reach, y)
                || WallBehind(m, room, b, after.normalized, Outward(Inward(b, after.normalized)), 0f, reach, y);
        }

        // Premier escalier : un coin et un sens de tour au mur plein derrière le bas des marches, au pied dégagé.
        var outlineB = CornerOutline(large, rnd.Next(3), out float reachB);
        float firstLength = firstSteps * StepDepth;
        int first = -1, turn = 1;
        int offset = rnd.Next(4), side = rnd.Next(2) * 2 - 1;
        for (int k = 0; k < 8 && first < 0; k++)
        {
            int c = (offset + k) % 4, t = k < 4 ? side : -side;
            Vector3 a = corners[c], b = corners[(c + t + 4) % 4], dir = (b - a).normalized;
            // Le pied de l'escalier se prend de face : il faut de la place devant lui.
            float start = (b - a).magnitude - reachB - GalleryMinBridge - firstLength;
            if (start < GalleryApproach) continue;
            Vector3 foot = a + dir * start, n = Inward(a, dir);
            Rect strip = MinMax(foot - dir, foot + dir * firstLength + n * GalleryWidth);
            if (WallBehind(m, room, a, dir, Outward(n), start - 0.5f, start + GalleryLowRun, -1f) && !m.blocks.Exists(r => r.Overlaps(strip))
                && GalleryFootFlat(foot, dir, n, room.floor)
                && Supported(a, b, reachB, firstLevel, t)) { first = c; turn = t; }
        }
        if (first < 0) return;

        var mb = new MeshBuilder();
        float level = room.floor, reachA = 0f;
        for (int k = 0; ; k++)
        {
            int c = (first + turn * k % 4 + 4) % 4, next = (c + turn + 4) % 4;
            Vector3 a = corners[c], b = corners[next], dir = (b - a).normalized, n = Inward(a, dir);
            float run = (b - a).magnitude - reachA - reachB;
            int steps = k == 0 ? firstSteps : Mathf.Min(GalleryMaxSteps, Mathf.Min(FloorSteps((run - GalleryMinBridge) / StepDepth), FloorSteps((top - level) / GalleryRise)));
            if (steps < GalleryMinSteps) break;
            float arrival = level + steps * GalleryRise, length = steps * StepDepth;
            // Plus de mur à cette hauteur (salles voisines aussi hautes, sans cloison) : la galerie s'arrête là.
            if (k > 0 && !Supported(a, b, reachB, arrival, turn)) break;
            Vector3 foot = (k == 0 ? b - dir * (reachB + GalleryMinBridge + length) : a + dir * reachA) + n * (GalleryWidth * 0.5f);
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            Vector3 Oriented(float along, float height, float across) => alongX ? new Vector3(along, height, across) : new Vector3(across, height, along);
            // Toutes les faces, même côté mur : à cette hauteur, le mur peut ne plus exister.
            for (int s = 1; s < steps; s++)
                mb.Box(foot + dir * ((s + 0.5f) * StepDepth) + Vector3.up * (level + s * GalleryRise - GalleryTreadDepth * 0.5f), Oriented(StepDepth, GalleryTreadDepth, GalleryWidth), 0.5f);
            AddFlyingRamp(props, foot + Vector3.up * level, foot + dir * length + Vector3.up * arrival, GalleryWidth);

            // Le pont finit à la plateforme ; un peu sous son sommet, pour ne pas se confondre avec lui.
            Vector3 deck = foot + dir * length;
            float bridge = Vector3.Dot(b - dir * reachB - deck, dir);
            if (bridge > 0.01f)
                AddSolid(mb, props, deck + dir * (bridge * 0.5f) + Vector3.up * (arrival - GalleryBridgeInset - BridgeDepth * 0.5f), Oriented(bridge, BridgeDepth, GalleryWidth));
            AddCornerPlatform(mb, props, b, -dir, n, outlineB, arrival);
            room.corners.Add(new GalleryCorner { point = b, u = -dir, v = n, level = arrival, reach = reachB, outline = outlineB });
            // Les fenêtres en relief évitent l'escalier, le pont et la plateforme.
            room.occupied.Add(Occupied(foot - n * (GalleryWidth * 0.5f), deck + dir * bridge + n * (GalleryWidth * 0.5f), level - GalleryTreadDepth, arrival + 3f));
            room.occupied.Add(Occupied(b, b + (n - dir) * reachB, arrival - ThinPlatformDepth, arrival + 3f));
            // Chapitre 10.3 (V0.6.8) : rambarde d'un escalier sur quatre (largeur 1,6 m) dans les salles de plus de 20 m, pont compris.
            if (GalleryWidth < GameRules.RailStairMaxWidth && Railed(room, rnd))
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 edge = n * (s * (GalleryWidth * 0.5f - RailThickness * 0.5f - RailOnStepInset));
                    AddRail(mb, props, foot + edge + Vector3.up * level, deck + edge + Vector3.up * arrival, n);
                    if (bridge > 0.01f) AddRail(mb, props, deck + edge + Vector3.up * arrival, deck + dir * bridge + edge + Vector3.up * arrival, n);
                }

            Vector3 approach = k == 0 ? dir * GalleryApproach : Vector3.zero;
            Rect strip = MinMax(foot - approach - n * (GalleryWidth * 0.5f), deck + dir * bridge + n * (GalleryWidth * 0.5f));
            if (k == 0) m.blocks.Add(strip);
            // Les colonnes du décor restent à l'écart de l'escalier et des plateformes.
            m.airLines.Add(Rect.MinMaxRect(strip.xMin - GalleryColumnGap, strip.yMin - GalleryColumnGap, strip.xMax + GalleryColumnGap, strip.yMax + GalleryColumnGap));
            m.airLines.Add(MinMax(b, b + (n - dir) * GalleryClearance));

            level = arrival;
            reachA = reachB;
            outlineB = CornerOutline(large, rnd.Next(3), out reachB);
        }
        room.gallery = true;
        GameArt.MeshObject("Architecture", props, mb.Build("Galerie"), GameArt.CheckerFloor);
    }

    // ================= Liaisons entre salles (flèches bleues du chapitre 10.3, V0.6.3) =================
    // Deux salles à plateformes séparées par au moins une cellule sont reliées par un tube (modèle Meshy) en ligne droite.
    // Souterraine : une trémie et son escalier s'enfoncent dans le sol de chaque salle, le tube passe sous le labyrinthe.
    // Aérienne : un palier et son escalier montent jusqu'à une ouverture percée dans le mur, le tube passe au-dessus des
    // plafonds des cellules intermédiaires. Réservées aux joueurs : rien de tout cela n'appartient au bâti des entités.

    const int ShaftSteps = 15, MaxLinksPerKind = 2, MaxLinkGap = 10;
    const float ShaftRise = 0.25f, ShaftHalfLength = ShaftSteps * StepDepth * 0.5f, ShaftHalfWidth = 1.5f, ShaftDepth = ShaftSteps * ShaftRise;
    // Le tube Meshy est en tonneau (rayon intérieur de 1,16 à 1,47 m) : le niveau de marche est calé sur son rayon moyen.
    const float TubeDiameter = 3f, TubeCenterHeight = 1.29f, TubeSegment = 10f, TubeWalkHalfWidth = 0.7f, TubeRoofHeight = 2.6f;
    const float CollarHalf = 1.62f, CollarInnerRadius = 1.4f, CollarOffset = 0.02f;
    const int CollarSides = 24;
    const int NoTop = 0b0011_1011;   // toutes les faces d'une boîte sauf le dessus
    const float DeckDepth = 2.4f, DeckHalfWidth = 2.2f, AerialClearance = 1.2f, AerialHeadroom = 3.7f, AerialHoleHeight = 2.9f, AerialHoleWidth = 3f, AerialSillDrop = 0.3f;
    const float AerialMinLevel = 5.2f, AerialMaxLevel = 8f;

    internal class RoomLink { public Vector2Int a, b; public int dir; public bool aerial; public float level; public readonly List<Vector2Int> holes = new List<Vector2Int>(); }

    // Cellules d'une liaison, extrémités comprises (dir : 0 = +X, 2 = +Z ; 'a' est toujours avant 'b').
    static IEnumerable<Vector2Int> LinkCells(Vector2Int a, Vector2Int b, int dir)
    {
        for (var c = a; ; c += new Vector2Int(DI[dir], DJ[dir]))
        {
            yield return c;
            if (c == b) break;
        }
    }

    // La cellule ne doit ouvrir sur l'extérieur de sa salle par aucun de ses côtés (sinon la trémie ou le palier boucherait une entrée).
    static bool ClosedCell(Maze m, Vector2Int c, Room room)
    {
        for (int d = 0; d < 4; d++)
            if (m.RoomAt(c.x + DI[d], c.y + DJ[d]) != room && !HasWall(m, c.x, c.y, d)) return false;
        return true;
    }

    // Note 01 du chapitre 10.3 (V0.6.5) : un minimum de tunnels par zone. Si les salles à plateformes tirées n'en offrent pas
    // assez, d'autres grandes salles sont converties, autant de fois qu'il faut.
    const int LinkPasses = 12, ConvertedRoomsPerPass = 6;

    static void ChooseLinks(Maze m, System.Random rnd)
    {
        if (m.zone < 2) return;
        var usedUnderground = new HashSet<Vector2Int>();
        var endsUnderground = new HashSet<Room>();
        var usedAerial = new HashSet<Vector2Int>();
        var endsAerial = new HashSet<Room>();
        int wanted = GameRules.MinTunnels(m.zone), underground = 0, aerial = 0;
        for (int pass = 0; pass < LinkPasses; pass++)
        {
            var candidates = LinkCandidates(m, rnd);
            // Premier passage : au plus 2 tunnels de chaque sorte ; ensuite, seulement ce qui manque pour atteindre le minimum.
            foreach (var (a, b, dir, ra, rb) in candidates)
            {
                if (pass == 0 ? underground >= MaxLinksPerKind : m.links.Count >= wanted) break;
                if (TryUnderground(m, a, b, dir, ra, rb, usedUnderground, endsUnderground)) underground++;
            }
            foreach (var (a, b, dir, ra, rb) in candidates)
            {
                if (pass == 0 ? aerial >= MaxLinksPerKind : m.links.Count >= wanted) break;
                if (TryAerial(m, a, b, dir, ra, rb, usedAerial, endsAerial)) aerial++;
            }
            if (m.links.Count >= wanted) return;
            ConvertRoomsToTemplate(m, rnd);
        }
    }

    // Toutes les rangées (ou colonnes) communes à deux salles à plateformes séparées par au moins une cellule, mélangées.
    static List<(Vector2Int a, Vector2Int b, int dir, Room ra, Room rb)> LinkCandidates(Maze m, System.Random rnd)
    {
        var rooms = m.rooms.FindAll(r => r.style == RoomStyle.Template);
        var candidates = new List<(Vector2Int a, Vector2Int b, int dir, Room ra, Room rb)>();
        foreach (Room ra in rooms)
            foreach (Room rb in rooms)
            {
                if (ra == rb) continue;
                int gapX = rb.rect.xMin - ra.rect.xMax, gapZ = rb.rect.yMin - ra.rect.yMax;
                if (gapX >= 1 && gapX <= MaxLinkGap)
                    for (int j = Mathf.Max(ra.rect.yMin, rb.rect.yMin); j < Mathf.Min(ra.rect.yMax, rb.rect.yMax); j++)
                        candidates.Add((new Vector2Int(ra.rect.xMax - 1, j), new Vector2Int(rb.rect.xMin, j), 0, ra, rb));
                if (gapZ >= 1 && gapZ <= MaxLinkGap)
                    for (int i = Mathf.Max(ra.rect.xMin, rb.rect.xMin); i < Mathf.Min(ra.rect.xMax, rb.rect.xMax); i++)
                        candidates.Add((new Vector2Int(i, ra.rect.yMax - 1), new Vector2Int(i, rb.rect.yMin), 2, ra, rb));
            }
        // Les tunnels restent dans l'Échiquier : aucun n'arrive dans une structure (Château, Blockhaus) ni ne la traverse (il se voyait
        // dans le ravin ou la douve).
        candidates.RemoveAll(q => TouchesStructure(m, q.a, q.b, q.dir, q.ra, q.rb));
        for (int k = candidates.Count - 1; k > 0; k--)
        {
            int other = rnd.Next(k + 1);
            (candidates[k], candidates[other]) = (candidates[other], candidates[k]);
        }
        return candidates;
    }

    static bool TouchesStructure(Maze m, Vector2Int a, Vector2Int b, int dir, Room ra, Room rb)
    {
        foreach (var c in LinkCells(a, b, dir)) if (m.InStructure(c.x, c.y)) return true;
        return ra.cells.Exists(c => m.InStructure(c.x, c.y)) || rb.cells.Exists(c => m.InStructure(c.x, c.y));
    }

    // Quelques grandes salles ordinaires deviennent des salles à plateformes (comme au tirage du labyrinthe).
    static void ConvertRoomsToTemplate(Maze m, System.Random rnd)
    {
        var rooms = m.rooms.FindAll(r => !r.plain && r.unique < 0 && r.style != RoomStyle.Template && r.style != RoomStyle.Pit && r.statueHeight <= 0f && r.rect.width >= 3 && r.rect.height >= 3);
        float maxHeight = GameRules.MaxRoomHeight(m.zone);
        for (int k = 0; k < ConvertedRoomsPerPass && rooms.Count > 0; k++)
        {
            int pick = rnd.Next(rooms.Count);
            Room room = rooms[pick];
            rooms.RemoveAt(pick);
            room.ceil = Mathf.Min(maxHeight, Mathf.Max(TemplateMinCeil, room.ceil - room.floor));
            room.floor = 0f;
            room.style = RoomStyle.Template;
            room.chess = false;
        }
    }

    static bool LineFree(Vector2Int a, Vector2Int b, int dir, HashSet<Vector2Int> used)
    {
        foreach (var c in LinkCells(a, b, dir)) if (used.Contains(c)) return false;
        return true;
    }

    // Première cellule de la rangée, depuis le bord de la salle vers son intérieur, sans ouverture sur l'extérieur.
    static bool FindClosedCell(Maze m, Vector2Int edge, int inward, Room room, out Vector2Int cell)
    {
        for (cell = edge; m.RoomAt(cell.x, cell.y) == room; cell += new Vector2Int(DI[inward], DJ[inward]))
            if (ClosedCell(m, cell, room)) return true;
        return false;
    }

    static bool TryUnderground(Maze m, Vector2Int a, Vector2Int b, int dir, Room ra, Room rb, HashSet<Vector2Int> used, HashSet<Room> endRooms)
    {
        if (endRooms.Contains(ra) || endRooms.Contains(rb)) return false;
        // La trémie peut être au milieu de la salle : le tube passe aussi sous ses dalles.
        if (!FindClosedCell(m, a, dir + 1, ra, out a) || !FindClosedCell(m, b, dir, rb, out b) || !LineFree(a, b, dir, used)) return false;
        foreach (var c in LinkCells(a, b, dir))
            if (m.IsPit(c.x, c.y) || m.Fixed(c.x, c.y) || m.Reserved(c.x, c.y)) return false;
        m.links.Add(new RoomLink { a = a, b = b, dir = dir, aerial = false, level = -ShaftDepth });
        foreach (var c in LinkCells(a, b, dir)) used.Add(c);
        endRooms.Add(ra); endRooms.Add(rb);
        foreach (var end in new[] { a, b })
        {
            m.shafts[end] = dir;
            m.blocks.Add(ShaftRect(m, end, dir));
        }
        return true;
    }

    static bool TryAerial(Maze m, Vector2Int a, Vector2Int b, int dir, Room ra, Room rb, HashSet<Vector2Int> used, HashSet<Room> endRooms)
    {
        if (endRooms.Contains(ra) || endRooms.Contains(rb) || !LineFree(a, b, dir, used)) return false;
        if (!HasWall(m, a.x, a.y, dir) || !HasWall(m, b.x, b.y, dir + 1)) return false;
        // Le palier occupe la largeur de la cellule : il ne doit pas masquer une entrée sur ses côtés.
        if (!DeckFits(m, a, dir, ra) || !DeckFits(m, b, dir, rb)) return false;

        // Le tube passe au-dessus des plafonds bas (leur collision fait 1 m d'épaisseur) ; il traverse à découvert les salles
        // dégagées en hauteur, dont les murs sont percés et le plafond rehaussé. Fosses, salles chaotiques et statues l'arrêtent.
        float highest = 0f;
        var crossed = new List<Room>();
        foreach (var c in LinkCells(a, b, dir))
        {
            if (m.Fixed(c.x, c.y) || m.Reserved(c.x, c.y)) return false;
            Room r = m.RoomAt(c.x, c.y);
            if (r != null && CanCross(r))
            {
                if (!crossed.Contains(r)) crossed.Add(r);
                continue;
            }
            highest = Mathf.Max(highest, m.Ceil(c.x, c.y));
        }
        float level = Mathf.Max(AerialMinLevel, highest + AerialClearance);
        if (level > AerialMaxLevel) return false;

        // Palier et escalier doivent tenir dans la longueur des deux salles.
        float need = DeckDepth + AerialSteps(level) * StepDepth + 1f;
        float lengthA = (dir < 2 ? ra.rect.width : ra.rect.height) * Cell, lengthB = (dir < 2 ? rb.rect.width : rb.rect.height) * Cell;
        if (need > lengthA || need > lengthB) return false;

        // Une ouverture à chaque limite d'une salle haute, dans le mur ou dans le linteau d'une arête ouverte.
        var holes = new List<(int, int, bool)>();
        Vector2Int step = new Vector2Int(DI[dir], DJ[dir]);
        for (var c = a; c != b; c += step)
        {
            Room here = m.RoomAt(c.x, c.y), next = m.RoomAt(c.x + step.x, c.y + step.y);
            if (here == next || !crossed.Contains(here) && !crossed.Contains(next)) continue;
            holes.Add((c.x, c.y, dir == 2));
        }

        // Ni palier ni escalier sur l'accès d'une autre liaison, ni sous un autre tube ; et ce tube ne coupe aucun palier existant.
        var (deckA, stairsA) = DeckRects(m, a, dir + 1, level);
        var (deckB, stairsB) = DeckRects(m, b, dir, level);
        var footprints = new[] { deckA, stairsA, deckB, stairsB };
        foreach (Rect f in footprints)
        {
            Rect padded = Rect.MinMaxRect(f.xMin - 0.5f, f.yMin - 0.5f, f.xMax + 0.5f, f.yMax + 0.5f);
            if (m.blocks.Exists(q => q.Overlaps(padded)) || m.airLines.Exists(q => q.Overlaps(padded))) return false;
        }
        Vector3 ca = m.Center(a.x, a.y), cb = m.Center(b.x, b.y);
        Vector3 half = dir < 2 ? new Vector3(0f, 0f, TubeDiameter * 0.5f) : new Vector3(TubeDiameter * 0.5f, 0f, 0f);
        Rect airLine = MinMax(ca - half, cb + half);
        if (m.deckBlocks.Exists(q => q.Overlaps(airLine))) return false;

        foreach (Room r in crossed)
        {
            r.ceil = Mathf.Max(r.ceil, level + AerialHeadroom);
            r.chess = false;
        }
        var link = new RoomLink { a = a, b = b, dir = dir, aerial = true, level = level };
        m.links.Add(link);
        foreach (var c in LinkCells(a, b, dir)) used.Add(c);
        endRooms.Add(ra); endRooms.Add(rb);
        foreach (var key in holes)
        {
            // Allège abaissée : le bas évasé du tube ne la traverse pas.
            m.wallHoles[key] = (level - AerialSillDrop, level + AerialHoleHeight);
            link.holes.Add(new Vector2Int(key.Item1, key.Item2));
        }
        foreach (Rect f in footprints)
        {
            m.blocks.Add(f);
            m.deckBlocks.Add(f);
        }
        // Couloir d'air du tube : pas de colonne dessous dans les salles qu'il traverse.
        m.airLines.Add(airLine);
        return true;
    }

    // Salle qu'un tube aérien peut traverser : plancher assez bas, sans statue ni plateformes empilées jusqu'au plafond.
    static bool CanCross(Room r) => r.statueHeight <= 0f && r.floor <= AerialMinLevel - TubeRoofHeight && !r.plain && r.style != RoomStyle.Chaotic;

    static bool DeckFits(Maze m, Vector2Int cell, int dir, Room room)
    {
        // Côtés perpendiculaires à la liaison.
        int side = dir < 2 ? 2 : 0;
        foreach (int d in new[] { side, side + 1 })
            if (m.RoomAt(cell.x + DI[d], cell.y + DJ[d]) != room && !HasWall(m, cell.x, cell.y, d)) return false;
        return true;
    }

    static int AerialSteps(float level) => CeilSteps(level / ShaftRise);

    // Emprises du palier (contre le mur) et de son escalier, qui descend vers l'intérieur de la salle ('inward' : direction depuis le mur).
    static (Rect deck, Rect stairs) DeckRects(Maze m, Vector2Int cell, int inward, float level)
    {
        Vector3 c = m.Center(cell.x, cell.y), o = new Vector3(DI[inward], 0f, DJ[inward]);
        Vector3 wall = c - o * (Cell * 0.5f);
        Vector3 side = new Vector3(o.z, 0f, o.x);
        Vector3 d0 = wall - side * DeckHalfWidth, d1 = wall + o * DeckDepth + side * DeckHalfWidth;
        Vector3 s0 = wall + o * DeckDepth - side * (StairWidth * 0.5f), s1 = wall + o * (DeckDepth + AerialSteps(level) * StepDepth) + side * (StairWidth * 0.5f);
        return (MinMax(d0, d1), MinMax(s0, s1));
    }

    static Rect MinMax(Vector3 a, Vector3 b) => Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));

    static Rect ShaftRect(Maze m, Vector2Int cell, int dir)
    {
        Vector3 c = m.Center(cell.x, cell.y);
        float halfX = dir < 2 ? ShaftHalfLength : ShaftHalfWidth, halfZ = dir < 2 ? ShaftHalfWidth : ShaftHalfLength;
        return Rect.MinMaxRect(c.x - halfX, c.z - halfZ, c.x + halfX, c.z + halfZ);
    }

    // Damier légèrement lumineux : il n'y a aucune lampe dans les tubes.
    static Material TubeMaterial
    {
        get
        {
            Material m = GameArt.Emissive("TubeDamier", Color.white, new Color(0.3f, 0.3f, 0.3f));
            Texture checker = GameArt.CheckerWall.mainTexture;
            if (m.mainTexture != checker)
            {
                m.mainTexture = checker;
                m.SetTexture("_EmissionMap", checker);
            }
            return m;
        }
    }

    static void BuildLinks(Maze m, Transform props, System.Random rnd)
    {
        Mesh tube = Resources.Load<Mesh>("Art/Decor/TunnelCanin");
        if (tube == null) return;
        foreach (RoomLink link in m.links)
        {
            var mb = new MeshBuilder();
            Vector3 along = new Vector3(DI[link.dir], 0f, DJ[link.dir]);
            Vector3 ca = m.Center(link.a.x, link.a.y), cb = m.Center(link.b.x, link.b.y);
            Vector3 from, to;
            if (link.aerial)
            {
                // Du nu intérieur d'un mur à l'autre : le tube ne déborde pas sur les paliers.
                from = ca + along * (Cell * 0.5f - Wall * 0.5f);
                to = cb - along * (Cell * 0.5f - Wall * 0.5f);
                AddDeck(mb, props, m, link.a, link.dir + 1, link.level, rnd);
                AddDeck(mb, props, m, link.b, link.dir, link.level, rnd);
                foreach (Vector2Int hole in link.holes)
                {
                    Vector3 edge = m.Center(hole.x, hole.y) + along * (Cell * 0.5f) + Vector3.up * (link.level + TubeCenterHeight);
                    AddCollar(mb, edge - along * (Wall * 0.5f + CollarOffset), -along);
                    AddCollar(mb, edge + along * (Wall * 0.5f + CollarOffset), along);
                }
            }
            else
            {
                float foot = ShaftSteps * StepDepth * 0.5f;
                from = ca + along * foot;
                to = cb - along * foot;
                AddShaft(mb, props, ca, along);
                AddShaft(mb, props, cb, -along);
            }
            AddTube(props, tube, from, to, link.level);
            // V0.6.14 : tunnel (caméra à la première personne à l'intérieur).
            Vector3 axis = Vector3.up * (link.level + TubeCenterHeight);
            TunnelZones.Register(props, from + axis, to + axis, TubeDiameter * 0.5f + 0.2f);
            GameArt.MeshObject("Liaison", props, mb.Build("Liaison"), TubeMaterial);
        }
    }

    // Trémie : escalier qui s'enfonce vers 'forward' jusqu'à l'embouchure du tube, parois de chaque côté, linteau au-dessus du tube.
    static void AddShaft(MeshBuilder mb, Transform props, Vector3 center, Vector3 forward)
    {
        float half = ShaftSteps * StepDepth * 0.5f;
        Vector3 head = center - forward * half, foot = center + forward * half;
        Vector3 side = new Vector3(forward.z, 0f, forward.x);
        bool alongX = Mathf.Abs(forward.x) > 0.5f;
        Vector3 Oriented(float length, float height, float width) => alongX ? new Vector3(length, height, width) : new Vector3(width, height, length);
        // Contremarche du haut, sous le bord du sol.
        mb.Box(head - forward * 0.05f + Vector3.down * (ShaftRise * 0.5f), Oriented(0.1f, ShaftRise, ShaftHalfWidth * 2f), 0.5f, NoTop);
        for (int k = 0; k < ShaftSteps; k++)
        {
            float top = -(k + 1) * ShaftRise;
            float h = top + ShaftDepth;
            if (h < 0.01f) continue;
            mb.Box(head + forward * ((k + 0.5f) * StepDepth) + Vector3.up * (top - h * 0.5f), Oriented(StepDepth, h, ShaftHalfWidth * 2f), 0.5f, 0b0011_0111);
        }
        AddRamp(props, foot + Vector3.down * ShaftDepth, head, ShaftHalfWidth * 2f);
        foreach (float s in new[] { -1f, 1f })
            AddSolid(mb, props, center + side * (s * (ShaftHalfWidth + 0.1f)) + Vector3.down * (ShaftDepth * 0.5f), Oriented(ShaftHalfLength * 2f, ShaftDepth, 0.2f), NoTop);
        float lintel = ShaftDepth - TubeCenterHeight - TubeDiameter * 0.5f;
        AddSolid(mb, props, center + forward * (ShaftHalfLength + 0.1f) + Vector3.down * (lintel * 0.5f), Oriented(0.2f, lintel, ShaftHalfWidth * 2f + 0.4f), NoTop);
        AddCollar(mb, foot + Vector3.down * (ShaftDepth - TubeCenterHeight) - forward * CollarOffset, -forward);
    }

    // Collerette autour d'une embouchure : un carré percé en rond, qui ferme les coins laissés entre l'ouverture et le tube rond.
    static void AddCollar(MeshBuilder mb, Vector3 center, Vector3 facing)
    {
        Vector3 across = new Vector3(facing.z, 0f, facing.x);
        for (int i = 0; i < CollarSides; i++)
        {
            float a0 = i * Mathf.PI * 2f / CollarSides, a1 = (i + 1) * Mathf.PI * 2f / CollarSides;
            Vector3 Inner(float a) => center + (across * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * CollarInnerRadius;
            Vector3 Outer(float a)
            {
                float c = Mathf.Cos(a), si = Mathf.Sin(a);
                return center + (across * c + Vector3.up * si) * (CollarHalf / Mathf.Max(Mathf.Abs(c), Mathf.Abs(si)));
            }
            mb.WorldQuad(Inner(a0), Outer(a0), Outer(a1), Inner(a1), facing, 0.5f);
        }
    }

    // Palier contre le mur, plein jusqu'au sol, et son escalier vers le centre de la salle.
    static void AddDeck(MeshBuilder mb, Transform props, Maze m, Vector2Int cell, int inward, float level, System.Random rnd)
    {
        Vector3 c = m.Center(cell.x, cell.y), o = new Vector3(DI[inward], 0f, DJ[inward]);
        Vector3 wall = c - o * (Cell * 0.5f - Wall * 0.5f);
        Vector3 side = new Vector3(o.z, 0f, o.x);
        bool alongX = Mathf.Abs(o.x) > 0.5f;
        float depth = DeckDepth - Wall * 0.5f;
        // Note 01 du chapitre 10.3 : au-dessus de 5 m dans une très haute salle, palier fin, sous lequel on passe.
        float bottom = m.RoomAt(cell.x, cell.y).ceil > TallRoom && level > ThinPlatformLevel ? level - ThinPlatformDepth : 0f;
        float height = level - bottom;
        Vector3 size = alongX ? new Vector3(depth, height, DeckHalfWidth * 2f) : new Vector3(DeckHalfWidth * 2f, height, depth);
        AddSolid(mb, props, wall + o * (depth * 0.5f) + Vector3.up * (bottom + height * 0.5f), size);
        AddRoomStairs(mb, props, wall + o * depth + Vector3.up * 0f, o, AerialSteps(level), level);
        if (Railed(m.RoomAt(cell.x, cell.y), rnd)) AddStairRails(mb, props, wall + o * depth + Vector3.up * level, wall + o * (depth + AerialSteps(level) * StepDepth), StairWidth);
    }

    static void AddSolid(MeshBuilder mb, Transform props, Vector3 center, Vector3 size, int faces = 63)
    {
        mb.Box(center, size, 0.5f, faces);
        var go = new GameObject("Plateforme");
        go.transform.SetParent(props, false);
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // Tube de 'from' à 'to' : morceaux du modèle Meshy et cage de collisions qui garde le joueur dedans. Pas de sol plat visible :
    // son intersection avec les nervures du tube dessinait des bords déchirés.
    static void AddTube(Transform props, Mesh tube, Vector3 from, Vector3 to, float floorY)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        Vector3 along = delta / length;
        bool alongX = Mathf.Abs(along.x) > 0.5f;
        int pieces = Mathf.Max(1, CeilSteps(length / TubeSegment));
        float piece = length / pieces;
        Quaternion rotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        for (int k = 0; k < pieces; k++)
        {
            var part = GameArt.MeshObject("Tube", props, tube, TubeMaterial);
            part.transform.position = new Vector3(from.x, floorY + TubeCenterHeight, from.z) + along * ((k + 0.5f) * piece);
            part.transform.rotation = rotation;
            part.transform.localScale = new Vector3(piece, TubeDiameter, TubeDiameter);
        }
        Vector3 mid = new Vector3((from.x + to.x) * 0.5f, floorY, (from.z + to.z) * 0.5f);
        Vector3 Oriented(float len, float height, float width) => alongX ? new Vector3(len, height, width) : new Vector3(width, height, len);
        var cage = new GameObject("Tube");
        cage.transform.SetParent(props, false);
        void Add(Vector3 center, Vector3 size)
        {
            var box = cage.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }
        Vector3 side = new Vector3(along.z, 0f, along.x);
        Add(mid + Vector3.down * 0.15f, Oriented(length + 0.4f, 0.3f, TubeDiameter));
        Add(mid + Vector3.up * (TubeRoofHeight + 0.1f), Oriented(length + 0.4f, 0.2f, TubeDiameter));
        foreach (float s in new[] { -1f, 1f })
            Add(mid + side * (s * (TubeWalkHalfWidth + 0.1f)) + Vector3.up * (TubeRoofHeight * 0.5f), Oriented(length + 0.4f, TubeRoofHeight, 0.2f));
    }

    // ================= Biseaux, rambardes et fenêtres (fin du chapitre 10.3, V0.6.8) =================

    // Renfoncement en biseau : le coin haut d'un couloir droit est comblé par un pan incliné en damier, du mur (entre le sol et 50 % de
    // la hauteur) au plafond (dans les 50 % centrales de la largeur). Des deux côtés, chaque pan s'arrête avant le milieu pour laisser
    // une bande de plafond à la lampe. Le pan n'est pas dans le bâti : les entités, qui suivent la grille au sol, passent dessous.
    const float BevelCeilingMin = 0.25f, BevelCeilingMax = 0.75f, BevelBothMax = 0.39f;

    static void BuildBevels(Maze m, Transform root, ZoneRefs refs, System.Random rnd)
    {
        var barred = new HashSet<Vector2Int>(m.archCells);
        barred.UnionWith(m.keepClear);
        barred.Add(m.start);
        for (int d = 0; d < 4; d++) barred.Add(m.start + new Vector2Int(DI[d], DJ[d]));
        foreach (Glyph g in refs.neutralGlyphs)

            if (m.CellAt(g.transform.position, out int gi, out int gj)) barred.Add(new Vector2Int(gi, gj));

        bool Straight(int i, int j, bool alongZ)
        {
            if (!m.InGrid(i, j) || m.RoomAt(i, j) != null || m.Reserved(i, j) || m.Fixed(i, j) || m.NoPlainFloor(i, j) || !Mathf.Approximately(m.Ceil(i, j), m.CorridorCeil(i, j))) return false;
            int side = alongZ ? 0 : 2;
            return HasWall(m, i, j, side) && HasWall(m, i, j, side + 1) && !m.HasWallHole(i, j, side) && !m.HasWallHole(i, j, side + 1);
        }

        Transform parent = null;
        int chunks = (m.N + WallChunkSize - 1) / WallChunkSize;
        var builders = new MeshBuilder[chunks, chunks];
        var brickBuilders = new MeshBuilder[chunks, chunks];
        foreach (bool alongZ in new[] { true, false })
            for (int line = 0; line < m.N; line++)
                for (int t = 0; t < m.N;)
                {
                    Vector2Int Cell2(int k) => alongZ ? new Vector2Int(line, k) : new Vector2Int(k, line);
                    if (!Straight(Cell2(t).x, Cell2(t).y, alongZ)) { t++; continue; }
                    int first = t;
                    bool allowed = true;
                    while (t < m.N && Straight(Cell2(t).x, Cell2(t).y, alongZ) && m.InStructure(Cell2(t).x, Cell2(t).y) == m.InStructure(Cell2(first).x, Cell2(first).y))
                    {
                        if (barred.Contains(Cell2(t))) allowed = false;
                        t++;
                    }
                    if (!allowed || rnd.NextDouble() >= (m.InStructure(Cell2(first).x, Cell2(first).y) ? m.structureBevelChance : m.bevelChance)) continue;
                    if (parent == null)
                    {
                        parent = new GameObject("Biseaux").transform;
                        parent.SetParent(root, false);
                    }
                    // V0.7.21 (Note 09) : au Château, le renfoncement en biseau est en briques noires et blanches, comme ses murs.
                    var first2 = Cell2(first);
                    bool brick = m.brickWalls && m.InStructure(first2.x, first2.y) && m.TerrainAt(first2.x, first2.y) == TerrainKind.Chateau;
                    AddBevelRun(m, parent, brick ? brickBuilders : builders, Cell2, first, t, alongZ, rnd);
                }
        if (parent == null) return;
        for (int x = 0; x < chunks; x++)
            for (int y = 0; y < chunks; y++)
            {
                if (builders[x, y] != null) GameArt.MeshObject("Biseau_" + x + "_" + y, parent, builders[x, y].Build("Biseau"), GameArt.CheckerWall);
                if (brickBuilders[x, y] != null) GameArt.MeshObject("BiseauBriques_" + x + "_" + y, parent, brickBuilders[x, y].Build("BiseauBriques"), GameArt.BrickWall);
            }
    }

    // Biseau(x) du couloir formé des cellules [first, end[ : à gauche, à droite, ou des deux côtés.
    static void AddBevelRun(Maze m, Transform parent, MeshBuilder[,] builders, System.Func<int, Vector2Int> cellAt, int first, int end, bool alongZ, System.Random rnd)
    {
        const float texScale = 0.5f, overlap = 0.03f;
        float height = m.CorridorCeil(cellAt(first).x, cellAt(first).y), width = Cell - Wall, halfWidth = width * 0.5f;
        int kind = rnd.Next(3);
        bool both = kind == 2;
        Vector3 c0 = m.Center(cellAt(first).x, cellAt(first).y);
        float across0 = alongZ ? c0.x : c0.z;
        float start = (alongZ ? c0.z : c0.x) - Cell * 0.5f, stop = start + (end - first) * Cell;
        Vector3 At(float along, float offset, float y) => alongZ ? new Vector3(across0 + offset, y, along) : new Vector3(along, y, across0 + offset);
        Vector3 forward = alongZ ? Vector3.forward : Vector3.right;
        float freeLow = -halfWidth, freeHigh = halfWidth;

        foreach (float s in new[] { -1f, 1f })
        {
            if (!both && (s < 0f) != (kind == 0)) continue;
            float wallY = Rand(rnd, 0f, height * 0.5f);
            float reach = Rand(rnd, BevelCeilingMin, both ? BevelBothMax : BevelCeilingMax) * width;
            if (s < 0f) freeLow += reach; else freeHigh -= reach;
            float offsetTop = s * (halfWidth - reach), offsetWall = s * halfWidth;
            Vector2 slope = new Vector2(offsetTop - offsetWall, height - wallY);
            float slopeLength = slope.magnitude;
            slope /= slopeLength;
            // Les bords du pan s'engagent un peu dans le mur et le plafond : aucune fente.
            float lowOffset = offsetWall - slope.x * overlap, lowY = wallY - slope.y * overlap;
            float highOffset = offsetTop + slope.x * overlap, highY = height + slope.y * overlap;
            // Normale du pan : vers le bas et vers le milieu du couloir.
            Vector3 normal = alongZ ? new Vector3(-s * (height - wallY), -reach, 0f).normalized : new Vector3(0f, -reach, -s * (height - wallY)).normalized;

            for (int k = first; k < end; k++)
            {
                Vector2Int cell = cellAt(k);
                MeshBuilder mb = builders[cell.x / WallChunkSize, cell.y / WallChunkSize] ??= new MeshBuilder();
                float a0 = start + (k - first) * Cell, a1 = a0 + Cell;
                mb.Quad(At(a0, lowOffset, lowY), At(a1, lowOffset, lowY), At(a1, highOffset, highY), At(a0, highOffset, highY), normal,
                    new Vector2(a0, 0f) * texScale, new Vector2(a1, 0f) * texScale, new Vector2(a1, slopeLength) * texScale, new Vector2(a0, slopeLength) * texScale);
            }
            // Extrémités du pan, visibles à l'entrée du couloir.
            Vector2Int e0 = cellAt(first), e1 = cellAt(end - 1);
            MeshBuilder cap0 = builders[e0.x / WallChunkSize, e0.y / WallChunkSize] ??= new MeshBuilder(), cap1 = builders[e1.x / WallChunkSize, e1.y / WallChunkSize] ??= new MeshBuilder();
            cap0.WorldQuad(At(start, offsetWall, wallY), At(start, offsetWall, height), At(start, offsetTop, height), At(start, offsetTop, height), -forward, texScale);
            cap1.WorldQuad(At(stop, offsetWall, wallY), At(stop, offsetWall, height), At(stop, offsetTop, height), At(stop, offsetTop, height), forward, texScale);

            var vertices = new[] { At(start, offsetWall, wallY), At(start, offsetWall, height), At(start, offsetTop, height), At(stop, offsetWall, wallY), At(stop, offsetWall, height), At(stop, offsetTop, height) };
            AddConvexCollider(parent, "Biseau", vertices);
        }

        // La lampe du couloir se place au milieu de la bande de plafond restée libre.
        Vector3 lampShift = (alongZ ? Vector3.right : Vector3.forward) * ((freeLow + freeHigh) * 0.5f);
        for (int k = first; k < end; k++) m.bevels[cellAt(k)] = lampShift;
    }

    static void AddConvexCollider(Transform parent, string name, Vector3[] vertices)
    {
        var triangles = new List<int>();
        for (int k = 1; k + 1 < vertices.Length; k++) triangles.AddRange(new[] { 0, k, k + 1 });
        var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles.ToArray() };
        mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = true;
    }

    // Rambardes (salles de plus de 20 m) : parapet plein en damier, à la manière de la photo du GDD.
    const float RailHeight = 1.05f, RailThickness = 0.14f;
    // V0.8.6 (Note 02) : rambarde posée sur des marches : sa face extérieure rentrée de 1,5 cm par rapport au flanc des marches
    // (avant : dans le même plan, les deux faces scintillaient l'une contre l'autre).
    const float RailOnStepInset = 0.015f;

    static float RoomHeight(Room room) => room.ceil - room.floor + room.pitDepth;
    static bool Railed(Room room, System.Random rnd) => RoomHeight(room) > GameRules.RailRoomHeight && rnd.NextDouble() < GameRules.RailChance;

    // Parapet posé de 'a' à 'b' (points au sol ou sur les marches : il suit la pente), d'épaisseur prise le long de 'across'.
    static void AddRail(MeshBuilder mb, Transform props, Vector3 a, Vector3 b, Vector3 across)
    {
        const float texScale = 0.5f;
        Vector3 up = Vector3.up * RailHeight, half = across * (RailThickness * 0.5f), along = b - a;
        Vector3 flat = new Vector3(along.x, 0f, along.z);
        float flatLength = flat.magnitude;
        flat /= flatLength;
        Vector3 top = Vector3.Cross(across, along).normalized;
        if (top.y < 0f) top = -top;
        mb.WorldQuad(a + half, b + half, b + half + up, a + half + up, across, texScale);
        mb.WorldQuad(a - half, b - half, b - half + up, a - half + up, -across, texScale);
        mb.WorldQuad(a - half + up, b - half + up, b + half + up, a + half + up, top, texScale);
        mb.WorldQuad(a - half, b - half, b + half, a + half, -top, texScale);
        mb.WorldQuad(a - half, a + half, a + half + up, a - half + up, -flat, texScale);
        mb.WorldQuad(b - half, b + half, b + half + up, b - half + up, flat, texScale);

        var go = new GameObject("Rambarde");
        go.transform.SetParent(props, false);
        go.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
        go.transform.position = (a + b) * 0.5f + up * 0.5f;
        go.AddComponent<BoxCollider>().size = new Vector3(RailThickness, RailHeight * flatLength / along.magnitude, along.magnitude);
    }

    // Rambardes des deux côtés d'un escalier (descendant de 'head' à 'foot'), juste à l'extérieur de ses marches : la grille des
    // entités n'en est pas réduite.
    static void AddStairRails(MeshBuilder mb, Transform props, Vector3 head, Vector3 foot, float width)
    {
        Vector3 along = new Vector3(foot.x - head.x, 0f, foot.z - head.z).normalized;
        Vector3 across = new Vector3(along.z, 0f, along.x);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 edge = across * (s * (width * 0.5f + RailThickness * 0.5f));
            AddRail(mb, props, foot + edge, head + edge, across);
        }
    }

    // Plateformes de coin à plus de 10 m : leurs bords libres, sauf les arrivées d'escalier et de pont. Une plateforme qui porte une
    // borne, un pont suspendu ou un toboggan n'en a pas (ils passent par ses bords).
    static void BuildRails(Maze m, Transform root, System.Random rnd)
    {
        Transform props = null;
        MeshBuilder mb = null;
        float clear = GalleryWidth + 0.15f;
        foreach (Room room in m.rooms)
            foreach (GalleryCorner c in room.corners)
            {
                if (c.used || c.outline == null || c.level - room.floor <= GameRules.RailPlatformLevel || !Railed(room, rnd)) continue;
                if (props == null)
                {
                    props = new GameObject("Rambardes").transform;
                    props.SetParent(root, false);
                    mb = new MeshBuilder();
                }
                for (int i = 1; i + 1 < c.outline.Count; i++)
                {
                    Vector2 p = c.outline[i], q = c.outline[i + 1];
                    if (!ClipRail(ref p, ref q, clear)) continue;
                    Vector3 a = c.point + c.u * p.x + c.v * p.y + Vector3.up * c.level, b = c.point + c.u * q.x + c.v * q.y + Vector3.up * c.level;
                    Vector3 d = (b - a).normalized, across = new Vector3(d.z, 0f, -d.x);
                    if (Vector3.Dot(across, new Vector3(a.x - c.point.x, 0f, a.z - c.point.z)) < 0f) across = -across;
                    Vector3 inset = -across * (RailThickness * 0.5f);
                    AddRail(mb, props, a + inset, b + inset, across);
                }
            }
        if (mb != null && !mb.IsEmpty) GameArt.MeshObject("Rambardes", props, mb.Build("Rambardes"), GameArt.CheckerWall);
    }

    // Garde la partie du segment où les deux coordonnées valent au moins 'min' ; faux s'il n'en reste rien.
    static bool ClipRail(ref Vector2 p, ref Vector2 q, float min)
    {
        float t0 = 0f, t1 = 1f;
        for (int axis = 0; axis < 2; axis++)
        {
            float a = p[axis], b = q[axis];
            if (a < min && b < min) return false;
            if (a < min) t0 = Mathf.Max(t0, (min - a) / (b - a));
            else if (b < min) t1 = Mathf.Min(t1, (min - a) / (b - a));
        }
        if (t1 - t0 < 0.02f) return false;
        Vector2 from = p, to = q;
        p = Vector2.Lerp(from, to, t0);
        q = Vector2.Lerp(from, to, t1);
        return true;
    }

    static Bounds Occupied(Vector3 a, Vector3 b, float low, float high)
    {
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(Mathf.Min(a.x, b.x), low, Mathf.Min(a.z, b.z)), new Vector3(Mathf.Max(a.x, b.x), high, Mathf.Max(a.z, b.z)));
        return bounds;
    }

    // Fenêtres d'immeuble brutaliste soviétique (salles de plus de 30 m, murs au-dessus de 20 m), une par cellule de mur et par rangée,
    // d'après le schéma du GDD : plaque de pierre, cadre de pierre plus saillant (trois vitres au-dessus d'une allège), vitres noires,
    // 10 % allumées.
    const float WindowWidth = 4.7f, WindowHeight = 3.1f, WindowPitch = 3.4f, WindowTopMargin = 0.5f, WindowSillRatio = 0.42f;
    const float WindowPlate = 0.12f, WindowFrame = 0.32f, WindowInset = 0.15f, WindowBar = 0.16f, WindowMullion = 0.22f;

    static void BuildWindows(Maze m, Transform root, System.Random rnd)
    {
        Transform parent = null;
        foreach (Room room in m.rooms)
        {
            if (room.plain || room.ceil - room.floor <= GameRules.WindowRoomHeight) continue;
            MeshBuilder stone = new MeshBuilder(), dark = new MeshBuilder(), lit = new MeshBuilder();
            foreach (Vector2Int c in room.cells)
                for (int d = 0; d < 4; d++)
                {
                    int ni = c.x + DI[d], nj = c.y + DJ[d];
                    if (m.RoomAt(ni, nj) == room) continue;
                    Vector3 toWall = new Vector3(DI[d], 0f, DJ[d]), along = new Vector3(DJ[d], 0f, DI[d]);
                    Vector3 wall = m.Center(c.x, c.y) + toWall * (Cell * 0.5f - Wall * 0.5f);
                    bool solid = HasWall(m, c.x, c.y, d);
                    for (float y = GameRules.WindowMinLevel + 0.3f; y + WindowHeight <= room.ceil - WindowTopMargin; y += WindowPitch)
                    {
                        // Sans mur plein, seul le linteau au-dessus d'un plafond voisin plus bas porte une fenêtre.
                        if (!solid && m.Ceil(ni, nj) > y) continue;
                        Bounds panel = Occupied(wall - along * (WindowWidth * 0.5f), wall + along * (WindowWidth * 0.5f) - toWall * WindowFrame, y, y + WindowHeight);
                        if (room.occupied.Exists(b => b.Intersects(panel))) continue;
                        bool on = rnd.NextDouble() < GameRules.LitWindowChance;
                        AddWindow(stone, on ? lit : dark, wall, along, -toWall, y);
                    }
                }
            if (stone.IsEmpty) continue;
            if (parent == null)
            {
                parent = new GameObject("Fenetres").transform;
                parent.SetParent(root, false);
            }
            GameArt.MeshObject("Fenetres_Pierre", parent, stone.Build("Fenetres"), GameArt.WindowStone);
            if (!dark.IsEmpty) GameArt.MeshObject("Fenetres_Vitres", parent, dark.Build("Vitres"), GameArt.WindowDark);
            if (!lit.IsEmpty) GameArt.MeshObject("Fenetres_Allumees", parent, lit.Build("Vitres"), GameArt.WindowLit);
        }
        rnd.Next();   // V0.7.27 (Note 02) : ancien tirage de l'EE1 (supprimé), gardé pour ne pas changer le reste de la zone.
    }

    // 'width', 'height' : V0.7.15 (Note 02), le même modèle à la taille des fenêtres des façades du Blockhaus.
    static void AddWindow(MeshBuilder stone, MeshBuilder glass, Vector3 wall, Vector3 along, Vector3 normal, float y, float width = WindowWidth, float height = WindowHeight)
    {
        const float texScale = 0.25f;
        Vector3 At(float u, float v, float depth) => wall + along * u + Vector3.up * (y + v) + normal * depth;

        // Volume saillant : face avant et quatre tranches.
        void Slab(float u0, float u1, float v0, float v1, float depth)
        {
            stone.WorldQuad(At(u0, v0, depth), At(u1, v0, depth), At(u1, v1, depth), At(u0, v1, depth), normal, texScale);
            stone.WorldQuad(At(u0, v0, 0f), At(u1, v0, 0f), At(u1, v0, depth), At(u0, v0, depth), Vector3.down, texScale);
            stone.WorldQuad(At(u0, v1, 0f), At(u1, v1, 0f), At(u1, v1, depth), At(u0, v1, depth), Vector3.up, texScale);
            stone.WorldQuad(At(u0, v0, 0f), At(u0, v1, 0f), At(u0, v1, depth), At(u0, v0, depth), -along, texScale);
            stone.WorldQuad(At(u1, v0, 0f), At(u1, v1, 0f), At(u1, v1, depth), At(u1, v0, depth), along, texScale);
        }

        float half = width * 0.5f, inner = half - WindowInset, top = height - WindowInset, sill = height * WindowSillRatio;
        Slab(-half, half, 0f, height, WindowPlate);
        Slab(-inner, inner, WindowInset, WindowInset + WindowBar, WindowFrame);
        Slab(-inner, inner, top - WindowBar, top, WindowFrame);
        Slab(-inner, -inner + WindowBar, WindowInset, top, WindowFrame);
        Slab(inner - WindowBar, inner, WindowInset, top, WindowFrame);
        Slab(-inner, inner, sill, sill + WindowBar, WindowFrame);
        float mullion = width * WindowMullion, bar = WindowBar * 0.5f, glassLow = sill + WindowBar, glassHigh = top - WindowBar, glassSide = inner - WindowBar;
        foreach (float s in new[] { -1f, 1f }) Slab(s * mullion - bar, s * mullion + bar, glassLow, glassHigh, WindowFrame);

        // V0.7.22 : la vitre à 6 cm devant la plaque (avant : 1 cm, elle scintillait avec elle de loin), toujours en retrait du cadre.
        const float glassDepth = WindowPlate + 0.06f;
        foreach (var (u0, u1) in new[] { (-glassSide, -mullion - bar), (-mullion + bar, mullion - bar), (mullion + bar, glassSide) })
            glass.WorldQuad(At(u0, glassLow, glassDepth), At(u1, glassLow, glassDepth), At(u1, glassHigh, glassDepth), At(u0, glassHigh, glassDepth), normal, texScale);
    }

    // Une zone sur deux, à partir de la Zone 2 : la statue de Pavlov se dresse dans la plus grande salle de plain-pied.
    // La salle est rehaussée s'il le faut, pour laisser au moins 2 m entre le sommet de la tête et le plafond.
    static void ChooseStatueRoom(Maze m, System.Random rnd)
    {
        if (m.zone < 2 || rnd.NextDouble() >= StatueChance) return;
        Room best = null;
        foreach (Room room in m.rooms)
        {
            if (room.plain || room.unique >= 0 || room.floor > 0f || room.levels != null || room.rect.width < 2 || room.rect.height < 2) continue;
            if (room.style == RoomStyle.Pit || room.style == RoomStyle.Chaotic || room.style == RoomStyle.Template) continue;
            if (best == null || room.rect.width * room.rect.height > best.rect.width * best.rect.height) best = room;
        }
        if (best == null) return;
        float side = Mathf.Min(best.rect.width, best.rect.height) * Cell - Wall;
        float tallest = Mathf.Min(StatueMaxHeight, 10f * m.zone - StatueHeadroom, (side - StatueAisle) / StatueFootprint);
        if (tallest < StatueMinHeight) return;
        best.statueHeight = Rand(rnd, StatueMinHeight, tallest);
        best.ceil = Mathf.Max(best.ceil, best.statueHeight + StatueHeadroom);
        // V0.6.8 : 50 % dans une salle vide, 50 % dans une salle qui garde son décor ; 5 % à tête de chien.
        best.statueFilled = rnd.NextDouble() < GameRules.StatueFilledRoomChance;
        best.statueDog = rnd.NextDouble() < GameRules.StatueDogHeadChance;
        if (!best.statueFilled) best.chess = false;
    }

    static List<Vector3> statueLog;

    // Volumes de la statue (fractions de sa boîte englobante, x, y, z ; mesurés sur le modèle Meshy) : piédestal (5 % de la hauteur),
    // jambes, manteau, tête.
    static readonly (Vector3 lo, Vector3 hi)[] StatueSolids =
    {
        (new Vector3(0f, 0f, 0f), new Vector3(1f, 0.05f, 1f)),
        (new Vector3(0.19f, 0.05f, 0.14f), new Vector3(0.83f, 0.275f, 0.72f)),
        (new Vector3(0.03f, 0.275f, 0.07f), new Vector3(0.99f, 0.85f, 0.92f)),
        (new Vector3(0.3f, 0.85f, 0.23f), new Vector3(0.71f, 1f, 0.69f)),
    };

    static void AddStatue(Transform parent, Vector3 center, float height, List<Vector3> spots, bool dogHead)
    {
        statueLog?.Add(center);
        var statue = GameArt.SpawnModel("Decor/StatuePavlov", parent, height);
        if (statue == null) return;
        statue.name = "Statue de Pavlov";
        // Légère lueur de sa propre texture : sous les hauts plafonds, la lampe seule la laisserait presque noire.
        Texture2D granite = Resources.Load<Texture2D>("Art/Decor/StatuePavlov_base_color");
        Material stone = GameArt.Emissive("StatuePavlov", Color.white, new Color(0.42f, 0.42f, 0.42f));
        stone.mainTexture = granite;
        stone.SetTexture("_EmissionMap", granite);
        foreach (var r in statue.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = stone;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        statue.transform.position = new Vector3(center.x, 0f, center.z);
        // Elle regarde vers le sud, d'où arrivent les joueurs.
        statue.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Bounds b = GameArt.LocalBounds(statue.transform);
        // V0.7.22 (Note 06) : collision au plus près du modèle : le piédestal (un bloc plat), puis les jambes, le manteau et la tête,
        // de moins en moins larges : on peut monter sur le piédestal et marcher autour de Pavlov (avant : une seule boîte englobante,
        // on butait contre le vide au-dessus du piédestal).
        foreach (var (lo, hi) in StatueSolids)
        {
            var solid = statue.AddComponent<BoxCollider>();
            Vector3 min = b.min + Vector3.Scale(lo, b.size), max = b.min + Vector3.Scale(hi, b.size);
            solid.center = (min + max) * 0.5f;
            solid.size = max - min;
        }
        float clearance = Mathf.Max(b.size.x, b.size.z) * 0.75f + MoundClearance;
        spots.RemoveAll(s => Flat(s - center) < clearance);
        if (dogHead) PutDogHead(statue, b, stone);
    }

    // Tête de chien de Snoops (Tete1), dans la pierre de la statue, à la place de celle d'Ivan Pavlov (corps sans tête préparé dans
    // l'éditeur par "FunGame/Préparer les modèles V0.6.8").
    static void PutDogHead(GameObject statue, Bounds b, Material stone)
    {
        Mesh body = Resources.Load<Mesh>("Art/Decor/StatuePavlovSansTete"), head = Resources.Load<Mesh>("Art/Decor/TetesChiens/Tete1");
        if (body == null || head == null) return;
        foreach (var mf in statue.GetComponentsInChildren<MeshFilter>()) mf.sharedMesh = body;
        var go = GameArt.MeshObject("TeteDeChien", statue.transform, head, stone);
        go.transform.localPosition = new Vector3(b.min.x + b.size.x * GameRules.StatueNeckX, b.min.y + b.size.y * GameRules.StatueHeadBase, b.min.z + b.size.z * GameRules.StatueNeckZ);
        go.transform.localScale = Vector3.one * b.size.y * GameRules.StatueDogHeadSize;
        go.GetComponent<MeshRenderer>().reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    // Pilier de béton gris sous une plateforme (sur un câble : pas de pilier, la plateforme flotte).
    static void AddPillar(Transform parent, Vector3 foot, float height)
    {
        if (NearCable(foot, 0.25f, foot.y, foot.y + height)) return;
        var go = GameArt.Prim(PrimitiveType.Cube, parent, foot + Vector3.up * (height * 0.5f), new Vector3(0.35f, height, 0.35f), GameArt.Concrete, true);
        go.name = "Pilier";
        greyBlocks.Add(go.transform);
    }

    // Faux : refusé, trop près d'un néon ou d'un câble.
    static bool AddBlock(Transform parent, Vector3 pos, float floor, float ceil, System.Random rnd)
    {
        var size = new Vector3(Rand(rnd, 0.8f, 1.8f), Rand(rnd, 0.5f, 1.6f), Rand(rnd, 0.8f, 1.8f));
        bool hanging = rnd.NextDouble() < 0.4;
        Vector3 p = new Vector3(pos.x, hanging ? ceil - size.y * 0.5f : floor + size.y * 0.5f, pos.z);
        Vector3 tall = Vector3.up * (size.y * 0.5f);
        float around = new Vector2(size.x, size.z).magnitude * 0.5f;
        if (NearNeon(p - tall, p + tall, around) || NearCable(p, around, p.y - tall.y, p.y + tall.y)) return false;
        var block = GameArt.Prim(PrimitiveType.Cube, parent, p, size, GameArt.Concrete, true);
        block.name = "Bloc";
        greyBlocks.Add(block.transform);
        return true;
    }
}
